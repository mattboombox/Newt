using Newt.Game;
using System.Numerics;

namespace Newt.Simulation.Tests;

public sealed class SkyVisualsTests
{
    [Fact]
    public void SkyWorldsKeepOriginalColorsAtNightAndGetOnlyASubtleDayTint()
    {
        Assert.Equal(Vector3.One, SkyVisuals.SkyWorldTint(Vector3.Zero));
        Assert.Equal(Vector3.One, SkyVisuals.SkyWorldTint(new Vector3(0.03f, 0.06f, 0.15f)));
        var day = SkyVisuals.SkyWorldTint(new Vector3(0.35f, 0.65f, 1));
        Assert.True(day.Z > day.Y && day.Y > day.X);
        foreach (var channel in new[] { day.X, day.Y, day.Z }) Assert.InRange(channel, 0.84f, 1);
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
            foreach (var component in new[] { large.X, large.Y, large.Z }) Assert.InRange(component, 0.94f, 1f);
            foreach (var component in new[] { small.X, small.Y, small.Z }) Assert.InRange(component, 0.98f, 1f);
            Assert.True(Vector3.Distance(small, Vector3.One) < Vector3.Distance(large, Vector3.One));
            Assert.Equal(large, SkyVisuals.StarTint(i + 4, true));
        }
        Assert.Equal(4, hues.Count);
    }
}
