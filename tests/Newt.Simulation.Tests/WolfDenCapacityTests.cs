using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WolfDenCapacityTests
{
    [Fact]
    public void NewDensRespectMinimumSpacingIncludingAcrossWrappedSeam()
    {
        var world = World();
        Assert.False(world.TryPlaceWolfDen(new(14, 5)));
        Assert.True(world.TryPlaceWolfDen(new(15, 5)));
        Assert.True(world.TryPlaceWolfDen(new(0, 5)));
        Assert.False(world.TryPlaceWolfDen(new(38, 5)));
        Assert.True(world.TryPlaceWolfDen(new(35, 5)));
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Den = new(10, 5);
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(40, 12, Terrain.Plains, seed: 17) { SeasonsEnabled = false };
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        NaturalEvents.SetEnabled(world, false);
        Assert.True(world.TryPlaceWolfDen(Den));
        return world;
    }
    private static Dictionary<int, int> Homes(SimulationWorld world) =>
        (Dictionary<int, int>)typeof(SimulationWorld).GetField("_wolfDenHomes", Private)!.GetValue(world)!;
    private static CritterId AddMember(SimulationWorld world, int offset)
    {
        var id = world.AddCritter(CritterSpecies.Wolf, new(10 + offset, 5));
        Homes(world)[id.Value] = Den.Y * world.Width + Den.X;
        return id;
    }

    [Fact]
    public void ExistingOversizedPackSplitsWithoutLosingWolves()
    {
        var world = World();
        for (var i = 0; i < 8; i++) AddMember(world, i);
        typeof(SimulationWorld).GetMethod("AdvanceWolfDens", Private)!.Invoke(world, null);
        Assert.Equal(8, world.GetCritterCount(CritterSpecies.Wolf));
        Assert.Equal(5, world.GetWolfDenAssociatedWolfCount(Den));
        Assert.True(world.WolfDenCount > 1);
        Assert.All(Homes(world).Values.Distinct(), tile =>
            Assert.InRange(world.GetWolfDenAssociatedWolfCount(new(tile % world.Width, tile / world.Width)), 1, 5));
        Assert.Equal(8, Homes(world).Count);
    }

    [Fact]
    public void NewWolfAtFullPackFoundsAnotherDen()
    {
        var world = World();
        for (var i = 0; i < 5; i++) AddMember(world, i);
        var newcomer = world.AddCritter(CritterSpecies.Wolf, new(16, 5));
        typeof(SimulationWorld).GetMethod("AssignWolfToDenOrFoundNew", Private)!.Invoke(world,
            [5, Den.Y * world.Width + Den.X]);
        Assert.Equal(5, world.GetWolfDenAssociatedWolfCount(Den));
        Assert.Equal(2, world.WolfDenCount);
        Assert.NotEqual(Den.Y * world.Width + Den.X, Homes(world)[newcomer.Value]);
    }

    [Fact]
    public void SearchingWolfCountsIncomingReservationsAgainstCapacity()
    {
        var world = World();
        for (var i = 0; i < 4; i++) AddMember(world, i);
        var incoming = world.AddCritter(CritterSpecies.Wolf, new(15, 5));
        var targets = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_wolfDenTargets", Private)!.GetValue(world)!;
        targets[incoming.Value] = Den.Y * world.Width + Den.X;
        world.AddCritter(CritterSpecies.Wolf, new(16, 5));
        var site = (int)typeof(SimulationWorld).GetMethod("FindWolfDenSite", Private)!.Invoke(world, [5, true])!;
        Assert.NotEqual(Den.Y * world.Width + Den.X, site);
        Assert.True(site >= 0);
    }

    [Fact]
    public void OffspringOfFullPackCreatesNewDenDuringBirth()
    {
        var world = World();
        for (var i = 0; i < 5; i++) AddMember(world, i);
        while (world.GetWolfDenCharges(Den) < SimulationWorld.MaximumWolfDenCharges)
            Assert.True(world.AddWolfDenCharge(Den));
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = CritterNutritions.Get(CritterSpecies.Wolf).ReproductionThreshold;
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
        Assert.Equal(6, world.GetCritterCount(CritterSpecies.Wolf));
        Assert.Equal(5, world.GetWolfDenAssociatedWolfCount(Den));
        Assert.Equal(2, world.WolfDenCount);
        Assert.Equal(6, Homes(world).Count);
    }

    [Fact]
    public void FullDenDoesNotSpendChargesToExceedItsPopulationCap()
    {
        var world = World();
        for (var i = 0; i < 5; i++) AddMember(world, i);
        var before = world.GetWolfDenCharges(Den);
        var spawned = (bool)typeof(SimulationWorld).GetMethod("TryTriggerWolfDenAround", Private)!.Invoke(world, [Den])!;
        Assert.False(spawned);
        Assert.Equal(before, world.GetWolfDenCharges(Den));
        Assert.Equal(5, world.GetCritterCount(CritterSpecies.Wolf));
    }
}
