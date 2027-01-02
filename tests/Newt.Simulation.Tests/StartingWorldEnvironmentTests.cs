using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class StartingWorldEnvironmentTests
{
    [Fact]
    public void StarterPlatformRollIsLimitedToPlanetoidsAndRemainsOptional()
    {
        Assert.True(StartingWorldEnvironment.StarterPlatforms(new Draw(0,10),WorldMapShape.Planetoid));
        Assert.False(StartingWorldEnvironment.StarterPlatforms(new Draw(9,10),WorldMapShape.Planetoid));
        foreach(var shape in StartingWorldEnvironment.Megastructures.Append(WorldMapShape.Board))
            Assert.False(StartingWorldEnvironment.StarterPlatforms(new Draw(-1),shape));
    }

    [Fact]
    public void RandomizedStarterPlatformsStayWithinStarterLimitsAndVary()
    {
        var random=new Random(417);
        var settings=Enumerable.Range(0,100).SelectMany(_=>StartingWorldEnvironment.RandomPlatforms(random,5,true)).ToArray();
        Assert.All(settings,choice=>
        {
            Assert.NotEqual(WorldMoisture.None,choice.Moisture);
            Assert.True(choice.Temperature is {} t && StartingWorldEnvironment.IsEngineeredStarterTemperature(t));
            Assert.Contains(choice.MapType,new[]{WorldMapType.Continents,WorldMapType.Archipelago,WorldMapType.Pangaea});
        });
        Assert.Equal(5,settings.Select(c=>c.Temperature).Distinct().Count());
        Assert.Equal(4,settings.Select(c=>c.Moisture).Distinct().Count());
        Assert.Equal(3,settings.Select(c=>c.MapType).Distinct().Count());
    }

    [Fact]
    public void StarterPlatformRegenerationRepairsUnsafeSettingsAndPreservesSafeChoices()
    {
        var random=new Random(418);
        foreach(var temperature in WorldTemperatureSettings.Levels)
        {
            var constrained=StartingWorldEnvironment.ConstrainStarterPlatform(random,
                new(WorldMapType.Marble,WorldMoisture.None,temperature));
            Assert.Equal(WorldMapType.Continents,constrained.MapType);
            Assert.Equal(WorldMoisture.VeryLow,constrained.Moisture);
            Assert.True(StartingWorldEnvironment.IsEngineeredStarterTemperature(constrained.Temperature!.Value));
        }
        var safe=new FloatingPlatformSettings(WorldMapType.Archipelago,WorldMoisture.High,TemperatureBand.Cold);
        Assert.Equal(safe,StartingWorldEnvironment.ConstrainStarterPlatform(new Draw(-1),safe));
    }

    private sealed class SatelliteRoll(int roll):Random
    {
        public override int Next(int maxValue){Assert.Equal(20,maxValue);return roll;}
    }
    [Theory]
    [InlineData(WorldMapShape.Planetoid,false,false,true)]
    [InlineData(WorldMapShape.Board,false,false,true)]
    [InlineData(WorldMapShape.Planetoid,true,false,false)]
    [InlineData(WorldMapShape.Planetoid,false,true,false)]
    [InlineData(WorldMapShape.ShellWorld,false,false,false)]
    [InlineData(WorldMapShape.RingWorld,false,false,false)]
    public void RandomArtificialStarsRespectBodyRingsAndMoonRestrictions(WorldMapShape shape,bool rings,bool moon,bool eligible)
    {
        Assert.Equal(eligible,StartingWorldEnvironment.ArtificialStar(new SatelliteRoll(0),shape,rings,moon));
        Assert.False(StartingWorldEnvironment.ArtificialStar(new SatelliteRoll(19),shape,rings,moon));
    }
    [Theory]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(10)]
    public void OtherSystemsCanGenerateEveryAvailableWorldCount(int capacity)
    {
        var random = new Random(729);
        var counts = Enumerable.Range(0, 1000)
            .Select(_ => StartingWorldEnvironment.WorldCount(random, false, capacity)).ToArray();
        Assert.All(counts, count => Assert.InRange(count, 1, capacity));
        Assert.Equal(Enumerable.Range(1, capacity), counts.Distinct().Order());
        Assert.All(counts, count => Assert.InRange(StartingWorldEnvironment.PrimaryWorldIndex(count), 0, count - 1));
    }

    [Fact]
    public void StarterSystemsKeepTheirExistingWorldCountRange()
    {
        var random = new Random(730);
        var counts = Enumerable.Range(0, 1000)
            .Select(_ => StartingWorldEnvironment.WorldCount(random, true, 10)).ToArray();
        Assert.All(counts, count => Assert.InRange(count, 4, 7));
        Assert.Equal(Enumerable.Range(4, 4), counts.Distinct().Order());
        Assert.Equal(0, StartingWorldEnvironment.PrimaryWorldIndex(1));
        Assert.Equal(1, StartingWorldEnvironment.PrimaryWorldIndex(2));
    }

    [Fact]
    public void OneFifthOfOrdinaryStarterRollsChooseMegastructures()
    {
        var random = new Random(722);
        var shapes = Enumerable.Range(0, 20000).Select(_ => StartingWorldEnvironment.Shape(random)).ToArray();
        Assert.InRange(shapes.Count(StartingWorldEnvironment.Megastructures.Contains), 3700, 4300);
        Assert.All(shapes, shape => Assert.True(shape is WorldMapShape.Planetoid ||
            StartingWorldEnvironment.Megastructures.Contains(shape)));
        foreach (var shape in StartingWorldEnvironment.Megastructures) Assert.Contains(shape, shapes);
        Assert.All(Enumerable.Range(0, 100).Select(_ => StartingWorldEnvironment.Shape(random, true)),
            shape => Assert.Contains(shape, StartingWorldEnvironment.Megastructures));
    }

    [Fact]
    public void MegastructuresInheritOrbitTemperatureExceptSubzeroAndInfernal()
    {
        foreach (var shape in StartingWorldEnvironment.Megastructures)
            foreach (var temperature in WorldTemperatureSettings.Levels)
                Assert.Equal(temperature is TemperatureBand.Subzero or TemperatureBand.Infernal
                        ? TemperatureBand.Temperate : temperature,
                    StartingWorldEnvironment.Temperature(shape, temperature));
        foreach (var temperature in WorldTemperatureSettings.Levels)
            Assert.Equal(temperature, StartingWorldEnvironment.Temperature(WorldMapShape.Planetoid, temperature));
    }

    [Fact]
    public void NaturalMegastructuresRarelyUseLargeAndMegaSizes()
    {
        foreach(var shape in StartingWorldEnvironment.Megastructures)
        {
            var sizes=Enumerable.Range(0,100).Select(i=>
                StartingWorldEnvironment.MegastructurePreset(new Draw(i,100),shape)).ToArray();
            Assert.Equal(2,sizes.Count(size=>size.Name=="Mega"));
            if(shape is WorldMapShape.RingWorld or WorldMapShape.ONeillCylinder)
            {
                Assert.Equal(8,sizes.Count(size=>size.Name=="Large"));
                Assert.Equal(3,sizes.Distinct().Count());
            }
            else Assert.Equal(2,sizes.Distinct().Count());
        }
    }

    [Fact]
    public void EngineeredStartersCanChooseFreezingThroughScorchingRegardlessOfOrbit()
    {
        TemperatureBand[] expected = [TemperatureBand.Freezing, TemperatureBand.Cold,
            TemperatureBand.Temperate, TemperatureBand.Hot, TemperatureBand.Scorching];
        foreach(var shape in StartingWorldEnvironment.Megastructures)
        foreach(var orbit in WorldTemperatureSettings.Levels)
        {
            var actual = Enumerable.Range(0, expected.Length).Select(i =>
                StartingWorldEnvironment.StarterTemperature(new Draw(i,expected.Length),shape,orbit)).ToArray();
            Assert.Equal(expected,actual);
        }
        foreach(var orbit in WorldTemperatureSettings.Levels)
            Assert.Equal(orbit,StartingWorldEnvironment.StarterTemperature(new Draw(-1),WorldMapShape.Planetoid,orbit));
        Assert.False(StartingWorldEnvironment.IsEngineeredStarterTemperature(TemperatureBand.Subzero));
        Assert.False(StartingWorldEnvironment.IsEngineeredStarterTemperature(TemperatureBand.Infernal));
    }

    // Each allowed draw must map to one distinct option, rather than clamping
    // several random values onto a preferred atmosphere, field or moisture.
    private sealed class Draw(int index, int? expectedCount = null) : Random
    {
        public override int Next(int maxValue)
        {
            if (expectedCount is { } count) Assert.Equal(count, maxValue);
            Assert.InRange(index, 0, maxValue - 1);
            return index;
        }
    }

    [Theory]
    [InlineData(AtmosphereKind.Normal)]
    [InlineData(AtmosphereKind.Thin)]
    public void AllLifeLevelsHaveEqualWeightWithNormalOrThinAtmosphere(AtmosphereKind atmosphere)
    {
        var expected = Enum.GetValues<LifeLevel>();
        var actual = Enumerable.Range(0, expected.Length)
            .Select(i => StartingWorldEnvironment.Life(new Draw(i, expected.Length), false, atmosphere)).ToArray();
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Fact]
    public void StarterMoistureFloorAllowsVeryLowButNeverNone()
    {
        Assert.Equal(WorldMoisture.VeryLow,StartingWorldEnvironment.MinimumStarterMoisture(WorldMoisture.None));
        foreach(var moisture in WorldMoistureSettings.Levels.Where(level=>level is not WorldMoisture.None))
            Assert.Equal(moisture,StartingWorldEnvironment.MinimumStarterMoisture(moisture));
    }
    [Fact]
    public void ThickAtmosphereChoosesSterileOrSimpleWithEqualWeight()
    {
        Assert.Equal(LifeLevel.Sterile, StartingWorldEnvironment.Life(new Draw(0, 2), false, AtmosphereKind.Thick));
        Assert.Equal(LifeLevel.Simple, StartingWorldEnvironment.Life(new Draw(1, 2), false, AtmosphereKind.Thick));
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    public void NoneAndTraceAtmospheresAlwaysGenerateSterileLife(AtmosphereKind atmosphere)
    {
        Assert.Equal(LifeLevel.Sterile, StartingWorldEnvironment.Life(new Draw(-1), false, atmosphere));
    }

    [Fact]
    public void EveryAtmosphereIncludingNoneAndThickHasOneEquallyWeightedDraw()
    {
        var expected = Enum.GetValues<AtmosphereKind>();
        var actual = Enumerable.Range(0, expected.Length)
            .Select(i => StartingWorldEnvironment.Atmosphere(new Draw(i), false)).ToArray();
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Fact]
    public void EveryMagneticFieldHasOneEquallyWeightedDraw()
    {
        var expected = Enum.GetValues<MagneticShielding>();
        var actual = Enumerable.Range(0, expected.Length)
            .Select(i => StartingWorldEnvironment.Shielding(new Draw(i), false)).ToArray();
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Theory]
    [InlineData(TemperatureBand.Subzero)]
    [InlineData(TemperatureBand.Freezing)]
    [InlineData(TemperatureBand.Cold)]
    [InlineData(TemperatureBand.Temperate)]
    [InlineData(TemperatureBand.Hot)]
    public void AllMoistureLevelsHaveOneEquallyWeightedDraw(TemperatureBand temperature)
    {
        var expected = Enum.GetValues<WorldMoisture>();
        var actual = Enumerable.Range(0, expected.Length)
            .Select(i => StartingWorldEnvironment.Moisture(new Draw(i), false, temperature)).ToArray();
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Fact]
    public void ScorchingChoosesOnlyDryMoistureLevelsWithoutClampingBias()
    {
        Assert.Equal(WorldMoisture.None, StartingWorldEnvironment.Moisture(new Draw(0), false, TemperatureBand.Scorching));
        Assert.Equal(WorldMoisture.VeryLow, StartingWorldEnvironment.Moisture(new Draw(1), false, TemperatureBand.Scorching));
        Assert.Equal(WorldMoisture.Low, StartingWorldEnvironment.Moisture(new Draw(2), false, TemperatureBand.Scorching));
        Assert.Equal(WorldMoisture.None, StartingWorldEnvironment.Moisture(new Draw(0), false, TemperatureBand.Infernal));
    }

    [Fact]
    public void DryGeneratedWorldsOnlyChooseSterileOrSimpleLife()
    {
        var random=new Random(42);
        var levels=Enumerable.Range(0,100).Select(_=>StartingWorldEnvironment.Life(random,false,AtmosphereKind.Normal,WorldMoisture.None)).ToHashSet();
        Assert.Equal(2,levels.Count);
        Assert.DoesNotContain(LifeLevel.Complex,levels);
    }

    [Fact]
    public void StarterKeepsNormalAtmosphereAndStrongShielding()
    {
        var random = new Draw(-1); // Starter defaults must not consume a random draw.
        Assert.Equal(AtmosphereKind.Normal, StartingWorldEnvironment.Atmosphere(random, true));
        Assert.Equal(MagneticShielding.Strong, StartingWorldEnvironment.Shielding(random, true));
        Assert.Equal(LifeLevel.Complex, StartingWorldEnvironment.Life(random, true, AtmosphereKind.Normal));
    }

    [Fact]
    public void RegeneratedStarterRandomizesAllSafeShieldingLevels()
    {
        var random = new Random(543);
        var levels = Enumerable.Range(0, 100).Select(_ => StartingWorldEnvironment.RegeneratedShielding(
            random, new RadiationSpectrum(10,10,10), WorldMapShape.Planetoid)).ToHashSet();
        Assert.True(levels.SetEquals(Enum.GetValues<MagneticShielding>()));
    }

    [Fact]
    public void RegeneratedStarterRejectsUnsafeFieldsAndIncludesParentProtection()
    {
        var exposure = new RadiationSpectrum(0,0,4000);
        var random = new Random(544);
        for(var i=0;i<100;i++)
            Assert.Equal(MagneticShielding.Strong, StartingWorldEnvironment.RegeneratedShielding(
                random, exposure, WorldMapShape.Planetoid));
        Assert.False(StartingWorldEnvironment.IsSafeStarterShielding(MagneticShielding.Weak,exposure,WorldMapShape.Planetoid));
        Assert.True(StartingWorldEnvironment.IsSafeStarterShielding(MagneticShielding.None,exposure,
            WorldMapShape.Planetoid,MagneticShielding.Strong));
        Assert.True(StartingWorldEnvironment.IsSafeStarterShielding(MagneticShielding.None,exposure,WorldMapShape.ShellWorld));
        Assert.True(StartingWorldEnvironment.IsSafeStarterShielding(MagneticShielding.None,exposure,WorldMapShape.ONeillCylinder));
    }

    [Fact]
    public void StarterMoistureIncludesVeryLowThroughHighWithEqualDraws()
    {
        var expected = new[] { WorldMoisture.VeryLow, WorldMoisture.Low, WorldMoisture.Normal, WorldMoisture.High };
        var actual = Enumerable.Range(0, expected.Length)
            .Select(i => StartingWorldEnvironment.Moisture(new Draw(i), true, TemperatureBand.Temperate)).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void InfernalWorldCanGenerateWithoutAtmosphere()
    {
        var world = WorldGenerator.Generate(new(new WorldPreset("Test", 96, 64), 42,
            Temperature: TemperatureBand.Infernal, Atmosphere: AtmosphereKind.None));
        Assert.Equal(AtmosphereKind.None, world.Atmosphere);
        Assert.Equal(TemperatureBand.Infernal, world.EffectiveTemperature);
        Assert.Equal(WorldMoisture.None, world.MoistureLevel);
    }
}
