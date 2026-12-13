namespace Newt.Simulation.Tests;

public sealed class AtmosphereTerrainTests
{
    private static WorldGenerationOptions Options(AtmosphereKind atmosphere)=>new(new WorldPreset("Test",96,64),42,
        Shape:WorldMapShape.Board,Atmosphere:atmosphere,SeasonsEnabled:false,Temperature:TemperatureBand.Freezing);
    [Fact]
    public void AtmosphereChangesPruneAndRestoreNaturalRiverBudgets()
    {
        var world=WorldGenerator.Generate(Options(AtmosphereKind.Normal) with{Temperature=TemperatureBand.Temperate});
        var normalBudget=WorldGenerator.GetNaturalSpringTargetCount(world.Width,world.Height);
        int Sources()=>world.SpringSources.Count(s=>s.Origin is SpringOrigin.Natural);
        Assert.InRange(Sources(),1,normalBudget);
        world.SetAtmosphere(AtmosphereKind.Thin);
        Assert.Equal(normalBudget/3,Sources());
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.Equal(normalBudget,Sources());
        world.SetAtmosphere(AtmosphereKind.Trace);
        Assert.Empty(world.SpringSources);
        Assert.All(Tiles(world),tile=>Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(tile)));
        world.SetAtmosphere(AtmosphereKind.Thin);
        Assert.Equal(normalBudget/3,Sources());
    }
    [Fact]
    public void UnsupportedGlaciersMeltGraduallyAndCanBeSavedByReversingAtmosphere()
    {
        var world=GlacierWorld(AtmosphereKind.None);
        NaturalEvents.SetEnabled(world,false);
        var ice=Tiles(world).Where(t=>world.GetTerrain(t) is Terrain.Glacier).ToArray();Assert.NotEmpty(ice);
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.True(world.MeltingGlacierCount>0);
        Assert.All(ice,t=>Assert.Equal(Terrain.Glacier,world.GetTerrain(t)));
        for(var tick=0;tick<(SimulationWorld.GlacierMeltMinimumSeconds-1)*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.All(ice,t=>Assert.Equal(Terrain.Glacier,world.GetTerrain(t)));
        for(var tick=0;tick<4*SimulationWorld.GlacierMeltMaximumSeconds*SimulationWorld.TicksPerSecond && world.MeltingGlacierCount>0;tick++)world.AdvanceOneTick();
        Assert.Equal(0,world.MeltingGlacierCount);
        Assert.Contains(ice,t=>world.GetTerrain(t) is not Terrain.Glacier);
        Assert.All(ice.Where(t=>world.GetTerrain(t) is Terrain.Glacier),t=>Assert.True(Glaciers.CanPersist(world,t)));

        var saved=GlacierWorld(AtmosphereKind.Trace);
        var oldIce=Tiles(saved).Where(t=>saved.GetTerrain(t) is Terrain.Glacier).ToArray();
        saved.SetAtmosphere(AtmosphereKind.Normal);Assert.True(saved.MeltingGlacierCount>0);
        saved.SetAtmosphere(AtmosphereKind.Trace);
        Assert.All(oldIce,t=>Assert.False(saved.IsGlacierMelting(t)));
        Assert.All(oldIce,t=>Assert.Equal(Terrain.Glacier,saved.GetTerrain(t)));
    }
    [Fact]
    public void AtmosphereEditTransitionRetainsOldGlaciersUntilTheyMelt()
    {
        var world=WorldGenerator.Generate(Options(AtmosphereKind.Trace));
        var ice=Tiles(world).Where(t=>world.GetTerrain(t) is Terrain.Glacier).ToArray();
        world.BeginMapTypeTransition(Options(AtmosphereKind.Normal));
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Equal(AtmosphereKind.Normal,world.Atmosphere);
        Assert.True(world.MeltingGlacierCount>0);
        Assert.All(ice,t=>Assert.Equal(Terrain.Glacier,world.GetTerrain(t)));
    }
    private static IEnumerable<GridPosition> Tiles(SimulationWorld world)=>Enumerable.Range(0,world.Height)
        .SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)));
    private static SimulationWorld GlacierWorld(AtmosphereKind atmosphere)
    {
        // Isolate melt timing from generated volcanoes and changing watersheds.
        var world=new SimulationWorld(1,1,Terrain.Glacier,42)
            {Atmosphere=atmosphere,SeasonsEnabled=false,HasOceans=false,UniformClimateTemperature=0.1f};
        world.SetElevation(new(0,0),-0.1f);world.SetTemperature(new(0,0),0.1f);world.SetBiome(new(0,0),Biome.Arctic);
        return world;
    }
}
