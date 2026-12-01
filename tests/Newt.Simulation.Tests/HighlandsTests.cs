using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class HighlandsTests
{
    [Theory]
    [InlineData(0.34f, Terrain.Plains)]
    [InlineData(0.341f, Terrain.Hills)]
    [InlineData(0.495f, Terrain.Hills)]
    [InlineData(0.496f, Terrain.Highlands)]
    [InlineData(0.65f, Terrain.Highlands)]
    [InlineData(0.651f, Terrain.Mountain)]
    public void FormerHillsBandIsSplitWithoutWideningMountains(float elevation, Terrain expected)
    {
        var world = new SimulationWorld(3, 3, Terrain.Plains);
        GridPosition position = new(1, 1);
        world.SetElevation(position, elevation);
        TerrainClassifier.RefreshImpactLandform(world, position);
        Assert.Equal(expected, world.GetTerrain(position));
    }

    [Theory]
    [InlineData(0.5f, 0.1f, Biome.Grassland)]
    [InlineData(0.5f, 0.5f, Biome.Forest)]
    [InlineData(0.25f, 0.1f, Biome.Tundra)]
    [InlineData(0.25f, 0.5f, Biome.Taiga)]
    [InlineData(0.1f, 0.5f, Biome.Arctic)]
    [InlineData(0.5f, 0.9f, Biome.Forest)]
    [InlineData(0.25f, 0.9f, Biome.Taiga)]
    public void HighlandsKeepClimateDrivenBiomesAndExistingUplandWetlandFallbacks(float temperature, float moisture, Biome expected)
    {
        var world = new SimulationWorld(1, 1, Terrain.Highlands);
        GridPosition position = new(0, 0);
        world.SetTemperature(position, temperature);
        world.SetMoisture(position, moisture);
        ClimateSystem.RebuildBiomeAt(world, position);
        Assert.Equal(expected, world.GetBiome(position));
        Assert.Equal(Terrain.Highlands, world.GetTerrain(position));
    }

    [Theory]
    [InlineData(CritterHabitat.LandDweller)]
    [InlineData(CritterHabitat.LandAndWaterDweller)]
    public void HighlandsRemainOrdinaryLandHabitat(CritterHabitat habitat) =>
        Assert.True(CritterHabitats.CanOccupy(habitat, Terrain.Highlands, SurfaceWaterKind.None, Biome.Grassland));

    [Fact]
    public void HighlandsCanStartSpringsAndRecoverFromBarrenStone()
    {
        var world = new SimulationWorld(3, 3, Terrain.Highlands);
        Assert.True(Hydrology.IsSnowmeltSource(world, new(1, 1)));
        Assert.True(LifeSystem.IsBarrenStoneTerrain(Terrain.Highlands));
    }

    [Fact]
    public void RoadsClimbViaHillsInsteadOfJumpingDirectlyToHighlands()
    {
        var world = new SimulationWorld(8, 3, Terrain.Ocean);
        world.SetTerrain(new(1, 1), Terrain.Plains);
        world.SetTerrain(new(2, 1), Terrain.Hills);
        world.SetTerrain(new(3, 1), Terrain.Highlands);
        for (var x = 1; x <= 3; x++)
        {
            world.SetTemperature(new(x, 1), 0.5f);
            world.SetBiome(new(x, 1), Biome.Grassland);
        }
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var find = typeof(SimulationWorld).GetMethod("FindRoadPath", flags, null,
            [typeof(IEnumerable<int>), typeof(HashSet<int>), typeof(bool)], null)!;
        var path = (List<int>?)find.Invoke(world, [new[] { 9 }, new HashSet<int> { 11 }, true]);
        Assert.Equal(new[] { 9, 10, 11 }, path);
        world.SetTerrain(new(2, 1), Terrain.Highlands);
        Assert.Null(find.Invoke(world, [new[] { 9 }, new HashSet<int> { 11 }, true]));
        Assert.Equal(13, SimulationWorld.GetRoadConstructionCost(Terrain.Hills, Biome.Grassland));
        Assert.Equal(17, SimulationWorld.GetRoadConstructionCost(Terrain.Highlands, Biome.Grassland));
    }
}
