using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class WorldMomentumTests
{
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
}
