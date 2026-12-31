using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class WorldFlightArrivalTests
{
    [Theory]
    [InlineData(WorldBody.Terrarium)]
    [InlineData(WorldBody.Planetoid)]
    public void OrdinaryWorldArrivalIsCloserThanTheExitBoundaryWithoutImmediatelyExiting(WorldBody body)
    {
        var world=new SimulationWorld(24,16,Terrain.Plains,42){Body=body};
        var height=ThreeDGeometry.FarthestWorldArrivalHeight(world);
        Assert.InRange(height,ThreeDGeometry.PlayerSystemFlightHeight*.75f,ThreeDGeometry.PlayerSystemFlightHeight*.85f);
        var next=ThreeDGeometry.FirstPersonFlightHeight(height,0,null,true,true,false,.1f,
            ThreeDGeometry.PlayerSystemFlightHeight,boosted:true,flightSpeedScale:1.18f);
        Assert.True(next.Height<ThreeDGeometry.PlayerSystemFlightHeight-.001f);
    }
    [Fact]
    public void NexusArrivalAccountsForPetalLift()
    {
        var world=new SimulationWorld(24,24,Terrain.Plains,42){Body=WorldBody.Nexus};
        Assert.Equal((ThreeDGeometry.PlayerSystemFlightHeight-3)*.8f,
            ThreeDGeometry.FarthestWorldArrivalHeight(world,12)+12);
    }
    [Theory]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.ONeillCylinder)]
    public void InwardRingArrivalIsOutsideTheHull(WorldBody body)
    {
        var world=new SimulationWorld(256,32,Terrain.Plains,42){Body=body};
        var height=ThreeDGeometry.FarthestWorldArrivalHeight(world);
        var point=RingGeometry.Position(new(0,height,world.Height/2f),world.Width,world.Height);
        var radial=MathF.Sqrt(point.X*point.X+MathF.Pow(point.Y-RingGeometry.Radius(world.Width),2));
        Assert.True(radial>RingGeometry.Radius(world.Width));
        Assert.True(height>ThreeDGeometry.PlayerSystemFallHeight);
        Assert.InRange(height,-52,-45);
    }
    [Fact]
    public void ShellArrivalIsOutsideTheOuterSurface()
    {
        var world=new SimulationWorld(192,128,Terrain.Plains,42){Body=WorldBody.Planetoid,IsShellWorld=true};
        var height=ThreeDGeometry.FarthestWorldArrivalHeight(world);
        var point=ShellGeometry.Position(new(16,height,16),world.Width);
        Assert.True(point.Length()>PlanetoidGeometry.Radius(world.Width));
        Assert.True(height>ThreeDGeometry.PlayerSystemFallHeight);
        Assert.InRange(height,-52,-45);
    }
    [Fact]
    public void ExteriorArrivalHoversWithoutInputAndCanApproachOrLeave()
    {
        const float height=-61;
        Assert.Equal(height,ThreeDGeometry.AdvanceExteriorArrivalHeight(height,false,false,.1f,false,1));
        Assert.True(ThreeDGeometry.AdvanceExteriorArrivalHeight(height,true,false,.1f,false,1)>height);
        Assert.True(ThreeDGeometry.AdvanceExteriorArrivalHeight(height,false,true,.1f,false,1)<height);
    }
}
