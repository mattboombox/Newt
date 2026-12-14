using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class InactivityAutoSpeedTests
{
    [Fact]
    public void EnablesOnlyAfterTwoMinutes()
    {
        var idle=new InactivityAutoSpeed();
        Assert.False(idle.Advance(119,true,false));
        Assert.True(idle.Advance(1,true,false));
    }
    [Fact]
    public void InputRestartsTheIdlePeriod()
    {
        var idle=new InactivityAutoSpeed();idle.Advance(119,true,false);
        Assert.False(idle.Advance(1,true,true));
        Assert.False(idle.Advance(119,true,false));
        Assert.True(idle.Advance(1,true,false));
    }
    [Fact]
    public void PausesAndMenusDoNotAccumulateIdleTime()
    {
        var idle=new InactivityAutoSpeed();idle.Advance(119,true,false);
        Assert.False(idle.Advance(600,false,false));
        Assert.False(idle.Advance(119,true,false));
        Assert.True(idle.Advance(1,true,false));
    }
    [Fact]
    public void EnablingAutoPreservesItsMinimumRate()
    {
        var idle=new InactivityAutoSpeed();var guard=new SimulationSpeedGuard{Enabled=false};
        if(idle.Advance(120,true,false))guard.Enabled=true;
        Assert.True(guard.Enabled);Assert.True(guard.GetRate(0.125)>=0.25);
    }
}
