using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class MonkeyDietTests
{
    [Theory]
    [InlineData(CritterSpecies.Worm, Terrain.DeepOcean)]
    [InlineData(CritterSpecies.Trilobite, Terrain.DeepOcean)]
    [InlineData(CritterSpecies.Nautilus, Terrain.Ocean)]
    [InlineData(CritterSpecies.Fish, Terrain.Shallows)]
    [InlineData(CritterSpecies.Newt, Terrain.Shallows)]
    [InlineData(CritterSpecies.Crab, Terrain.Shallows)]
    [InlineData(CritterSpecies.SquidEgg, Terrain.Ocean)]
    [InlineData(CritterSpecies.Snail, Terrain.Plains)]
    public void MonkeysEatAdjacentNoncombatantsWithoutEnteringTheirTile(CritterSpecies species, Terrain habitat)
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains, 42) { SeasonsEnabled = false, NaturalEventsEnabled = false };
        GridPosition origin = new(3, 3), target = new(4, 3);
        world.SetTerrain(target, habitat);
        var monkey = world.AddCritter(CritterSpecies.Monkey, origin);
        var prey = world.AddCritter(species, target);
        Assert.Equal(0, world.GetCritterCombatDamage(prey));
        var energy = world.GetCritter(0).Energy;
        Assert.Equal(target, world.FindHunterPrey(0, CritterSpecies.Monkey, 4, null));
        var destination = (GridPosition?)typeof(SimulationWorld).GetMethod("TryMoveMonkey", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [0, null]);
        Assert.Equal(target, destination);
        world.CommitEncounter(origin, target);
        Assert.False(world.TryGetCritter(prey, out _));
        Assert.True(world.TryGetCritter(monkey, out var fed));
        Assert.Equal(origin, fed.Position);
        Assert.Equal(Math.Min(fed.MaximumEnergy, energy + CritterNutritions.Get(species).FoodEnergy), fed.Energy);
    }

    [Theory]
    [InlineData(CritterSpecies.Plankton, Terrain.Ocean)]
    [InlineData(CritterSpecies.Jellyfish, Terrain.Ocean)]
    [InlineData(CritterSpecies.Monkey, Terrain.Plains)]
    [InlineData(CritterSpecies.Deer, Terrain.Plains)]
    [InlineData(CritterSpecies.Elk, Terrain.Plains)]
    [InlineData(CritterSpecies.Gazelle, Terrain.Plains)]
    [InlineData(CritterSpecies.Goat, Terrain.Plains)]
    [InlineData(CritterSpecies.Wolf, Terrain.Plains)]
    public void ExcludedOrCombatCapableCrittersAreNotMonkeyFood(CritterSpecies species, Terrain habitat)
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        GridPosition origin = new(3, 3), target = new(4, 3);
        world.SetTerrain(target, habitat);
        world.AddCritter(CritterSpecies.Monkey, origin);
        var other = world.AddCritter(species, target);
        Assert.False(SimulationWorld.CanEat(CritterSpecies.Monkey, species));
        Assert.Null(world.FindHunterPrey(0, CritterSpecies.Monkey, 4, null));
        world.CommitEncounter(origin, target);
        Assert.True(world.TryGetCritter(other, out _));
    }

    [Fact]
    public void MonkeysCannotGrabDistantPreyOrReachAcrossBlockedCorners()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        GridPosition origin = new(2, 2), target = new(4, 2);
        world.AddCritter(CritterSpecies.Monkey, origin);
        var prey = world.AddCritter(CritterSpecies.Snail, target);
        Assert.Null(world.FindHunterPrey(0, CritterSpecies.Monkey, 4, null));
        world.CommitEncounter(origin, target);
        Assert.True(world.TryGetCritter(prey, out _));
        world.RemoveCritterAt(target);
        target = new(3, 3);
        prey = world.AddCritter(CritterSpecies.Snail, target);
        world.SetTerrain(new(3, 2), Terrain.Mountain);
        world.SetTerrain(new(2, 3), Terrain.Mountain);
        Assert.Null(world.FindHunterPrey(0, CritterSpecies.Monkey, 4, null));
        world.CommitEncounter(origin, target);
        Assert.True(world.TryGetCritter(prey, out _));
    }

    [Fact]
    public void AdjacentEatingWorksAcrossPlanetoidFaceSeams()
    {
        var world = new SimulationWorld(24, 16, Terrain.Plains) { Body = WorldBody.Planetoid };
        GridPosition origin = new(7, 3);
        var target = PlanetoidLayout.Offset(origin, 1, 0, 8);
        world.AddCritter(CritterSpecies.Monkey, origin);
        var prey = world.AddCritter(CritterSpecies.Snail, target);
        Assert.Equal(target, world.FindHunterPrey(0, CritterSpecies.Monkey, 4, null));
        world.CommitEncounter(origin, target);
        Assert.False(world.TryGetCritter(prey, out _));
    }
}
