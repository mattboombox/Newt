using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CombatDamageTests
{
    [Theory]
    [InlineData(CritterSpecies.BaleenWhale, 6)]
    [InlineData(CritterSpecies.ToothedWhale, 6)]
    [InlineData(CritterSpecies.Squid, 6)]
    [InlineData(CritterSpecies.SeaScorpion, 6)]
    [InlineData(CritterSpecies.Fish, 3)]
    [InlineData(CritterSpecies.Nautilus, 3)]
    [InlineData(CritterSpecies.SquidEgg, 3)]
    public void SailorDealsDoubleDamageOnlyToOceanPredators(CritterSpecies prey, int expectedDamage)
    {
        var world = new SimulationWorld(5, 5, Terrain.Ocean, seed: 17);
        world.AddCritter(CritterSpecies.ApeSailor, new(1, 1));
        world.AddCritter(prey, new(2, 1));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energies[1] = 30;
        var predicted = (int)typeof(SimulationWorld).GetMethod("GetMaximumHitDamage", flags)!.Invoke(world, [0, 1])!;
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(expectedDamage, predicted);
        Assert.Equal(30 - expectedDamage, energies[1]);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape, 29, 1, 5)]
    [InlineData(CritterSpecies.Vampire, 29, 1, 5)]
    [InlineData(CritterSpecies.Ape, 14, 1, 3)]
    [InlineData(CritterSpecies.Vampire, 13, 1, 2)]
    [InlineData(CritterSpecies.Ape, 12, 1, 1)]
    [InlineData(CritterSpecies.Vampire, 2, 1, 1)]
    [InlineData(CritterSpecies.ApeTrader, 80, 1, 5)]
    [InlineData(CritterSpecies.ApeTraderSailor, 14, 1, 3)]
    [InlineData(CritterSpecies.Wolf, 15, 1, 5)]
    [InlineData(CritterSpecies.Ape, 29, 10, 11)]
    [InlineData(CritterSpecies.Ape, 29, 20, 20)]
    public void CombatTransfersOnlyDamageAboveVictimCapacity(
        CritterSpecies victim, int victimEnergy, int attackerEnergy, int expectedEnergy)
    {
        var world = new SimulationWorld(10, 1, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Wolf, new(0, 0));
        if (victim is CritterSpecies.ApeTraderSailor)
            world.SetTerrain(new(1, 0), Terrain.Ocean);
        world.AddCritter(victim, new(1, 0));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energies[0] = attackerEnergy;
        energies[1] = victimEnergy;
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(expectedEnergy, energies[0]);
        Assert.Equal(Math.Max(0, victimEnergy - 4), energies[1]);
    }

    [Fact]
    public void VampireFeedingDoesNotDoubleCountStolenEnergy()
    {
        var world = new SimulationWorld(10, 1, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Vampire, new(0, 0));
        world.AddCritter(CritterSpecies.Ape, new(1, 0));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energies[0] = 1;
        energies[1] = 29;
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(5, energies[0]);
        Assert.Equal(25, energies[1]);
    }

    [Fact]
    public void UndeadWarriorDealsThreeDamage()
    {
        var world = new SimulationWorld(10, 1, Terrain.Plains);
        world.AddCritter(CritterSpecies.UndeadWarrior, new(0, 0));
        world.AddCritter(CritterSpecies.Ape, new(1, 0));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energies[1] = 6;
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(3, energies[1]);
        Assert.Equal(3, SimulationWorld.GetCombatDamage(CritterSpecies.UndeadWarrior));
    }

    [Theory]
    [InlineData(CritterSpecies.Therapsid)]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Gazelle)]
    [InlineData(CritterSpecies.MegaSlug)]
    public void WolfDealsFourDamageRegardlessOfPreyStartingEnergy(CritterSpecies prey)
    {
        var world = new SimulationWorld(10, 1, Terrain.Plains, seed: 17);
        world.AddCritter(CritterSpecies.Wolf, new(0, 0));
        world.AddCritter(prey, new(1, 0));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energies[1] = CritterNutritions.Get(prey).MaximumEnergy;
        var before = energies[1];
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(before - 4, energies[1]);
        energies[1] = 2;
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", flags)!.Invoke(world, [0, 1]);
        Assert.Equal(0, energies[1]);
    }
}
