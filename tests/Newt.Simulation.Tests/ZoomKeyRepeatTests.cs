using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class ZoomKeyRepeatTests
{
    [Fact]
    public void TapStepsOnceAndHoldRepeatsAfterDelay()
    {
        var keys = new ZoomKeyRepeat(0.25, 0.075);
        Assert.Equal(1, keys.Advance(false, true, 0));
        Assert.Equal(0, keys.Advance(false, true, 0.20));
        Assert.Equal(1, keys.Advance(false, true, 0.06));
        Assert.Equal(0, keys.Advance(false, true, 0.06));
        Assert.Equal(1, keys.Advance(false, true, 0.01));
        Assert.Equal(0, keys.Advance(false, false, 0.1));
        Assert.Equal(1, keys.Advance(false, true, 0.01));
    }

    [Fact]
    public void ReversingStepsImmediatelyAndOpposingKeysCancel()
    {
        var keys = new ZoomKeyRepeat(0.25, 0.075);
        Assert.Equal(-1, keys.Advance(true, false, 0));
        Assert.Equal(-1, keys.Advance(true, false, 0.3));
        Assert.Equal(1, keys.Advance(false, true, 0.01));
        Assert.Equal(0, keys.Advance(true, true, 0.5));
        Assert.Equal(-1, keys.Advance(true, false, 0.01));
    }
}
