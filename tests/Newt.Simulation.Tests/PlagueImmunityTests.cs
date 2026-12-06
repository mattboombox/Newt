using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class PlagueImmunityTests
{
    [Theory]
    [InlineData(CritterSpecies.Lich, true)]
    [InlineData(CritterSpecies.UndeadApe, true)]
    [InlineData(CritterSpecies.UndeadWarrior, false)]
    [InlineData(CritterSpecies.UndeadBeast, false)]
    [InlineData(CritterSpecies.UndeadDog, true)]
    [InlineData(CritterSpecies.UndeadWolfDog, true)]
    [InlineData(CritterSpecies.UndeadWolf, true)]
    public void LichWarriorsCannotTransmitPlagueButLichesAndUndeadApesStillCan(CritterSpecies species, bool contagious)
    {
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var world = new SimulationWorld(30, 10, Terrain.Plains);
        var lich = world.AddCritter(CritterSpecies.Lich, new(5, 5));
        var source = species is CritterSpecies.Lich ? lich : world.AddCritter(species, new(15, 5));
        if (source != lich)
            typeof(SimulationWorld).GetMethod("SetLichArmyOwner", flags)!.Invoke(world, [source.Value, lich.Value]);
        var target = new GridPosition(20, 5);
        var ape = world.AddCritter(CritterSpecies.Ape, target);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == source);
        var spread = typeof(SimulationWorld).GetMethod("TrySpreadCritterPlague", flags)!;
        Assert.Equal(contagious, (bool)spread.Invoke(world, [index, target, PlagueKind.Zombie, 1 - ape.Value % 2])!);
        Assert.True(world.TryGetCritter(ape, out var victim));
        Assert.Equal(contagious ? PlagueKind.Zombie : PlagueKind.None, victim.Plague);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void LichBorneZombiePlagueProtectsHalfEvenAfterRepeatedExposure(int remainder)
    {
        var world = new SimulationWorld(40, 3, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Lich, new(0, 1));
        var spread = typeof(SimulationWorld).GetMethod("TrySpreadCritterPlague",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var apes = Enumerable.Range(10, 20).Select(x => world.AddCritter(CritterSpecies.Ape, new(x, 1))).ToArray();
        for (var exposure = 0; exposure < 5; exposure++)
            for (var x = 10; x < 30; x++)
                spread.Invoke(world, [0, new GridPosition(x, 1), PlagueKind.Zombie, remainder]);
        Assert.Equal(10, world.SickApeCount);
        foreach (var id in apes)
        {
            Assert.True(world.TryGetCritter(id, out var ape));
            Assert.Equal(ape.Id.Value % 2 == remainder ? PlagueKind.None : PlagueKind.Zombie, ape.Plague);
        }
    }
    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    [InlineData(PlagueKind.Vampire)]
    public void EachRemainderProtectsExactlyHalfAndOtherOutbreaksCanInfectSurvivors(PlagueKind kind)
    {
        for (var remainder = 0; remainder < 2; remainder++)
        {
            var world = new SimulationWorld(20, 1, Terrain.Plains, seed: 17);
            var immune = new List<GridPosition>();
            for (var x = 0; x < 20; x++)
            {
                var position = new GridPosition(x, 0);
                var id = world.AddCritter(CritterSpecies.Ape, position);
                var infected = world.TryInfectApeAt(position, kind, remainder);
                Assert.Equal(id.Value % 2 != remainder, infected);
                if (!infected) immune.Add(position);
            }
            Assert.Equal(10, immune.Count);
            foreach (var position in immune)
                Assert.True(world.TryInfectApeAt(position, kind, (remainder + 1) % 2));
        }
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    [InlineData(PlagueKind.Vampire)]
    public void NewOutbreaksCanProtectEitherParity(PlagueKind kind)
    {
        var outcomes = new HashSet<bool>();
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var world = new SimulationWorld(5, 1, Terrain.Plains, seed: seed);
            for (var x = 0; x < 5; x++) world.AddCritter(CritterSpecies.Ape, new(x, 0));
            outcomes.Add(world.TryInfectApeAt(new(4, 0), kind));
        }
        Assert.Contains(true, outcomes);
        Assert.Contains(false, outcomes);
    }
}
