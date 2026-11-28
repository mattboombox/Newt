using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class DiagonalVillageBuildingTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void AutomaticConstructionUsesOnlyAvailableDiagonalLand()
    {
        var world = new SimulationWorld(40, 20, Terrain.Mountain, seed: 17);
        var center = new GridPosition(10, 10);
        var corner = new GridPosition(11, 11);
        world.SetTerrain(center, Terrain.Plains);
        world.SetTerrain(corner, Terrain.Plains);
        world.SetBiome(corner, Biome.Grassland);
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
        structures[410] = ApeStructureKind.Village;
        Assert.True(world.TryBuildApeStructure(410, ApeStructureKind.Farm));
        Assert.Equal(ApeStructureKind.Farm, world.GetApeStructure(corner));
        Assert.Equal(center, world.GetApeStructureVillage(corner));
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
