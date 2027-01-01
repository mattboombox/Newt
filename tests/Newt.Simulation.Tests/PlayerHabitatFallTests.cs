using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class PlayerHabitatFallTests
{
    [Theory]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.ONeillCylinder)]
    [InlineData(WorldBody.Terrarium)]
    public void HabitatEndsHaveNoInvisibleFloor(WorldBody body)
    {
        var world = new SimulationWorld(96, 96, Terrain.Plains) { Body = body };
        Assert.False(ThreeDGeometry.PlayerOutsideHabitat(world, 48, 0));
        Assert.False(ThreeDGeometry.PlayerOutsideHabitat(world, 48, 95.99f));
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world, 48, -0.01f));
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world, 48, 96));
    }

    [Fact]
    public void NexusOpeningsAndOutsideEdgesHaveNoFloorButLandStillDoes()
    {
        var world = new SimulationWorld(96, 96, Terrain.Plains) { Body = WorldBody.Nexus };
        var center = NexusLayout.Center(world);
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world, center.X, center.Y));
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world, -1, 48));
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world, 48, 97));
        var land = NexusLayout.ArmPosition(world, 0, 0.5f);
        Assert.False(ThreeDGeometry.PlayerOutsideHabitat(world, land.X, land.Y));
    }
    [Theory]
    [InlineData(-8.1f,20,true)]
    [InlineData(104.1f,20,true)]
    [InlineData(48,-8.1f,true)]
    [InlineData(-4,20,false)]
    [InlineData(100,20,false)]
    [InlineData(48,20,false)]
    public void CylinderReleasesThePlayerSoonBeyondEitherEndOrOutsideTheHull(float axial,float eye,bool expected)
    {
        var world=new SimulationWorld(192,96,Terrain.Plains){Body=WorldBody.ONeillCylinder};
        Assert.Equal(expected,ThreeDGeometry.PlayerLeavesCylinder(world,axial,eye));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AngledCylinderArrivalStartsInsideTheExitMargin(bool farEnd)
    {
        var world=new SimulationWorld(192,96,Terrain.Plains){Body=WorldBody.ONeillCylinder};
        var entry=RingGeometry.CylinderFlightEntry(48,world.Width,world.Height,farEnd,2);
        Assert.False(ThreeDGeometry.PlayerLeavesCylinder(world,entry.Position.Z,entry.Position.Y));
    }
    [Theory]
    [InlineData(WorldBody.Planetoid)]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.Nexus)]
    public void CylinderExitMarginDoesNotChangeOtherWorlds(WorldBody body)
    {
        var world=new SimulationWorld(96,96,Terrain.Plains){Body=body};
        Assert.False(ThreeDGeometry.PlayerLeavesCylinder(world,-20,-20));
    }
}
