using Newt.Game;
using System.Numerics;

namespace Newt.Simulation.Tests;

public sealed class SkyVisualsTests
{
    [Theory]
    [InlineData(1,false,true,1)]
    [InlineData(-1,false,true,.05f)]
    [InlineData(-1,true,true,1)]
    [InlineData(-1,false,false,1)]
    public void OrbitingArtificialSunOnlyDimsAtNightWithALuminousHost(float elevation,bool darkHost,bool cycling,float expected)
        =>Assert.Equal(expected,SkyVisuals.OrbitingArtificialSunBrightness(elevation,darkHost,cycling),5);
    [Theory]
    [InlineData(0f,1f)]
    [InlineData(.1f,1f)]
    [InlineData(.4f,0f)]
    [InlineData(.5f,0f)]
    [InlineData(1f,1f)]
    public void ArtificialSunHasFullDaylightAndSwitchesOffAtNight(float phase,float expected)
        =>Assert.Equal(expected,SkyVisuals.ArtificialSunBrightness(phase),5);
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0.25f, 0.67f)]
    [InlineData(0.5f, 0.34f)]
    [InlineData(0.75f, 0.67f)]
    [InlineData(1f, 1f)]
    public void InternalLightingSmoothlyCyclesWithoutSolarElevation(float phase, float expected)
    {
        Assert.InRange(SkyVisuals.InternalLightBrightness(phase), expected - 0.0001f, expected + 0.0001f);
    }

    [Fact]
    public void SkyWorldsKeepOriginalColorsAtNightAndGetAStrongDayTint()
    {
        Assert.Equal(Vector3.One, SkyVisuals.SkyWorldTint(Vector3.Zero));
        Assert.Equal(Vector3.One, SkyVisuals.SkyWorldTint(new Vector3(0.03f, 0.06f, 0.15f)));
        var day = SkyVisuals.SkyWorldTint(new Vector3(0.35f, 0.65f, 1));
        Assert.True(day.Z > day.Y && day.Y > day.X);
        Assert.InRange(day.X, 0.51f, 0.52f);
        Assert.InRange(day.Y, 0.73f, 0.74f);
        Assert.Equal(1f, day.Z);
    }

    [Theory]
    [InlineData(0f, false, 1f)]
    [InlineData(0.1f, false, 0.5f)]
    [InlineData(0.2f, false, 0f)]
    [InlineData(1f, false, 0f)]
    [InlineData(0f, true, 0f)]
    [InlineData(0.55f, true, 0f)]
    [InlineData(0.775f, true, 0.5f)]
    [InlineData(1f, true, 1f)]
    public void DaylightFadesBeforeTransitionEndpoints(float progress, bool visiting, float expected)
    {
        Assert.InRange(SkyVisuals.TravelDaylight(progress, visiting), expected - 0.0001f, expected + 0.0001f);
    }

    [Fact]
    public void LargeStarColorsAreSubtleAndSmallStarColorsAreWeaker()
    {
        var hues = new HashSet<Vector3>();
        for (var i = 0; i < 4; i++)
        {
            var large = SkyVisuals.StarTint(i, true);
            var small = SkyVisuals.StarTint(i, false);
            hues.Add(large);
            foreach (var component in new[] { large.X, large.Y, large.Z }) Assert.InRange(component, 0.68f, 1f);
            Assert.True(Vector3.Distance(large, Vector3.One) > 0.15f);
            foreach (var component in new[] { small.X, small.Y, small.Z }) Assert.InRange(component, 0.96f, 1f);
            Assert.True(Vector3.Distance(small, Vector3.One) < Vector3.Distance(large, Vector3.One));
            Assert.Equal(large, SkyVisuals.StarTint(i + 4, true));
        }
        Assert.Equal(4, hues.Count);
    }
    [Fact]
    public void CylinderLightRodTracksDayAndNightSmoothly()
    {
        Assert.Equal(1f,SkyVisuals.CylinderRodBrightness(0),5);
        Assert.Equal(0.05f,SkyVisuals.CylinderRodBrightness(0.5f),5);
        Assert.Equal(SkyVisuals.CylinderRodBrightness(0.25f),SkyVisuals.CylinderRodBrightness(0.75f),5);
        var previous=SkyVisuals.CylinderRodBrightness(0);
        for(var step=1;step<=50;step++)
        {
            var brightness=SkyVisuals.CylinderRodBrightness(step/100f);
            Assert.True(brightness<=previous+0.00001f);Assert.InRange(brightness,0.05f,1f);previous=brightness;
        }
    }
}
