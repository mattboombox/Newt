using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class StartingWorldEnvironmentTests
{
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
    public void StarterKeepsNormalAtmosphereAndMoistureAndStrongShielding()
    {
        var random = new Draw(-1); // Starter defaults must not consume a random draw.
        Assert.Equal(AtmosphereKind.Normal, StartingWorldEnvironment.Atmosphere(random, true));
        Assert.Equal(MagneticShielding.Strong, StartingWorldEnvironment.Shielding(random, true));
        Assert.Equal(WorldMoisture.Normal, StartingWorldEnvironment.Moisture(random, true, TemperatureBand.Temperate));
        Assert.Equal(LifeLevel.Complex, StartingWorldEnvironment.Life(random, true, AtmosphereKind.Normal));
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
