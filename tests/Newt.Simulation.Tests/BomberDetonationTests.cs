using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class BomberDetonationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyReflectedBomberDamageCreatesCraterAndFlash(bool bomberAttacks)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var bomberTile = new GridPosition(3, 3);
        var enemyTile = new GridPosition(4, 3);
        world.SetElevation(bomberTile, 0.3f);
        world.SetElevation(enemyTile, 0.3f);
        world.AddCritter(CritterSpecies.ApeBomber, bomberTile);
        world.AddCritter(CritterSpecies.ApeWarrior, enemyTile);
        var flashes = new List<GridPosition>();
        world.BomberDetonated += flashes.Add;
        var attack = typeof(SimulationWorld).GetMethod("ApplyCombatDamage", BindingFlags.Instance | BindingFlags.NonPublic)!;
        if (bomberAttacks) attack.Invoke(world, [0, 1]);
        else
        {
            while (world.GetCritter(0).Energy > 0) attack.Invoke(world, [1, 0]);
        }
        Assert.Equal(2, world.CritterCount); // Terrain changes must not invalidate combat indices.
        world.RemoveCritterAt(bomberTile);
        Assert.Equal(bomberAttacks ? new[] { bomberTile } : Array.Empty<GridPosition>(), flashes);
        Assert.Equal(bomberAttacks ? 0.26f : 0.3f, world.GetElevation(bomberTile), 5);
        Assert.Equal(0.3f, world.GetElevation(enemyTile));
        Assert.Equal(bomberAttacks ? SurfaceCover.Stone : SurfaceCover.None, world.GetSurfaceCover(bomberTile));
        Assert.Equal(0, world.ActiveImpactWaveCount); // No extra area damage from the cosmetic flash.
    }

    [Fact]
    public void InstantFlashDoesNotApplyAnotherProjectileImpact()
    {
        var timing = new RifleShotTiming(0, shockwave: true, instant: true, fadeSeconds: 0.6f);
        Assert.True(timing.Advance(0));
        Assert.True(timing.ShockwaveVisible);
        Assert.False(timing.Advance(0.1f));
        Assert.True(timing.ShockwaveVisible);
        Assert.False(timing.Advance(0.6f));
        Assert.True(timing.Finished);
    }
}
