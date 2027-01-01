using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class FlightLockTests
{
    [Theory]
    [InlineData(1,0,0)]
    [InlineData(0,0,1)]
    [InlineData(0,1,0)]
    public void LockTurnsGraduallyIncludingTargetsDirectlyBehind(float x,float y,float z)
    {
        var target=new Vector3(x,y,z);var forward=-Vector3.UnitZ;var up=Vector3.UnitY;
        var first=SystemFlightGeometry.AimAt(forward,up,target,.1f);
        Assert.InRange(MathF.Acos(Math.Clamp(Vector3.Dot(forward,first.Forward),-1,1)),0,.251f);
        for(var step=0;step<30;step++)
        {
            var next=SystemFlightGeometry.AimAt(forward,up,target,.1f);
            forward=next.Forward;up=next.Up;
            Assert.True(float.IsFinite(forward.Length()));
            Assert.Equal(1,forward.Length(),5);Assert.Equal(1,up.Length(),5);
            Assert.InRange(Math.Abs(Vector3.Dot(forward,up)),0,.00001f);
        }
        Assert.True(Vector3.Distance(target,forward)<.0001f);
    }
    [Fact]
    public void CoincidentTargetDoesNotCorruptTheFlightFrame()
    {
        var frame=SystemFlightGeometry.AimAt(-Vector3.UnitZ,Vector3.UnitX,Vector3.Zero,.1f);
        Assert.Equal(-Vector3.UnitZ,frame.Forward);Assert.Equal(Vector3.UnitX,frame.Up);
    }
    [Fact]
    public void FlameReleaseFadesThenExpiresAndRepressRespondsImmediately()
    {
        var power=SystemFlightGeometry.FadeFlame(0,1.5f,.016f);
        Assert.Equal(1.5f,power);
        var released=SystemFlightGeometry.FadeFlame(power,0,.016f);
        Assert.InRange(released,.001f,power-.001f);
        Assert.Equal(1,SystemFlightGeometry.FadeFlame(released,1,.016f));
        for(var frame=0;frame<30;frame++)released=SystemFlightGeometry.FadeFlame(released,0,.016f);
        Assert.Equal(0,released);
    }
    [Fact]
    public void LeadInterceptsALaterallyMovingTargetInsteadOfItsOldPosition()
    {
        var offset=new Vector3(10,0,0);var velocity=new Vector3(0,0,1);
        var time=SystemFlightGeometry.InterceptTime(offset,velocity,3);
        var lead=offset+velocity*time;
        Assert.Equal(lead.Length()/3,time,4);
        Assert.True(lead.Z>0);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GuidanceReachesAnOrbitingWorldDespiteInitialSidewaysMomentum(bool boosted)
    {
        const float dt=.016f,radius=.3f;
        Vector3 Target(float t)=>new(MathF.Cos(t*.06f)*8,0,MathF.Sin(t*.06f)*8);
        var position=new Vector3(-12,1,0);var velocity=new Vector3(0,0,3);var reached=false;
        for(var frame=0;frame<10000;frame++)
        {
            var t=frame*dt;var target=Target(t);var nextTarget=Target(t+dt);
            var thrust=SystemFlightGeometry.LockGuidanceThrust(target-position,velocity,(nextTarget-target)/dt,
                boosted?SystemFlightGeometry.BoostFlightAcceleration:SystemFlightGeometry.FlightAcceleration,boosted?15:6);
            var next=SystemFlightGeometry.Advance(position,velocity,thrust,dt,boosted,false);
            if(SystemFlightGeometry.EntryFraction(position-target,next.Position-nextTarget,Vector3.Zero,radius) is not null){reached=true;break;}
            position=next.Position;velocity=next.Velocity;
        }
        Assert.True(reached);
    }
    [Fact]
    public void RelativeSweepFindsAWorldPassingAcrossTheShipsPosition()
    {
        var ship=Vector3.Zero;var before=new Vector3(-1,0,0);var after=new Vector3(1,0,0);
        Assert.NotNull(SystemFlightGeometry.EntryFraction(ship-before,ship-after,Vector3.Zero,.2f));
    }
    [Fact]
    public void ShiftDoesNotIncreaseBraking()
    {
        var normal=SystemFlightGeometry.Advance(Vector3.Zero,new(9,0,0),Vector3.Zero,.1f,false,true);
        var shifted=SystemFlightGeometry.Advance(Vector3.Zero,new(9,0,0),Vector3.Zero,.1f,true,true);
        Assert.Equal(normal,shifted);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AutomaticBrakingEntersMovingWorldGentlyFromHighSpeed(bool boosted)
    {
        const float dt=.016f,radius=.3f;var targetVelocity=new Vector3(.1f,0,.1f);
        var position=new Vector3(-25,0,0);var velocity=new Vector3(15,0,2);var reached=false;
        for(var frame=0;frame<10000;frame++)
        {
            var target=targetVelocity*(frame*dt);var nextTarget=target+targetVelocity*dt;
            var thrust=SystemFlightGeometry.LockGuidanceThrust(target-position,velocity,targetVelocity,
                SystemFlightGeometry.FlightAcceleration,boosted?15:6);
            var moved=SystemFlightGeometry.Advance(position,velocity,thrust,dt,boosted,false);
            var braked=SystemFlightGeometry.BrakeLockedApproach(nextTarget-moved.Position,moved.Velocity,targetVelocity,radius,
                SystemFlightGeometry.FlightAcceleration,dt);
            var next=moved.Position+(braked-moved.Velocity)*(dt*.5f);
            if(SystemFlightGeometry.EntryFraction(position-target,next-nextTarget,Vector3.Zero,radius) is not null)
            {
                Assert.InRange((braked-targetVelocity).Length(),0,1);
                reached=true;break;
            }
            position=next;velocity=braked;
        }
        Assert.True(reached);
    }
    [Fact]
    public void ApproachBrakingPreservesWorldVelocityAndDoesNotStopGentleEntry()
    {
        var targetVelocity=new Vector3(1,0,1);var relative=new Vector3(.1f,0,0);
        Assert.Equal(targetVelocity+relative,SystemFlightGeometry.BrakeLockedApproach(Vector3.UnitX*.31f,
            targetVelocity+relative,targetVelocity,.3f,.45f,.016f));
        var fast=SystemFlightGeometry.BrakeLockedApproach(Vector3.UnitX, targetVelocity+Vector3.UnitX*10,targetVelocity,.3f,.45f,.016f);
        Assert.InRange(fast.X-targetVelocity.X,.15f,10);Assert.Equal(targetVelocity.Z,fast.Z);
    }
    [Fact]
    public void LateralLockCorrectionNeedsNoForwardThrustAndPreservesClosingSpeed()
    {
        var offset=Vector3.UnitX*10;var targetVelocity=new Vector3(.2f,0,.5f);
        var velocity=targetVelocity+new Vector3(2,1,3);
        for(var frame=0;frame<900;frame++)
        {
            var correction=SystemFlightGeometry.LockLateralThrust(offset,velocity,targetVelocity);
            Assert.InRange(Math.Abs(Vector3.Dot(correction,Vector3.UnitX)),0,.00001f);
            velocity=SystemFlightGeometry.Advance(Vector3.Zero,velocity,correction,.016f,false,false).Velocity;
        }
        Assert.Equal(2.2f,velocity.X,4);
        Assert.InRange(Math.Abs(velocity.Y-targetVelocity.Y),0,.1f);
        Assert.InRange(Math.Abs(velocity.Z-targetVelocity.Z),0,.1f);
    }
    [Fact]
    public void MatchingOrbitalVelocityOrCoincidentTargetNeedsNoLateralAdjustment()
    {
        var velocity=new Vector3(.1f,0,.5f);
        Assert.Equal(Vector3.Zero,SystemFlightGeometry.LockLateralThrust(Vector3.UnitX,velocity,velocity));
        Assert.Equal(Vector3.Zero,SystemFlightGeometry.LockLateralThrust(Vector3.Zero,velocity,Vector3.Zero));
    }
}
