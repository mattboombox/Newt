using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class SkyBoundaryFadeTests
{
    private static readonly Vector3 Day = new Vector3(90, 170, 235) / 255;

    [Theory]
    [InlineData(-0.1f, 5, 10, true)]
    [InlineData(80, 5, 10, true)]
    [InlineData(40, 5, -0.1f, true)]
    [InlineData(40, 5, 48, true)]
    [InlineData(40, -0.1f, 24, true)]
    [InlineData(40, 5, 24, false)]
    public void BoardEdgesAndUndersideEnterSpace(float x, float y, float z, bool outside) =>
        Assert.Equal(outside, ThreeDGeometry.BoardSpaceView(80,48,x,y,z));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrossingFadesOverTimeEvenWithoutFurtherMovement(bool startsOutside)
    {
        var fade = new SkyBoundaryFade();
        var initial = startsOutside ? Vector3.Zero : Day;
        var destination = startsOutside ? Day : Vector3.Zero;
        fade.Sample(startsOutside, initial, startsOutside ? 1 : 0, 0, 0);
        var crossed = fade.Sample(!startsOutside, destination, startsOutside ? 0 : 1, 0, 1);
        Assert.Equal(initial, crossed.Sky);
        var halfway = fade.Sample(!startsOutside, destination, startsOutside ? 0 : 1, 0, 1.4);
        Assert.NotEqual(initial, halfway.Sky);
        Assert.NotEqual(destination, halfway.Sky);
        var completed = fade.Sample(!startsOutside, destination, startsOutside ? 0 : 1, 0, 1.8);
        Assert.Equal(destination, completed.Sky);
    }

    [Fact]
    public void ReversingAtTheWallDoesNotSnapTheSky()
    {
        var fade = new SkyBoundaryFade();
        fade.Sample(false, Day, 0, 0.5f, 0);
        fade.Sample(true, Vector3.Zero, 1, 0, 1);
        var halfway = fade.Sample(true, Vector3.Zero, 1, 0, 1.4);
        Assert.Equal(halfway, fade.Sample(false, Day, 0, 0.5f, 1.4));
        var returned = fade.Sample(false, Day, 0, 0.5f, 2.2);
        Assert.Equal(Day, returned.Sky);
        Assert.Equal(0, returned.Space);
        Assert.Equal(0.5f, returned.Twilight);
    }

    [Fact]
    public void NewViewStartsAtItsCurrentSkyWithoutAFlash()
    {
        var fade = new SkyBoundaryFade();
        Assert.Equal(Vector3.Zero, fade.Sample(true, Vector3.Zero, 1, 0, 12).Sky);
    }

    [Fact]
    public void TransitionDependsOnElapsedTimeRatherThanNumberOfFrames()
    {
        var frequent = new SkyBoundaryFade();
        var sparse = new SkyBoundaryFade();
        frequent.Sample(false, Day, 0, 0, 0);
        sparse.Sample(false, Day, 0, 0, 0);
        frequent.Sample(true, Vector3.Zero, 1, 0, 1);
        sparse.Sample(true, Vector3.Zero, 1, 0, 1);
        for (var frame = 1; frame < 24; frame++)
            frequent.Sample(true, Vector3.Zero, 1, 0, 1 + frame / 60d);
        Assert.Equal(sparse.Sample(true, Vector3.Zero, 1, 0, 1.4),
            frequent.Sample(true, Vector3.Zero, 1, 0, 1.4));
    }
}
