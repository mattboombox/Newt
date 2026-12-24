using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VillageFoodBalanceTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Home = new(10, 10);
    private static int Tile(SimulationWorld world, GridPosition position) => position.Y * world.Width + position.X;
    private static Dictionary<int, int> Store(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static SimulationWorld Create(int farms, Biome biome = Biome.Savannah)
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        for (var i = 0; i < 8; i++) Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, new(30 + i, 30)), Home));
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        for (var i = 0; i < farms; i++)
        {
            var site = new GridPosition(10 + i, 11);
            world.SetBiome(site, biome);
            typeof(SimulationWorld).GetMethod("BuildApeStructureAt", Private)!.Invoke(world,
                [Tile(world, Home), Tile(world, site), ApeStructureKind.Farm]);
            typeof(SimulationWorld).GetMethod("AssignApeFarmer", Private)!.Invoke(world, [residents[i].Id.Value, Tile(world, site)]);
        }
        Store(world, "_apeVillageFood")[Tile(world, Home)] = world.GetApeVillageFoodCapacity(Home);
        Store(world, "_apeVillageWealth")[Tile(world, Home)] = 100;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 60L * SimulationWorld.TicksPerSecond);
        return world;
    }
    private static bool NeedsFarm(SimulationWorld world) =>
        (bool)typeof(SimulationWorld).GetMethod("NeedsEmergencyApeFarm", Private)!.Invoke(world, [Tile(world, Home)])!;

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, false)]
    public void VillagesSeekProductionStrictlyAboveConsumptionEvenWithFullStores(int farms, bool expand)
    {
        var world = Create(farms);
        Assert.Equal(8d, world.GetApeVillageExpectedFoodConsumptionPerMinute(Home), 6);
        Assert.Equal(farms * 3d, world.GetApeVillageFoodPerMinute(Home), 6);
        Assert.Equal(expand, NeedsFarm(world));
    }

    [Fact]
    public void ExpectedConsumptionIncludesDogsAndDoesNotDependOnFertility()
    {
        var world = Create(3);
        var births = Store(world, "_critterBirthCounts");
        foreach (var ape in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter))
            births[ape.Id.Value] = SimulationWorld.GetCritterBirthLimit(ape.Id, ape.Species);
        var dog = world.AddCritter(CritterSpecies.Dog, new(40, 30));
        typeof(SimulationWorld).GetMethod("SetApeVillageHome", Private)!.Invoke(world, [dog.Value, Tile(world, Home)]);
        Assert.Equal(8.8, world.GetApeVillageExpectedFoodConsumptionPerMinute(Home), 6);
    }

    [Fact]
    public void ProductionTargetAccountsForOneThirdTributeAndFullOverlordStorage()
    {
        var world = Create(3, Biome.Grassland);
        var lord = new GridPosition(50, 10);
        Assert.True(world.TrySpawnTestApeVillage(lord));
        Store(world, "_apeOverlords")[Tile(world, Home)] = Tile(world, lord);
        Assert.Equal(12d, world.GetApeVillageFoodPerMinute(Home));
        Assert.Equal(-4d, world.GetApeVillageTributePerMinute(Home).Food);
        Assert.True(NeedsFarm(world)); // Eight retained equals eight consumed.
        Store(world, "_apeVillageFood")[Tile(world, lord)] = world.GetApeVillageFoodCapacity(lord);
        Assert.Equal(0d, world.GetApeVillageTributePerMinute(Home).Food);
        Assert.False(NeedsFarm(world));
    }
}
