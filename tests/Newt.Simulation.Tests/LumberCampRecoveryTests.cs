using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LumberCampRecoveryTests
{
    [Theory]
    [InlineData(Biome.Forest, 5)]
    [InlineData(Biome.Taiga, 5)]
    [InlineData(Biome.Jungle, 4)]
    [InlineData(Biome.Swamp, 2)]
    [InlineData(Biome.Bog, 2)]
    [InlineData(Biome.Grassland, 1)]
    [InlineData(Biome.Savannah, 1)]
    public void StaffedCampHarvestsMatchNewBiomeRates(Biome biome, double perMinute)
    {
        var world = Create(4);
        var home = Home.Y * world.Width + Home.X;
        Recover(world);
        var camp = Assert.Single(Camps(world));
        world.SetBiome(camp, biome);
        var next = (Dictionary<int, long>)typeof(SimulationWorld).GetField("_apeStructureNextActionTicks", Private)!.GetValue(world)!;
        next[camp.Y * world.Width + camp.X] = SimulationWorld.GetApeLumberProductionIntervalTicks(biome);
        Stores(world, "_apeVillageWood")[home] = 0;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 120L * SimulationWorld.TicksPerSecond);
        typeof(SimulationWorld).GetMethod("AdvanceApeLumberCamp", Private)!.Invoke(world, [home, camp.Y * world.Width + camp.X]);
        Assert.Equal(perMinute * 2, world.GetApeVillageWood(Home));
        Assert.Equal(perMinute, world.GetApeStructureProductionPerMinute(camp));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 2)]
    [InlineData(100, 1)]
    public void WoodExpansionUsesOnlyTradeMoneyAboveWageReserve(int wealth, int expectedCamps)
    {
        var world = Create(4);
        var home = Home.Y * world.Width + Home.X;
        Stores(world, "_apeVillageWood")[home] = 0;
        Recover(world);
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [1000, ApeStructureKind.Market]);
        Stores(world, "_apeAuxiliaryVillages")[1000] = home;
        Stores(world, "_apeVillageFood")[home] = 100;
        Stores(world, "_apeVillageWealth")[home] = wealth;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 60L * SimulationWorld.TicksPerSecond);
        Recover(world);
        Assert.Equal(expectedCamps, Camps(world).Length);
    }

    [Fact]
    public void SmallVillageCanExpandWoodSupplyFromDemandWithoutPopulationThreshold()
    {
        var world = Create(4);
        var home = Home.Y * world.Width + Home.X;
        Stores(world, "_apeVillageWood")[home] = 0;
        Recover(world);
        Assert.Single(Camps(world));
        Recover(world);
        Assert.Single(Camps(world));
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 60L * SimulationWorld.TicksPerSecond);
        Stores(world, "_apeVillageFood")[home] = 2;
        Recover(world);
        Assert.Equal(2, Camps(world).Length);
        Assert.All(Camps(world), camp => Assert.True(world.IsApeStructureOperational(camp)));
        Recover(world);
        Assert.Equal(2, Camps(world).Length);
        Stores(world, "_apeVillageWood")[home] = 20;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 120L * SimulationWorld.TicksPerSecond);
        Recover(world);
        Assert.Equal(2, Camps(world).Length);
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Home = new(10, 10);
    private static Dictionary<int, int> Stores(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static IEnumerable<GridPosition> Positions(SimulationWorld world) => Enumerable.Range(0, world.Width * world.Height)
        .Select(tile => new GridPosition(tile % world.Width, tile / world.Width));
    private static GridPosition[] Camps(SimulationWorld world) => Positions(world)
        .Where(tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp && world.GetApeStructureVillage(tile) == Home).ToArray();
    private static SimulationWorld Create(int population,bool starterFarms=true)
    {
        var world = new SimulationWorld(100, 60, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in Positions(world)) world.SetBiome(position, Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        for (var i = 2; i < population; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, new(30 + i % 50, 30 + i / 50)), Home));
        Stores(world, "_apeVillageFood")[Home.Y * world.Width + Home.X] = 2;
        if(starterFarms)FarmPriorityTests.AddStarterFarms(world,Home);
        return world;
    }
    private static void Recover(SimulationWorld world) => typeof(SimulationWorld).GetMethod("TryRecoverMissingApeLumberCamp", Private)!
        .Invoke(world, [Home.Y * world.Width + Home.X, world.GetApeVillageResidentCount(Home)]);

    [Fact]
    public void FirstCampAndWorkerAppearBeforeStartingWoodRunsOut()
    {
        var world = Create(2);
        var wood = world.GetApeVillageWood(Home);
        Assert.True(wood >= 4);
        Recover(world);
        Assert.True(world.IsApeStructureOperational(Assert.Single(Camps(world))));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeLumberjack));
        Assert.Equal(wood, world.GetApeVillageWood(Home));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(26, 1)]
    [InlineData(51, 1)]
    public void EmptyStoresRecoverOneStarterCampAndWaitForItsFirstProduction(int population, int camps)
    {
        var world = Create(population);
        var home = Home.Y * world.Width + Home.X;
        Stores(world, "_apeVillageFood")[home] = 2;
        Stores(world, "_apeVillageWood")[home] = 0;
        for (var i = 0; i < camps + 2; i++) Recover(world);
        Assert.Equal(camps, Camps(world).Length);
        Assert.All(Camps(world), camp => Assert.True(world.IsApeStructureOperational(camp)));
        Assert.Equal(camps, world.GetCritterCount(CritterSpecies.ApeLumberjack));
        Assert.Equal(0, world.GetApeVillageFood(Home));
        Assert.DoesNotContain(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.Market);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 120L * SimulationWorld.TicksPerSecond);
        foreach (var camp in Camps(world)) typeof(SimulationWorld).GetMethod("AdvanceApeLumberCamp", Private)!
            .Invoke(world, [home, camp.Y * world.Width + camp.X]);
        Assert.Equal(camps * 2, world.GetApeVillageWood(Home));
    }

    [Fact]
    public void EmptyExistingCampGetsStaffInsteadOfSpawningDuplicates()
    {
        var world = Create(2);
        var home = Home.Y * world.Width + Home.X;
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.LumberCamp));
        var camp = Assert.Single(Camps(world));
        Stores(world, "_apeVillageWood")[home] = 0;
        Recover(world);
        Recover(world);
        Assert.Equal(camp, Assert.Single(Camps(world)));
        Assert.True(world.IsApeStructureOperational(camp));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void NewCampCannotTakeEmployedFarmersWhenThereAreNoUnemployedApes(int farmers)
    {
        var world = Create(2,starterFarms:false);
        var home = Home.Y * world.Width + Home.X;
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        for (var i = 0; i < farmers; i++)
        {
            Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.Farm));
            var farm = Positions(world).Where(tile => world.GetApeStructure(tile) is ApeStructureKind.Farm)
                .First(tile => !Stores(world, "_apeFarmers").ContainsKey(tile.Y * world.Width + tile.X));
            typeof(SimulationWorld).GetMethod("AssignApeFarmer", Private)!.Invoke(world,
                [residents[i].Id.Value, farm.Y * world.Width + farm.X]);
        }
        if (farmers == 1)
        {
            var indices = Stores(world, "_critterIndicesById");
            typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", Private)!.Invoke(world,
                [indices[residents[1].Id.Value], CritterSpecies.ApeChieftain, true, true]);
        }
        Stores(world, "_apeVillageWood")[home] = 0;
        Recover(world);
        Assert.Equal(farmers, world.GetCritterCount(CritterSpecies.ApeFarmer));
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeLumberjack));
    }

    [Fact]
    public void EligibleVillagePlansMarketBeforeMilitaryOrHousingSpendsItsWood()
    {
        var world = Create(50);
        var home = Home.Y * world.Width + Home.X;
        Stores(world, "_apeVillageWood")[home] = 0;
        Recover(world);
        Recover(world);
        // Provide sufficient food capacity; leave the farms unstaffed so there
        // is no new emergency-farm project in this isolated planning check.
        for (var tile = 5000; tile < 5012; tile++)
        {
            typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [tile, ApeStructureKind.Farm]);
            Stores(world, "_apeAuxiliaryVillages")[tile] = home;
        }
        Stores(world, "_apeVillageFood")[home] = 125;
        Stores(world, "_apeVillageWood")[home] = 4;
        var targets = world.GetVillageResourceTargets(Home);
        Assert.Equal(ApeStructureKind.Market, targets.PlannedBuilding);
        Assert.Equal(10, targets.WoodTarget);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void VillageCanReplaceLostLumberCampWithTwoFoodAndNoWood(int population)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var world = new SimulationWorld(40, 30, Terrain.Plains)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var village = new GridPosition(10, 10);
        var home = village.Y * world.Width + village.X;
        Assert.True(world.TrySpawnTestApeVillage(village));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", flags)!.GetValue(world)!;
        for (var i = 2; i < population; i++)
            homes[world.AddCritter(CritterSpecies.Ape, new(20 + i, 20)).Value] = home;
        FarmPriorityTests.AddStarterFarms(world,village);
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.LumberCamp));
        IEnumerable<GridPosition> Camps() => Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is ApeStructureKind.LumberCamp);
        Assert.True(world.RemoveApeStructureAt(Assert.Single(Camps())));
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", flags)!.GetValue(world)!;
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", flags)!.GetValue(world)!;
        wood[home] = 0;
        food[home] = 2;
        var tick = typeof(SimulationWorld).GetProperty(nameof(world.Tick))!;
        tick.SetValue(world, 1L);
        var manage = typeof(SimulationWorld).GetMethod("AdvanceApeVillages", flags)!;
        manage.Invoke(world, null);
        var camp = Assert.Single(Camps());
        Assert.Equal(0, world.GetApeVillageWood(village));
        Assert.Equal(0, world.GetApeVillageFood(village));
        tick.SetValue(world, 31L * SimulationWorld.TicksPerSecond);
        manage.Invoke(world, null);
        Assert.Single(Camps());
        Assert.True(world.IsApeStructureOperational(camp));
        var produce = typeof(SimulationWorld).GetMethod("AdvanceApeLumberCamp", flags)!;
        tick.SetValue(world, 152L * SimulationWorld.TicksPerSecond);
        produce.Invoke(world, [home, camp.Y * world.Width + camp.X]);
        Assert.True(world.GetApeVillageWood(village) > 0);
    }
}
