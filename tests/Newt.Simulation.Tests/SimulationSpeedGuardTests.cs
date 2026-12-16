using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class SimulationSpeedGuardTests
{
    private const double Step = 1d / 20, Frame = 1d / 60;

    private static void Run(SimulationSpeedGuard guard, double tickCost, double seconds,
        double frame = Frame, bool runningSlowly = false)
    {
        var pending = 0d;
        for (var elapsed = 0d; elapsed < seconds; elapsed += frame)
        {
            pending += guard.GetRate(1) * frame / Step;
            var ticks = (int)pending;
            pending -= ticks;
            guard.ObserveFrame(frame, ticks * tickCost, ticks, Step, runningSlowly: runningSlowly);
        }
    }

    [Fact]
    public void EmptyWorldCapsAutoSpeedButPreservesManualAndSlowerRates()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.0001, 15);
        Assert.Equal(32, guard.GetRate(32, 1));
        Assert.Equal(1, guard.GetRate(32, 0));
        Assert.Equal(32, guard.GetRate(32, 1));
        guard.Enabled = false;
        Assert.Equal(32, guard.GetRate(32, 0));
        guard.Enabled = true;
        Run(guard, 0.1, 15);
        Assert.Equal(0.25, guard.GetRate(32, 0));
    }

    [Fact]
    public void EnablingStartsAtNormalSpeedToMeasureBeforeAccelerating()
    {
        var guard = new SimulationSpeedGuard { Enabled = false };
        Assert.Equal(32, guard.GetRate(32));
        guard.Enabled = true;
        Assert.Equal(1, guard.GetRate(32));
    }

    [Theory]
    [InlineData(0.0001, 32)]
    [InlineData(0.001, 32)]
    [InlineData(0.01, 2)]
    [InlineData(0.02, 1)]
    [InlineData(0.1, 0.25)]
    public void SelectsSustainableRateFromMeasuredTickCost(double tickCost, double expected)
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, tickCost, 15);
        Assert.Equal(expected, guard.GetRate(1));
    }

    [Fact]
    public void IncreasedCostReducesSpeedAndRecoveryRequiresSustainedHeadroom()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.001, 12);
        Assert.Equal(32, guard.GetRate(1));
        Run(guard, 0.02, 4);
        Assert.Equal(1, guard.GetRate(1));
        Run(guard, 0.001, 1);
        Assert.Equal(1, guard.GetRate(1));
        Run(guard, 0.001, 18);
        Assert.Equal(32, guard.GetRate(1));
    }

    [Fact]
    public void RepeatedBudgetOverrunsCutSpeedButAnIsolatedOverrunDoesNot()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.0001, 12);
        Assert.Equal(32, guard.GetRate(1));
        guard.ObserveFrame(Frame, 0.012, 8, Step, budgetLimited: true);
        Assert.Equal(32, guard.GetRate(1));
        guard.ObserveFrame(Frame, 0.012, 8, Step, budgetLimited: true);
        Assert.Equal(32, guard.GetRate(1));
        guard.ObserveFrame(Frame, 0.012, 8, Step, budgetLimited: true);
        Assert.Equal(16, guard.GetRate(1));
        Run(guard, 0.0001, 1.5);
        Assert.True(guard.GetRate(1) <= 16);
        Run(guard, 0.0001, 3);
        Assert.Equal(32, guard.GetRate(1));
    }

    [Fact]
    public void SustainedSlowFramesWithSimulationLoadReduceSpeed()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.0001, 12);
        Run(guard, 0.001, 2, frame: 1d / 20, runningSlowly: true);
        Assert.True(guard.GetRate(1) < 32);
    }

    [Fact]
    public void RenderingPressureAloneDoesNotKeepHalvingSimulationSpeed()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.0001, 12);
        for (var frame = 0; frame < 120; frame++)
            guard.ObserveFrame(1d / 30, 0, 0, Step, runningSlowly: true);
        Assert.Equal(32, guard.GetRate(1));
    }

    [Fact]
    public void OneSlowFrameDoesNotCollapseSpeed()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.001, 12);
        guard.ObserveFrame(0.05, 0.03, 5, Step, runningSlowly: true);
        Run(guard, 0.001, 1);
        Assert.Equal(32, guard.GetRate(1));
    }

    [Fact]
    public void ModerateFrameSlowdownIsAllowedEvenWhenFrameworkReportsRunningSlowly()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.001, 15);
        Assert.Equal(32, guard.GetRate(1));
        Run(guard, 0.001, 5, frame: 1d / 40, runningSlowly: true);
        Assert.Equal(32, guard.GetRate(1));
    }

    [Fact]
    public void UpdateBudgetAllowsAFullTargetFrameOfSimulationWork()
    {
        Assert.InRange(SimulationSpeedGuard.UpdateBudgetSeconds(Frame), 0.016, 0.017);
        Assert.Equal(0.025, SimulationSpeedGuard.UpdateBudgetSeconds(1d / 30));
    }

    [Theory]
    [InlineData(0.125)]
    [InlineData(0.25)]
    [InlineData(1)]
    [InlineData(32)]
    public void DisabledAutoSpeedHonorsManualSelectionAndIgnoresMeasurements(double rate)
    {
        var guard = new SimulationSpeedGuard { Enabled = false };
        guard.ObserveFrame(0.1, 1, 1, Step, budgetLimited: true, runningSlowly: true);
        Assert.Equal(rate, guard.GetRate(rate));
        Assert.False(guard.AutomaticallyReduced);
    }

    [Fact]
    public void NoSimulationTicksAndLongSuspensionsDoNotCauseAcceleration()
    {
        var guard = new SimulationSpeedGuard();
        for (var frame = 0; frame < 600; frame++) guard.ObserveFrame(Frame, 0, 0, Step);
        guard.ObserveFrame(10, 10, 1, Step, runningSlowly: true);
        Assert.Equal(1, guard.GetRate(1));
    }

    [Fact]
    public void ResetDiscardsMeasurementsForNewWorld()
    {
        var guard = new SimulationSpeedGuard();
        Run(guard, 0.1, 2);
        Assert.Equal(0.25, guard.GetRate(1));
        guard.Reset();
        Assert.Equal(1, guard.GetRate(1));
        Run(guard, 0.0001, 12);
        Assert.Equal(32, guard.GetRate(1));
        Assert.False(guard.AutomaticallyReduced);
    }

    [Fact]
    public void InvalidTimingSamplesAreIgnored()
    {
        var guard = new SimulationSpeedGuard();
        guard.ObserveFrame(double.NaN, 1, 1, Step);
        guard.ObserveFrame(Frame, double.NaN, 1, Step);
        guard.ObserveFrame(-1, 1, 1, Step);
        guard.ObserveFrame(Frame, 1, -1, Step);
        Assert.Equal(1, guard.GetRate(1));
    }

}
