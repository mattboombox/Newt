using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeIdleMovementTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Home = new(10, 10);
    private static T Field<T>(SimulationWorld world, string name) => (T)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static SimulationWorld Create()
    {
        var world = new SimulationWorld(40, 30, Terrain.Plains, seed: 17) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Home.Y * world.Width + Home.X] = 100;
        return world;
    }

    [Fact]
    public void IdleApeUsesFourTimesItsNormalMovementIntervalButHuntersDoNot()
    {
        var world = Create();
        var normal = SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape);
        Assert.Equal(normal * 4, world.GetCritterMovementIntervalTicks(0));
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Home.Y * world.Width + Home.X] = 0;
        Assert.True(world.ShouldApeHunt(world.GetCritter(0).Id));
        Assert.Equal(normal, world.GetCritterMovementIntervalTicks(0));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeLumberjack)]
    [InlineData(CritterSpecies.ApeWarrior)]
    public void EmployedApesKeepTheirNormalMovementInterval(CritterSpecies species)
    {
        var world = Create();
        var id = world.AddCritter(species, new(20, 20));
        Assert.True(world.TryAssignApeToVillage(id, Home));
        var index = Field<Dictionary<int, int>>(world, "_critterIndicesById")[id.Value];
        Assert.Equal(SimulationWorld.GetMovementIntervalTicks(species), world.GetCritterMovementIntervalTicks(index));
    }

    [Fact]
    public void FoodDeliveryAndReservedConstructionWorkersDoNotSlowDown()
    {
        var world = Create();
        var id = world.GetCritter(0).Id.Value;
        var normal = SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape);
        var carried = Field<Dictionary<int, int>>(world, "_apeCarriedFood");
        carried[id] = 1;
        Assert.Equal(normal, world.GetCritterMovementIntervalTicks(0));
        carried.Remove(id);
        Field<HashSet<int>>(world, "_apeBuildingStaffReservations").Add(id);
        Assert.Equal(normal, world.GetCritterMovementIntervalTicks(0));
    }

    [Fact]
    public void FoodShortageWakesAnAlreadyScheduledIdleApeWithoutWaitingForItsSlowDelay()
    {
        var world = Create();
        var id = world.GetCritter(0).Id;
        Field<bool[]>(world, "_slowApeMovementScheduled")[0] = true;
        Field<long[]>(world, "_nextMovementTicks")[0] = 100000;
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Home.Y * world.Width + Home.X] = 0;
        world.AdvanceOneTick();
        var index = Field<Dictionary<int, int>>(world, "_critterIndicesById")[id.Value];
        Assert.False(Field<bool[]>(world, "_slowApeMovementScheduled")[index]);
        Assert.InRange(Field<long[]>(world, "_nextMovementTicks")[index], world.Tick,
            world.Tick + SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape));
    }
}
