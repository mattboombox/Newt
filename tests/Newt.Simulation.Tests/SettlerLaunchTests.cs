using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class SettlerLaunchTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Village = new(10, 10);

    private static SimulationWorld CreateWorld()
    {
        var world = new SimulationWorld(80, 40, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Village));
        foreach (var tile in new[] { new GridPosition(11, 10), new GridPosition(12, 10), new GridPosition(13, 10) })
        {
            world.RemoveCritterAt(tile);
            Assert.True(world.TryPlaceApeBuilding(tile, ApeStructureKind.Farm));
        }
        return world;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VillageAndOwnedBuildingLaunchWithExactlyCampCostDespiteExhaustedAutomaticBudget(bool buildingClick)
    {
        var world = CreateWorld();
        world.StoreApeVillageFood(Village, 30);
        typeof(SimulationWorld).GetField("_apeSiteBudgetTick", Private)!.SetValue(world, world.Tick);
        typeof(SimulationWorld).GetField("_apeSiteBudgetUsed", Private)!.SetValue(world, SimulationWorld.ApeSettlementSiteBudgetPerTick);
        Assert.True(world.TrySendApeColonist(buildingClick ? new(11, 10) : Village, out var status), status);
        Assert.Contains("25 food", status);
        Assert.Equal(5, world.GetApeVillageFood(Village));
        var settler = Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter), c => c.IsColonist);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy + 25, settler.Energy);
        Assert.NotNull(settler.ColonistDestination);
    }

    [Fact]
    public void InsufficientFoodReportsActualReasonWithoutChargingOrLaunching()
    {
        var world = CreateWorld();
        world.StoreApeVillageFood(Village, 24);
        var population = world.CritterCount;
        Assert.False(world.TrySendApeColonist(Village, out var status));
        Assert.Contains("25 stored food", status);
        Assert.Contains("24", status);
        Assert.Equal(24, world.GetApeVillageFood(Village));
        Assert.Equal(population, world.CritterCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(24)]
    public void PlayerOverrideLaunchesFullyProvisionedSettlerWithoutNegativeStores(int food)
    {
        var world=CreateWorld();world.StoreApeVillageFood(Village,food);
        Assert.True(world.TrySendApeColonist(Village,out var status,playerOverride:true),status);
        var settler=Assert.Single(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),c=>c.IsColonist);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy+25,settler.Energy);
        Assert.Equal(0,world.GetApeVillageFood(Village));
        Assert.Contains("player supplied",status);
    }

    [Fact]
    public void LargeVillageDoesNotMissAutomaticMinuteRollWhenManagementIsStaggered()
    {
        var world = CreateWorld();
        var villageTile = Village.Y * world.Width + Village.X;
        Assert.NotEqual(0, villageTile % SimulationWorld.TicksPerSecond);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        for (var i = 0; i < 100; i++)
        {
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(1 + i % 50, 25 + i / 50));
            homes[id.Value] = villageTile;
        }
        world.StoreApeVillageFood(Village, 30);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)(60 * SimulationWorld.TicksPerSecond));
        var management = (Dictionary<int, long>)typeof(SimulationWorld).GetField("_apeVillageManagementTicks", Private)!.GetValue(world)!;
        management[villageTile] = world.Tick + 1;
        var advance = typeof(SimulationWorld).GetMethod("AdvanceApeVillages", Private)!;
        bool Launched() => Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).Any(c => c.IsColonist);
        for (var attempt = 0; attempt < 2000 && !Launched(); attempt++) advance.Invoke(world, null);
        Assert.True(Launched());
        Assert.Equal(5, world.GetApeVillageFood(Village));
        Assert.Equal(world.Tick + 1, management[villageTile]);
    }
}
