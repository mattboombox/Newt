using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class SystemFlightGeometryTests
{
    [Fact]
    public void DepartureMovesOutwardEvenIfTheLastSurfaceVelocityPointedBackAtTheWorld()
    {
        var departure=SystemFlightGeometry.Departure(Vector3.Zero,Vector3.UnitZ*10,-Vector3.UnitZ*100,1,0);
        Assert.True(Vector3.Dot(departure.Position,departure.Velocity)>0);
        Assert.False(SystemFlightGeometry.DepartureWorldCleared(departure.Position,1));
        Assert.True(SystemFlightGeometry.DepartureWorldCleared(Vector3.UnitZ*2.01f,1));
    }
    [Fact]
    public void GalacticDepartureUsesAnOuterBoundaryAndStartsOutsideItsSourceMarker()
    {
        var boundary=SystemFlightGeometry.SystemExitDistance([3,8,13,48]);
        Assert.True(boundary>48);Assert.Equal(60,boundary);
        var center=new Vector3(50,20,-10);
        var position=SystemFlightGeometry.GalaxyDeparture(center,new(100,0,0),1.25f);
        Assert.True(Vector3.Distance(position,center)>1.25f);
        Assert.Equal(center+Vector3.UnitX*3.75f,position);
        Assert.True(float.IsFinite(SystemFlightGeometry.GalaxyDeparture(center,Vector3.Zero,1.25f).Length()));
    }
    [Theory]
    [InlineData(.05f)]
    [InlineData(.5f)]
    public void DepartureStartsBesideImageWithGentleMomentum(float radius)
    {
        var center=new Vector3(10,20,30);
        var departure=SystemFlightGeometry.Departure(center,center+Vector3.UnitZ*100,new(0,0,100),radius,0);
        Assert.Equal(radius*1.37f,Vector3.Distance(center,departure.Position),4);
        Assert.InRange(departure.Velocity.Length(),0,radius*.00001001f);
        Assert.True(departure.Velocity.Z>0);
    }
    [Fact]
    public void ThirdPersonDepartureLeavesRoomForTheChaseCamera()
    {
        var departure=SystemFlightGeometry.Departure(Vector3.Zero,Vector3.UnitZ*100,Vector3.Zero,1,.4f);
        Assert.Equal(1.75f,departure.Position.Z,5);
        Assert.True(departure.Position.Z-.4f>1);
        Assert.Equal(Vector3.Zero,departure.Velocity);
    }
    [Fact]
    public void OppositeRollInputsCancelAndPreserveTheViewAxis()
    {
        var forward=-Vector3.UnitZ;var up=SystemFlightGeometry.RollUp(forward,Vector3.UnitY,.4f);
        Assert.True(MathF.Abs(Vector3.Dot(forward,up))<.00001f);
        Assert.True(Vector3.Distance(up,Vector3.UnitY)>.1f);
        Assert.True(Vector3.Distance(SystemFlightGeometry.RollUp(forward,up,-.4f),Vector3.UnitY)<.00001f);
    }
    [Fact]
    public void CoastingPreservesMomentum()
    {
        var velocity=new Vector3(2,-3,4);var position=new Vector3(5,6,7);
        var step=SystemFlightGeometry.Advance(position,velocity,Vector3.Zero,.1f,false,false);
        Assert.Equal(velocity,step.Velocity);Assert.True(Vector3.Distance(position+velocity*.1f,step.Position)<.00001f);
    }
    [Fact]
    public void ThrustAndBrakingChangeVelocityGradually()
    {
        var step=SystemFlightGeometry.Advance(Vector3.Zero,Vector3.UnitX,Vector3.UnitZ,.1f,false,false);
        Assert.Equal(1,step.Velocity.X);Assert.True(step.Velocity.Z>0);
        var braked=SystemFlightGeometry.Advance(step.Position,step.Velocity,Vector3.Zero,.1f,false,true);
        Assert.True(braked.Velocity.Length()<step.Velocity.Length());Assert.True(braked.Velocity.Length()>0);
    }
    [Fact]
    public void BoostAllowsFasterTravelAndDiagonalThrustIsNormalized()
    {
        var normal=SystemFlightGeometry.Advance(Vector3.Zero,Vector3.Zero,Vector3.UnitX,.1f,false,false);
        var boosted=SystemFlightGeometry.Advance(Vector3.Zero,Vector3.Zero,Vector3.UnitX,.1f,true,false);
        var diagonal=SystemFlightGeometry.Advance(Vector3.Zero,Vector3.Zero,new(1,1,1),.1f,false,false);
        Assert.True(boosted.Velocity.Length()>normal.Velocity.Length());
        Assert.Equal(normal.Velocity.Length(),diagonal.Velocity.Length(),5);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecentWorldDepartureStaysBelowHalfAUnitEvenWhileThrusting(bool boosted)
    {
        var position=Vector3.Zero;var velocity=Vector3.Zero;
        for(var frame=0;frame<30;frame++)
        {
            var next=SystemFlightGeometry.Advance(position,velocity,Vector3.UnitX,.1f,boosted,false,
                SystemFlightGeometry.DepartureSpeedLimit(frame*.1f));
            Assert.InRange(next.Velocity.Length(),0,.500001f);
            Assert.InRange(Vector3.Distance(next.Position,position),0,.050001f);
            position=next.Position;velocity=next.Velocity;
        }
        Assert.True(SystemFlightGeometry.DepartureSpeedLimit(4)>.5f);
        Assert.Equal(15,SystemFlightGeometry.DepartureSpeedLimit(11));
    }
    [Fact]
    public void NormalFlightBuildsSpeedGradually()
    {
        var position=Vector3.Zero;var velocity=Vector3.Zero;
        for(var i=0;i<10;i++)
            (position,velocity)=SystemFlightGeometry.Advance(position,velocity,Vector3.UnitX,.1f,false,false);
        Assert.InRange(velocity.Length(),.44f,.46f);
    }
    [Fact]
    public void BoostReachesFifteenAndNeverExceedsIt()
    {
        var position=Vector3.Zero;var velocity=Vector3.Zero;
        for(var i=0;i<200;i++)
        {
            (position,velocity)=SystemFlightGeometry.Advance(position,velocity,Vector3.UnitX,.1f,true,false);
            Assert.InRange(velocity.Length(),0,15.00001f);
        }
        Assert.Equal(15,velocity.Length(),4);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReleasingShiftKeepsBoostMomentumEvenWhileThrusting(bool thrusting)
    {
        var next=SystemFlightGeometry.Advance(Vector3.Zero,new(12,0,0),thrusting?Vector3.UnitX:Vector3.Zero,.1f,false,false);
        Assert.Equal(12,next.Velocity.Length(),4);
    }
    [Fact]
    public void BrakeSlowsSmoothlyInsteadOfRemovingMostSpeedInOneFrame()
    {
        var position=Vector3.Zero;var velocity=new Vector3(15,0,0);
        (position,velocity)=SystemFlightGeometry.Advance(position,velocity,Vector3.Zero,.1f,false,true);
        Assert.InRange(velocity.Length(),12,14);
        for(var i=0;i<19;i++)
            (position,velocity)=SystemFlightGeometry.Advance(position,velocity,Vector3.Zero,.1f,false,true);
        Assert.InRange(velocity.Length(),0,.3f);
    }
    [Theory]
    [InlineData(100)]
    [InlineData(1)]
    public void SweptEntryCatchesWorldsEvenWhenBothEndpointsAreOutside(float distance)
    {
        var fraction=SystemFlightGeometry.EntryFraction(new(-distance,0,0),new(distance,0,0),Vector3.Zero,.12f);
        Assert.NotNull(fraction);Assert.InRange(fraction.Value,0,.5f);
    }
    [Fact]
    public void PassingBesideAWorldDoesNotVisitIt()
        =>Assert.Null(SystemFlightGeometry.EntryFraction(new(-10,1,0),new(10,1,0),Vector3.Zero,.12f));
    [Fact]
    public void StartingInsideAWorldAndStationaryInputsStayFinite()
    {
        Assert.Equal(0f,SystemFlightGeometry.EntryFraction(Vector3.Zero,Vector3.Zero,Vector3.Zero,1));
        Assert.Null(SystemFlightGeometry.EntryFraction(new(2,0,0),new(2,0,0),Vector3.Zero,1));
    }
    [Fact]
    public void IdleDriftSlowsGraduallyAndKeepsAnOrbitalVelocity()
    {
        var position=new Vector3(10,0,0);var velocity=new Vector3(0,0,2);
        var initial=SystemFlightGeometry.OrbitDrift(position,velocity,Vector3.Zero,Vector3.UnitY,.1f);
        Assert.InRange(initial.Length(),1.9f,2);
        for(var i=0;i<6000;i++)
        {
            velocity=SystemFlightGeometry.OrbitDrift(position,velocity,Vector3.Zero,Vector3.UnitY,.1f);
            position+=velocity*.1f;
        }
        Assert.InRange(velocity.Length(),.02f,.3f);
        Assert.True(Math.Abs(Vector3.Dot(Vector3.Normalize(position),Vector3.Normalize(velocity)))<.05f);
        Assert.True(float.IsFinite(position.Length()));
    }
}
