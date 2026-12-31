namespace Newt.Simulation.Tests;

public sealed class GlacierTests
{
    [Fact]
    public void LocalWarmingSchedulesGlacierThawWithoutAGlobalClimateEdit()
    {
        var world=World();NaturalEvents.SetEnabled(world,false);
        world.SetElevation(Center,.8f);world.SetTemperature(Center,.05f);world.SetMoisture(Center,.8f);
        Glaciers.Seed(world);Assert.Equal(Terrain.Glacier,world.GetTerrain(Center));
        world.SetTemperature(Center,.5f);
        Assert.False(Glaciers.CanPersist(world,Center));Assert.True(world.IsGlacierMelting(Center));
        Assert.Equal(Terrain.Glacier,world.GetTerrain(Center));
        for(var tick=0;tick<(SimulationWorld.GlacierMeltMaximumSeconds+2)*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.NotEqual(Terrain.Glacier,world.GetTerrain(Center));
    }

    [Fact]
    public void RefreezingBeforeTheMeltDeadlineSavesAGlacier()
    {
        var world=World();world.SetElevation(Center,.8f);world.SetTemperature(Center,.05f);world.SetMoisture(Center,.8f);
        Glaciers.Seed(world);world.SetTemperature(Center,.5f);Assert.True(world.IsGlacierMelting(Center));
        world.SetTemperature(Center,.05f);Assert.False(world.IsGlacierMelting(Center));
        Assert.Equal(Terrain.Glacier,world.GetTerrain(Center));
    }
    private static readonly GridPosition Center=new(12,1);
    private static SimulationWorld World(AtmosphereKind atmosphere=AtmosphereKind.Normal)
    {
        var world=new SimulationWorld(32,24,Terrain.Plains,42){Atmosphere=atmosphere,HasOceans=false,SeasonsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {var tile=new GridPosition(x,y);world.SetTemperature(tile,0.6f);world.SetMoisture(tile,0);}
        return world;
    }

    [Theory]
    [InlineData(0.5f,Terrain.Ocean)]
    [InlineData(0.17f,Terrain.Ocean)]
    [InlineData(0.159f,Terrain.Ice)]
    [InlineData(0.1f,Terrain.Ice)]
    public void ConnectedOceanCoversGlacierWithoutRemovingGroundIce(float temperature,Terrain surface)
    {
        var world=new SimulationWorld(5,3,Terrain.Glacier,42)
            {HasOceans=true,Atmosphere=AtmosphereKind.Normal,SeasonsEnabled=false};
        var tile=new GridPosition(2,1);
        for(var y=0;y<3;y++)for(var x=0;x<5;x++)
        {world.SetElevation(new(x,y),-0.1f);world.SetTemperature(new(x,y),temperature);}
        TerrainClassifier.RebuildLandformsFromCurrentTemperature(world);
        Assert.Equal(Terrain.Glacier,world.GetTerrain(tile));
        Assert.Equal(surface,world.GetSurfaceTerrain(tile));
        Assert.Equal(0f,world.GetWaterSurfaceElevation(tile));
        Assert.Equal(0.1f,world.GetWaterDepth(tile));
        Assert.Equal(0f,Newt.Game.ThreeDGeometry.WaterElevation(world.GetSurfaceTerrain(tile),
            world.GetSurfaceWater(tile),world.HasOceans,world.SeaLevel,world.GetWaterSurfaceElevation(tile)));
        Assert.Equal(surface is Terrain.Ice,Newt.Game.ThreeDGeometry.IsIce(world.GetSurfaceTerrain(tile),
            world.GetSurfaceWater(tile),world.GetBiome(tile)));
        world.SetAtmosphere(AtmosphereKind.Trace);
        Assert.Equal(Terrain.Glacier,world.GetSurfaceTerrain(tile));
        Assert.Null(world.GetWaterSurfaceElevation(tile));
    }

    [Fact]
    public void OceanDoesNotFloodAnIsolatedGlacierBasin()
    {
        var world=new SimulationWorld(7,5,Terrain.Glacier,42)
            {HasOceans=true,SeasonsEnabled=false,UniformClimateTemperature=0.5f};
        for(var y=0;y<5;y++)for(var x=0;x<7;x++)world.SetElevation(new(x,y),0.5f);
        world.SetElevation(world.OceanSeed,-0.1f);
        var isolated=new GridPosition(0,0);world.SetElevation(isolated,-0.1f);
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(Terrain.Glacier,world.GetSurfaceTerrain(isolated));
        Assert.Null(world.GetWaterSurfaceElevation(isolated));
        Assert.Equal(Terrain.Ocean,world.GetSurfaceTerrain(world.OceanSeed));
        Geology.ChangeSeaLevel(world,0.6f);
        Assert.Equal(Terrain.DeepOcean,world.GetSurfaceTerrain(isolated));
        Geology.ChangeSeaLevel(world,-0.6f);
        Assert.Equal(Terrain.Glacier,world.GetSurfaceTerrain(isolated));
    }

    [Theory]
    [InlineData(AtmosphereKind.Normal,0.1f,0.5f,true)]
    [InlineData(AtmosphereKind.Thin,0.1f,0.5f,true)]
    [InlineData(AtmosphereKind.Normal,0.2f,0.5f,false)]
    [InlineData(AtmosphereKind.Normal,0.1f,0.1f,false)]
    [InlineData(AtmosphereKind.Thin,0.1f,0.1f,false)]
    public void LandGlaciersRequireColdSummerAndMoisture(AtmosphereKind atmosphere,float temperature,float moisture,bool glacier)
    {
        var world=World(atmosphere);world.SetTemperature(Center,temperature);world.SetMoisture(Center,moisture);
        world.SetElevation(Center,0.8f);world.SetTerrain(Center,Terrain.Mountain);
        Glaciers.Seed(world);
        Assert.Equal(glacier,world.GetTerrain(Center)==Terrain.Glacier);
    }

    [Fact]
    public void WinterFreezingAloneDoesNotMakeAPermanentGlacier()
    {
        var world=World();world.SeasonsEnabled=true;world.SeasonTick=SeasonSystem.TicksPerYear*3L/4;
        world.SetTemperature(Center,0.13f);world.SetMoisture(Center,0.6f);
        Assert.True(SeasonSystem.GetTemperatureChange(world,Center)<0);
        Assert.True(Glaciers.EstimatedSummerTemperature(world,Center)>ClimateSystem.FreezingThreshold);
        Glaciers.Seed(world);Assert.NotEqual(Terrain.Glacier,world.GetTerrain(Center));
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    public void AirlessGlaciersAlsoRequireFreezingSummers(AtmosphereKind atmosphere)
    {
        var world=World(atmosphere);world.SeasonsEnabled=true;
        world.SeasonTick=SeasonSystem.TicksPerYear*3L/4;
        world.SetElevation(Center,-0.1f);world.SetTemperature(Center,0.13f);
        Assert.True(Glaciers.EstimatedSummerTemperature(world,Center)>ClimateSystem.FreezingThreshold);
        Assert.False(Glaciers.CanPersist(world,Center));
        Glaciers.Seed(world);Assert.NotEqual(Terrain.Glacier,world.GetTerrain(Center));
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    public void GlacierFootprintStaysFixedAcrossAllSeasons(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:shape,SeasonsEnabled:true));
        HashSet<GridPosition> Ice()=>Enumerable.Range(0,world.Height)
            .SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)))
            .Where(t=>world.GetTerrain(t) is Terrain.Glacier).ToHashSet();
        var original=Ice();Assert.NotEmpty(original);
        for(var month=0;month<24;month++)
        {
            world.SeasonTick=SeasonSystem.TicksPerYear*(long)month/12;
            TerrainClassifier.RebuildAll(world);
            Assert.True(original.SetEquals(Ice()));
            Assert.Equal(0,world.MeltingGlacierCount);
            Assert.All(original,t=>Assert.True(world.GetTemperature(t)<ClimateSystem.FreezingThreshold));
        }
    }

    [Theory]
    [InlineData(Terrain.Ocean,SurfaceWaterKind.None)]
    [InlineData(Terrain.Ice,SurfaceWaterKind.None)]
    [InlineData(Terrain.Plains,SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.Plains,SurfaceWaterKind.River)]
    public void WaterAndSeasonalIceAreNeverConverted(Terrain terrain,SurfaceWaterKind water)
    {
        var world=World();world.SetTerrain(Center,terrain);world.SetSurfaceWater(Center,water);
        world.SetTemperature(Center,0.05f);world.SetMoisture(Center,0.8f);
        Glaciers.Seed(world);Assert.Equal(terrain,world.GetTerrain(Center));Assert.Equal(water,world.GetSurfaceWater(Center));
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    public void TemperateWorldsGeneratePermanentWetColdLandGlaciers(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,Shape:shape));
        var glaciers=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)))
            .Where(tile=>world.GetTerrain(tile)==Terrain.Glacier).ToHashSet();
        Assert.NotEmpty(glaciers);
        Assert.All(glaciers,tile=>
        {
            Assert.True(Glaciers.EstimatedSummerTemperature(world,tile)<ClimateSystem.FreezingThreshold);
            Assert.True(world.GetMoisture(tile)>=ClimateSystem.DryThreshold);
            Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(tile));
        });
        world.GlobalTemperatureOffset=0.7f;TerrainClassifier.RebuildAll(world);
        Assert.All(glaciers,tile=>Assert.Equal(Terrain.Glacier,world.GetTerrain(tile)));
    }
}
