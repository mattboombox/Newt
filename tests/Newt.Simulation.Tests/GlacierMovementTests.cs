using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class GlacierMovementTests
{
    [Fact]
    public void TallGlaciersUseMountainMovementWithoutMountainFood()
    {
        var mountain = new SimulationWorld(3, 2, Terrain.Mountain);
        var glacier = new SimulationWorld(3, 2, Terrain.Glacier);
        GridPosition tile = new(1, 1);
        mountain.SetElevation(tile, 0.8f);
        glacier.SetElevation(tile, 0.8f);
        mountain.SetTemperature(tile, 0.5f);
        glacier.SetTemperature(tile, 0.1f);
        var canLive = typeof(SimulationWorld).GetMethod("CanLiveOn", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var species in Enum.GetValues<CritterSpecies>())
            Assert.Equal((bool)canLive.Invoke(mountain, [species, 4])!,
                (bool)canLive.Invoke(glacier, [species, 4])!);
        Assert.Equal(Terrain.Glacier, glacier.GetSurfaceTerrain(tile));
        Assert.Equal(0, glacier.GetTileNutritionCapacity(tile));
        glacier.AddCritter(CritterSpecies.Goat, tile);
        glacier.SetElevation(new(0, 0), 0.8f);
        Assert.Throws<InvalidOperationException>(() => glacier.AddCritter(CritterSpecies.Deer, new(0, 0)));
    }

    [Theory]
    [InlineData(0.3f, true)]
    [InlineData(TerrainClassifier.MountainElevationThreshold, true)]
    [InlineData(0.8f, false)]
    public void LowGlaciersRemainWalkable(float elevation, bool walkable)
    {
        var world = new SimulationWorld(1, 1, Terrain.Glacier);
        GridPosition tile = new(0, 0);
        world.SetElevation(tile, elevation);
        var canLive = typeof(SimulationWorld).GetMethod("CanLiveOn", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.Equal(walkable, (bool)canLive.Invoke(world, [CritterSpecies.Deer, 0])!);
    }

    [Fact]
    public void TallGlaciersBlockDiagonalCornerCuttingLikeMountains()
    {
        var world = new SimulationWorld(3, 3, Terrain.Plains);
        foreach (var tile in new[] { new GridPosition(1, 0), new GridPosition(0, 1) })
        {
            world.SetTerrain(tile, Terrain.Glacier);
            world.SetElevation(tile, 0.8f);
        }
        var clear = typeof(SimulationWorld).GetMethod("IsMovementDiagonalClear", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.False((bool)clear.Invoke(world, [new GridPosition(0, 0), new GridPosition(1, 1)])!);
        world.SetElevation(new(1, 0), 0.3f);
        world.SetElevation(new(0, 1), 0.3f);
        Assert.True((bool)clear.Invoke(world, [new GridPosition(0, 0), new GridPosition(1, 1)])!);
    }

    [Fact]
    public void CubeNeighborSpritesHaveNormalSizeAndFeetAboveTheSurfaceOnCurvedWorlds()
    {
        var foot = new System.Numerics.Vector3(10, 20, 30);
        var up = System.Numerics.Vector3.Normalize(new System.Numerics.Vector3(1, 2, 3));
        var frame = ThreeDGeometry.FrozenNeighborFrame(foot, up, System.Numerics.Vector3.UnitX,
            ThreeDGeometry.CritterSpriteScale);
        Assert.InRange(frame.Right.Length() * 2, 0.72f, 0.74f);
        Assert.InRange(frame.Up.Length() * 2, 0.72f, 0.74f);
        Assert.InRange(Math.Abs(System.Numerics.Vector3.Dot(frame.Right, up)), 0, 0.00001f);
        foreach (var bottom in new[] { frame.Center - frame.Up - frame.Right, frame.Center - frame.Up + frame.Right })
            Assert.InRange(Math.Abs(System.Numerics.Vector3.Dot(bottom - foot, up)), 0, 0.00001f);
        Assert.True(frame.Up.Length() * 2 < 0.78f); // Fits beside the ice cube.
    }

    [Fact]
    public void CubeNeighborsStayOutsideTheCubeAndFaceFourStableDirections()
    {
        var sides = Enumerable.Range(1, 4).Select(id => ThreeDGeometry.FrozenCubeNeighbor(new(id))).ToArray();
        Assert.Equal(4, sides.Distinct().Count());
        foreach (var side in sides)
        {
            Assert.True(Math.Abs(side.X) > 0.36f || Math.Abs(side.Z) > 0.36f);
            Assert.Equal(0, side.X * side.RightX + side.Z * side.RightZ);
            Assert.Equal(1, side.RightX * side.RightX + side.RightZ * side.RightZ);
        }
    }
}
