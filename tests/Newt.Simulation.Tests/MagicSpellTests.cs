using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MagicSpellTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Center = new(12, 12);
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(32, 24, Terrain.Plains, 17) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            world.SetBiome(new(x, y), Biome.Grassland);
            world.SetTemperature(new(x, y), 0.6f);
        }
        return world;
    }
    private static void AddRuin(SimulationWorld world) => typeof(SimulationWorld).GetMethod("AddApeRuin", Private)!.Invoke(world, [Center.Y * world.Width + Center.X]);
    private static void Ticks(SimulationWorld world, int count) { for (var i = 0; i < count; i++) world.AdvanceOneTick(); }

    [Theory]
    [InlineData(WaveKind.Banish)]
    [InlineData(WaveKind.MassTeleport)]
    public void PlayerClaimsTeleportFrontOncePerWave(WaveKind kind)
    {
        var world=World();
        if(kind==WaveKind.MassTeleport)world.CreateMassTeleport(Center,0);
        else world.CastMagicSpell(Center,kind,0);
        Assert.False(world.TryConsumePlayerTeleportWave(new(25,20),out _));
        Assert.True(world.TryConsumePlayerTeleportWave(Center,out var front));
        Assert.Equal(kind,front.Kind);
        Assert.False(world.TryConsumePlayerTeleportWave(Center,out _));
    }

    [Fact]
    public void NonTeleportMagicCannotMovePlayer()
    {
        var world=World();world.CastMagicSpell(Center,WaveKind.Rage,0);
        Assert.False(world.TryConsumePlayerTeleportWave(Center,out _));
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadApe, CritterSpecies.Ape)]
    [InlineData(CritterSpecies.UndeadWarrior, CritterSpecies.Ape)]
    [InlineData(CritterSpecies.UndeadDog, CritterSpecies.Dog)]
    [InlineData(CritterSpecies.UndeadWolf, CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.UndeadWolfDog, CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.UndeadBeast, CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.Vampire, CritterSpecies.Ape)]
    public void CureRestoresUndeadAndVampires(CritterSpecies undead, CritterSpecies living)
    {
        var world = World(); var id = world.AddCritter(undead,Center);
        world.CastMagicSpell(Center,WaveKind.Cure,0);
        Assert.True(world.TryGetCritter(id,out var restored));
        Assert.Equal(living,restored.Species);
        Assert.Equal(PlagueKind.None,restored.Plague);
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    [InlineData(PlagueKind.Vampire)]
    [InlineData(PlagueKind.Mega)]
    public void CureRemovesEveryApeInfectionWithoutChangingLivingRoles(PlagueKind plague)
    {
        var world = World(); var id = world.AddCritter(CritterSpecies.ApeFarmer,Center);
        Assert.True(world.TryInfectApeAt(Center,plague,1-id.Value%2));
        world.CastMagicSpell(Center,WaveKind.Cure,0);
        Assert.True(world.TryGetCritter(id,out var restored));
        Assert.Equal(CritterSpecies.ApeFarmer,restored.Species);
        Assert.Equal(PlagueKind.None,restored.Plague);
        Assert.Equal(0,world.SickCritterCount);
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadDog)]
    [InlineData(CritterSpecies.UndeadWolf)]
    [InlineData(CritterSpecies.UndeadWolfDog)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    [InlineData(CritterSpecies.Vampire)]
    [InlineData(CritterSpecies.Lich)]
    public void VanquishKillsAllUndeadWithoutReanimation(CritterSpecies undead)
    {
        var world = World(); var id = world.AddCritter(undead,Center);
        ((HashSet<int>)typeof(SimulationWorld).GetField("_spellRaisedUndead",Private)!.GetValue(world)!).Add(id.Value);
        world.CastMagicSpell(Center,WaveKind.VanquishUndead,0);
        Assert.False(world.TryGetCritter(id,out _));
        Assert.Equal(0,world.CritterCount);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.Dog)]
    [InlineData(CritterSpecies.Wolf)]
    public void VanquishLeavesLivingCrittersAlive(CritterSpecies species)
    {
        var world = World(); var id = world.AddCritter(species,Center);
        world.CastMagicSpell(Center,WaveKind.VanquishUndead,0);
        Assert.True(world.TryGetCritter(id,out _));
    }

    [Fact]
    public void RaisingConsumesRuinsAndDoesNotCreateALichOrArmyOwner()
    {
        var world = World(); AddRuin(world);
        Assert.True(world.CastMagicSpell(Center, WaveKind.RaiseUndead, 0));
        Assert.Null(world.GetApeStructure(Center));
        Assert.True(world.TryGetCritterAt(Center, out var raised));
        Assert.Contains(raised.Species, new[] { CritterSpecies.UndeadApe, CritterSpecies.UndeadDog, CritterSpecies.UndeadWarrior, CritterSpecies.UndeadBeast });
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.Lich));
        Assert.Empty((Dictionary<int, int>)typeof(SimulationWorld).GetField("_lichArmy", Private)!.GetValue(world)!);
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(Center));
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadApe, CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadDog, CritterSpecies.UndeadBeast)]
    public void OnlyDirectlyRaisedUndeadHaveTheExtraLife(CritterSpecies undead, CritterSpecies promoted)
    {
        var world = World(); var id = world.AddCritter(undead, Center);
        var reanimate = typeof(SimulationWorld).GetMethod("TryReanimateApe", Private)!;
        Assert.False((bool)reanimate.Invoke(world, [0])!);
        var direct = (HashSet<int>)typeof(SimulationWorld).GetField("_spellRaisedUndead", Private)!.GetValue(world)!;
        direct.Add(id.Value);
        Assert.True((bool)reanimate.Invoke(world, [0])!);
        Assert.Equal(promoted, world.GetCritter(0).Species);
        Assert.False((bool)reanimate.Invoke(world, [0])!);
    }

    [Fact]
    public void RaisedUndeadSpreadOrdinaryZombieInfectionWithoutPromotionInheritance()
    {
        var world = World(); var undead = world.AddCritter(CritterSpecies.UndeadApe, Center);
        var victim = world.AddCritter(CritterSpecies.Ape, new(13, 12));
        ((HashSet<int>)typeof(SimulationWorld).GetField("_spellRaisedUndead", Private)!.GetValue(world)!).Add(undead.Value);
        Assert.True(world.TryInfectApeAt(new(13, 12), PlagueKind.Zombie, 1));
        var victimIndex = 1;
        var reanimate = typeof(SimulationWorld).GetMethod("TryReanimateApe", Private)!;
        Assert.True((bool)reanimate.Invoke(world, [victimIndex])!);
        Assert.Equal(CritterSpecies.UndeadApe, world.GetCritter(victimIndex).Species);
        Assert.False((bool)reanimate.Invoke(world, [victimIndex])!);
        Assert.Equal(PlagueKind.Zombie, world.GetCritter(0).Plague);
        Assert.DoesNotContain(victim.Value, (HashSet<int>)typeof(SimulationWorld).GetField("_spellRaisedUndead", Private)!.GetValue(world)!);
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadApe, CritterSpecies.Ape)]
    [InlineData(CritterSpecies.UndeadWarrior, CritterSpecies.Ape)]
    [InlineData(CritterSpecies.UndeadBeast, CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.UndeadDog, CritterSpecies.Dog)]
    [InlineData(CritterSpecies.UndeadWolf, CritterSpecies.Wolf)]
    public void ResurrectionRestoresLivingSpecies(CritterSpecies undead, CritterSpecies living)
    {
        var world = World(); var id = world.AddCritter(undead, Center);
        world.CastMagicSpell(Center, WaveKind.Resurrect, 0);
        Assert.True(world.TryGetCritter(id, out var result));
        Assert.Equal(living, result.Species);
        Assert.Equal(PlagueKind.None, result.Plague);
    }

    [Fact]
    public void ResurrectionRestoresRuinAndStoneBiome()
    {
        var world = World(); AddRuin(world);
        world.CastMagicSpell(Center, WaveKind.Resurrect, 0);
        Assert.Null(world.GetApeStructure(Center));
        Assert.True(world.TryGetCritterAt(Center, out var ape)); Assert.Equal(CritterSpecies.Ape, ape.Species);
        var stone = new GridPosition(20, 12);
        world.SetMoisture(stone, 0.5f);
        world.SetSurfaceCover(stone, SurfaceCover.Stone, long.MaxValue);
        world.CastMagicSpell(stone, WaveKind.Resurrect, 0);
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(stone));
        Assert.NotEqual(Biome.None, world.GetBiome(stone));
    }

    [Fact]
    public void RageAttacksNearestCritterAndLeavesStoneUntouched()
    {
        var world = World(); var attacker = world.AddCritter(CritterSpecies.Deer, Center);
        var victim = world.AddCritter(CritterSpecies.Ape, new(13, 12));
        var before = world.GetCritter(1).Energy;
        world.SetSurfaceCover(Center, SurfaceCover.Stone, long.MaxValue);
        world.CastMagicSpell(Center, WaveKind.Rage, 0);
        Assert.True(world.IsCritterRaging(attacker));
        world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(victim, out var after)); Assert.True(after.Energy < before);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(Center));
        typeof(SimulationWorld).GetProperty("Tick")!.SetValue(world, (long)SimulationWorld.RageDurationTicks);
        Assert.False(world.IsCritterRaging(attacker));
    }

    [Fact]
    public void RageDoesNotAffectZeroDamageCritters()
    {
        var world = World(); world.SetTerrain(Center, Terrain.DeepOcean);
        var id = world.AddCritter(CritterSpecies.Plankton, Center);
        Assert.Equal(0, world.GetCritterCombatDamage(id));
        world.CastMagicSpell(Center, WaveKind.Rage, 0);
        Assert.False(world.IsCritterRaging(id));
    }

    [Fact]
    public void BanishTransfersToAnotherWorldOnceAndLeavesStone()
    {
        var world = World(); var destination = World(); var id = world.AddCritter(CritterSpecies.Deer, Center);
        world.MagicBanishHandler = target => world.TryBanishCritterTo(destination, target);
        world.CastMagicSpell(Center, WaveKind.Banish, 0);
        for (var i = 0; i < 15; i++) Impacts.Advance(world);
        Assert.False(world.TryGetCritter(id, out _));
        Assert.Equal(0, world.CritterCount); Assert.Equal(1, destination.CritterCount);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(Center));
        Assert.Equal(destination.GetCritter(0).Position, Assert.Single(destination.ConsumeBanishArrivals()));
        Assert.Empty(destination.ConsumeBanishArrivals());
    }

    [Fact]
    public void FailedBanishDoesNotLoseOrLeaveTheCritterHeld()
    {
        var world = World(); var ocean = new SimulationWorld(12, 12, Terrain.DeepOcean);
        var id = world.AddCritter(CritterSpecies.Deer, Center);
        Assert.False(world.TryBanishCritterTo(ocean, id));
        Assert.True(world.TryGetCritter(id, out var result));
        Assert.False(result.IsHeld); Assert.Equal(Center, result.Position); Assert.Equal(0, ocean.CritterCount);
    }

    [Fact]
    public void FlashFreezeStopsMovementAndKillsWhenTemperatureRecovers()
    {
        var world = World(); var id = world.AddCritter(CritterSpecies.Deer, Center);
        world.CastMagicSpell(Center, WaveKind.FlashFreeze, 0);
        Assert.Equal(0, world.GetTemperature(Center)); Assert.True(world.IsCritterFrozen(id));
        Ticks(world, SimulationWorld.FreezeDurationTicks - 1);
        Assert.True(world.TryGetCritter(id, out var frozen)); Assert.Equal(Center, frozen.Position);
        Ticks(world, 31 * SimulationWorld.TicksPerSecond);
        Assert.False(world.TryGetCritter(id, out _));
        Assert.InRange(world.GetTemperature(Center), 0.59f, 0.61f);
    }

    [Fact]
    public void NaturallyFreezingTilesKeepIceUntilTheyWarm()
    {
        var world = World(); world.SetTemperature(Center, 0.1f);
        var id = world.AddCritter(CritterSpecies.Deer, Center);
        world.CastMagicSpell(Center, WaveKind.FlashFreeze, 0);
        Ticks(world, 100 * SimulationWorld.TicksPerSecond);
        Assert.True(world.TryGetCritter(id, out _)); Assert.True(world.IsCritterFrozen(id));
        world.SetTemperature(Center, 0.6f); world.AdvanceOneTick();
        Assert.False(world.TryGetCritter(id, out _));
    }
}
