using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ShantyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DestroyedShantiesLeaveRuinsIncludingWhenVillageIsDestroyed(bool wholeVillage)
    {
        var (world, village) = CrowdedVillage();
        var shanties = Positions(world).Where(position => world.GetApeStructure(position) is ApeStructureKind.Shanty).ToArray();
        Assert.NotEmpty(shanties);
        if (wholeVillage) Assert.True(world.RemoveApeStructureAt(village));
        else foreach (var shanty in shanties) Assert.True(world.RemoveApeStructureAt(shanty));
        Assert.All(shanties, shanty => Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(shanty)));
    }

    [Fact]
    public void CampHasFiveBaseHousingAndRemovesSurplusShantiesLeavingRuins()
    {
        var world = new SimulationWorld(60, 40, Terrain.Plains) { ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in Positions(world)) world.SetBiome(position, Biome.Grassland);
        var camp = new GridPosition(10, 10);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        Assert.Equal(10, world.GetApeVillageResidentCount(camp));
        Assert.Equal(15, world.GetApeVillagePopulationCapacity(camp));
        Assert.Equal(10, world.GetApeVillageHousingCapacity(camp));
        Assert.Equal(1, Positions(world).Count(position => world.GetApeStructure(position) is ApeStructureKind.Shanty));
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).Skip(5).ToArray())
            world.RemoveCritterAt(resident.Position);
        world.AdvanceOneTick();
        Assert.Equal(5, world.GetApeVillageResidentCount(camp));
        Assert.Equal(5, world.GetApeVillageHousingCapacity(camp));
        Assert.DoesNotContain(Positions(world), position => world.GetApeStructure(position) is ApeStructureKind.Shanty);
        Assert.Contains(Positions(world), position => world.GetApeStructure(position) is ApeStructureKind.Ruin);
    }

    [Theory]
    [InlineData(9, 2, 11)]
    [InlineData(8, 1, 8)]
    [InlineData(6, 1, 8)]
    [InlineData(5, 0, 5)]
    public void PopulationLossRemovesOnlyUnneededShantiesLeavingRuins(int residents, int expectedShanties, int capacity)
    {
        var (world, village) = CrowdedVillage();
        for (var i = 0; i < 9 - residents; i++) world.RemoveCritterAt(new(30 + i, 30));
        world.AdvanceOneTick();
        Assert.Equal(residents, world.GetApeVillageResidentCount(village));
        Assert.Equal(5, world.GetApeVillagePopulationCapacity(village));
        Assert.Equal(5, Assert.Single(world.GetVillagePopulations()).Capacity);
        Assert.Equal(expectedShanties, Positions(world).Count(position =>
            world.GetApeStructure(position) is ApeStructureKind.Shanty));
        Assert.Equal(2 - expectedShanties, Positions(world).Count(position => world.GetApeStructure(position) is ApeStructureKind.Ruin));
        Assert.Equal(capacity, world.GetApeVillageHousingCapacity(village));
    }

    [Fact]
    public void AdditionalHousingLeavesRuinsOnUnneededShantyTile()
    {
        var (world, village) = CrowdedVillage();
        var shanties = Positions(world).Where(position => world.GetApeStructure(position) is ApeStructureKind.Shanty).ToArray();
        Assert.Equal(2, shanties.Length);
        var building = Positions(world).First(position => world.GetApeStructure(position) is null &&
            !world.IsOccupied(position) && Math.Abs(position.X - village.X) <= 1 && Math.Abs(position.Y - village.Y) <= 1);
        Assert.True(world.TryPlaceApeBuilding(building, ApeStructureKind.ResidentialDistrict));
        world.AdvanceOneTick();
        Assert.Single(shanties, position => world.GetApeStructure(position) is ApeStructureKind.Ruin);
        Assert.Single(shanties, position => world.GetApeStructure(position) is ApeStructureKind.Shanty);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(building));
        Assert.Equal(11, world.GetApeVillageHousingCapacity(village));
    }

    private static (SimulationWorld World, GridPosition Village) CrowdedVillage()
    {
        var world = new SimulationWorld(60, 40, Terrain.Plains) { ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in Positions(world)) world.SetBiome(position, Biome.Grassland);
        var village = new GridPosition(10, 10);
        Assert.True(world.TrySpawnTestApeVillage(village));
        for (var i = 0; i < 7; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, new(30 + i, 30)), village));
        // Keep this check independent of unrelated construction spending.
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!)
            [village.Y * world.Width + village.X] = 0;
        return (world, village);
    }

    private static IEnumerable<GridPosition> Positions(SimulationWorld world) =>
        Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width));

    [Fact]
    public void FullVillageAcceptsResidentsAndUpgradesFreeShantiesInPlace()
    {
        var world = new SimulationWorld(60, 40, Terrain.Plains) { ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetBiome(new(x, y), Biome.Grassland);
        var village = new GridPosition(10, 10);
        Assert.True(world.TrySpawnTestApeVillage(village));
        var food = world.GetApeVillageFood(village);
        var wood = world.GetApeVillageWood(village);
        for (var i = 0; i < 7; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, new(30 + i, 30)), village));
        Assert.Equal(9, world.GetApeVillageResidentCount(village));
        Assert.Equal(5, world.GetApeVillagePopulationCapacity(village));
        Assert.Equal(11, world.GetApeVillageHousingCapacity(village));
        Assert.Equal(food, world.GetApeVillageFood(village));
        Assert.Equal(wood, world.GetApeVillageWood(village));
        var tile = village.Y * world.Width + village.X;
        Assert.True(world.TryBuildApeStructure(tile, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(11, world.GetApeVillageHousingCapacity(village));
        Assert.True(world.TryBuildApeStructure(tile, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(11, world.GetApeVillageHousingCapacity(village));
    }
}
