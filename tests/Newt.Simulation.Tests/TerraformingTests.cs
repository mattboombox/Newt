namespace Newt.Simulation.Tests;

public sealed class TerraformingTests
{
    [Theory]
    [InlineData(TerraformBuildingKind.GeothermalHeater,0.06f)]
    [InlineData(TerraformBuildingKind.HeatExtractor,-0.06f)]
    public void LocalTemperatureAuraFallsOffAndDisappearsOnRemoval(TerraformBuildingKind kind,float heat)
    {
        var world=World();world.UniformClimateTemperature=0.5f;
        Assert.True(world.TryPlaceTerraformBuilding(new(10,10),kind));
        Assert.Equal(heat,world.GetTerraformLocalTemperatureOffset(new(10,10)),4);
        Assert.Equal(heat*0.75f,world.GetTerraformLocalTemperatureOffset(new(11,10)),4);
        Assert.Equal(0,world.GetTerraformLocalTemperatureOffset(new(14,10)));
        Assert.Equal(heat,world.GetTemperature(new(10,10))-world.GetTemperature(new(20,10)),4);
        ClimateSystem.RebuildTemperature(world);
        Assert.Equal(heat,world.GetTemperature(new(10,10))-world.GetTemperature(new(20,10)),4);
        world.RemoveTerraformBuilding(new(10,10));
        Assert.Equal(0,world.GetTerraformLocalTemperatureOffset(new(10,10)));
        Assert.Equal(world.GetTemperature(new(20,10)),world.GetTemperature(new(10,10)));
    }
    [Fact]
    public void LocalHeatCrossesPlanetoidFaceSeams()
    {
        var world=new SimulationWorld(96,64,Terrain.Plains,42){Body=WorldBody.Planetoid,UniformClimateTemperature=0.5f,SeasonsEnabled=false};
        var source=new GridPosition(31,16);
        var neighbor=world.OffsetTile(source,new(1,0));
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.GeothermalHeater));
        Assert.Equal(0.045f,world.GetTerraformLocalTemperatureOffset(neighbor),4);
    }
    private static SimulationWorld World(AtmosphereKind atmosphere=AtmosphereKind.Normal)
    {
        var world=new SimulationWorld(40,32,Terrain.Plains,42){SeasonsEnabled=false,Shielding=MagneticShielding.Weak,Atmosphere=atmosphere};
        NaturalEvents.SetEnabled(world,false);
        for(var y=0;y<32;y++)for(var x=0;x<40;x++)
        {world.SetElevation(new(x,y),0.1f);world.SetTemperature(new(x,y),0.6f);world.SetMoisture(new(x,y),0.5f);}
        return world;
    }
    [Fact]
    public void ThreeExtractorsLowerThreeLevelsAndHeaterReplacesExactlyOne()
    {
        var world=World();
        foreach(var x in new[]{5,7,9})Assert.True(world.TryPlaceTerraformBuilding(new(x,5),TerraformBuildingKind.HeatExtractor));
        Assert.Equal(TemperatureBand.Subzero,world.ConfiguredTemperature);
        Assert.False(world.TryPlaceTerraformBuilding(new(11,5),TerraformBuildingKind.HeatExtractor));
        Assert.True(world.TryPlaceTerraformBuilding(new(11,5),TerraformBuildingKind.GeothermalHeater));
        Assert.Equal(TemperatureBand.Cold,world.ConfiguredTemperature);
        Assert.Equal(3,world.TerraformBuildings.Count);
        Assert.Equal(2,world.TerraformBuildings.Values.Count(k=>k is TerraformBuildingKind.HeatExtractor));
        Assert.Equal(TerraformBuildingKind.GeothermalHeater,world.GetTerraformBuilding(new(11,5)));
        foreach(var tile in world.TerraformBuildings.Keys.ToArray())world.RemoveTerraformBuilding(tile);
        Assert.Equal(TemperatureBand.Temperate,world.ConfiguredTemperature);
    }
    [Fact]
    public void OpposingFieldBuildingRemainsAndBoundsDoNotDeleteAnything()
    {
        var world=World();var tile=new GridPosition(5,5);
        Assert.True(world.TryPlaceTerraformBuilding(tile,TerraformBuildingKind.FieldGenerator));
        Assert.Equal(MagneticShielding.Strong,world.Shielding);
        Assert.False(world.TryPlaceTerraformBuilding(new(7,5),TerraformBuildingKind.FieldGenerator));
        Assert.True(world.TryPlaceTerraformBuilding(tile,TerraformBuildingKind.FieldDampener));
        Assert.Equal(MagneticShielding.None,world.Shielding);
        Assert.Equal(TerraformBuildingKind.FieldDampener,world.GetTerraformBuilding(tile));
        Assert.False(world.TryPlaceTerraformBuilding(new(7,5),TerraformBuildingKind.FieldDampener));
        Assert.Single(world.TerraformBuildings);
        world.RemoveTerraformBuilding(tile);Assert.Equal(MagneticShielding.Weak,world.Shielding);
    }
    [Fact]
    public void AtmosphereUsesNoneTraceThinNormalThickOrderAndReturnsOnRemoval()
    {
        var world=World(AtmosphereKind.Trace);
        Assert.True(world.TryPlaceTerraformBuilding(new(5,5),TerraformBuildingKind.AtmosphereGenerator));Assert.Equal(AtmosphereKind.Thin,world.Atmosphere);
        Assert.True(world.HasOceans);Assert.True(world.NaturalSpringsEnabled);
        Assert.True(Place(TerraformBuildingKind.AtmosphereGenerator));Assert.Equal(AtmosphereKind.Normal,world.Atmosphere);
        Assert.True(Place(TerraformBuildingKind.AtmosphereGenerator));Assert.Equal(AtmosphereKind.Thick,world.Atmosphere);
        Assert.False(world.TryPlaceTerraformBuilding(new(9,5),TerraformBuildingKind.AtmosphereGenerator));
        Assert.True(Place(TerraformBuildingKind.AtmosphericScrubber));Assert.Equal(AtmosphereKind.Thin,world.Atmosphere);
        Assert.True(world.HasOceans);Assert.True(world.NaturalSpringsEnabled);
        Assert.Equal(3,world.TerraformBuildings.Count);
        foreach(var tile in world.TerraformBuildings.Keys.ToArray())world.RemoveTerraformBuilding(tile);
        Assert.Equal(AtmosphereKind.Trace,world.Atmosphere);
        bool Place(TerraformBuildingKind kind)
        {
            // Atmosphere changes can flood the original fixture's flat sites.
            for(var y=1;y<world.Height-1;y++)for(var x=1;x<world.Width-1;x++)
                if(world.TryPlaceTerraformBuilding(new(x,y),kind))return true;
            return false;
        }
    }
    [Fact]
    public void UniformClimateStaysUniformAndTraversesAllTemperatureLevels()
    {
        var world=World();world.UniformClimateTemperature=0.5f;
        foreach(var x in new[]{5,7,9})Assert.True(world.TryPlaceTerraformBuilding(new(x,5),TerraformBuildingKind.HeatExtractor));
        Assert.Equal(TemperatureBand.Subzero,world.ConfiguredTemperature);
        Assert.Equal(0.5f,world.UniformClimateTemperature);
        Assert.Equal(0.02f,world.UniformClimateTemperature!.Value+world.GlobalTemperatureOffset,3);
    }
    [Fact]
    public void PlayerOnlyBuildingsWorkWithoutLifeAndCannotOverlapOrExceedLimits()
    {
        var world=World();LifeSystem.SetEnabled(world,false);
        Assert.True(world.TryPlaceTerraformBuilding(new(5,5),TerraformBuildingKind.GeothermalHeater));
        Assert.False(world.TryPlaceTerraformBuilding(new(5,5),TerraformBuildingKind.FieldGenerator));
        Assert.True(world.TryPlaceTerraformBuilding(new(7,5),TerraformBuildingKind.GeothermalHeater));
        Assert.Equal(TemperatureBand.Scorching,world.ConfiguredTemperature);
        Assert.True(world.TryPlaceTerraformBuilding(new(9,5),TerraformBuildingKind.GeothermalHeater));
        Assert.Equal(TemperatureBand.Infernal,world.ConfiguredTemperature);
        Assert.False(world.TryPlaceTerraformBuilding(new(11,5),TerraformBuildingKind.GeothermalHeater));
        Assert.Equal(0,world.CritterCount);
        world.SetTerrain(new(9,5),Terrain.Mountain);
        Assert.False(world.TryPlaceTerraformBuilding(new(9,5),TerraformBuildingKind.FieldGenerator));
    }
    [Fact]
    public void ImpactDestroysTerraformerAndRemovesItsEffect()
    {
        var world=World();var tile=new GridPosition(5,5);
        Assert.True(world.TryPlaceTerraformBuilding(tile,TerraformBuildingKind.FieldGenerator));
        Impacts.CreateRifleImpact(world,tile);
        Assert.Null(world.GetTerraformBuilding(tile));Assert.Equal(MagneticShielding.Weak,world.Shielding);
    }
    [Fact]
    public void ExternalTemperatureChangesShiftTheBaseUnderExistingBuildings()
    {
        var world=World();world.TryPlaceTerraformBuilding(new(5,5),TerraformBuildingKind.HeatExtractor);
        ClimateSystem.AdjustGlobalTemperature(world,0.25f);
        Assert.Equal(TemperatureBand.Temperate,world.ConfiguredTemperature);
        world.RemoveTerraformBuilding(new(5,5));
        Assert.Equal(TemperatureBand.Hot,world.ConfiguredTemperature);
    }
    [Theory]
    [InlineData(TerraformBuildingKind.GeothermalHeater,TemperatureBand.Infernal)]
    [InlineData(TerraformBuildingKind.HeatExtractor,TemperatureBand.Subzero)]
    public void StoneColorEditWithClampedTemperatureBuildingDoesNotRequestZeroAdjustment(
        TerraformBuildingKind kind,TemperatureBand temperature)
    {
        var world=World();var building=new GridPosition(5,5);
        Assert.True(world.TryPlaceTerraformBuilding(building,kind));
        world.BeginMapTypeTransition(new WorldGenerationOptions(new WorldPreset("Test",40,32),42,
            Shape:WorldMapShape.Board,Temperature:temperature,StoneColor:StonePalette.Cream));
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Equal(StonePalette.Cream,world.StoneColor);
        Assert.Equal(kind,world.GetTerraformBuilding(building));
        Assert.Equal(temperature,world.ConfiguredTemperature);
        Assert.Equal(kind is TerraformBuildingKind.GeothermalHeater?0.06f:-0.06f,
            world.GetTerraformLocalTemperatureOffset(building),4);
    }

    [Fact]
    public void InPlaceTerrainEditRebasesExistingTerraformingEffects()
    {
        var world=World();world.TryPlaceTerraformBuilding(new(5,5),TerraformBuildingKind.HeatExtractor);
        world.BeginMapTypeTransition(new WorldGenerationOptions(new WorldPreset("Test",40,32),43,Shape:WorldMapShape.Board,Temperature:TemperatureBand.Hot));
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Single(world.TerraformBuildings);Assert.Equal(TemperatureBand.Temperate,world.ConfiguredTemperature);
    }
}
