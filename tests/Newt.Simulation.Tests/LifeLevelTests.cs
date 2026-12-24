namespace Newt.Simulation.Tests;

public sealed class LifeLevelTests
{
    [Theory]
    [InlineData(AtmosphereKind.Normal)]
    [InlineData(AtmosphereKind.Thin)]
    public void NoMoistureGenerationCannotHaveComplexLife(AtmosphereKind atmosphere)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",48,32),42,
            Shape:WorldMapShape.Board,Atmosphere:atmosphere,Moisture:WorldMoisture.None,LifeLevel:LifeLevel.Complex));
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.All(Tiles(world),tile=>AssertNoLivingBiome(world,tile));
        LifeSystem.SetLevel(world,LifeLevel.Complex);
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
    }

    [Fact]
    public void RemovingMoistureSuppressesComplexLifeWithoutRemovingResidents()
    {
        var world=new SimulationWorld(8,8,Terrain.Plains,42);
        world.SetBiome(new(4,4),Biome.Grassland);world.AddCritter(CritterSpecies.Ape,new(4,4));
        world.SetMoistureLevel(WorldMoisture.None);
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.Equal(1,world.CritterCount);
        Assert.All(Tiles(world),tile=>AssertNoLivingBiome(world,tile));
        Assert.False(world.TryPlaceTerraformBuilding(new(2,2),TerraformBuildingKind.Terraformer));
        world.SetMoistureLevel(WorldMoisture.Normal);
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        LifeSystem.SetLevel(world,LifeLevel.Complex);
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
    }

    [Fact]
    public void NoMoistureEnvironmentEditCannotRestoreComplexLife()
    {
        var world=new SimulationWorld(8,8,Terrain.Plains,42);
        world.ApplyEnvironmentSettings(new(WorldPreset.Small,42,Moisture:WorldMoisture.None,LifeLevel:LifeLevel.Complex));
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.All(Tiles(world),tile=>AssertNoLivingBiome(world,tile));
    }

    private static void AssertNoLivingBiome(SimulationWorld world, GridPosition tile)
    {
        var biome = world.GetBiome(tile);
        Assert.True(biome is Biome.None || world.Atmosphere is not AtmosphereKind.None &&
            (biome is Biome.Desert || biome is Biome.Arctic && world.MoistureLevel is not WorldMoisture.None),
            $"Unexpected biome {biome} on a world without complex life.");
    }
    private static IEnumerable<GridPosition> Tiles(SimulationWorld world)=>Enumerable.Range(0,world.Height)
        .SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)));
    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    public void SimpleLifeStartsBeneathSubzeroOceanIce(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,
            Shape:shape,Temperature:TemperatureBand.Subzero,LifeLevel:LifeLevel.Simple));
        Assert.True(world.GetCritterCount(CritterSpecies.Plankton)>0);
        var plankton=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter)
            .First(c=>c.Species is CritterSpecies.Plankton);
        Assert.Equal(Terrain.Ice,world.GetSurfaceTerrain(plankton.Position));
        world.RemoveCritterAt(plankton.Position);
        Assert.True(world.EnablePlanktonRecovery());
        Assert.True(world.GetCritterCount(CritterSpecies.Plankton)>0);
        Assert.True(world.JumpStartPlankton()>0);
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    public void LosingAtmosphereSterilizesLifeAndItDoesNotReturnWithAir(AtmosphereKind atmosphere)
    {
        var world=new SimulationWorld(16,10,Terrain.Plains,42)
            {HasOceans=false,NaturalSpringsEnabled=false,SeasonsEnabled=false};
        world.SetBiome(new(4,4),Biome.Grassland);world.AddCritter(CritterSpecies.Ape,new(4,4));
        world.SetAtmosphere(atmosphere);
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);Assert.Equal(0,world.CritterCount);
        Assert.All(Tiles(world),t=>AssertNoLivingBiome(world,t));
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
        Assert.All(Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.None),t=>AssertNoLivingBiome(world,t));
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    public void AirlessAndTraceWorldsStartSterileAndNeedTerraformerAfterAtmosphereRestoration(AtmosphereKind atmosphere)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,Atmosphere:atmosphere,LifeLevel:LifeLevel.Complex,SeasonsEnabled:false));
        NaturalEvents.SetEnabled(world,false);
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);Assert.Equal(0,world.CritterCount);
        world.SetAtmosphere(AtmosphereKind.Normal);
        for(var tick=0;tick<50*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
        Assert.All(Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.None),t=>AssertNoLivingBiome(world,t));
        var source=Tiles(world).First(t=>world.GetTerrain(t) is Terrain.Plains or Terrain.Hills or Terrain.Highlands &&
            world.GetSurfaceWater(t) is SurfaceWaterKind.None && world.GetSurfaceCover(t) is SurfaceCover.None);
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.Terraformer));
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        world.AdvanceOneTick();Assert.NotEqual(Biome.None,world.GetBiome(source));
    }

    [Theory]
    [InlineData(LifeLevel.Sterile)]
    [InlineData(LifeLevel.Simple)]
    public void AtmosphereGeneratorPlacementAndRemovalNeverEnableLandBiomes(LifeLevel level)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,Atmosphere:AtmosphereKind.None,LifeLevel:level,SeasonsEnabled:false));
        LifeSystem.SetLevel(world,level);
        NaturalEvents.SetEnabled(world,false);
        var buildings=new List<GridPosition>();
        void CheckLife()
        {
            Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
            Assert.All(Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.None),
                t=>AssertNoLivingBiome(world,t));
            if(level is LifeLevel.Sterile)Assert.Equal(0,world.CritterCount);
        }
        for(var step=0;step<3;step++)
        {
            var site=Tiles(world).First(t=>world.GetTerrain(t) is Terrain.Plains or Terrain.Hills or Terrain.Highlands &&
                world.GetSurfaceWater(t) is SurfaceWaterKind.None && world.GetSurfaceCover(t) is SurfaceCover.None &&
                world.GetTerraformBuilding(t) is null && !world.IsOccupied(t));
            Assert.True(world.TryPlaceTerraformBuilding(site,TerraformBuildingKind.AtmosphereGenerator));
            buildings.Add(site);CheckLife();
            for(var tick=0;tick<50*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
            CheckLife();
        }
        foreach(var site in buildings)
        {
            Assert.True(world.RemoveTerraformBuilding(site));CheckLife();
            for(var tick=0;tick<50*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
            CheckLife();
        }
    }

    [Theory]
    [InlineData(LifeLevel.Sterile)]
    [InlineData(LifeLevel.Simple)]
    public void LowerLifeLevelsSuppressLandBiomesAcrossClimateChanges(LifeLevel level)
    {
        var world=new SimulationWorld(12,8,Terrain.Plains,42){HasOceans=false,NaturalSpringsEnabled=false};
        LifeSystem.SetLevel(world,level);
        ClimateSystem.AdjustGlobalTemperature(world,0.2f);
        for(var tick=0;tick<50*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.All(Tiles(world),t=>AssertNoLivingBiome(world,t));
        Assert.Equal(level is LifeLevel.Simple,world.LifeEnabled);
    }
    [Theory]
    [InlineData(LifeLevel.Sterile)]
    [InlineData(LifeLevel.Simple)]
    [InlineData(LifeLevel.Complex)]
    public void GenerationAppliesRequestedLifeLevel(LifeLevel level)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.Board,LifeLevel:level));
        Assert.Equal(level,world.LifeLevel);
        if(level is LifeLevel.Sterile)Assert.Equal(0,world.CritterCount);
        if(level is LifeLevel.Simple)
        {
            Assert.True(world.PlanktonRecoveryEnabled);
            Assert.True(world.GetCritterCount(CritterSpecies.Plankton)>0);
            Assert.All(Enumerable.Range(0,world.CritterCount),i=>Assert.Equal(CritterSpecies.Plankton,world.GetCritter(i).Species));
        }
        if(level is not LifeLevel.Complex)
            Assert.All(Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.None),t=>AssertNoLivingBiome(world,t));
        else Assert.Contains(Tiles(world),t=>world.GetBiome(t) is Biome.Forest or Biome.Grassland or Biome.Jungle);
    }
    [Fact]
    public void PlayerPlacementUpgradesSterileToSimpleWithoutRestoringBiomes()
    {
        var world=new SimulationWorld(8,6,Terrain.Plains,42){HasOceans=false};
        LifeSystem.SetLevel(world,LifeLevel.Sterile);
        Assert.False(world.TryAddCritter(CritterSpecies.Ape,new(3,3)));
        Assert.True(world.TrySpawnCritter(CritterSpecies.Ape,new(3,3)));
        Assert.Equal(LifeLevel.Simple,world.LifeLevel);
        Assert.Equal(1,world.GetCritterCount(CritterSpecies.Ape));
        Assert.All(Tiles(world),t=>AssertNoLivingBiome(world,t));
        Assert.False(world.TrySpawnCritter(CritterSpecies.Ape,new(3,3)));
    }
    [Fact]
    public void InvalidPlacementDoesNotEnableLife()
    {
        var world=new SimulationWorld(3,3,Terrain.MegaWall);
        LifeSystem.SetLevel(world,LifeLevel.Sterile);
        Assert.False(world.TrySpawnCritter(CritterSpecies.Ape,new(1,1)));
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
    }
    [Fact]
    public void HeldCritterCanSeedSterileWorld()
    {
        var source=new SimulationWorld(8,6,Terrain.Plains);
        var destination=new SimulationWorld(8,6,Terrain.Plains);
        source.AddCritter(CritterSpecies.Ape,new(2,2));
        Assert.True(source.TryPickUpCritter(new(2,2),out var held));
        LifeSystem.SetLevel(destination,LifeLevel.Sterile);
        Assert.True(source.TryTransferHeldCritterTo(destination,held,new(2,2),out var placed));
        Assert.Equal(LifeLevel.Simple,destination.LifeLevel);
        Assert.True(destination.TryGetCritter(placed,out _));
        Assert.Equal(0,source.CritterCount);
    }
    [Fact]
    public void SimpleLifeAllowsEvolvedDescendantsAndSterileRemovesThem()
    {
        var world=new SimulationWorld(8,6,Terrain.Ocean);
        LifeSystem.SetLevel(world,LifeLevel.Simple);
        Assert.True(CritterEvolution.TryGetEvolvedSpecies(CritterSpecies.Plankton,2,out var descendant));
        Assert.True(world.TryAddCritter(descendant,new(2,2)));
        LifeSystem.SetLevel(world,LifeLevel.Sterile);
        Assert.Equal(0,world.CritterCount);Assert.False(world.PlanktonRecoveryEnabled);
    }
    [Fact]
    public void WorldEditAppliesLifeLevelAndRemovesExistingCrittersWhenSterile()
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,Shape:WorldMapShape.Board);
        var world=WorldGenerator.Generate(options);
        world.BeginMapTypeTransition(options with{LifeLevel=LifeLevel.Sterile});
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);Assert.Equal(0,world.CritterCount);
        Assert.All(Tiles(world).Where(t=>world.GetSurfaceWater(t) is SurfaceWaterKind.None),t=>AssertNoLivingBiome(world,t));
    }
}
