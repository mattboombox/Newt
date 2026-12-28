using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    private static void Lifecycle(SimulationWorld world)=>typeof(SimulationWorld)
        .GetMethod("AdvanceCritterLifecycles",Private)!.Invoke(world,null);
    private static void FillEnergy(SimulationWorld world)
    {
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        for(var i=0;i<world.CritterCount;i++)energy[i]=CritterNutritions.Get(world.GetCritter(i).Species).MaximumEnergy;
    }
    [Fact]
    public void CommandStartsWithBreedingOffAndBlocksTerrainFedApesAndDogs()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(8,9));
        Assert.True(world.TrySpawnCritter(CritterSpecies.Dog,new(9,9)));
        Assert.True(world.TryGetCritterAt(new(9,9),out var dog));Assert.Equal(Home,world.GetApeHomeVillage(dog.Id));
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.False(world.SettlementAutoReproduction);
        FillEnergy(world);
        for(var i=0;i<30;i++)Lifecycle(world);
        Assert.Equal(2,world.CritterCount);
        world.SetSettlementAutoReproduction(true);Lifecycle(world);
        Assert.True(world.CritterCount>2);
        world.EndSettlementCommand();Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.False(world.SettlementAutoReproduction);
    }
    [Fact]
    public void IndividualBreedingRequiresOneExplicitRequestAndUsesNormalEnergy()
    {
        var world=Create();var deer=world.AddCritter(CritterSpecies.Deer,new(20,20));
        Assert.True(world.TryBeginCritterCommand(deer));FillEnergy(world);
        Lifecycle(world);Assert.Equal(1,world.CritterCount);
        Assert.True(world.TryCommandReproduction(out var reason),reason);
        Lifecycle(world);Assert.Equal(2,world.CritterCount);
        Assert.True(world.TryGetCritter(deer,out var parent));
        Assert.True(parent.Energy<parent.MaximumEnergy);
        FillEnergy(world);
        // Isolate the parent, so its child's ordinary automatic birth cannot affect the assertion.
        foreach(var child in Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Where(c=>c.Id!=deer).ToArray())world.RemoveCritterAt(child.Position);
        Lifecycle(world);Assert.Equal(1,world.CritterCount);
    }
    [Fact]
    public void IndividualControlUsesStableIdentityAndEndsWhenCritterDies()
    {
        var world=Create();var first=world.AddCritter(CritterSpecies.Deer,new(20,20));
        var second=world.AddCritter(CritterSpecies.Deer,new(22,20));
        Assert.True(world.TryBeginCritterCommand(second));world.RemoveCritterAt(new(20,20));
        Assert.Equal(second,world.CommandedCritter);Assert.True(world.CanCommandSettlementUnit(second));
        Assert.Equal(1,world.OrderSettlementUnits([second],new(23,20)));
        Assert.True(world.TryGetCritter(second,out var before));
        for(var tick=0;tick<world.GetCritterMovementIntervalTicks(0)+1;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(second,out var after));Assert.NotEqual(before.Position,after.Position);
        world.RemoveCritterAt(after.Position);Assert.Null(world.CommandedCritter);
    }
    [Theory]
    [InlineData(CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.MegaSpider)]
    public void CommandedBuildersUseTheirOwnHomeAndEnergy(CritterSpecies species)
    {
        var world=Create();var id=world.AddCritter(species,new(20,20));
        Assert.True(world.TryBeginCritterCommand(id));FillEnergy(world);
        Assert.True(world.TryBuildCommandCritterHome(out var reason),reason);
        Assert.True(species is CritterSpecies.Wolf?world.WolfDenCount==1:world.MegaSpiderWebCount==1);
        Assert.True(world.TryGetCritter(id,out var critter));Assert.True(critter.Energy<critter.MaximumEnergy);
        Assert.False(world.TryBuildCommandCritterHome(out _));
    }
    [Theory]
    [InlineData(WaveKind.RaiseUndead)]
    [InlineData(WaveKind.Banish)]
    [InlineData(WaveKind.Rage)]
    [InlineData(WaveKind.Resurrect)]
    [InlineData(WaveKind.FlashFreeze)]
    [InlineData(WaveKind.Cure)]
    [InlineData(WaveKind.VanquishUndead)]
    [InlineData(WaveKind.Fear)]
    public void OnlyCommandedLichCanCastMagic(WaveKind spell)
    {
        var world=Create();var deer=world.AddCritter(CritterSpecies.Deer,new(20,20));
        Assert.True(world.TryBeginCritterCommand(deer));Assert.False(world.TryCommandLichSpell(spell,new(30,20)));
        var lich=world.AddCritter(CritterSpecies.Lich,new(30,20));
        Assert.True(world.TryBeginCritterCommand(lich));Assert.True(world.TryCommandLichSpell(spell,new(40,20)));
        Assert.False(world.TryCommandLichSpell(WaveKind.Nuke,new(40,20)));
    }
    [Fact]
    public void CommandedLichRetainsConversionAndItsSpellAffectsTheTarget()
    {
        var world=Create();var lich=world.AddCritter(CritterSpecies.Lich,new(20,20));
        var ape=world.AddCritter(CritterSpecies.Ape,new(21,20));
        Assert.True(world.TryBeginCritterCommand(lich));
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        var victim=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==ape);
        energy[victim]=1;
        for(var hit=0;hit<20 && world.TryGetCritter(ape,out var living) && living.Species is CritterSpecies.Ape;hit++)
            typeof(SimulationWorld).GetMethod("SettlementCommandCombat",Private)!.Invoke(world,[0,victim]);
        Assert.True(world.TryGetCritter(ape,out var undead));Assert.Equal(CritterSpecies.UndeadApe,undead.Species);
        Assert.True(world.TryCommandLichSpell(WaveKind.FlashFreeze,undead.Position));Assert.True(world.IsCritterFrozen(ape));
    }
    [Fact]
    public void IndividualCustodianMovesOnGasGiantWithoutAllocatingSurfaceTiles()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.PlanetoidLarge,42,MapType:WorldMapType.GasGiant,
            Shape:WorldMapShape.Planetoid,Temperature:TemperatureBand.Temperate));
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,new(20,20)));
        var custodian=world.GetCritter(0).Id;Assert.True(world.TryBeginCritterCommand(custodian));
        Assert.Equal(1,world.OrderSettlementUnits([custodian],new(22,20)));
        for(var tick=0;tick<200;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(custodian,out var moved));Assert.Equal(new(22,20),moved.Position);
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }
}
