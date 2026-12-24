using Newt.Game;
namespace Newt.Simulation.Tests;

public sealed class SystemStarSettingsTests
{
    [Fact]
    public void ThickAirOnlyWarmsTheSubzeroOrbitAdjacentToFreezing()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        for(var slot=SystemStarSettings.EngulfedOrbits(star);slot<SystemStarSettings.OrbitCount;slot++)
        {
            var baseline=SystemStarSettings.Temperature(star,slot);
            if(baseline is not TemperatureBand.Subzero)continue;
            var warmed=AtmosphereSettings.WarmedTemperature(baseline,AtmosphereKind.Thick,SystemStarSettings.ColdLevels(star,slot));
            Assert.Equal(SystemStarSettings.TemperatureLevel(star,slot)==0?TemperatureBand.Freezing:TemperatureBand.Subzero,warmed);
        }
    }

    [Fact]
    public void EveryStarHasAnAvailableStarterOrbitOrAnEngineeredFallback()
    {
        foreach(var star in SystemStarSettings.StartingStars)
        {
            var slot=SystemStarSettings.StartingOrbit(star);
            Assert.InRange(slot,SystemStarSettings.EngulfedOrbits(star),SystemStarSettings.OrbitCount-1);
            Assert.Equal(SystemStarSettings.SafeStarterSlot(star)<0,SystemStarSettings.RequiresEngineeredStarter(star));
            if(!SystemStarSettings.RequiresEngineeredStarter(star))Assert.Contains(SystemStarSettings.Temperature(star,slot),new[]{TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing});
        }
        var random=new Random(42);
        Assert.Equal(SystemStarSettings.StartingStars.Length,Enumerable.Range(0,10000).Select(_=>SystemStarSettings.RandomType(random)).Distinct().Count());
    }

    [Fact]
    public void SkySunShrinksInEverySuccessiveOrbitForEveryStarType()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        {
            var previous=float.MaxValue;
            for(var slot=SystemStarSettings.EngulfedOrbits(star);slot<SystemStarSettings.OrbitCount;slot++)
            {
                var diameter=SystemSceneGeometry.ImagePixels(SystemSceneGeometry.SunRadius,SystemOrbitGeometry.Radius(slot),2.414f,900);
                var scale=SystemStarSettings.SpritePixelScale(diameter,star);
                Assert.True(scale<previous,$"{star} orbit {slot+1} did not shrink");previous=scale;
            }
        }
    }
    [Fact]
    public void SkySunRetainsStarSizeAndZoomDifferencesEvenWhenSmall()
    {
        foreach(var diameter in new[]{7f,15f,40f})
        {
            var dwarf=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.RedDwarf);
            var yellow=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.Normal);
            var giant=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.RedGiant);
            var blue=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.BlueSupergiant);
            Assert.True(dwarf<yellow && yellow<giant && giant<blue);
            Assert.Equal(yellow*2,SystemStarSettings.SpritePixelScale(diameter*2,SystemStarType.Normal),5);
        }
    }

    [Fact]
    public void StarTypesShiftOrbitTemperaturesAsSpecified()
    {
        Assert.Equal(new[]{TemperatureBand.Infernal,TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.Normal));
        Assert.Equal(new[]{TemperatureBand.Infernal,TemperatureBand.Infernal,TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.RedGiant));
        Assert.Equal(new[]{TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.RedDwarf));
        Assert.Equal(new[]{TemperatureBand.Infernal,TemperatureBand.Infernal,TemperatureBand.Infernal,TemperatureBand.Infernal,TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero},Temperatures(SystemStarType.BlueSupergiant));
    }
    [Fact]
    public void GiantsEngulfOnlySpecifiedInnerOrbits()
    {
        Assert.Equal(0,SystemStarSettings.EngulfedOrbits(SystemStarType.Normal));
        Assert.Equal(1,SystemStarSettings.EngulfedOrbits(SystemStarType.RedGiant));
        Assert.Equal(0,SystemStarSettings.EngulfedOrbits(SystemStarType.RedDwarf));
        Assert.Equal(2,SystemStarSettings.EngulfedOrbits(SystemStarType.BlueSupergiant));
    }
    [Fact]
    public void SizeOrdersDwarfNormalGiantSupergiant()
    {
        Assert.True(SystemStarSettings.Size(SystemStarType.RedDwarf)<SystemStarSettings.Size(SystemStarType.Normal));
        Assert.True(SystemStarSettings.Size(SystemStarType.Normal)<SystemStarSettings.Size(SystemStarType.RedGiant));
        Assert.True(SystemStarSettings.Size(SystemStarType.RedGiant)<SystemStarSettings.Size(SystemStarType.BlueSupergiant));
    }
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UniformClimateShiftsToTheNewOrbitalTemperature(int selection)
    {
        var type=(SystemStarType)selection;
        for(var slot=SystemStarSettings.EngulfedOrbits(type);slot<SystemStarSettings.OrbitCount;slot++)
        {
            var before=SystemStarSettings.Temperature(SystemStarType.Normal,slot);
            var after=SystemStarSettings.Temperature(type,slot);
            var world=new SimulationWorld(8,8,Terrain.Plains){UniformClimateTemperature=SystemStarSettings.UniformTemperature(before),SeasonsEnabled=false};
            var delta=SystemStarSettings.UniformTemperature(after)-SystemStarSettings.UniformTemperature(before);
            if(delta!=0)ClimateSystem.AdjustGlobalTemperature(world,delta);else ClimateSystem.RebuildTemperature(world);
            Assert.Equal(SystemStarSettings.UniformTemperature(after),world.GetTemperature(new(4,4)),5);
        }
    }
    [Fact]
    public void WhiteDwarfHasSmallSizeLowHeatAndMoreRadiationThanRedDwarf()
    {
        Assert.Equal(SystemStarSettings.Size(SystemStarType.RedDwarf),SystemStarSettings.Size(SystemStarType.WhiteDwarf));
        Assert.Equal(0,SystemStarSettings.EngulfedOrbits(SystemStarType.WhiteDwarf));
        Assert.Equal(TemperatureBand.Hot,SystemStarSettings.Temperature(SystemStarType.WhiteDwarf,0));
        Assert.Equal(TemperatureBand.Temperate,SystemStarSettings.Temperature(SystemStarType.WhiteDwarf,1));
        Assert.True(SystemStarSettings.RadiationPower(SystemStarType.WhiteDwarf)>SystemStarSettings.RadiationPower(SystemStarType.Normal));
    }

    [Fact]
    public void OnlySmallStarsCanBeBinaryComponents()
    {
        Assert.Equal(new[]{SystemStarType.RedDwarf,SystemStarType.Normal,SystemStarType.OrangeStar,SystemStarType.BrownDwarf,SystemStarType.BlackHole,SystemStarType.WhiteDwarf,SystemStarType.NeutronStar},SystemStarSettings.SmallStars);
        foreach(var type in Enum.GetValues<SystemStarType>())
            Assert.Equal(SystemStarSettings.SmallStars.Contains(type),SystemStarSettings.AllowsBinary(type));
    }

    [Fact]
    public void BinaryRadiationAddsBothStarsAndIdenticalPairsWarmOneLevel()
    {
        foreach(var primary in SystemStarSettings.SmallStars)
        foreach(var companion in SystemStarSettings.SmallStars)
        {
            Assert.Equal(SystemStarSettings.RadiationPower(primary)+SystemStarSettings.RadiationPower(companion),SystemStarSettings.RadiationPower(primary,true,companion));
            for(var orbit=0;orbit<SystemStarSettings.OrbitCount;orbit++)
            {
                var level=SystemStarSettings.TemperatureLevel(primary,orbit,true,companion);
                Assert.Equal(level,SystemStarSettings.TemperatureLevel(companion,orbit,true,primary));
                Assert.Equal(Math.Max(0,-level),SystemStarSettings.ColdLevels(primary,orbit,true,companion));
                if(primary==companion && SystemStarSettings.HeatPower(primary)>0)Assert.Equal(SystemStarSettings.TemperatureLevel(primary,orbit)+1,level);
            }
        }
    }

    [Fact]
    public void CompactStarsHaveDistinctHeatRadiationAndSizes()
    {
        Assert.True(SystemStarSettings.Size(SystemStarType.NeutronStar)<SystemStarSettings.Size(SystemStarType.WhiteDwarf));
        Assert.True(SystemStarSettings.RadiationPower(SystemStarType.NeutronStar)>SystemStarSettings.RadiationPower(SystemStarType.WhiteDwarf));
        Assert.True(SystemStarSettings.HeatPower(SystemStarType.WhiteDwarf)<SystemStarSettings.HeatPower(SystemStarType.RedDwarf));
        Assert.True(SystemStarSettings.HeatPower(SystemStarType.NeutronStar)<SystemStarSettings.HeatPower(SystemStarType.WhiteDwarf));
        var stars=Enum.GetValues<SystemStarType>().Where(star=>star is not (SystemStarType.Nebula or SystemStarType.SupermassiveBlackHole)).ToArray();
        Assert.Equal(stars.Length,stars.Select(star=>(SystemStarSettings.HeatPower(star),SystemStarSettings.RadiationPower(star))).Distinct().Count());
    }

    [Theory]
    [InlineData((int)SystemStarType.BlackHole)]
    [InlineData((int)SystemStarType.Nebula)]
    [InlineData((int)SystemStarType.BrownDwarf)]
    public void DarkObjectsHaveNoRadiationAndExpectedColdOrbits(int value)
    {
        var type=(SystemStarType)value;
        Assert.Equal(0,SystemStarSettings.RadiationPower(type));
        Assert.Equal(-1,SystemStarSettings.TemperateSlot(type));
        Assert.Contains(type,SystemStarSettings.StartingStars);
        Assert.Equal(type is SystemStarType.Nebula?5:0,SystemStarSettings.EngulfedOrbits(type));
        for(var orbit=0;orbit<SystemStarSettings.OrbitCount;orbit++)
        {
            var expected=type is SystemStarType.BrownDwarf?orbit switch {0=>TemperatureBand.Freezing,_=>TemperatureBand.Subzero}:TemperatureBand.Subzero;
            Assert.Equal(expected,SystemStarSettings.Temperature(type,orbit));
        }
        if(type is SystemStarType.BlackHole or SystemStarType.Nebula)
        {
            Assert.Equal(0,SystemStarSettings.HeatPower(type));
            Assert.Equal(0,SystemStarSettings.VisibleLight(type));
            for(var orbit=0;orbit<SystemStarSettings.OrbitCount;orbit++)
                Assert.Equal(TemperatureBand.Subzero,AtmosphereSettings.WarmedTemperature(SystemStarSettings.Temperature(type,orbit),AtmosphereKind.Thick,SystemStarSettings.ColdLevels(type,orbit)));
        }
        else Assert.InRange(SystemStarSettings.HeatPower(type),double.Epsilon,SystemStarSettings.HeatPower(SystemStarType.NeutronStar)-double.Epsilon);
    }

    [Fact]
    public void AQuietBlackHoleAddsNoHeatRadiationOrDaylightToItsCompanion()
    {
        foreach(var companion in SystemStarSettings.SmallStars)
        {
            Assert.Equal(SystemStarSettings.RadiationPower(companion),SystemStarSettings.RadiationPower(SystemStarType.BlackHole,true,companion));
            Assert.Equal(SystemStarSettings.VisibleLight(companion),SystemStarSettings.VisibleLight(SystemStarType.BlackHole,true,companion));
            for(var orbit=0;orbit<SystemStarSettings.OrbitCount;orbit++)
                Assert.Equal(SystemStarSettings.TemperatureLevel(companion,orbit),SystemStarSettings.TemperatureLevel(SystemStarType.BlackHole,orbit,true,companion));
        }
    }

    [Fact]
    public void GeneratedStarConfigurationsIncludeSafeBinariesAndTemperateStarterOrbits()
    {
        var random=new Random(42);var binaryCount=0;var singleCount=0;var companions=new HashSet<SystemStarType>();
        for(var generation=0;generation<2000;generation++)
        {
            var (primary,binary,companion)=SystemStarSettings.RandomConfiguration(random);
            var starter=SystemStarSettings.StartingOrbit(primary,binary,companion);
            Assert.InRange(starter,SystemStarSettings.EngulfedOrbits(primary),SystemStarSettings.OrbitCount-1);
            if(!SystemStarSettings.RequiresEngineeredStarter(primary,binary,companion))Assert.Contains(SystemStarSettings.Temperature(primary,starter,binary,companion),new[]{TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing});
            if(binary)
            {
                Assert.True(SystemStarSettings.AllowsBinary(primary));Assert.True(SystemStarSettings.AllowsBinary(companion));
                binaryCount++;companions.Add(companion);
            }
            else singleCount++;
        }
        Assert.InRange(binaryCount,580,750);Assert.True(singleCount>0);
        Assert.Equal(SystemStarSettings.SmallStars.Order(),companions.Order());
    }

    [Fact]
    public void BlueSupergiantHasTwoUsableInfernalOrbitsThenEveryColderTier()
    {
        var first=SystemStarSettings.EngulfedOrbits(SystemStarType.BlueSupergiant);
        var available=Enumerable.Range(first,SystemStarSettings.OrbitCount-first)
            .Select(slot=>SystemStarSettings.Temperature(SystemStarType.BlueSupergiant,slot)).ToArray();
        Assert.Equal(new[]{TemperatureBand.Infernal,TemperatureBand.Infernal,TemperatureBand.Scorching,TemperatureBand.Hot,
            TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero},available);
    }

    [Fact]
    public void LaunchStarsAndBinaryCompanionsUseWeightedRarities()
    {
        var random=new Random(42);var primaryCounts=Enum.GetValues<SystemStarType>().ToDictionary(type=>type,_=>0);
        var companionCounts=SystemStarSettings.SmallStars.ToDictionary(type=>type,_=>0);var binaryCount=0;
        for(var trial=0;trial<30000;trial++)
        {
            var (primary,binary,companion)=SystemStarSettings.RandomConfiguration(random);primaryCounts[primary]++;
            if(binary){binaryCount++;companionCounts[companion]++;}
        }
        Assert.All(SystemStarSettings.StartingStars,star=>Assert.True(primaryCounts[star]>0));
        Assert.Equal(0,primaryCounts[SystemStarType.SupermassiveBlackHole]);
        Assert.InRange(binaryCount,9500,10500);
        Assert.True(primaryCounts[SystemStarType.Normal]>primaryCounts[SystemStarType.BlueSupergiant]);
        Assert.True(primaryCounts[SystemStarType.RedDwarf]>primaryCounts[SystemStarType.BlackHole]);
        Assert.True(companionCounts[SystemStarType.Normal]>companionCounts[SystemStarType.WhiteDwarf]);
        Assert.True(companionCounts[SystemStarType.RedDwarf]>companionCounts[SystemStarType.NeutronStar]);
        Assert.True(companionCounts[SystemStarType.WhiteDwarf]>companionCounts[SystemStarType.BlackHole]);
        Assert.True(primaryCounts[SystemStarType.BrownDwarf]<primaryCounts[SystemStarType.WhiteDwarf]/2);
        Assert.True(companionCounts[SystemStarType.BrownDwarf]<companionCounts[SystemStarType.WhiteDwarf]/2);
        Assert.InRange(primaryCounts[SystemStarType.Nebula],800,1200);
        Assert.InRange(primaryCounts[SystemStarType.BrownDwarf],100,300);
    }

    [Fact]
    public void SupermassiveBlackHoleIsLargeDarkSingleAndReservedForTheGalaxyCenter()
    {
        var star=SystemStarType.SupermassiveBlackHole;
        Assert.Equal(SystemStarSettings.EngulfedOrbits(SystemStarType.BlueSupergiant),SystemStarSettings.EngulfedOrbits(star));
        Assert.Equal(2,SystemStarSettings.EngulfedOrbits(star));
        Assert.True(SystemStarSettings.Size(star)>SystemStarSettings.Size(SystemStarType.BlackHole));
        Assert.True(SystemStarSettings.GalaxySize(star)>SystemStarSettings.GalaxySize(SystemStarType.BlueSupergiant));
        Assert.Equal(0,SystemStarSettings.HeatPower(star));
        Assert.Equal(0,SystemStarSettings.RadiationPower(star));
        Assert.Equal(0,SystemStarSettings.VisibleLight(star));
        Assert.True(SystemStarSettings.IsDarkHost(star));
        Assert.False(SystemStarSettings.AllowsBinary(star));
        Assert.DoesNotContain(star,SystemStarSettings.StartingStars);
        Assert.All(Enumerable.Range(2,8),slot=>Assert.Equal(TemperatureBand.Subzero,SystemStarSettings.Temperature(star,slot)));
    }

    [Fact]
    public void GalaxyStarsHaveDistinctGiantNormalAndDwarfSizes()
    {
        var normal=SystemStarSettings.GalaxySize(SystemStarType.Normal);
        Assert.Equal(normal,SystemStarSettings.GalaxySize(SystemStarType.OrangeStar));
        Assert.True(SystemStarSettings.GalaxySize(SystemStarType.RedGiant)>normal);
        Assert.True(SystemStarSettings.GalaxySize(SystemStarType.BlueSupergiant)>
            SystemStarSettings.GalaxySize(SystemStarType.RedGiant));
        var dwarf=SystemStarSettings.GalaxySize(SystemStarType.RedDwarf);
        Assert.True(dwarf<normal);
        foreach(var type in new[]{SystemStarType.WhiteDwarf,SystemStarType.NeutronStar,SystemStarType.BrownDwarf})
            Assert.Equal(dwarf,SystemStarSettings.GalaxySize(type));
    }

    [Fact]
    public void OrangeStarsAreSmallerCoolerAndLessIrradiatingThanYellowStars()
    {
        Assert.Equal(8,(int)SystemStarType.OrangeStar);
        Assert.Equal("Orange Star",SystemStarSettings.Name(SystemStarType.OrangeStar));
        Assert.True(SystemStarSettings.AllowsBinary(SystemStarType.OrangeStar));
        Assert.InRange(SystemStarSettings.HeatPower(SystemStarType.OrangeStar),
            SystemStarSettings.HeatPower(SystemStarType.RedDwarf)+0.01,SystemStarSettings.HeatPower(SystemStarType.Normal)-0.01);
        Assert.InRange(SystemStarSettings.Size(SystemStarType.OrangeStar),
            SystemStarSettings.Size(SystemStarType.RedDwarf)+0.01f,SystemStarSettings.Size(SystemStarType.Normal)-0.01f);
        Assert.True(SystemStarSettings.RadiationPower(SystemStarType.OrangeStar)<SystemStarSettings.RadiationPower(SystemStarType.Normal));
        Assert.Equal(TemperatureBand.Temperate,SystemStarSettings.Temperature(SystemStarType.OrangeStar,2));
    }

    [Fact]
    public void CommonExoticAndBinaryRollsHaveIndependentSpecifiedOdds()
    {
        Assert.Equal(new[]{SystemStarType.RedDwarf,SystemStarType.Normal,SystemStarType.OrangeStar,SystemStarType.RedGiant},SystemStarSettings.CommonStars);
        Assert.Equal(new[]{SystemStarType.BlueSupergiant,SystemStarType.BlackHole,SystemStarType.WhiteDwarf,SystemStarType.NeutronStar},SystemStarSettings.ExoticStars);
        var random=new Random(4567);var common=0;var binaries=0;var commonBinary=0;var exoticBinary=0;
        var exoticWithCommon=0;var exoticWithExotic=0;var commonWithExotic=0;
        for(var trial=0;trial<60000;trial++)
        {
            var config=SystemStarSettings.RandomConfiguration(random);
            var isCommon=SystemStarSettings.IsCommon(config.Primary);
            if(isCommon)common++;
            if(!config.Binary)continue;
            binaries++;
            if(isCommon)commonBinary++;else exoticBinary++;
            var commonCompanion=SystemStarSettings.IsCommon(config.Companion);
            if(!isCommon && commonCompanion)exoticWithCommon++;
            if(!isCommon && !commonCompanion)exoticWithExotic++;
            if(isCommon && !commonCompanion)commonWithExotic++;
            Assert.True(SystemStarSettings.AllowsBinary(config.Primary));
            Assert.True(SystemStarSettings.AllowsBinary(config.Companion));
        }
        Assert.InRange(common,48000,50500);
        Assert.InRange(binaries,18500,20500);
        Assert.InRange(commonBinary,16000,18000);
        Assert.InRange(exoticBinary,2500,3500);
        Assert.True(exoticWithCommon>exoticWithExotic*2);
        Assert.True(exoticWithExotic>0);
        Assert.True(commonWithExotic>0);
    }

    [Theory]
    [InlineData((int)SystemStarType.Nebula,false,(int)SystemStarType.Normal,true)]
    [InlineData((int)SystemStarType.BlackHole,false,(int)SystemStarType.Normal,true)]
    [InlineData((int)SystemStarType.BrownDwarf,false,(int)SystemStarType.Normal,true)]
    [InlineData((int)SystemStarType.BlackHole,true,(int)SystemStarType.BlackHole,true)]
    [InlineData((int)SystemStarType.BlackHole,true,(int)SystemStarType.BrownDwarf,true)]
    [InlineData((int)SystemStarType.BrownDwarf,true,(int)SystemStarType.BrownDwarf,true)]
    [InlineData((int)SystemStarType.BlackHole,true,(int)SystemStarType.Normal,false)]
    [InlineData((int)SystemStarType.BrownDwarf,true,(int)SystemStarType.RedDwarf,false)]
    [InlineData((int)SystemStarType.WhiteDwarf,false,(int)SystemStarType.BlackHole,false)]
    [InlineData((int)SystemStarType.Normal,true,(int)SystemStarType.BlackHole,false)]
    public void OnlyEntirelyDarkHostsNeedAnEngineeredCentralSun(int primary,bool binary,int companion,bool expected)
    {
        Assert.Equal(expected,SystemStarSettings.IsDarkHost((SystemStarType)primary,binary,(SystemStarType)companion));
    }

    private static TemperatureBand[] Temperatures(SystemStarType type)=>Enumerable.Range(0,SystemStarSettings.OrbitCount).Select(slot=>SystemStarSettings.Temperature(type,slot)).ToArray();
}
