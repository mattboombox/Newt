namespace Newt.Simulation.Tests;

public sealed class ClimateTransitionTests
{
    private static IEnumerable<GridPosition> Tiles(SimulationWorld world)=>Enumerable.Range(0,world.Height)
        .SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)));
    [Theory]
    [InlineData(SurfaceWaterKind.River,0.5f)]
    [InlineData(SurfaceWaterKind.FreshwaterLake,0.5f)]
    [InlineData(SurfaceWaterKind.FreshwaterLake,0.1f)]
    public void ClearingFreshwaterImmediatelyRemovesWaterBiomes(SurfaceWaterKind water,float temperature)
    {
        var world=new SimulationWorld(8,6,Terrain.Plains,42){HasOceans=false};
        var tile=new GridPosition(3,3);world.SetTemperature(tile,temperature);world.SetMoisture(tile,0.5f);
        world.SetSurfaceWater(tile,water);world.EnableGradualClimateBiomes();
        Assert.Contains(world.GetBiome(tile),new[]{Biome.River,Biome.Lake,Biome.FrozenLake});
        world.ClearFreshwater();
        Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(tile));
        Assert.DoesNotContain(world.GetBiome(tile),new[]{Biome.River,Biome.Lake,Biome.FrozenLake});
        world.SetSurfaceWater(tile,water);world.ClearFreshwaterForTerrainRebuild(tile);
        Assert.DoesNotContain(world.GetBiome(tile),new[]{Biome.River,Biome.Lake,Biome.FrozenLake});
    }
    [Fact]
    public void TerraformingBuildingCyclesDoNotLeavePhantomRivers()
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,SeasonsEnabled:false,Atmosphere:AtmosphereKind.Thin));
        NaturalEvents.SetEnabled(world,false);
        while(world.ActiveSpringCount>0)Hydrology.AdvanceSprings(world);
        void CheckWaterBiomes()=>Assert.All(Tiles(world),t=>
        {
            if(world.GetSurfaceWater(t) is SurfaceWaterKind.None)
                Assert.DoesNotContain(world.GetBiome(t),new[]{Biome.River,Biome.Lake,Biome.FrozenLake});
        });
        foreach(var kind in new[]{TerraformBuildingKind.AtmosphereGenerator,TerraformBuildingKind.AtmosphericScrubber,
            TerraformBuildingKind.GeothermalHeater,TerraformBuildingKind.HeatExtractor})
        {
            var site=Tiles(world).First(t=>world.GetTerrain(t) is Terrain.Plains or Terrain.Hills or Terrain.Highlands &&
                world.GetSurfaceWater(t) is SurfaceWaterKind.None && world.GetSurfaceCover(t) is SurfaceCover.None && !world.IsOccupied(t));
            Assert.True(world.TryPlaceTerraformBuilding(site,kind));CheckWaterBiomes();
            for(var tick=0;tick<5;tick++)world.AdvanceOneTick();CheckWaterBiomes();
            Assert.True(world.RemoveTerraformBuilding(site));CheckWaterBiomes();
        }
        world.SetAtmosphere(AtmosphereKind.Trace);CheckWaterBiomes();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestoringAtmosphereStartsRiversAtSourcesAndLetsThemFlow(bool building)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,Atmosphere:AtmosphereKind.Trace,SeasonsEnabled:false));
        if(building)
        {
            var tile=Tiles(world).First(t=>world.GetTerrain(t) is Terrain.Plains or Terrain.Hills or Terrain.Highlands &&
                world.GetElevation(t)>0 && world.GetSurfaceCover(t) is SurfaceCover.None);
            Assert.True(world.TryPlaceTerraformBuilding(tile,TerraformBuildingKind.AtmosphereGenerator));
        }
        else world.SetAtmosphere(AtmosphereKind.Normal);
        var sources=world.SpringSources.Count;
        Assert.True(sources>0);Assert.Equal(sources,world.ActiveSpringCount);
        int RiverTiles()=>Tiles(world).Count(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.River);
        Assert.Equal(sources,RiverTiles());
        for(var tick=0;tick<10;tick++)Hydrology.AdvanceSprings(world);
        Assert.True(RiverTiles()>sources);
    }
    [Fact]
    public void WorldMenuEditsLeaveRiversFlowingAndBiomesPending()
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,Atmosphere:AtmosphereKind.Thin,SeasonsEnabled:false);
        var world=WorldGenerator.Generate(options);
        var original=Tiles(world).ToDictionary(t=>t,world.GetBiome);
        world.BeginMapTypeTransition(options with{Atmosphere=AtmosphereKind.Normal});
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.True(world.ActiveSpringCount>0);
        Assert.Equal(world.SpringSources.Count,Tiles(world).Count(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.River));
        Assert.Contains(Tiles(world),t=>LifeSystem.IsBarrenStoneTerrain(world.GetTerrain(t)) &&
            ClimateSystem.GetClimateBiome(world,t)!=original[t] && world.GetBiome(t)==original[t]);
    }

    [Fact]
    public void AddingMoreRiversKeepsExistingChannels()
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,Atmosphere:AtmosphereKind.Thin,SeasonsEnabled:false));
        while(world.ActiveSpringCount>0)Hydrology.AdvanceSprings(world);
        var existing=Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.River).ToArray();
        var before=world.SpringSources.Count;
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.True(world.SpringSources.Count>before);Assert.True(world.ActiveSpringCount>0);
        Assert.All(existing,t=>Assert.Equal(SurfaceWaterKind.River,world.GetSurfaceWater(t)));
    }
    [Fact]
    public void BiomeChangesUseStaggeredStoneRecoveryTimingAndSurviveClimateRefreshes()
    {
        var world=new SimulationWorld(32,24,Terrain.Plains,42)
            {HasOceans=false,NaturalSpringsEnabled=false,SeasonsEnabled=false,UniformClimateTemperature=0.5f};
        NaturalEvents.SetEnabled(world,false);
        foreach(var tile in Tiles(world)){world.SetElevation(tile,0.1f);world.SetBiome(tile,Biome.Grassland);}
        ClimateSystem.AdjustGlobalTemperature(world,0.3f);
        Assert.All(Tiles(world),t=>Assert.Equal(Biome.Grassland,world.GetBiome(t)));
        for(var tick=0;tick<17*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.All(Tiles(world),t=>Assert.Equal(Biome.Grassland,world.GetBiome(t)));
        for(var tick=0;tick<10*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        var changed=Tiles(world).Count(t=>world.GetBiome(t)!=Biome.Grassland);
        Assert.InRange(changed,1,world.Width*world.Height-1);
        ClimateSystem.RebuildBiomesFromCurrentMoisture(world);
        Assert.Equal(changed,Tiles(world).Count(t=>world.GetBiome(t)!=Biome.Grassland));
        for(var tick=0;tick<25*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.All(Tiles(world),t=>Assert.Equal(ClimateSystem.GetClimateBiome(world,t),world.GetBiome(t)));
    }
    [Fact]
    public void SecondSettingChangeCancelsObsoleteBiomeTargets()
    {
        var world=new SimulationWorld(1,1,Terrain.Plains,42){SeasonsEnabled=false};
        var tile=new GridPosition(0,0);world.SetTemperature(tile,0.5f);world.SetMoisture(tile,0.5f);
        world.SetBiome(tile,Biome.Grassland);world.EnableGradualClimateBiomes();
        world.SetClimateBiome(tile,Biome.Desert);
        world.SetClimateBiome(tile,Biome.Grassland);
        for(var tick=0;tick<50*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.Equal(Biome.Grassland,world.GetBiome(tile));
    }
}
