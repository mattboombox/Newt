using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class WorldMomentumTests
{
    [Theory]
    [InlineData(72,48,"Low")]
    [InlineData(288,192,"Normal")]
    [InlineData(576,384,"High")]
    [InlineData(1152,768,"Crushing")]
    public void GravityHudUsesDescriptiveLevels(int width,int height,string expected)=>
        Assert.Equal(expected,ThreeDGeometry.PlayerGravityName(new SimulationWorld(width,height,Terrain.Plains){Body=WorldBody.Planetoid}));
    [Theory]
    [InlineData(72,48,.25f)]
    [InlineData(144,96,.5f)]
    [InlineData(288,192,1f)]
    [InlineData(576,384,2f)]
    [InlineData(1152,768,4f)]
    public void PlanetoidGravityScalesWithWorldSize(int width,int height,float expected)
    {
        var world=new SimulationWorld(width,height,Terrain.Plains){Body=WorldBody.Planetoid};
        Assert.Equal(expected,ThreeDGeometry.PlayerGravityScale(world));
    }
    [Theory]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.ONeillCylinder)]
    [InlineData(WorldBody.Nexus)]
    public void EngineeredWorldsKeepStandardGravityAtEverySize(WorldBody body)
    {
        foreach(var width in new[]{96,192,384})
            Assert.Equal(1,ThreeDGeometry.PlayerGravityScale(new SimulationWorld(width,96,Terrain.Plains){Body=body}));
    }
    [Fact]
    public void ShellAndFloatingHabitatsKeepStandardGravity()
    {
        var shell=new SimulationWorld(576,384,Terrain.Plains){Body=WorldBody.Planetoid,IsShellWorld=true};
        Assert.Equal(1,ThreeDGeometry.PlayerGravityScale(shell));
        var floating=WorldGenerator.Generate(new(new("Test",192,128),5,MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,GasGiantPlatforms:true));
        Assert.Equal(1,ThreeDGeometry.PlayerGravityScale(floating));
    }
    [Fact]
    public void ReleasingThrustPreservesLateralMomentumAndGravityChangesOnlyVerticalVelocity()
    {
        var velocity=new Vector3(20,12,-4);
        var next=ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.Zero,Vector3.UnitY,40,.1f,false,false,600);
        Assert.Equal(velocity.X,next.X);Assert.Equal(velocity.Z,next.Z);Assert.Equal(8,next.Y);
        Assert.Equal(velocity,ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.Zero,Vector3.UnitY,0,.1f,false,false,600));
    }
    [Fact]
    public void ReleasingBoostKeepsEarnedSpeedAndTurningThrustDoesNotReplaceVelocity()
    {
        var velocity=new Vector3(100,0,0);
        var next=ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.UnitZ,Vector3.UnitY,40,.1f,false,false,600);
        Assert.Equal(100,next.X);Assert.True(next.Z>0);Assert.True(next.Y<0);
    }
    [Fact]
    public void GravityAndBrakingRemainActiveWithoutThrust()
    {
        var start=new Vector3(10,0,0);
        var weak=ThreeDGeometry.AdvanceWorldVelocity(start,Vector3.Zero,Vector3.UnitY,10,.1f,false,false,600);
        var strong=ThreeDGeometry.AdvanceWorldVelocity(start,Vector3.Zero,Vector3.UnitY,80,.1f,false,false,600);
        Assert.Equal(weak.X,strong.X);Assert.True(strong.Y<weak.Y);
        var brake=ThreeDGeometry.AdvanceWorldVelocity(start,Vector3.Zero,Vector3.UnitY,0,.1f,false,true,600);
        Assert.InRange(brake.X,0,10);
        Assert.Equal(ThreeDGeometry.AdvancePlayerFall(0,.1f).Distance*2,ThreeDGeometry.AdvancePlayerFall(0,.1f,2).Distance,5);
    }
    [Fact]
    public void SteppingOntoAWallDoesNotBecomeALaunchImpulse()
    {
        var launch=ThreeDGeometry.CaptureWorldLaunchVelocity(new(0,5,0),new(.4f,13,0),Vector3.UnitY,0,.016f,24);
        Assert.Equal(0,launch.Y);Assert.InRange(launch.Length(),0,24.001f);
        var jump=ThreeDGeometry.CaptureWorldLaunchVelocity(new(0,5,0),new(.4f,13,0),Vector3.UnitY,6,.016f,24);
        Assert.Equal(6,jump.Y);
        Assert.Equal(Vector3.Zero,ThreeDGeometry.CaptureWorldLaunchVelocity(Vector3.Zero,Vector3.UnitY*12,Vector3.UnitY,0,.016f,0));
    }
    [Theory]
    [InlineData(63.99f,32f,.2f,0f)]
    [InlineData(128.01f,32f,-.2f,0f)]
    [InlineData(32f,63.99f,0f,.2f)]
    public void InertialFaceCrossingTransportsHeadingLikeNormalWalking(float x,float y,float dx,float dy)
    {
        var from=new Vector2(x,y);const float yaw=.7f;
        var moved=PlanetoidGeometry.Move(from,new(dx,dy),yaw,192);
        var transported=PlanetoidGeometry.TransportYaw(from,moved.Position,yaw,192);
        Assert.InRange(Math.Abs(MathF.Sin(transported-moved.Yaw)),0,.0001f);
    }
    [Theory]
    [InlineData(10f)]
    [InlineData(40f)]
    [InlineData(160f)]
    public void HoldingXBrakesIntoAStableHoverAndReleasingResumesGravity(float gravity)
    {
        var velocity=new Vector3(20,12,3);
        for(var frame=0;frame<400;frame++)
            velocity=ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.UnitZ,Vector3.UnitY,gravity,.016f,true,true,600);
        Assert.Equal(Vector3.Zero,velocity);
        Assert.Equal(Vector3.Zero,ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.Zero,Vector3.UnitY,gravity,.016f,false,true,600));
        Assert.True(ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.Zero,Vector3.UnitY,gravity,.016f,false,false,600).Y<0);
    }
    [Fact]
    public void UnrestrictedWorldFlightDoesNotClipExistingOrAcceleratedSpeed()
    {
        var velocity=new Vector3(2000,0,0);
        var coast=ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.Zero,Vector3.UnitY,0,.1f,false,false,float.PositiveInfinity);
        Assert.Equal(velocity,coast);
        var accelerated=ThreeDGeometry.AdvanceWorldVelocity(velocity,Vector3.UnitX,Vector3.UnitY,0,.1f,true,false,float.PositiveInfinity);
        Assert.True(accelerated.X>2000);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void ShellGravityCarriesThePlayerOutwardThroughEitherPolarOpening(int pole)
    {
        var world=new SimulationWorld(192,128,Terrain.Plains){Body=WorldBody.Planetoid,IsShellWorld=true};
        var radial=Vector3.UnitY*pole;var tile=PlanetoidLayout.AtlasPosition(radial,64);
        var up=ShellGeometry.Frame(tile.X,tile.Y,192).Up;
        var gravityUp=ThreeDGeometry.WorldGravityUp(world,up,Vector3.Zero,false);
        var velocity=ThreeDGeometry.AdvanceWorldVelocity(Vector3.Zero,Vector3.Zero,gravityUp,40,.1f,false,false,float.PositiveInfinity);
        Assert.True(Vector3.Dot(velocity,radial)>0);
    }
}
