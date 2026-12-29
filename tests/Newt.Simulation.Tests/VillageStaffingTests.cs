using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VillageStaffingTests
{
    [Fact]
    public void StarterCampSpendsFoodOnceAndImmediatelyEmploysAnUnemployedApe()
    {
        var world = Create(2);
        FarmPriorityTests.AddStarterFarms(world,Home);
        var food = world.GetApeVillageFood(Home);
        var recover = typeof(SimulationWorld).GetMethod("TryRecoverMissingApeLumberCamp", Private)!;
        recover.Invoke(world, [Tile(world), 2]);
        var camp = Positions(world).Single(tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp);
        Assert.True(world.IsApeStructureOperational(camp));
        Assert.Equal(food - 2, world.GetApeVillageFood(Home));
        recover.Invoke(world, [Tile(world), 2]);
        Assert.Equal(food - 2, world.GetApeVillageFood(Home));
        Assert.Single(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp);
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Home = new(10, 10);
    private static int Tile(SimulationWorld world) => Home.Y * world.Width + Home.X;
    private static Dictionary<int, int> Store(SimulationWorld world, string name) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static IEnumerable<GridPosition> Positions(SimulationWorld world) =>
        Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width));
    private static void Tick(SimulationWorld world, long tick) => typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, tick);
    private static SimulationWorld Create(int population, bool barbarian = false)
    {
        var world = new SimulationWorld(80, 50, Terrain.Plains, seed: 17) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in Positions(world)) world.SetBiome(position, Biome.Grassland);
        Assert.True(barbarian ? world.TrySpawnBarbarianApeVillage(Home) : world.TrySpawnTestApeVillage(Home));
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray()) world.RemoveCritterAt(critter.Position);
        foreach (var position in Positions(world).Where(tile => tile.X >= 30 && tile.Y >= 25).Take(population))
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, position), Home));
        Store(world, "_apeVillageFood")[Tile(world)] = 20;
        Store(world, "_apeVillageWood")[Tile(world)] = 20;
        world.AddApeVillageWealth(Tile(world), 50);
        return world;
    }

    [Theory]
    [InlineData(2, false, false)]
    [InlineData(4, false, false)]
    [InlineData(5, false, true)]
    [InlineData(2, true, true)]
    public void ChieftainRequiresFiveApesExceptInBarbarianCamps(int population, bool barbarian, bool recruit)
    {
        var world = Create(population, barbarian);
        var chief = typeof(SimulationWorld).GetMethod("TryRecruitApeChieftain", Private)!;
        chief.Invoke(world, [Tile(world)]);
        Tick(world, 30L * SimulationWorld.TicksPerSecond);
        Assert.Equal(recruit, (bool)chief.Invoke(world, [Tile(world)])!);
        Assert.Equal(recruit ? 1 : 0, world.GetApeVillageChieftainCount(Home));
    }

    [Theory]
    [InlineData(ApeStructureKind.Farm)]
    [InlineData(ApeStructureKind.LumberCamp)]
    [InlineData(ApeStructureKind.Library)]
    [InlineData(ApeStructureKind.MilitaryDistrict)]
    [InlineData(ApeStructureKind.NavalDistrict)]
    [InlineData(ApeStructureKind.Market)]
    public void OccupiedWorkforceCannotSpendResourcesOnAnotherWorkplace(ApeStructureKind kind)
    {
        var world = Create(2);
        var civilians = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        foreach (var ape in civilians)
        {
            Assert.True(world.TryBuildApeStructure(Tile(world), ApeStructureKind.Farm));
            var farm = Positions(world).First(tile => world.GetApeStructure(tile) is ApeStructureKind.Farm &&
                !Store(world, "_apeFarmers").ContainsKey(tile.Y * world.Width + tile.X));
            typeof(SimulationWorld).GetMethod("AssignApeFarmer", Private)!.Invoke(world, [ape.Id.Value, farm.Y * world.Width + farm.X]);
        }
        var food = world.GetApeVillageFood(Home); var wood = world.GetApeVillageWood(Home); var wealth = world.GetApeVillageWealth(Home);
        Assert.False(world.TryPurchaseApeStructure(Tile(world), kind));
        typeof(SimulationWorld).GetMethod("TryRecoverMissingApeLumberCamp", Private)!.Invoke(world, [Tile(world), 2]);
        Assert.Equal(food, world.GetApeVillageFood(Home));
        Assert.Equal(wood, world.GetApeVillageWood(Home));
        Assert.Equal(wealth, world.GetApeVillageWealth(Home));
        Assert.DoesNotContain(Positions(world), tile => world.GetApeStructure(tile) is ApeStructureKind.LumberCamp);
    }

    [Fact]
    public void ConstructionReservesWorkerAndFinishesWithStaffedFarm()
    {
        var world = Create(5);
        ConstructionTestSetup.EnsureLumberjack(world, Home);
        Assert.True(world.TryPurchaseApeStructure(Tile(world), ApeStructureKind.Farm));
        var reservations = (HashSet<int>)typeof(SimulationWorld).GetField("_apeBuildingStaffReservations", Private)!.GetValue(world)!;
        var recruit = Assert.Single(reservations);
        Tick(world, 1000);
        var index = Store(world, "_critterIndicesById")[recruit];
        Assert.False((bool)typeof(SimulationWorld).GetMethod("CanRecruitApe", Private)!.Invoke(world, [index])!);
        ConstructionTestSetup.Finish(world, Home);
        Assert.Empty(reservations);
        Assert.True(world.TryGetCritter(new(recruit), out var farmer));
        Assert.Equal(CritterSpecies.ApeFarmer, farmer.Species);
        var farm = Positions(world).Single(tile => world.GetApeStructure(tile) is ApeStructureKind.Farm);
        Assert.True(world.IsApeStructureOperational(farm));
    }

    [Fact]
    public void LostReservedWorkerCancelsConstructionAndRefundsWood()
    {
        var world = Create(5);
        ConstructionTestSetup.EnsureLumberjack(world, Home);
        var wood = world.GetApeVillageWood(Home);
        Assert.True(world.TryPurchaseApeStructure(Tile(world), ApeStructureKind.Farm));
        var reservations = (HashSet<int>)typeof(SimulationWorld).GetField("_apeBuildingStaffReservations", Private)!.GetValue(world)!;
        var recruit = Assert.Single(reservations);
        Assert.True(world.TryGetCritter(new(recruit), out var ape));
        world.RemoveCritterAt(ape.Position);
        typeof(SimulationWorld).GetMethod("AdvanceApeConstructionJobs", Private)!.Invoke(world, null);
        Assert.Null(world.GetApeVillageConstruction(Home));
        Assert.Empty(reservations);
        Assert.Equal(wood, world.GetApeVillageWood(Home));
    }
}
