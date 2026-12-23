namespace Newt.Simulation.Tests;

public sealed class AtmosphericEntityTests
{
    private static SimulationWorld Create()=>WorldGenerator.Generate(new(WorldPreset.PlanetoidLarge,42,
        MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,Temperature:TemperatureBand.Temperate));

    [Fact]
    public void CustodiansUseSparseOccupancyAndCanMoveWhileLifeStaysSterile()
    {
        var world=Create();var start=new GridPosition(20,20);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,start));
        Assert.False(world.TrySpawnCritter(CritterSpecies.Ape,new(21,20)));
        Assert.False(world.TrySpawnCritter(CritterSpecies.Custodian,start));
        Assert.True(world.TryGetCritterAt(start,out var drone));
        for(var i=0;i<1000;i++)world.AdvanceOneTick();
        var moved=world.GetCritter(0);
        Assert.NotEqual(start,moved.Position);Assert.True(world.IsOccupied(moved.Position));
        Assert.Equal(drone.Id,moved.Id);Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }

    [Fact]
    public void PlayerCustodiansIncludeRegularAndAncientVariantsAndGrowStorage()
    {
        var world=Create();
        for(var i=0;i<200;i++)Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,new(i%100,i/100)));
        var ancient=Enumerable.Range(0,world.CritterCount).Count(i=>world.GetCritter(i).IsAncientCustodian);
        Assert.InRange(ancient,30,70);
        Assert.True(world.RemoveCritterAt(new(0,0)));
        Assert.True(world.TryGetCritterAt(new(99,1),out _));
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }

    [Fact]
    public void FloatingBuildingsHaveShieldEffectsAndLinkedTeleportersWork()
    {
        var world=Create();
        Assert.True(world.TryPlaceTerraformBuilding(new(20,20),TerraformBuildingKind.FieldDampener));
        Assert.Equal(MagneticShielding.Weak,world.Shielding);
        Assert.True(world.TryPlaceTerraformBuilding(new(22,20),TerraformBuildingKind.FieldDampener));
        Assert.True(world.TryPlaceTerraformBuilding(new(21,20),TerraformBuildingKind.FieldGenerator));
        Assert.Equal(MagneticShielding.Strong,world.Shielding);
        Assert.Equal(2,world.TerraformBuildings.Count);
        Assert.False(world.TryPlaceTerraformBuilding(new(22,20),TerraformBuildingKind.GeothermalHeater));
        Assert.True(world.TryPlaceTeleporter(new(30,30)));
        Assert.True(world.TryPlaceTeleporter(new(100,30)));
        var arrival=world.FindTeleporterArrival(new(30,30));
        Assert.NotNull(arrival);Assert.InRange(arrival.Value.X,99,101);
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)]
    public void WeaponsDamageEntitiesWithoutCreatingTerrainOrFallout(int weapon)
    {
        var world=Create();var center=new GridPosition(20,20);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,center));
        Assert.True(world.TryPlaceTeleporter(new(21,20)));
        Assert.True(world.TryPlaceTerraformBuilding(new(20,21),TerraformBuildingKind.FieldDampener));
        switch(weapon)
        {
            case 0:Impacts.CreateRifleImpact(world,center);break;
            case 1:Impacts.CreateMissileImpact(world,center);break;
            case 2:Impacts.CreateMeteorImpact(world,center,0.5f);break;
            case 3:Impacts.CreateNuclearImpact(world,center,10);break;
            case 4:Volcanism.MeltWithLaser(world,center,2);break;
        }
        for(var tick=0;tick<100;tick++)world.AdvanceOneTick();
        Assert.Equal(0,world.CritterCount);
        Assert.Equal(Terrain.Atmosphere,world.GetTerrain(center));
        Assert.Equal(SurfaceCover.None,world.GetSurfaceCover(center));
        Assert.Equal(0,world.GetNuclearContamination(center));
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }

    [Theory]
    [InlineData(WaveKind.RaiseUndead)] [InlineData(WaveKind.Banish)] [InlineData(WaveKind.Rage)] [InlineData(WaveKind.Fear)]
    [InlineData(WaveKind.Resurrect)] [InlineData(WaveKind.FlashFreeze)] [InlineData(WaveKind.Cure)]
    [InlineData(WaveKind.VanquishUndead)] [InlineData(WaveKind.MassTeleport)]
    public void MagicCanReachAtmosphericEntitiesWithoutGround(WaveKind spell)
    {
        var world=Create();var center=new GridPosition(20,20);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,center));
        var banished=false;world.MagicBanishHandler=id=>banished=true;
        Assert.True(spell==WaveKind.MassTeleport?world.CreateMassTeleport(center,0.2f):world.CastMagicSpell(center,spell,0.2f));
        if(spell==WaveKind.Banish)Assert.True(banished);
        if(spell==WaveKind.FlashFreeze)Assert.True(world.GetCritter(0).IsFrozen);
        if(spell==WaveKind.Rage)Assert.True(world.GetCritter(0).IsRaging);
        if(spell==WaveKind.MassTeleport)Assert.NotEqual(center,world.GetCritter(0).Position);
        for(var tick=0;tick<200;tick++)world.AdvanceOneTick();
        Assert.Equal(0,world.StoredSurfaceTileCount);Assert.Equal(SurfaceCover.None,world.GetSurfaceCover(center));
    }

    [Fact]
    public void FrozenCustodianStaysStillAndDiesWhenItThaws()
    {
        var world=Create();world.NaturalEventsEnabled=false;
        var tile=new GridPosition(20,20);world.TrySpawnCritter(CritterSpecies.Custodian,tile);
        world.CastMagicSpell(tile,WaveKind.FlashFreeze,0);
        for(var tick=0;tick<SimulationWorld.FreezeDurationTicks;tick++)world.AdvanceOneTick();
        Assert.Equal(tile,world.GetCritter(0).Position);
        for(var tick=0;tick<30*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.Equal(0,world.CritterCount);
    }

    [Fact]
    public void RagingCustodianCanFightAndMoveAcrossEmptyAtmosphere()
    {
        var world=Create();world.NaturalEventsEnabled=false;
        var tile=new GridPosition(20,20);world.TrySpawnCritter(CritterSpecies.Custodian,tile);
        world.TrySpawnCritter(CritterSpecies.Custodian,new(23,23));
        world.CastMagicSpell(tile,WaveKind.Rage,0.4f);
        for(var tick=0;tick<300;tick++)world.AdvanceOneTick();
        Assert.True(world.CritterCount<2 || Enumerable.Range(0,world.CritterCount).Any(i=>world.GetCritter(i).Energy<world.GetCritter(i).MaximumEnergy));
    }

    [Fact]
    public void CustodiansCanBeBanishedBetweenGiantsAndPickedUpWithoutChangingLife()
    {
        var source=Create();var destination=Create();
        source.TrySpawnCritter(CritterSpecies.Custodian,new(20,20));var id=source.GetCritter(0).Id;
        Assert.True(source.TryBanishCritterTo(destination,id));
        Assert.Equal(0,source.CritterCount);Assert.Equal(1,destination.CritterCount);
        var arrived=destination.GetCritter(0);
        Assert.True(destination.TryPickUpCritter(arrived.Position,out var held));
        Assert.True(destination.TryPlaceHeldCritter(held,new(20,20)));
        Assert.Equal(LifeLevel.Sterile,destination.LifeLevel);
    }

    [Fact]
    public void AtmosphereAndStonePalettesAreIndependentAndPreservedByEdits()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.Micro,42,StoneColor:StonePalette.RustRed,AtmosphereColor:StonePalette.BlueGreen));
        Assert.Equal(StonePalette.RustRed,world.StoneColor);Assert.Equal(StonePalette.BlueGreen,world.AtmosphereColor);
        world.SetStoneColor(StonePalette.Cream);Assert.Equal(StonePalette.BlueGreen,world.AtmosphereColor);
        world.ApplyEnvironmentSettings(new(WorldPreset.Micro,42,StoneColor:StonePalette.Slate,AtmosphereColor:StonePalette.LavenderGray));
        Assert.Equal(StonePalette.LavenderGray,world.AtmosphereColor);
    }
}

