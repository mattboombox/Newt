using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class WorldFlightArrivalTests
{
    [Theory]
    [InlineData(80,48)]
    [InlineData(320,192)]
    [InlineData(1280,642)]
    public void BoardFlightStartsAwayFromEdges(int width,int height)
    {
        foreach(var position in new[]{new System.Numerics.Vector2(-100,-100),new(width+100,height+100),new(width/2f,height/2f)})
        {
            var inset=ThreeDGeometry.InsetBoardFlightPosition(position,width,height);
            Assert.InRange(inset.X,Math.Min(24,width*.25f),width-Math.Min(24,width*.25f));
            Assert.InRange(inset.Y,Math.Min(24,height*.25f),height-Math.Min(24,height*.25f));
        }
    }
    [Theory]
    [InlineData(WorldBody.Terrarium)]
    [InlineData(WorldBody.Planetoid)]
    public void OrdinaryWorldArrivalIsCloserThanTheExitBoundaryWithoutImmediatelyExiting(WorldBody body)
    {
        var world=new SimulationWorld(24,16,Terrain.Plains,42){Body=body};
        var height=ThreeDGeometry.FarthestWorldArrivalHeight(world);
        Assert.InRange(height,16,96);
        var next=ThreeDGeometry.FirstPersonFlightHeight(height,0,null,true,true,false,.1f,
            ThreeDGeometry.PlayerSystemFlightHeight,boosted:true,flightSpeedScale:1.18f);
        Assert.True(next.Height<ThreeDGeometry.PlayerSystemFlightHeight-.001f);
    }
    [Fact]
    public void NexusArrivalAccountsForPetalLift()
    {
        var world=new SimulationWorld(24,24,Terrain.Plains,42){Body=WorldBody.Nexus};
        Assert.Equal(32,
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
        Assert.InRange(height,-24,-4);
    }
    [Fact]
    public void ShellArrivalIsOutsideTheOuterSurface()
    {
        var world=new SimulationWorld(192,128,Terrain.Plains,42){Body=WorldBody.Planetoid,IsShellWorld=true};
        var height=ThreeDGeometry.FarthestWorldArrivalHeight(world);
        var point=ShellGeometry.Position(new(16,height,16),world.Width);
        Assert.True(point.Length()>PlanetoidGeometry.Radius(world.Width));
        Assert.True(height>ThreeDGeometry.PlayerSystemFallHeight);
        Assert.InRange(height,-24,-4);
    }
    [Fact]
    public void ExteriorManualControlsCanApproachOrLeaveWithoutPassiveMovement()
    {
        const float height=-61;
        Assert.Equal(height,ThreeDGeometry.AdvanceExteriorArrivalHeight(height,false,false,.1f,false,1));
        Assert.True(ThreeDGeometry.AdvanceExteriorArrivalHeight(height,true,false,.1f,false,1)>height);
        Assert.True(ThreeDGeometry.AdvanceExteriorArrivalHeight(height,false,true,.1f,false,1)<height);
    }
    [Theory]
    [InlineData(30,-100,5,false,5)]
    [InlineData(-10,100,5,true,-.1f)]
    public void FastArrivalCannotTunnelThroughEitherSurface(float before,float next,float ground,bool exterior,float expected)
        =>Assert.Equal(expected,ThreeDGeometry.FlightSurfaceContact(before,next,ground,exterior));
    [Fact]
    public void MovingAwayDoesNotCauseAnImpact()
    {
        Assert.Null(ThreeDGeometry.FlightSurfaceContact(10,20,5,false));
        Assert.Null(ThreeDGeometry.FlightSurfaceContact(-10,-20,5,true));
    }
    [Theory]
    [InlineData(448,336,false)]
    [InlineData(448,336,true)]
    [InlineData(448,672,false)]
    [InlineData(448,672,true)]
    [InlineData(512,1344,false)]
    [InlineData(512,1344,true)]
    [InlineData(1280,44,false)]
    [InlineData(1280,44,true)]
    [InlineData(2560,44,false)]
    [InlineData(2560,44,true)]
    [InlineData(5120,44,false)]
    [InlineData(5120,44,true)]
    public void RingAndCylinderArrivalPassesThroughOpeningBeforeAngledDeckContact(int width,int length,bool farEnd)
    {
        const float surface=12;
        var entry=RingGeometry.CylinderFlightEntry(32.5f,width,length,farEnd,surface);
        Assert.True(farEnd?entry.Position.Z>length:entry.Position.Z<0);
        Assert.InRange(entry.Position.Y,surface+1,RingGeometry.Radius(width)-.5f);
        Assert.True(entry.Position.Y<ThreeDGeometry.PlayerSystemFlightHeight);
        var opening=farEnd?length:0;
        var distanceToOpening=(opening-entry.Position.Z)/entry.Direction.Z;
        var atOpening=entry.Position+entry.Direction*distanceToOpening;
        Assert.True(atOpening.Y>ThreeDGeometry.ColumnHeight(SimulationWorld.MegaWallElevation)+2);
        var distanceToDeck=(surface-entry.Position.Y)/entry.Direction.Y;
        var contact=entry.Position+entry.Direction*distanceToDeck;
        Assert.InRange(contact.Z,2,length-2);
        Assert.True(distanceToDeck>distanceToOpening);
    }
    [Theory]
    [InlineData(192,false)]
    [InlineData(192,true)]
    [InlineData(768,false)]
    [InlineData(768,true)]
    public void ShellArrivalClearsThePolarCollarBeforeReachingInnerTerrain(int width,bool north)
    {
        var world=new SimulationWorld(width,width*2/3,Terrain.Plains,42){Body=WorldBody.Planetoid,IsShellWorld=true};
        var radius=PlanetoidGeometry.Radius(width);
        const float surface=14;
        var entry=ShellGeometry.FlightEntry(width,north,.7f,surface);
        Assert.True(entry.Position.Length()>radius);
        var collar=ThreeDGeometry.ColumnHeight(SimulationWorld.MegaWallElevation)+2;
        var entered=false;var landed=false;
        for(var i=0;i<4000;i++)
        {
            var point=entry.Position+entry.Direction*(i*radius/1000);
            var local=ShellGeometry.TilePosition(point,width);
            var tile=new GridPosition((int)local.X,(int)local.Z);
            if(local.Y<0)continue;
            if(local.Y<=collar)Assert.False(ShellWorldLayout.IsRim(world,tile));
            if(local.Y>surface+1)entered=true;
            if(entered && local.Y<=surface && !ShellWorldLayout.IsOpening(world,tile))
            {landed=true;break;}
        }
        Assert.True(landed);
    }
}
