namespace Newt.Simulation.Tests;

public sealed class AtmosphereTests
{
    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    public void AirlessGlaciersRemainFixedThroughSeasonsWithoutBeaches(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:shape,Atmosphere:AtmosphereKind.None,SeasonsEnabled:true));
        var glaciers=Tiles(world).Where(tile=>world.GetTerrain(tile)==Terrain.Glacier).ToHashSet();
        Assert.NotEmpty(glaciers);
        foreach(var offset in new[]{1f,-1f,0f})
        {
            world.GlobalTemperatureOffset=offset;
            SeasonSystem.AlignWithOrbit(world,Math.PI*offset,600);
            TerrainClassifier.RebuildAll(world);
            var after=Tiles(world).Where(tile=>world.GetTerrain(tile)==Terrain.Glacier).ToHashSet();
            Assert.True(glaciers.SetEquals(after));
            Assert.DoesNotContain(Tiles(world),tile=>world.GetTerrain(tile) is Terrain.Beach or Terrain.Ice);
            Assert.All(glaciers,tile=>Assert.Equal(0,world.GetTileNutritionCapacity(tile)));
        }
    }

    [Fact]
    public void GlacierIsSolidGroundNotWaterUnderAnIceSheet()
    {
        Assert.True(CritterHabitats.CanOccupy(CritterHabitat.LandDweller,Terrain.Glacier,SurfaceWaterKind.None));
        Assert.False(CritterHabitats.CanOccupy(CritterHabitat.OceanDweller,Terrain.Glacier,SurfaceWaterKind.None));
        Assert.False(Newt.Game.ThreeDGeometry.IsIce(Terrain.Glacier,SurfaceWaterKind.None,Biome.Arctic));
        Assert.Null(Newt.Game.ThreeDGeometry.WaterElevation(Terrain.Glacier,SurfaceWaterKind.None,true,0,null));
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void AirlessWorldsHaveNoLiquidWaterOrNaturalLife(WorldMapShape shape)
    {
        var world = WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:shape, Atmosphere:AtmosphereKind.None));
        Assert.Equal(AtmosphereKind.None,world.Atmosphere);
        Assert.False(world.HasOceans);
        Assert.False(world.NaturalSpringsEnabled);
        Assert.False(world.EnablePlanktonRecovery());
        foreach(var tile in Tiles(world))
        {
            Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(tile));
            Assert.DoesNotContain(world.GetTerrain(tile),new[]{Terrain.Ocean,Terrain.DeepOcean,Terrain.Shallows});
            Assert.Contains(world.GetBiome(tile),new[]{Biome.None,Biome.Arctic});
        }
        LifeSystem.SetEnabled(world,true);
        for(var i=0;i<20;i++) world.AdvanceOneTick();
        Assert.Equal(0,world.CritterCount);
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void ThinWorldsKeepOceansAndUseReducedRiverBudget(WorldMapShape shape)
    {
        var world = WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:shape, Atmosphere:AtmosphereKind.Thin));
        Assert.True(world.HasOceans);
        Assert.True(world.NaturalSpringsEnabled);
        Assert.Contains(Tiles(world),tile=>world.GetTerrain(tile) is Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows or Terrain.Ice);
        Assert.InRange(world.SpringSources.Count(source=>source.Origin is SpringOrigin.Natural),1,WorldGenerator.GetNaturalSpringTargetCount(world.Width,world.Height)/3);
        Assert.True(world.EnablePlanktonRecovery());
    }

    [Fact]
    public void ThinClimateHasDryInteriorsAndWetterShores()
    {
        SimulationWorld Coast(AtmosphereKind atmosphere)
        {
            var world = new SimulationWorld(80,32,Terrain.Plains,42){Atmosphere=atmosphere,SeasonsEnabled=false,OceanSeed=new(0,16)};
            foreach(var tile in Tiles(world))world.SetElevation(tile,tile.X<8?-0.1f:0.1f);
            TerrainClassifier.RebuildAll(world);
            return world;
        }
        var normal=Coast(AtmosphereKind.Normal);var thin=Coast(AtmosphereKind.Thin);
        Assert.True(thin.GetMoisture(new(8,16))>thin.GetMoisture(new(25,16)));
        Assert.True(thin.GetMoisture(new(15,16))<normal.GetMoisture(new(15,16)));
        Assert.True(thin.GetMoisture(new(25,16))<ClimateSystem.DryThreshold);
    }

    [Theory]
    [InlineData(AtmosphereKind.Trace)]
    [InlineData(AtmosphereKind.None)]
    public void NaturalSpringsAreBlockedEvenWhenTheirToggleIsEnabled(AtmosphereKind atmosphere)
    {
        var world=new SimulationWorld(32,24,Terrain.Mountain,42){Atmosphere=atmosphere};
        Assert.Equal(SpringTermination.InvalidSource,Hydrology.StartSnowmeltSpring(world,new(12,12)).Termination);
        Assert.False(Hydrology.ShiftNaturalWatershed(world));
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void TraceHasNoLiquidWaterOrLivingBiomesButRetainsPermanentIce(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:shape,Atmosphere:AtmosphereKind.Trace,Temperature:TemperatureBand.Freezing));
        Assert.False(world.HasOceans);Assert.False(world.NaturalSpringsEnabled);Assert.False(world.EnablePlanktonRecovery());
        Assert.Empty(world.SpringSources);
        Assert.All(Tiles(world),tile=>
        {
            Assert.Equal(SurfaceWaterKind.None,world.GetSurfaceWater(tile));
            Assert.DoesNotContain(world.GetTerrain(tile),new[]{Terrain.Ocean,Terrain.DeepOcean,Terrain.Shallows,Terrain.Ice});
            Assert.Contains(world.GetBiome(tile),new[]{Biome.None,Biome.Arctic});
        });
        var glaciers=Tiles(world).Where(tile=>world.GetTerrain(tile) is Terrain.Glacier).ToArray();
        Assert.NotEmpty(glaciers);
        ClimateSystem.AdjustGlobalTemperature(world,0.8f);
        Assert.All(glaciers,tile=>Assert.Equal(Terrain.Glacier,world.GetTerrain(tile)));
        Assert.Equal(new RadiationSpectrum(0.2,0.4,0.8),RadiationSystem.AirTransmission(AtmosphereKind.Trace));
        Assert.True(AtmosphereSettings.SkyStrength(AtmosphereKind.Trace)>0);
    }
    [Fact]
    public void AtmosphereDefaultsToNormal()
    {
        Assert.Equal(AtmosphereKind.Normal,new WorldGenerationOptions(WorldPreset.Micro,42).Atmosphere);
        Assert.Equal(AtmosphereKind.Normal,new SimulationWorld(8,8,Terrain.Plains).Atmosphere);
    }

    private static IEnumerable<GridPosition> Tiles(SimulationWorld world) => Enumerable.Range(0,world.Height)
        .SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)));
}


