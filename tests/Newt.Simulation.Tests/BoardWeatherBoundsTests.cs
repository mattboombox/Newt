using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class BoardWeatherBoundsTests
{
    [Theory]
    [InlineData(0f, 0f, true)]
    [InlineData(79.99f, 47.99f, true)]
    [InlineData(-0.01f, 24f, false)]
    [InlineData(80f, 24f, false)]
    [InlineData(40f, -0.01f, false)]
    [InlineData(40f, 48f, false)]
    [InlineData(-80f, 24f, false)]
    [InlineData(160f, 24f, false)]
    public void RainCannotUseWrappedCopiesBeyondBoardEdges(float x, float z, bool expected)
    {
        Assert.Equal(expected, WeatherVisuals.WithinBoard(x, z, 80, 48));
    }
}
