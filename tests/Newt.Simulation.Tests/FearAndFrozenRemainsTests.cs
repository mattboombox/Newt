using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class FearAndFrozenRemainsTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Center = new(10, 10);
    [Theory]
    [InlineData(Terrain.Ocean)]
    [InlineData(Terrain.DeepOcean)]
    [InlineData(Terrain.Shallows)]
    public void ColdDeathsNeverLeaveFrozenBodiesFloatingOnOpenWater(Terrain terrain)
    {
        var world = World(); var source = new GridPosition(9, 10);
        world.SetTerrain(Center, terrain); world.SetTemperature(Center, 0.1f);
        var id = world.AddCritter(CritterSpecies.Deer, source);
        Assert.True(world.TryPickUpCritter(source, out _));
        Assert.True(world.TryPlaceHeldCritter(id, Center, ignoreEnvironment: true));
        Assert.True(world.RemoveCritterAt(Center));
        Assert.Empty(world.FrozenCritterRemains);
    }

    [Fact]
    public void FrozenDeathDepositsNutritionAndEatingItRemovesTheFrozenBody()
    {
        var world = World(); world.SetTemperature(Center, 0.1f);
        var before = world.GetTileNutrition(Center);
        world.AddCritter(CritterSpecies.Deer, Center);
        Assert.True(world.RemoveCritterAt(Center));
        Assert.Single(world.FrozenCritterRemains);
        Assert.Equal(before + CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer), world.GetTileNutrition(Center));
        var scavenger = world.AddCritter(CritterSpecies.Snail, Center);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = 1;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryFeedFromTerrain", Private)!.Invoke(world, [0])!);
        Assert.Empty(world.FrozenCritterRemains);
        Assert.Equal(before + CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer) - 1, world.GetTileNutrition(Center));
        Assert.True(world.TryGetCritter(scavenger, out var fed)); Assert.Equal(2, fed.Energy);
    }

    [Fact]
    public void StarvingFrozenCritterDepositsNutritionOnlyOnce()
    {
        var world = World(); world.SetTemperature(Center, 0.1f);
        var before = world.GetTileNutrition(Center);
        world.AddCritter(CritterSpecies.Deer, Center);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = 0;
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
        Assert.Equal(0, world.CritterCount); Assert.Single(world.FrozenCritterRemains);
        Assert.Equal(before + CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Deer), world.GetTileNutrition(Center));
    }

    [Fact]
    public void FrozenRemainsDisappearImmediatelyWhenTheirIceSheetBecomesOpenWater()
    {
        var world = World(); world.SetTerrain(Center, Terrain.Ice); world.SetTemperature(Center, 0.1f);
        world.AddCritter(CritterSpecies.Deer, Center); world.RemoveCritterAt(Center);
        Assert.Single(world.FrozenCritterRemains);
        world.SetTerrain(Center, Terrain.Ocean);
        Assert.Empty(world.FrozenCritterRemains);
        Assert.True(world.GetTileNutrition(Center) > 0);
    }
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(50, 30, Terrain.Plains, 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false, NaturalEventsEnabled = false };
        for (var y = 0; y < world.Height; y++) for (var x = 0; x < world.Width; x++)
        { world.SetTemperature(new(x, y), 0.6f); world.SetBiome(new(x, y), Biome.Grassland); }
        return world;
    }

    [Theory]
    [InlineData(Terrain.Plains)]
    [InlineData(Terrain.Ice)]
    public void EatenPreyOnFreezingTilesFeedsHunterWithoutLeavingFrozenRemains(Terrain terrain)
    {
        var world = World(); var hunterTile = new GridPosition(9, 10);
        world.SetTerrain(Center, terrain); world.SetTemperature(Center, 0.1f);
        var hunter = world.AddCritter(CritterSpecies.Wolf, hunterTile);
        var prey = world.AddCritter(CritterSpecies.Deer, Center);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = 1;
        var before = world.GetCritter(0);
        typeof(SimulationWorld).GetMethod("CommitPredation", Private)!.Invoke(world, [hunterTile, Center, false]);
        Assert.False(world.TryGetCritter(prey, out _));
        Assert.True(world.TryGetCritter(hunter, out var after));
        Assert.Equal(Math.Min(before.MaximumEnergy, before.Energy + CritterNutritions.Get(CritterSpecies.Deer).FoodEnergy), after.Energy);
        Assert.Empty(world.FrozenCritterRemains);
    }

    [Fact]
    public void CombatPredationOnFreezingGroundFeedsWinnerWithoutIceRemains()
    {
        var world = World(); var hunterTile = new GridPosition(9, 10);
        world.SetTemperature(hunterTile, 0.1f); world.SetTemperature(Center, 0.1f);
        var wolf = world.AddCritter(CritterSpecies.Wolf, hunterTile);
        var therapsid = world.AddCritter(CritterSpecies.Therapsid, Center);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        energy[0] = 1; energy[1] = 1;
        typeof(SimulationWorld).GetMethod("CommitMutualPredatorCombat", Private)!.Invoke(world, [hunterTile, Center]);
        Assert.Equal(1, world.CritterCount);
        Assert.True(world.TryGetCritter(wolf, out _) || world.TryGetCritter(therapsid, out _));
        Assert.True(world.GetCritter(0).Energy > 1);
        Assert.Empty(world.FrozenCritterRemains);
    }

    [Fact]
    public void FearMakesNoncombatantFleeWithoutChangingItsBiomeAndExpires()
    {
        var world = World(); var id = world.AddCritter(CritterSpecies.Deer, Center);
        Assert.True(world.CastMagicSpell(Center, WaveKind.Fear, 0));
        Assert.True(world.TryGetCritter(id, out var scared)); Assert.True(scared.IsAfraid);
        var positions = new HashSet<GridPosition>();
        for (var tick = 0; tick < 100; tick++)
        {
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(id, out scared)); positions.Add(scared.Position);
        }
        Assert.True(positions.Count > 2);
        Assert.Equal(Biome.Grassland, world.GetBiome(Center));
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, (long)SimulationWorld.FearDurationTicks);
        typeof(SimulationWorld).GetMethod("AdvanceMagicEffects", Private)!.Invoke(world, null);
        Assert.False(world.IsCritterAfraid(id));
    }

    [Fact]
    public void FearUnrecruitsWarApesAndPreventsImmediateRedrafting()
    {
        var world = World(); var enemy = new GridPosition(35, 10);
        Assert.True(world.TrySpawnTestApeVillage(Center)); Assert.True(world.TrySpawnTestApeVillage(enemy));
        WarTestSetup.Fund(world);
        Assert.True(world.TryStartApeWar(Center, enemy, true));
        var warrior = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .First(c => c.Species is CritterSpecies.ApeWarrior);
        Assert.True(world.TryGetApeWarSide(warrior.Id, out _));
        world.CastMagicSpell(warrior.Position, WaveKind.Fear, 0);
        Assert.False(world.TryGetApeWarSide(warrior.Id, out _));
        Assert.True(world.TryGetCritter(warrior.Id, out var civilian));
        Assert.Equal(CritterSpecies.Ape, civilian.Species);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == warrior.Id);
        Assert.False((bool)typeof(SimulationWorld).GetMethod("CanRecruitWarApe", Private)!.Invoke(world, [index])!);
        world.AdvanceApeWars();
        Assert.False(world.TryGetApeWarSide(warrior.Id, out _));
    }

    [Fact]
    public void FearReplacesRageAndPreventsCombat()
    {
        var world = World(); var attacker = world.AddCritter(CritterSpecies.Wolf, Center);
        var prey = world.AddCritter(CritterSpecies.Deer, new(11, 10));
        world.CastMagicSpell(Center, WaveKind.Rage, 0);
        world.CastMagicSpell(Center, WaveKind.Fear, 0);
        Assert.True(world.IsCritterAfraid(attacker)); Assert.False(world.IsCritterRaging(attacker));
        Assert.True(world.TryGetCritter(prey, out var before));
        typeof(SimulationWorld).GetMethod("ApplyCombatDamage", Private)!.Invoke(world, [0, 1]);
        Assert.True(world.TryGetCritter(prey, out var after)); Assert.Equal(before.Energy, after.Energy);
    }

    [Theory]
    [InlineData(0.1f, true)]
    [InlineData(0.6f, false)]
    public void DeathOnFreezingGroundLeavesFrozenRemainsInsteadOfALivingCritter(float temperature, bool frozen)
    {
        var world = World(); world.SetTemperature(Center, temperature);
        var id = world.AddCritter(CritterSpecies.Deer, Center);
        Assert.True(world.RemoveCritterAt(Center)); Assert.False(world.TryGetCritter(id, out _));
        Assert.Equal(0, world.CritterCount);
        if (!frozen) { Assert.Empty(world.FrozenCritterRemains); return; }
        var remains = Assert.Single(world.FrozenCritterRemains);
        Assert.Equal(id, remains.Id); Assert.True(remains.IsFrozen); Assert.True(remains.IsFrozenRemains);
        Assert.Equal(0, remains.Energy); Assert.False(remains.CanReproduce);
        world.SetTemperature(Center, 0.6f);
        for (var tick = 0; tick < SimulationWorld.TicksPerSecond; tick++) world.AdvanceOneTick();
        Assert.Empty(world.FrozenCritterRemains);
    }

    [Fact]
    public void UnderIceAquaticDeathsDoNotLeaveIceCubes()
    {
        var world = World(); world.SetTerrain(Center, Terrain.Ice); world.SetTemperature(Center, 0.1f);
        var water = (float[])typeof(SimulationWorld).GetField("_waterSurfaceElevations", Private)!.GetValue(world)!;
        water[Center.Y * world.Width + Center.X] = 0.2f;
        world.AddCritter(CritterSpecies.Fish, Center);
        Assert.True(world.RemoveCritterAt(Center));
        Assert.Empty(world.FrozenCritterRemains);
    }

    [Fact]
    public void RepeatedDeathsOnOneTileKeepOnlyOneFrozenBody()
    {
        var world = World(); world.SetTemperature(Center, 0.1f);
        for (var i = 0; i < 10; i++)
        { world.AddCritter(CritterSpecies.Deer, Center); world.RemoveCritterAt(Center); }
        Assert.Single(world.FrozenCritterRemains);
    }

    [Theory]
    [InlineData(CritterSpecies.Plankton)]
    [InlineData(CritterSpecies.Jellyfish)]
    [InlineData(CritterSpecies.Fish)]
    [InlineData(CritterSpecies.Squid)]
    [InlineData(CritterSpecies.Nautilus)]
    [InlineData(CritterSpecies.Trilobite)]
    [InlineData(CritterSpecies.ToothedWhale)]
    [InlineData(CritterSpecies.BaleenWhale)]
    [InlineData(CritterSpecies.SeaScorpion)]
    public void AquaticDeathsNeverLeaveFrozenRemainsWithOrWithoutAnIceSheet(CritterSpecies species)
    {
        foreach (var terrain in new[] { Terrain.Ocean, Terrain.Ice })
        {
            var world = World(); world.SetTerrain(Center, terrain); world.SetTemperature(Center, 0.1f);
            world.AddCritter(species, Center);
            Assert.True(world.RemoveCritterAt(Center));
            Assert.Empty(world.FrozenCritterRemains);
        }
    }
}
