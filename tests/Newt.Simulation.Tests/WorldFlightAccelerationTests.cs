using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class WorldFlightAccelerationTests
{
    [Theory]
    [InlineData(true,false,3,0,null,false)]
    [InlineData(true,false,3.1f,0,null,true)]
    [InlineData(false,false,20,0,null,false)]
    [InlineData(true,true,20,0,null,false)]
    [InlineData(true,false,12,0,10f,false)]
    [InlineData(true,false,14,0,10f,true)]
    public void ThrustersRequireFlightAboveJumpAndWaterHeight(bool flying,bool submerged,float eye,float ground,float? water,bool expected)
        =>Assert.Equal(expected,ThreeDGeometry.WorldThrustersVisible(flying,submerged,eye,ground,water,1,true,false));

    [Theory]
    [InlineData(false,false,false)]
    [InlineData(true,true,false)]
    [InlineData(true,false,true)]
    public void ThrustersRequireActiveControlAndNeverShowDuringPassiveFalling(bool accelerating,bool falling,bool expected)
        =>Assert.Equal(expected,ThreeDGeometry.WorldThrustersVisible(true,false,20,0,null,1,accelerating,falling));

    [Fact]
    public void ControlledDescentAcceleratesLikeAscentAndStopsAtTheSurface()
    {
        var up=ThreeDGeometry.FirstPersonFlightHeight(100,0,null,true,true,false,.1f,512,flightSpeedScale:10);
        var down=ThreeDGeometry.FirstPersonFlightHeight(100,0,null,true,false,false,.1f,512,flightSpeedScale:10,controlledDescent:true);
        Assert.Equal(up.Height-100,100-down.Height,4);
        Assert.True(down.Height<ThreeDGeometry.FirstPersonFlightHeight(100,0,null,true,false,false,.1f,512,controlledDescent:true).Height);
        var landed=ThreeDGeometry.FirstPersonFlightHeight(2,0,null,true,false,false,.1f,512,flightSpeedScale:10,controlledDescent:true);
        Assert.Equal(1.2f,landed.Height);Assert.False(landed.Flying);
    }
    [Theory]
    [InlineData(true,false,true,false,true)]
    [InlineData(true,false,false,false,false)]
    [InlineData(true,false,true,true,false)]
    [InlineData(true,true,true,false,false)]
    [InlineData(false,false,true,false,false)]
    public void OpenHabitatAirShowsActiveThrustWithoutAnArtificialFloor(bool flying,bool submerged,bool accelerating,bool falling,bool expected)
    {
        // Outside the rim, WalkingSurfaceHeight follows the eye; it is not a real floor.
        Assert.Equal(expected,ThreeDGeometry.WorldThrustersVisible(flying,submerged,-4,-5,null,1,accelerating,falling,true));
    }
    [Fact]
    public void SustainedFlightRampsSmoothlyAndStopsRampingOnReleaseOrLanding()
    {
        var elapsed=0f;var previous=1f;
        for(var frame=0;frame<100;frame++)
        {
            elapsed=ThreeDGeometry.AdvanceWorldFlightAcceleration(elapsed,true,true,.1f);
            var speed=ThreeDGeometry.WorldFlightSpeedScale(elapsed);
            Assert.InRange(speed,previous,previous+.181f);previous=speed;
        }
        Assert.Equal(ThreeDGeometry.MaximumWorldFlightSpeedScale,previous);
        Assert.Equal(0,ThreeDGeometry.AdvanceWorldFlightAcceleration(elapsed,true,false,.1f));
        Assert.Equal(0,ThreeDGeometry.AdvanceWorldFlightAcceleration(elapsed,false,true,.1f));
    }
    [Fact]
    public void AcceleratingAscentReachesSystemHeightInUnderFifteenSeconds()
    {
        var elapsed=0f;var height=2f;var frames=0;
        while(height<ThreeDGeometry.PlayerSystemFlightHeight && frames<150)
        {
            elapsed=ThreeDGeometry.AdvanceWorldFlightAcceleration(elapsed,true,true,.1f);
            height=ThreeDGeometry.FirstPersonFlightHeight(height,0,null,true,true,false,.1f,
                ThreeDGeometry.PlayerSystemFlightHeight,flightSpeedScale:ThreeDGeometry.WorldFlightSpeedScale(elapsed)).Height;
            frames++;
        }
        Assert.Equal(ThreeDGeometry.PlayerSystemFlightHeight,height);
        Assert.True(frames<150);
    }
    [Fact]
    public void FlightAccelerationDoesNotMultiplyFallingOrSwimming()
    {
        var normal=ThreeDGeometry.FirstPersonFlightHeight(20,0,null,true,false,false,.1f,512,fallingDistance:2);
        var fast=ThreeDGeometry.FirstPersonFlightHeight(20,0,null,true,false,false,.1f,512,fallingDistance:2,flightSpeedScale:10);
        Assert.Equal(normal,fast);
        normal=ThreeDGeometry.FirstPersonFlightHeight(3,0,10,false,true,false,.1f,512);
        fast=ThreeDGeometry.FirstPersonFlightHeight(3,0,10,false,true,false,.1f,512,flightSpeedScale:10);
        Assert.Equal(normal,fast);
    }
}
