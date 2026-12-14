using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VillageResourcePolicyTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(100, false)]
    public void FoodShortageAddsFarmOnlyWhenTradeCannotAffordIt(int wealth, bool expand)
    {
        var world = Create();
        FarmStorage(world, First, 1000, 3);
        for (var tile = 1000; tile < 1003; tile++)
        {
            var farmer = AddResident(world, CritterSpecies.Ape, First);
            typeof(SimulationWorld).GetMethod("AssignApeFarmer", Private)!.Invoke(world, [farmer.Value, tile]);
        }
        var home = Tile(world, First);
        Stores(world, "_apeVillageFood")[home] = 0;
        Stores(world, "_apeVillageWealth")[home] = wealth;
        Assert.Equal(expand, (bool)typeof(SimulationWorld).GetMethod("NeedsEmergencyApeFarm", Private)!.Invoke(world, [home])!);
        // An existing empty farm must get its worker before another is added.
        typeof(SimulationWorld).GetMethod("RemoveApeFarmStaff", Private)!.Invoke(world, [1000]);
        Assert.False((bool)typeof(SimulationWorld).GetMethod("NeedsEmergencyApeFarm", Private)!.Invoke(world, [home])!);
    }

    [Theory]
    [InlineData(ApeStructureKind.LudditeTemple)]
    [InlineData(ApeStructureKind.Castle)]
    public void CulturalBuildingsAddOneHundredTreasuryCapacityAndRemovalClampsIt(ApeStructureKind kind)
    {
        var world = Create();
        Assert.Equal(100, world.GetApeVillageWealthCapacity(First));
        const int building = 1200;
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [building, kind]);
        Stores(world, "_apeAuxiliaryVillages")[building] = Tile(world, First);
        Assert.Equal(200, world.GetApeVillageWealthCapacity(First));
        world.AddApeVillageWealth(Tile(world, First), 200);
        Assert.Equal(200, world.GetApeVillageWealth(First));
        Assert.Equal(2, world.GetVillageResourceTargets(First).WealthReserve);
        world.RemoveApeStructureAt(new(building % world.Width, building / world.Width));
        Assert.Equal(100, world.GetApeVillageWealthCapacity(First));
        Assert.Equal(100, world.GetApeVillageWealth(First));
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(10, 10), Second = new(40, 10);
    private static Dictionary<int, int> Stores(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static int Tile(SimulationWorld world, GridPosition position) => position.Y * world.Width + position.X;

    private static SimulationWorld Create()
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        Assert.True(world.TryPlaceVillageRoad(First));
        return world;
    }

    private static void FarmStorage(SimulationWorld world, GridPosition village, int start, int farms)
    {
        for (var tile = start; tile < start + farms; tile++)
        {
            typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [tile, ApeStructureKind.Farm]);
            Stores(world, "_apeAuxiliaryVillages")[tile] = Tile(world, village);
        }
    }

    private static CritterId AddResident(SimulationWorld world, CritterSpecies species, GridPosition village)
    {
        var position = Enumerable.Range(2400, 1000).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .First(position => !world.IsOccupied(position));
        var id = world.AddCritter(species, position);
        if (species is CritterSpecies.Dog)
        {
            typeof(SimulationWorld).GetMethod("SetApeVillageHome", Private)!.Invoke(world, [id.Value, Tile(world, village)]);
            Assert.Equal(village, world.GetApeHomeVillage(id));
        }
        else Assert.True(world.TryAssignApeToVillage(id, village));
        return id;
    }

    [Fact]
    public void FoodReserveFollowsResidentsAndDogsRatherThanStorageSize()
    {
        var world = Create();
        FarmStorage(world, First, 1000, 3);
        Assert.Equal(4, world.GetVillageFoodReserve(First));
        AddResident(world, CritterSpecies.Ape, First);
        Assert.Equal(6, world.GetVillageFoodReserve(First));
        AddResident(world, CritterSpecies.Dog, First);
        Assert.Equal(8, world.GetVillageFoodReserve(First));
        FarmStorage(world, First, 1100, 10);
        Assert.Equal(8, world.GetVillageFoodReserve(First));
        Assert.True(world.GetApeVillageFoodCapacity(First) > 100);
    }

    [Fact]
    public void PlannedBuildingUsesCurrentCostAndKeepsDemandForNextHousingProject()
    {
        var world = Create();
        FarmStorage(world, First, 1000, 10);
        while (world.GetApeVillageResidentCount(First) < 20) AddResident(world, CritterSpecies.Ape, First);
        ConstructionTestSetup.EnsureLumberjack(world, First);
        Assert.True(world.TryBuildApeStructure(Tile(world, First), ApeStructureKind.LumberCamp));
        var targets = world.GetVillageResourceTargets(First);
        Assert.Equal(ApeStructureKind.ResidentialDistrict, targets.PlannedBuilding);
        Assert.Equal(10, targets.WoodTarget);
        Assert.Equal(12, targets.WoodSaleReserve);
        var home = Tile(world, First);
        Stores(world, "_apeVillageWood")[home] = 3;
        Assert.False(world.TryPurchaseApeStructure(home, ApeStructureKind.ResidentialDistrict));
        Stores(world, "_apeVillageWood")[home] = 10;
        Assert.True(world.TryPurchaseApeStructure(home, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(0, world.GetApeVillageWood(First));
        Assert.Single(world.GetApeVillageConstructions(First));
        Assert.Equal(10, world.GetVillageResourceTargets(First).WoodTarget);
    }

    [Fact]
    public void TradingBuysMaintenanceThenPlannedWoodThenGrowthAndKeepsWages()
    {
        var world = Create();
        FarmStorage(world, First, 1000, 20);
        FarmStorage(world, Second, 1100, 20);
        while (world.GetApeVillageResidentCount(First) < 20) AddResident(world, CritterSpecies.Ape, First);
        ConstructionTestSetup.EnsureLumberjack(world, First);
        Assert.True(world.TryBuildApeStructure(Tile(world, First), ApeStructureKind.LumberCamp));
        var first = Tile(world, First);
        var second = Tile(world, Second);
        var targets = world.GetVillageResourceTargets(First);
        Assert.Equal(42, targets.FoodReserve);
        Assert.Equal(10, targets.WoodTarget);
        Assert.Equal(4, targets.WealthReserve);
        Stores(world, "_apeVillageFood")[first] = 0;
        Stores(world, "_apeVillageFood")[second] = world.GetApeVillageFoodCapacity(Second);
        Stores(world, "_apeVillageWood")[first] = 0;
        Stores(world, "_apeVillageWood")[second] = 30;
        Stores(world, "_apeVillageWealth")[first] = 52;
        Stores(world, "_apeVillageWealth")[second] = 0;
        world.AdvanceMarketTrading();
        Assert.Equal(42, world.GetApeVillageFood(First));
        Assert.Equal(4, world.GetApeVillageWood(First));
        Assert.Equal(4, world.GetApeVillageWealth(First));
        Assert.Equal(new[] { true, false }, world.MarketHistory.Select(entry => entry.Trade.Food));
        Assert.Equal(new[] { 42, 4 }, world.MarketHistory.Select(entry => entry.Trade.Amount));
        Assert.Equal(2,world.MarketHistory.Sum(entry=>entry.Trade.DeliveryFee));
        Assert.Equal(46,world.GetApeVillageWealth(Second));
        Assert.Equal(52,world.GetApeVillageWealth(First)+world.GetApeVillageWealth(Second)+world.MarketHistory.Sum(entry=>entry.Trade.DeliveryFee));
    }

    [Fact]
    public void LumberCampRequiresAndSpendsTwoFood()
    {
        var world = Create();
        FarmStorage(world, First, 1000, 3);
        var home = Tile(world, First);
        for(var i=0;i<4;i++)AddResident(world,CritterSpecies.Ape,First);
        ConstructionTestSetup.EnsureLumberjack(world,First);
        Stores(world, "_apeVillageFood")[home] = 0;
        Assert.False(world.TryPurchaseApeStructure(home, ApeStructureKind.LumberCamp));
        Stores(world, "_apeVillageFood")[home] = 2;
        Assert.True(world.TryPurchaseApeStructure(home, ApeStructureKind.LumberCamp));
        Assert.Equal(0, world.GetApeVillageFood(First));
    }

    [Fact]
    public void MarketCostsTenWoodAndAddsTwoWealthEachMinute()
    {
        var world = Create();
        var existing = Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Single(position => world.GetApeStructure(position) is ApeStructureKind.Market && world.GetApeStructureVillage(position) == First);
        world.RemoveApeStructureAt(existing);
        var home = Tile(world, First);
        Stores(world, "_apeVillageWood")[home] = 10;
        Assert.True(world.TryPlaceApeBuilding(existing, ApeStructureKind.Market));
        Assert.Equal(0, world.GetApeVillageWood(First));
        Assert.Equal(2, world.GetApeVillageMarketIncome(First));
        Stores(world, "_apeVillageWealth")[home] = 10;
        world.AdvanceApeWealth();
        Assert.Equal(12, world.GetApeVillageWealth(First));
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, 1L);
        world.AdvanceApeWealth();
        Assert.Equal(12, world.GetApeVillageWealth(First));
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, (long)SimulationWorld.ApeWealthIntervalTicks);
        world.AdvanceApeWealth();
        Assert.Equal(14, world.GetApeVillageWealth(First));
    }
}
