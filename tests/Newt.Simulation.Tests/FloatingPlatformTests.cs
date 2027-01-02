using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class FloatingPlatformTests
{
    [Theory]
    [InlineData(TemperatureBand.Subzero)]
    [InlineData(TemperatureBand.Hot)]
    public void StarterPlatformHabitatHasComplexLifeAndIndependentClimateAboveAGasHost(TemperatureBand orbit)
    {
        var settings=StartingWorldEnvironment.RandomPlatforms(new Random(421),5,true);
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,Temperature:orbit,Atmosphere:AtmosphereKind.Normal,
            Shielding:MagneticShielding.Strong,LifeLevel:LifeLevel.Complex,StellarExposure:0));
        world.WarmUpGeneration();
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        Assert.Equal(AtmosphereKind.Normal,world.Atmosphere);
        Assert.Equal(MagneticShielding.Strong,world.Shielding);
        Assert.Equal(AtmosphereKind.Thick,world.GasGiantHost!.Atmosphere);
        Assert.Equal(0,world.GasGiantHost.StoredSurfaceTileCount);
        Assert.False(world.HasArtificialStar);
        for(var i=0;i<settings.Length;i++)
        {
            var center=world.FloatingPlatforms!.Centers[i];
            Assert.Equal(WorldTemperatureSettings.Uniform(settings[i].Temperature!.Value),world.GetTemperature(center),4);
            Assert.NotEqual(WorldMoisture.None,world.FloatingPlatforms.Settings[i].Moisture);
        }
    }
    private static SimulationWorld Generate(ulong seed=5,WorldMapType type=WorldMapType.Continents,WorldMoisture moisture=WorldMoisture.Normal)=>
        WorldGenerator.Generate(new(new("Test",192,128),seed,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformMapType:type,Moisture:moisture,Atmosphere:AtmosphereKind.Normal,StellarExposure:0));

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(5UL)]
    [InlineData(8UL)]
    [InlineData(9UL)]
    public void CurvedPlatformsHaveAConnectedRandomBridgeGraph(ulong seed)
    {
        var world=Generate(seed);var layout=Assert.IsType<FloatingPlatformLayout>(world.FloatingPlatforms);
        var count=FloatingPlatformLayout.CountForSeed(seed);
        Assert.Equal(count,layout.Centers.Count);Assert.InRange(layout.Bridges.Count,count-1,count==1?0:count);
        var visited=new HashSet<int>{0};
        for(var pass=0;pass<5;pass++)foreach(var (from,to) in layout.Bridges)
            if(visited.Contains(from) || visited.Contains(to)){visited.Add(from);visited.Add(to);}
        Assert.Equal(count,visited.Count);
        foreach(var center in layout.Centers)Assert.True(layout.Contains(center));
        for(var a=0;a<count;a++)for(var b=a+1;b<count;b++)
        {
            Assert.True(System.Numerics.Vector3.Dot(layout.Directions[a],layout.Directions[b])<MathF.Cos(.6f));
        }
        var reachable=new HashSet<GridPosition>{layout.Centers[0]};var queue=new Queue<GridPosition>();queue.Enqueue(layout.Centers[0]);
        while(queue.TryDequeue(out var tile))foreach(var delta in new[]{new GridPosition(1,0),new(-1,0),new(0,1),new(0,-1)})
        {
            var next=world.OffsetTile(tile,delta);
            if(layout.Contains(next) && world.GetTerrain(next) is not Terrain.MegaWall && reachable.Add(next))queue.Enqueue(next);
        }
        foreach(var center in layout.Centers)Assert.Contains(center,reachable);
    }

    [Fact]
    public void HabitatTerrainAndMoistureDoNotCreateAGasSurface()
    {
        var world=Generate(type:WorldMapType.Archipelago,moisture:WorldMoisture.High);
        Assert.True(world.HasSurface);
        Assert.All(world.FloatingPlatforms!.Settings,settings=>Assert.Equal(WorldMoisture.High,settings.Moisture));
        var host=Assert.IsType<SimulationWorld>(world.GasGiantHost);
        Assert.True(host.IsGasGiant);Assert.False(host.HasSurface);Assert.Equal(WorldMoisture.None,host.MoistureLevel);
        Assert.Equal(0,host.StoredSurfaceTileCount);
        Assert.Equal(WorldMapType.Archipelago,world.FloatingPlatforms!.MapType);
        Assert.Equal(Terrain.Atmosphere,host.GetTerrain(new(0,0)));
        Assert.Equal(0,host.ActiveImpactWaveCount);
        var gasTile=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .First(tile=>!world.FloatingPlatforms.Contains(tile));
        Assert.Equal(Terrain.Atmosphere,world.GetTerrain(gasTile));
        for(var i=0;i<world.CritterCount;i++)
            Assert.True(world.FloatingPlatforms.Contains(world.GetCritter(i).Position));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void ExplicitPlatformCountOverridesSeedAndKeepsEachSetting(int count)
    {
        // Seed 1 naturally generates only one platform; the editor may request any count.
        Assert.Equal(1,FloatingPlatformLayout.CountForSeed(1));
        var settings=Enumerable.Range(0,count).Select(i=>new FloatingPlatformSettings(WorldMapType.Continents,
            i%2==0?WorldMoisture.Low:WorldMoisture.High,TemperatureBand.Temperate)).ToArray();
        var options=new WorldGenerationOptions(new("Test",192,128),1,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,StellarExposure:0);
        var world=WorldGenerator.Generate(options);
        Assert.Equal(count,world.FloatingPlatforms!.Centers.Count);
        Assert.Equal(settings,world.FloatingPlatforms.Settings);
        Assert.InRange(world.FloatingPlatforms.Bridges.Count,count-1,count==1?0:count);
        var repeated=WorldGenerator.Generate(options);
        Assert.Equal(world.FloatingPlatforms.Centers,repeated.FloatingPlatforms!.Centers);
        Assert.Equal(world.FloatingPlatforms.Bridges,repeated.FloatingPlatforms.Bridges);
    }

    [Fact]
    public void VolcanoesAndLavaCannotOccupyGasBetweenPlatforms()
    {
        var world=Generate(1);var layout=world.FloatingPlatforms!;
        var gas=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .First(world.IsAtmosphericTile);
        var elevation=world.GetElevation(gas);
        Assert.False(Volcanism.SpawnVolcano(world,gas));
        Assert.False(Volcanism.PlaceLava(world,gas));
        Assert.False(Volcanism.PlaceStone(world,gas));
        Assert.False(Volcanism.DepositLava(world,gas,.5f));
        Assert.False(Volcanism.CreateLightningStrike(world,gas));
        var vent=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .First(tile=>layout.Contains(tile) && !layout.IsWall(world,tile) && !world.IsOccupied(tile));
        Assert.True(Volcanism.SpawnVolcano(world,vent));
        Assert.True(Volcanism.TriggerEruption(world,vent));
        for(var tick=0;tick<160;tick++)world.AdvanceOneTick();
        Assert.All(world.Volcanoes,volcano=>Assert.False(world.IsAtmosphericTile(volcano.Position)));
        Assert.All(world.ActiveSurfaceCovers,tile=>Assert.False(world.IsAtmosphericTile(tile)));
        Assert.Equal(elevation,world.GetElevation(gas));
        Assert.Equal(Terrain.Atmosphere,world.GetTerrain(gas));
        Assert.Equal(0,world.GasGiantHost!.StoredSurfaceTileCount);
    }

    [Fact]
    public void PlatformTemperaturesSurviveClimateRebuildsAndDoNotChangeGasHost()
    {
        var choices=new[]{TemperatureBand.Freezing,TemperatureBand.Cold,TemperatureBand.Temperate,TemperatureBand.Hot,TemperatureBand.Scorching};
        var settings=choices.Select(t=>new FloatingPlatformSettings(WorldMapType.Continents,WorldMoisture.Normal,t)).ToArray();
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,Temperature:TemperatureBand.Subzero,StellarExposure:0));
        ClimateSystem.RebuildTemperature(world);
        for(var i=0;i<world.FloatingPlatforms!.Centers.Count;i++)
            Assert.Equal(WorldTemperatureSettings.Uniform(choices[i]),world.GetTemperature(world.FloatingPlatforms.Centers[i]),4);
        Assert.Equal(AtmosphereKind.Normal,world.Atmosphere);
        Assert.Equal(AtmosphereKind.Thick,world.GasGiantHost!.Atmosphere);
        Assert.Equal(TemperatureBand.Subzero,world.GasGiantHost.ConfiguredTemperature);
        Assert.Equal(WorldMoisture.Low,world.FloatingPlatforms.Settings[4].Moisture);
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Thin)]
    [InlineData(AtmosphereKind.Thick)]
    public void AllPlatformsShareHabitatAtmosphereWhileHostStaysThick(AtmosphereKind atmosphere)
    {
        var settings=Enumerable.Repeat(new FloatingPlatformSettings(WorldMapType.Continents,WorldMoisture.Normal,TemperatureBand.Temperate),5).ToArray();
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,Atmosphere:atmosphere,StellarExposure:0));
        var expected=WorldTemperatureSettings.Uniform(AtmosphereSettings.WarmedTemperature(TemperatureBand.Temperate,atmosphere));
        foreach(var center in world.FloatingPlatforms!.Centers)Assert.Equal(expected,world.GetTemperature(center),4);
        Assert.Equal(atmosphere,world.Atmosphere);
        Assert.Equal(AtmosphereKind.Thick,world.GasGiantHost!.Atmosphere);
    }

    [Fact]
    public void SameSeedReproducesLayoutAndDifferentSeedsVaryConnections()
    {
        var first=Generate();var second=Generate();
        Assert.Equal(first.FloatingPlatforms!.Centers,second.FloatingPlatforms!.Centers);
        Assert.Equal(first.FloatingPlatforms.Bridges,second.FloatingPlatforms.Bridges);
        var graphs=Enumerable.Range(1,8).Select(seed=>string.Join(';',Generate((ulong)seed).FloatingPlatforms!.Bridges)).Distinct().Count();
        Assert.True(graphs>1);
    }

    [Fact]
    public void ContinentsAndArchipelagosUseDifferentTerrain()
    {
        var continents=Generate();var islands=Generate(type:WorldMapType.Archipelago);
        Assert.Contains(continents.FloatingPlatforms!.Centers,center=>
            continents.GetElevation(center)!=islands.GetElevation(center));
    }
    [Fact]
    public void BordersStayWalledAndBridgesStaySolidAfterClimateRebuild()
    {
        var world=Generate();TerrainClassifier.RebuildAll(world);
        var bridges=0;var walls=0;
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(!world.FloatingPlatforms!.Contains(tile))continue;
            if(NexusLayout.IsWall(world,tile))
            {Assert.Equal(Terrain.MegaWall,world.GetTerrain(tile));walls++;}
            else if(world.FloatingPlatforms.IsBridge(tile))
            {
                Assert.True(world.GetElevation(tile)>world.SeaLevel);
                Assert.Equal(SurfaceCover.None,world.GetSurfaceCover(tile));
                Assert.Equal(Biome.None,world.GetBiome(tile));
                Assert.True(CritterHabitats.CanOccupy(CritterHabitat.LandDweller,world.GetTerrain(tile),world.GetSurfaceWater(tile),world.GetBiome(tile),world.GetSurfaceCover(tile)));
                bridges++;
            }
        }
        Assert.True(walls>0);Assert.True(bridges>0);
    }
    [Fact]
    public void EachPlatformKeepsItsOwnMapAndHumidity()
    {
        FloatingPlatformSettings[] settings=[
            new(WorldMapType.Continents,WorldMoisture.None),new(WorldMapType.Archipelago,WorldMoisture.VeryLow),
            new(WorldMapType.Pangaea,WorldMoisture.Low),new(WorldMapType.Marble,WorldMoisture.Normal),
            new(WorldMapType.Continents,WorldMoisture.High)];
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,StellarExposure:0));
        var layout=world.FloatingPlatforms!;
        Assert.Equal(settings,layout.Settings);
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.Equal(0,world.GetMoisture(layout.Centers[0]));
        Assert.InRange(world.GetMoisture(layout.Centers[1]),0,.14f);
        Assert.True(world.GetMoisture(layout.Centers[4])>=.2f);
        settings[0]=new(WorldMapType.Marble,WorldMoisture.High);
        Assert.Equal(WorldMoisture.None,layout.Settings[0].Moisture);
    }
    [Fact]
    public void NaturalPlatformsAreRareAndExcludeOtherAdditions()
    {
        var random=new PlatformRollRandom(0);
        Assert.True(StartingWorldEnvironment.GasGiantPlatforms(random,true,false,false));
        Assert.Equal(30,random.Bound);
        Assert.False(StartingWorldEnvironment.GasGiantPlatforms(new PlatformRollRandom(29),true,false,false));
        Assert.False(StartingWorldEnvironment.GasGiantPlatforms(random,false,false,false));
        Assert.False(StartingWorldEnvironment.GasGiantPlatforms(random,true,true,false));
        Assert.False(StartingWorldEnvironment.GasGiantPlatforms(random,true,false,true));
    }
    [Fact]
    public void ALocalWetPlatformAllowsComplexLifeEvenWithANoneDefault()
    {
        var settings=Enumerable.Repeat(new FloatingPlatformSettings(WorldMapType.Continents,WorldMoisture.None),5).ToArray();
        settings[4]=new(WorldMapType.Archipelago,WorldMoisture.High);
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,PlatformSettings:settings,Moisture:WorldMoisture.None,StellarExposure:0));
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        Assert.Equal(0,world.GetMoisture(world.FloatingPlatforms!.Centers[0]));
        Assert.DoesNotContain(world.SpringSources,spring=>world.FloatingPlatforms.PlatformIndex(spring.Position)==0);
    }
    [Fact]
    public void LocalHumidityCannotCreateMoistureWithoutAtmosphere()
    {
        var world=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,
            GasGiantPlatforms:true,Moisture:WorldMoisture.High,Atmosphere:AtmosphereKind.None,StellarExposure:0));
        foreach(var center in world.FloatingPlatforms!.Centers)Assert.Equal(0,world.GetMoisture(center));
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);
        Assert.False(world.HasOceans);
    }
    [Fact]
    public void GasImpactsDoNotExcavateTheHabitatOrCreateFallout()
    {
        var world=Generate();
        var gas=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .First(world.IsAtmosphericTile);
        var elevations=Enumerable.Range(0,world.Width*world.Height)
            .Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray();
        Assert.Equal(0,Impacts.CreateMeteorImpact(world,gas,.2f).CraterRadius);
        Assert.Equal(0,Impacts.CreateNuclearImpact(world,gas,1).CraterRadius);
        for(var tick=0;tick<100;tick++)world.AdvanceOneTick();
        Assert.Equal(elevations,Enumerable.Range(0,elevations.Length)
            .Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray());
        Assert.Equal(Terrain.Atmosphere,world.GetTerrain(gas));
        Assert.Equal(0,world.GasGiantHost!.StoredSurfaceTileCount);
    }
    [Theory]
    [InlineData(2UL,.95f)]
    [InlineData(5UL,-.8f)]
    public void BridgeApproachesGradeExtremeTerrainAndLeaveDistantGroundAlone(ulong seed,float elevation)
    {
        var world=Generate(seed);var layout=world.FloatingPlatforms!;
        var ground=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .Where(tile=>layout.Contains(tile) && !layout.IsBridge(tile) && !layout.IsWall(world,tile)).ToArray();
        foreach(var tile in ground)world.SetElevation(tile,elevation);
        layout.BlendBridgeApproaches(world);
        var approaches=ground.Where(tile=>Enumerable.Range(-1,3).Any(dy=>Enumerable.Range(-1,3).Any(dx=>
        {
            var next=world.OffsetTile(tile,new(dx,dy));
            return layout.IsBridge(next) && !layout.IsWall(world,next);
        }))).ToArray();
        Assert.NotEmpty(approaches);
        foreach(var tile in approaches)
        {
            Assert.InRange(Math.Abs(world.GetElevation(tile)-FloatingPlatformLayout.BridgeDeckElevation),0,.1f);
            Assert.True(world.GetElevation(tile)>world.SeaLevel);
        }
        Assert.Contains(ground,tile=>world.GetElevation(tile)==elevation);
        Assert.Contains(ground,tile=>world.GetElevation(tile)!=elevation && !approaches.Contains(tile));
        var before=ground.Select(world.GetElevation).ToArray();
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(before,ground.Select(world.GetElevation).ToArray());
    }
    [Fact]
    public void SinglePlatformHasNoBridgeGrading()
    {
        var world=Generate(1);var layout=world.FloatingPlatforms!;
        var before=Enumerable.Range(0,world.Width*world.Height)
            .Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray();
        layout.BlendBridgeApproaches(world);
        Assert.Equal(before,Enumerable.Range(0,before.Length)
            .Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray());
    }
    [Fact]
    public void PlatformWallsIgnoreGasHeightAndStillClearAdjacentMountains()
    {
        var world=Generate(1,moisture:WorldMoisture.None);var layout=world.FloatingPlatforms!;
        var interior=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .Where(tile=>layout.Contains(tile) && world.GetTerrain(tile) is not Terrain.MegaWall).ToArray();
        foreach(var tile in interior)world.SetElevation(tile,0);
        TerrainClassifier.RebuildAll(world);
        var heights=ThreeDGeometry.MegaWallHeights(world);
        Assert.NotEmpty(heights);
        var baseline=Math.Max(ThreeDGeometry.ColumnHeight(SimulationWorld.MegaWallElevation),
            ThreeDGeometry.ColumnHeight(0)+ThreeDGeometry.MegaWallClearance);
        Assert.All(heights.Values,height=>Assert.Equal(baseline,height,4));
        var mountain=interior.First(tile=>new[]{new GridPosition(1,0),new(-1,0),new(0,1),new(0,-1)}
            .Any(delta=>heights.ContainsKey(world.OffsetTile(tile,delta))));
        world.SetElevation(mountain,SimulationWorld.MaximumGroundElevation);
        var raised=ThreeDGeometry.MegaWallHeights(world);
        Assert.Contains(raised.Values,height=>height>=ThreeDGeometry.ColumnHeight(SimulationWorld.MaximumGroundElevation)+ThreeDGeometry.MegaWallClearance);
    }
    [Fact]
    public void PlatformCloudFootprintsStayInsideWallsAndBackingLeavesNoWalkableGasGap()
    {
        var world=Generate();var layout=world.FloatingPlatforms!;var allowed=0;var excluded=0;
        const int cloudFaceSize=100;
        var scale=world.Width/3f/cloudFaceSize;
        for(var y=0;y<cloudFaceSize*2;y++)for(var x=0;x<cloudFaceSize*3;x++)
        {
            if(!ThreeDGeometry.PlatformCloudCellAllowed(world,x,y,cloudFaceSize)){excluded++;continue;}
            allowed++;
            foreach(var dx in new[]{.001f,.5f,.999f})foreach(var dy in new[]{.001f,.5f,.999f})
            {
                var tile=new GridPosition((int)((x+dx)*scale),(int)((y+dy)*scale));
                Assert.True(layout.Contains(tile));Assert.NotEqual(Terrain.MegaWall,world.GetTerrain(tile));
            }
        }
        Assert.True(allowed>0 && excluded>allowed);
        Assert.InRange(FloatingPlatformLayout.HeightOffset-SimulationWorld.GasGiantNavigationHeight,.5f,.7f);
    }
    [Fact]
    public void EnteringPlayerViewKeepsAnExistingPlatformPosition()
    {
        var world=Generate();var layout=world.FloatingPlatforms!;
        var tile=Enumerable.Range(0,world.Width*world.Height).Select(i=>new GridPosition(i%world.Width,i/world.Width))
            .First(tile=>layout.Contains(tile) && world.GetTerrain(tile) is not Terrain.MegaWall && !layout.Centers.Contains(tile));
        var position=new System.Numerics.Vector2(tile.X+.25f,tile.Y+.75f);
        Assert.Equal(position,ThreeDGeometry.PlayerSpawnPosition(world,position));
    }
    private sealed class PlatformRollRandom(int value):Random
    {
        public int Bound {get;private set;}
        public override int Next(int maxValue){Bound=maxValue;return value;}
    }
}
