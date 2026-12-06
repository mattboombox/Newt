using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LichRuinTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Origin = new(5, 5), Ruin = new(6, 5);
    private static SimulationWorld World(out CritterId lich)
    {
        var world = new SimulationWorld(30, 30, Terrain.Plains, seed: 17);
        NaturalEvents.SetEnabled(world, false);
        lich = world.AddCritter(CritterSpecies.Lich, Origin);
        while (world.CritterCount > 1) world.RemoveCritterAt(world.GetCritter(1).Position);
        AddRuin(world);
        return world;
    }
    private static void AddRuin(SimulationWorld world) => typeof(SimulationWorld)
        .GetMethod("AddApeRuin", Private)!.Invoke(world, [Ruin.Y * world.Width + Ruin.X]);

    [Fact]
    public void TouchingRuinReplacesItWithOwnedUndeadAndSignalsOnlyVisualPulse()
    {
        var world = World(out var lich);
        var pulses = new List<GridPosition>();
        world.UndeadRaisedFromRuin += pulses.Add;
        Assert.True(world.TryRaiseDeadFromRuin(0));
        Assert.Null(world.GetApeStructure(Ruin));
        Assert.True(world.TryGetCritterAt(Ruin, out var raised));
        Assert.Contains(raised.Species, new[] { CritterSpecies.UndeadApe, CritterSpecies.UndeadWarrior, CritterSpecies.UndeadBeast });
        var owners = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_lichArmy", Private)!.GetValue(world)!;
        Assert.Equal(lich.Value, owners[raised.Id.Value]);
        Assert.Equal(SettlementFaction.Necropolis, world.GetSettlementMemberFaction(raised.Id));
        Assert.Equal(Ruin, Assert.Single(pulses));
        Assert.Equal(0, world.ActiveImpactWaveCount);
        Assert.False(world.TryRaiseDeadFromRuin(0));
        Assert.Single(pulses);
    }

    [Fact]
    public void RaisingUsesTheQuarterHalfQuarterMixAcrossRepeatedRuins()
    {
        var world = World(out _);
        var counts = new Dictionary<CritterSpecies, int>();
        for (var i = 0; i < 256; i++)
        {
            AddRuin(world);
            Assert.True(world.TryRaiseDeadFromRuin(0));
            Assert.True(world.TryGetCritterAt(Ruin, out var raised));
            counts[raised.Species] = counts.GetValueOrDefault(raised.Species) + 1;
            world.RemoveCritterAt(Ruin);
        }
        Assert.InRange(counts.GetValueOrDefault(CritterSpecies.UndeadApe), 35, 95);
        Assert.InRange(counts.GetValueOrDefault(CritterSpecies.UndeadWarrior), 95, 165);
        Assert.InRange(counts.GetValueOrDefault(CritterSpecies.UndeadBeast), 35, 95);
    }

    [Fact]
    public void FullArmyOrOccupiedRuinDoesNotConsumeTheRuin()
    {
        var world = World(out var lich);
        var blocker = world.AddCritter(CritterSpecies.Deer, Ruin);
        Assert.False(world.TryRaiseDeadFromRuin(0));
        Assert.True(world.TryGetCritter(blocker, out _));
        Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(Ruin));
        world.RemoveCritterAt(Ruin);
        for (var i = 0; i < SimulationWorld.LichUndeadWarriorLimit; i++)
        {
            var id = world.AddCritter(CritterSpecies.UndeadWarrior, new(5 + i % 20, 10 + i / 20));
            typeof(SimulationWorld).GetMethod("SetLichArmyOwner", Private)!.Invoke(world, [id.Value, lich.Value]);
        }
        Assert.False(world.TryRaiseDeadFromRuin(0));
        Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(Ruin));
    }

    [Fact]
    public void MovingIntoContactAutomaticallyRaisesFromRuin()
    {
        var world = World(out _);
        typeof(SimulationWorld).GetMethod("MoveCritter", Private)!
            .Invoke(world, [0, 4 * world.Width + 5, new GridPosition(5, 4), false]);
        Assert.Null(world.GetApeStructure(Ruin));
        Assert.True(world.TryGetCritterAt(Ruin, out _));
    }
}
