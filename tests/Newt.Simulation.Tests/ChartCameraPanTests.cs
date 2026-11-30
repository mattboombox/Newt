using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class ChartCameraPanTests
{
    [Fact]
    public void PanEasesBetweenEndpointsAndStopsAtDestination()
    {
        var pan = new ChartCameraPan(new(0, 0), new(100, 20));
        Assert.Equal(Vector2.Zero, pan.Advance(0));
        var quarter = pan.Advance(ChartCameraPan.Duration / 4);
        Assert.InRange(quarter.X, 0.01f, 24.99f);
        var halfway = pan.Advance(ChartCameraPan.Duration / 4);
        Assert.Equal(new Vector2(50, 10), halfway);
        Assert.False(pan.Finished);
        Assert.Equal(new Vector2(100, 20), pan.Advance(10));
        Assert.True(pan.Finished);
        Assert.Equal(new Vector2(100, 20), pan.Advance(1));
    }

    [Fact]
    public void PanningIsIndependentOfFrameRate()
    {
        var oneStep = new ChartCameraPan(new(8, 2), new(91, 57));
        var severalSteps = new ChartCameraPan(new(8, 2), new(91, 57));
        var expected = oneStep.Advance(0.3f);
        Vector2 actual = default;
        for (var i = 0; i < 3; i++) actual = severalSteps.Advance(0.1f);
        Assert.InRange(Vector2.Distance(expected, actual), 0, 0.0001f);
    }

    [Theory]
    [InlineData(98, 2, 102)]
    [InlineData(2, 98, -2)]
    public void WrappedPansTakeTheShortRouteAcrossTheSeam(float start, float target, float endpoint)
    {
        var pan = new ChartCameraPan(new(start, 3), new(target, 3), wrapWidth: 100);
        var middle = pan.Advance(ChartCameraPan.Duration / 2);
        Assert.Equal((start + endpoint) / 2, middle.X);
        Assert.Equal(endpoint, pan.Advance(ChartCameraPan.Duration).X);
    }

    [Fact]
    public void UnwrappedPansKeepTheDirectMapRoute()
    {
        var pan = new ChartCameraPan(new(98, 3), new(2, 3));
        Assert.Equal(50, pan.Advance(ChartCameraPan.Duration / 2).X);
    }

    [Fact]
    public void PlanetoidPanFollowsTheSurfaceAndReachesTheSelectedAtlasTile()
    {
        const int width = 48;
        Vector2 start = new(5.5f, 5.5f), target = new(40.5f, 23.5f);
        var pan = new ChartCameraPan(start, target, planetWidth: width);
        var startUp = PlanetoidGeometry.Frame(start.X, start.Y, width).Up;
        var targetUp = PlanetoidGeometry.Frame(target.X, target.Y, width).Up;
        var expected = Vector3.Normalize(startUp + targetUp);
        var mid = pan.Advance(ChartCameraPan.Duration / 2);
        var actual = PlanetoidGeometry.Frame(mid.X, mid.Y, width).Up;
        Assert.InRange(Vector3.Distance(expected, actual), 0, 0.0001f);
        Assert.Equal(target, pan.Advance(ChartCameraPan.Duration));
    }
}
