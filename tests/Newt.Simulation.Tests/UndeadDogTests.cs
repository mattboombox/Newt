using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class UndeadDogTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int Index(SimulationWorld world, CritterId id) =>
        Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
    private static bool Reanimate(SimulationWorld world, CritterId id) =>
        (bool)typeof(SimulationWorld).GetMethod("TryReanimateApe", Private)!.Invoke(world, [Index(world, id)])!;

    [Theory]
    [InlineData(false, CritterSpecies.UndeadDog)]
    [InlineData(true, CritterSpecies.UndeadWolfDog)]
    [InlineData(false, CritterSpecies.UndeadWolf)]
    public void ZombieDogsRetainTheirFormThenRiseAsLichBeasts(bool barbarian, CritterSpecies risen)
    {
        var world = new SimulationWorld(50, 40, Terrain.Plains, seed: 17) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        var lich = world.AddCritter(CritterSpecies.Lich, new(5, 5));
        var tile = new GridPosition(25, 25);
        var living = risen is CritterSpecies.UndeadWolf ? CritterSpecies.Wolf : CritterSpecies.Dog;
        var dog = world.AddCritter(living, tile);
        if (barbarian)
        {
            const int home = 20 * 50 + 20;
            ((HashSet<int>)typeof(SimulationWorld).GetField("_barbarianVillageTiles", Private)!.GetValue(world)!).Add(home);
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!)[dog.Value] = home;
        }
        Assert.True(world.TryInfectCritterAt(tile, PlagueKind.Zombie, 1 - dog.Value % 2, lich.Value));
        Assert.Equal(living, world.GetCritter(Index(world, dog)).Species);
        Assert.True(Reanimate(world, dog));
        var zombie = world.GetCritter(Index(world, dog));
        Assert.Equal(risen, zombie.Species);
        Assert.Equal(PlagueKind.Zombie, zombie.Plague);
        Assert.Equal(SettlementFaction.Necropolis, world.GetSettlementMemberFaction(dog));
        Assert.Equal(11, zombie.MaximumEnergy);
        Assert.Equal(2, world.GetCritterCombatDamage(dog));
        Assert.False(zombie.CanReproduce);
        Assert.True(Reanimate(world, dog));
        var beast = world.GetCritter(Index(world, dog));
        Assert.Equal(CritterSpecies.UndeadBeast, beast.Species);
        Assert.Equal(6, beast.Energy);
        Assert.Equal(6, beast.MaximumEnergy);
        Assert.Equal(5, world.GetCritterCombatDamage(dog));
        Assert.Equal(PlagueKind.None, beast.Plague);
        Assert.Equal(5, world.GetLichUndeadWarriorCount(lich));
        Assert.Equal(SettlementFaction.Necropolis, world.GetSettlementMemberFaction(dog));
        Assert.False(CritterNutritions.Get(beast.Species).HasMetabolism);
        world.RemoveCritterAt(new(5, 5));
        Assert.False(world.TryGetCritter(dog, out _));
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Vampire)]
    public void DogsOnlyCatchZombiePlague(PlagueKind kind)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var dog = world.AddCritter(CritterSpecies.Dog, new(5, 5));
        Assert.False(world.TryInfectCritterAt(new(5, 5), kind, 1 - dog.Value % 2));
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadDog)]
    [InlineData(CritterSpecies.UndeadWolfDog)]
    [InlineData(CritterSpecies.UndeadWolf)]
    public void IndependentUndeadDogsSpreadZombiePlagueWithoutAnInfectedApe(CritterSpecies species)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        var zombie = world.AddCritter(species, new(5, 5));
        var dog = world.AddCritter(CritterSpecies.Dog, new(6, 5));
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_plagueImmunityRemainders", Private)!.GetValue(world)!)[zombie.Value] = 1 - dog.Value % 2;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.PlagueSpreadIntervalTicks);
        typeof(SimulationWorld).GetMethod("SpreadPlagues", Private)!.Invoke(world, null);
        Assert.Equal(PlagueKind.Zombie, world.GetCritter(Index(world, dog)).Plague);
        Assert.True(SimulationWorld.IsPredator(species));
        Assert.True(SimulationWorld.CanEat(species, CritterSpecies.Ape));
        Assert.True(SimulationWorld.CanEat(species, CritterSpecies.Dog));
        Assert.False(SimulationWorld.CanEat(species, CritterSpecies.UndeadBeast));
    }

    [Theory]
    [InlineData(CritterSpecies.Ape, false)]
    [InlineData(CritterSpecies.Dog, false)]
    [InlineData(CritterSpecies.Wolf, false)]
    [InlineData(CritterSpecies.Ape, true)]
    [InlineData(CritterSpecies.Dog, true)]
    [InlineData(CritterSpecies.Wolf, true)]
    public void ApesDogsAndWolvesHaveIdenticalHalfImmuneOutbreaks(CritterSpecies species, bool lichBorne)
    {
        for (var remainder = 0; remainder < 2; remainder++)
        {
            var world = new SimulationWorld(64, 8, Terrain.Plains, seed: 17);
            var lich = lichBorne ? world.AddCritter(CritterSpecies.Lich, new(60, 4)) : (CritterId?)null;
            var infected = 0;
            for (var i = 0; i < 20; i++)
            {
                var tile = new GridPosition(i, 2);
                var id = world.AddCritter(species, tile);
                var expected = id.Value % 2 != remainder;
                Assert.Equal(expected, world.TryInfectCritterAt(tile, PlagueKind.Zombie, remainder, lich?.Value));
                if (expected) infected++;
                // Repeated exposure does not bypass immunity or reinfect the susceptible half.
                Assert.False(world.TryInfectCritterAt(tile, PlagueKind.Zombie, remainder, lich?.Value));
            }
            Assert.Equal(10, infected);
        }
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadDog)]
    [InlineData(CritterSpecies.UndeadWolfDog)]
    [InlineData(CritterSpecies.UndeadWolf)]
    public void OnlySpellRaisedUnownedUndeadCaninesRiseAsBeasts(CritterSpecies species)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var id = world.AddCritter(species, new(5, 5));
        Assert.False(Reanimate(world,id));
        ((HashSet<int>)typeof(SimulationWorld).GetField("_spellRaisedUndead",Private)!.GetValue(world)!).Add(id.Value);
        Assert.True(Reanimate(world, id));
        Assert.Equal(CritterSpecies.UndeadBeast, world.GetCritter(Index(world, id)).Species);
        Assert.False(Reanimate(world, id));
    }
}
