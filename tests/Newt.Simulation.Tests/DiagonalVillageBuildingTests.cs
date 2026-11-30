using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class DiagonalVillageBuildingTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void ManualAndAutomaticBuildingsRespectBothSidesOfMountainCorners(bool firstBlocked, bool secondBlocked, bool wrap)
    {
        foreach (var manual in new[] { false, true })
        {
            var (world, center, corner) = CornerWorld(firstBlocked, secondBlocked, wrap);
            var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
            var village = center.Y * world.Width + center.X;
            structures[village] = ApeStructureKind.Village;
            var built = manual ? world.TryPlaceApeBuilding(corner, ApeStructureKind.Farm)
                : world.TryBuildApeStructure(village, ApeStructureKind.Farm);
            Assert.Equal(!firstBlocked && !secondBlocked, built);
            if (built)
            {
                Assert.Equal(ApeStructureKind.Farm, world.GetApeStructure(corner));
                Assert.Equal(center, world.GetApeStructureVillage(corner));
            }
            else Assert.Null(world.GetApeStructure(corner));
        }
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void InitialVillageSiteRequiresAccessibleAuxiliaryBuilding(bool firstBlocked, bool secondBlocked, bool wrap)
    {
        var (world, center, _) = CornerWorld(firstBlocked, secondBlocked, wrap);
        Assert.Equal(!firstBlocked && !secondBlocked, world.TrySpawnTestApeVillage(center));
    }

    private static (SimulationWorld World, GridPosition Center, GridPosition Corner) CornerWorld(bool firstBlocked, bool secondBlocked, bool wrap)
    {
        var world = new SimulationWorld(40, 20, Terrain.Mountain, seed: 17);
        var center = new GridPosition(wrap ? 39 : 10, 10);
        var corner = new GridPosition(wrap ? 0 : 11, 11);
        world.SetTerrain(center, Terrain.Plains);
        world.SetTerrain(corner, Terrain.Plains);
        world.SetBiome(corner, Biome.Grassland);
        world.SetTerrain(new(corner.X, center.Y), firstBlocked ? Terrain.Mountain : Terrain.Beach);
        world.SetTerrain(new(center.X, corner.Y), secondBlocked ? Terrain.Mountain : Terrain.Beach);
        return (world, center, corner);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VillagesDoNotMergeAcrossBlockedMountainCorner(bool wrap)
    {
        var (world, center, corner) = CornerWorld(true, false, wrap);
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
        var ids = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageIds", Private)!.GetValue(world)!;
        var first = center.Y * world.Width + center.X;
        var second = corner.Y * world.Width + corner.X;
        structures[first] = structures[second] = ApeStructureKind.Village;
        ids[first] = 1;
        ids[second] = 2;
        world.MergeAdjacentApeVillages();
        Assert.Equal(2, world.ApeVillageCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiagonalBuildingChainConnectsAndMergesAtCorner(bool wrap)
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        foreach (var tile in Enumerable.Range(0, 800))
            world.SetBiome(new(tile % 40, tile / 40), Biome.Grassland);
        var first = new GridPosition(wrap ? 38 : 10, 5);
        var second = new GridPosition(wrap ? 1 : 13, 8);
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
        var ids = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageIds", Private)!.GetValue(world)!;
        int Tile(GridPosition p) => p.Y * 40 + p.X;
        structures[Tile(first)] = structures[Tile(second)] = ApeStructureKind.Village;
        ids[Tile(first)] = 1;
        ids[Tile(second)] = 2;
        var link = new GridPosition((first.X + 1) % 40, 6);
        var next = new GridPosition((first.X + 2) % 40, 7);
        Assert.True(world.TryPlaceApeBuilding(link, ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryPlaceApeBuilding(next, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(first, world.GetApeStructureVillage(next));
        world.MergeAdjacentApeVillages();
        Assert.Equal(1, world.ApeVillageCount);
        Assert.Equal(first, world.GetApeStructureVillage(second));
    }
}
