using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CritterDeathTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void LichKillReportsOriginalEquipmentRoleBeforeReanimation()
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var victim = world.AddCritter(CritterSpecies.ApeFarmer, new(4, 3));
        var lich = world.AddCritter(CritterSpecies.Lich, new(3, 3));
        var killerIndex = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == lich);
        var victimIndex = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == victim);
        CritterSnapshot? death = null;
        world.CritterDied += (critter, _) => death = critter;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryLichConversion", Private)!.Invoke(world, [killerIndex, victimIndex])!);
        Assert.Equal(victim, death!.Value.Id);
        Assert.Equal(CritterSpecies.ApeFarmer, death.Value.Species);
        Assert.Equal(CritterSpecies.UndeadApe, world.GetCritter(victimIndex).Species);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeRoyalGuard)]
    [InlineData(CritterSpecies.ApeKing)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void DeathNotificationPreservesIdentityAndPreRemovalState(CritterSpecies species)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var tile = new GridPosition(3, 3);
        if (species is CritterSpecies.ApeTraderSailor) world.SetTerrain(tile, Terrain.Ocean);
        var id = world.AddCritter(species, tile);
        world.SetTerrain(tile, Terrain.Ocean);
        var calls = 0;
        world.CritterDied += (critter, spent) =>
        {
            calls++;
            Assert.Equal(id, critter.Id);
            Assert.Equal(species, critter.Species);
            Assert.Equal(tile, critter.Position);
            Assert.False(spent);
            Assert.Equal(id, world.GetCritter(0).Id);
        };
        Assert.True(world.RemoveCritterAt(tile));
        Assert.False(world.RemoveCritterAt(tile));
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BombIsSpentOnlyWhenBomberAttacks(bool attacks)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var tile = new GridPosition(3, 3);
        world.AddCritter(CritterSpecies.ApeBomber, tile);
        world.AddCritter(CritterSpecies.ApeWarrior, new(4, 3));
        if (attacks)
            typeof(SimulationWorld).GetMethod("ApplyCombatDamage", Private)!.Invoke(world, [0, 1]);
        bool? spentBomb = null;
        world.CritterDied += (critter, spent) =>
        {
            if (critter.Species == CritterSpecies.ApeBomber) spentBomb = spent;
        };
        world.RemoveCritterAt(tile);
        Assert.Equal(attacks, spentBomb);
    }
}
