using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class ItemDropMotionTests
{
    [Theory]
    [InlineData(4f, 4f)]
    [InlineData(4f, 1f)]
    [InlineData(4f, -8f)]
    public void ItemsReachTheBedBeforeFading(float surface, float bed)
    {
        var motion = new ItemDropMotion(0.7f, 0.9f, 3, surface, surface, bed);
        Assert.Equal(bed, motion.Height(motion.LandingTime), 5);
        Assert.Equal(bed, motion.Height(motion.Lifetime - 0.1f), 5);
        Assert.Equal(1, motion.Opacity(motion.LandingTime));
        Assert.Equal(0, motion.Opacity(motion.Lifetime));
        if (bed < surface)
        {
            var halfway = motion.FlightSeconds + motion.SinkSeconds / 2;
            Assert.InRange(motion.Height(halfway), bed + 0.01f, surface - 0.01f);
        }
    }

    [Fact]
    public void LandingRotationRemainsFixedAfterFlight()
    {
        var motion = new ItemDropMotion(0.6f, 1, -5, 4, 4, 1);
        Assert.Equal(2.3f, motion.Rotation(motion.FlightSeconds, 2.3f));
        Assert.Equal(2.3f, motion.Rotation(motion.Lifetime, 2.3f));
        Assert.NotEqual(2.3f, motion.Rotation(0.2f, 2.3f));
    }
}
