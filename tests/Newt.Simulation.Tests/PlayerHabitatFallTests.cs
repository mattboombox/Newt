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
}
