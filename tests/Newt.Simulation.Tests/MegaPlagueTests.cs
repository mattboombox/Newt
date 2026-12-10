using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MegaPlagueTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static IEnumerable<object[]> LivingRoles => Enum.GetValues<CritterSpecies>()
        .Where(s => s.ToString().StartsWith("Ape", StringComparison.Ordinal)).Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(LivingRoles))]
    public void EveryLivingRoleIgnoresBothImmunityRemainders(CritterSpecies species)
    {
        for (var parity = 0; parity < 2; parity++)
        {
            var world = new SimulationWorld(4, 2, species is CritterSpecies.ApeSailor or CritterSpecies.ApeTraderSailor ? Terrain.Ocean : Terrain.Plains);
            var position = new GridPosition(1, 1);
            var id = world.AddCritter(species, position);
            Assert.True(world.TryInfectCritterAt(position, PlagueKind.Mega, parity));
            Assert.True(world.TryGetCritter(id, out var ape));
            Assert.Equal(PlagueKind.Mega, ape.Plague);
            Assert.False(ape.IsPlagueImmune);
            Assert.Equal(1, world.SickApeCount);
            Assert.False(world.TryInfectCritterAt(position, PlagueKind.Vampire, 1 - id.Value % 2));
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Vampire)]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    [InlineData(CritterSpecies.Monkey)]
    [InlineData(CritterSpecies.Dog)]
    public void NonLivingApeRolesCannotBeInfected(CritterSpecies species)
    {
        var world = new SimulationWorld(4, 2, species is CritterSpecies.ApeSailor or CritterSpecies.ApeTraderSailor ? Terrain.Ocean : Terrain.Plains);
        world.AddCritter(species, new(1, 1));
        Assert.False(world.TryInfectCritterAt(new(1, 1), PlagueKind.Mega));
    }

    [Fact]
    public void SpreadsToImmuneSailorAndDrainsLikeNormalPlagueWithoutReanimation()
    {
        var world = new SimulationWorld(5, 3, Terrain.Plains);
        var source = world.AddCritter(CritterSpecies.Ape, new(1, 1));
        world.SetTerrain(new(2, 1), Terrain.Ocean);
        var sailor = world.AddCritter(CritterSpecies.ApeSailor, new(2, 1));
        Assert.True(world.TryInfectCritterAt(new(1, 1), PlagueKind.Mega, sailor.Value % 2));
        typeof(SimulationWorld).GetProperty("Tick")!.SetValue(world, (long)SimulationWorld.PlagueSpreadIntervalTicks);
        typeof(SimulationWorld).GetMethod("SpreadPlagues", Private)!.Invoke(world, null);
        Assert.True(world.TryGetCritter(sailor, out var infected));
        Assert.Equal(PlagueKind.Mega, infected.Plague);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == source);
        var before = world.GetCritter(index).Energy;
        typeof(SimulationWorld).GetProperty("Tick")!.SetValue(world, (long)SimulationWorld.PlagueDrainIntervalTicks);
        typeof(SimulationWorld).GetMethod("DrainPlagueEnergy", Private)!.Invoke(world, [index]);
        Assert.Equal(before - 1, world.GetCritter(index).Energy);
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryReanimateApe", Private)!.Invoke(world, [index])!);
    }

    [Fact]
    public void BarbarianResidentsAreVulnerableAndRoamingLichesAreHidden()
    {
        var world = new SimulationWorld(40, 30, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnBarbarianApeVillage(new(10, 10)));
        var barbarians = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(c => world.IsBarbarianApe(c.Id) && PopulationCounts.IsCondensedApe(c.Species)).ToArray();
        Assert.NotEmpty(barbarians);
        foreach (var ape in barbarians)
            Assert.True(world.TryInfectCritterAt(ape.Position, PlagueKind.Mega, ape.Id.Value % 2));
        world.AddCritter(CritterSpecies.Lich, new(30, 20));
        Assert.DoesNotContain(world.GetVillagePopulations(), p => p.Lich is not null);
        Assert.True(world.TryPlaceNecropolis(new(25, 10)));
        Assert.Single(world.GetVillagePopulations(), p => p.Lich is not null);
    }
}
