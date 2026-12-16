using Newt.Game;
using System.Numerics;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class SystemSceneGeometryTests
{
    [Fact]
    public void CloseVisitsFinishQuicklyWhileDistantVisitsKeepTheFullTravelTime()
    {
        Assert.InRange(SystemSceneGeometry.VisitDuration(100,75),0.18f,0.3f);
        Assert.True(SystemSceneGeometry.VisitDuration(500,75)>SystemSceneGeometry.VisitDuration(100,75));
        Assert.Equal(1.8f,SystemSceneGeometry.VisitDuration(75000,75));
        Assert.Equal(0.18f,SystemSceneGeometry.VisitDuration(0,75));
    }
    [Fact]
    public void WorldImagesScaleWithDistanceSizeAndZoomWithoutAConstantSizeCap()
    {
        foreach(var depth in new[]{1f,2f,4f,8f,16f,32f})
        {
            var size=SystemSceneGeometry.ImagePixels(0.12f,depth,2.4f,900);
            Assert.Equal(size/2,SystemSceneGeometry.ImagePixels(0.12f,depth*2,2.4f,900),5);
            Assert.Equal(size*2,SystemSceneGeometry.ImagePixels(0.24f,depth,2.4f,900),5);
            Assert.Equal(size*2,SystemSceneGeometry.ImagePixels(0.12f,depth,4.8f,900),5);
        }
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void AllShapesUseTheSamePhysicalReference(WorldMapShape shape)
    {
        var preset = SystemSceneGeometry.StandardPreset(shape);
        Assert.Equal(SystemSceneGeometry.PhysicalWorldRadius(shape, preset) / SystemSceneGeometry.ReferenceWorldRadius,
            SystemSceneGeometry.WorldImageScale(shape, preset));
    }

    [Fact]
    public void EveryShapesSizeVariantsChangeImageSize()
    {
        (WorldMapShape Shape, WorldPreset[] Sizes)[] variants =
        [
            (WorldMapShape.Board, [WorldPreset.Micro, WorldPreset.Small, WorldPreset.Standard, WorldPreset.Large, WorldPreset.Huge]),
            (WorldMapShape.Planetoid, [WorldPreset.PlanetoidMicro, WorldPreset.PlanetoidSmall, WorldPreset.PlanetoidStandard, WorldPreset.PlanetoidLarge, WorldPreset.PlanetoidHuge]),
            (WorldMapShape.RingWorld, [WorldPreset.Ring, WorldPreset.RingLarge, WorldPreset.RingMega]),
            (WorldMapShape.ONeillCylinder, [WorldPreset.ONeillCylinder, WorldPreset.ONeillCylinderLarge, WorldPreset.ONeillCylinderMega]),
            (WorldMapShape.Nexus, [WorldPreset.Nexus, WorldPreset.NexusMega]),
        ];
        foreach (var (shape, sizes) in variants)
        {
            var previous = 0f;
            foreach (var size in sizes)
            {
                var scale = SystemSceneGeometry.WorldImageScale(shape, size);
                Assert.True(scale > previous);
                previous = scale;
            }
        }
        Assert.Equal(1f, SystemSceneGeometry.WorldImageScale(WorldMapShape.Planetoid, WorldPreset.PlanetoidStandard));
        var board = SystemSceneGeometry.WorldImageScale(WorldMapShape.Board, WorldPreset.Standard);
        var ring = SystemSceneGeometry.WorldImageScale(WorldMapShape.RingWorld, WorldPreset.Ring);
        Assert.True(board > 2 && ring > board);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void SkyMagnificationFollowsPerspectiveZoom(int zoom)
    {
        var scale = zoom / MathF.Tan(MathF.PI / 8);
        Assert.InRange(SystemSceneGeometry.SkyMagnification(scale), zoom - 0.0001f, zoom + 0.0001f);
    }

    [Theory]
    [InlineData(-6.2f)]
    [InlineData(-3.1415927f)]
    [InlineData(-1.5707964f)]
    [InlineData(0f)]
    [InlineData(1.5707964f)]
    [InlineData(3.1415927f)]
    [InlineData(6.2f)]
    public void OverviewCameraAlwaysAimsAtTheSameSunThroughFullRotations(float pitch)
    {
        var (eye, up) = SystemSceneGeometry.OverviewCamera(0.7f, pitch, 1.6f);
        Assert.InRange(eye.Length(), SystemOrbitGeometry.OverviewDistance - 0.0001f, SystemOrbitGeometry.OverviewDistance + 0.0001f);
        Assert.InRange(MathF.Abs(Vector3.Dot(Vector3.Normalize(eye), up)), 0, 0.00001f);
        var view = Matrix4x4.CreateLookAt(eye, Vector3.Zero, up);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(MathF.PI/4, 1.6f, 0.1f, 100);
        var sun = Vector4.Transform(new Vector4(Vector3.Zero, 1), view * projection);
        Assert.True(sun.W > 0);
        Assert.InRange(MathF.Abs(sun.X / sun.W), 0, 0.00001f);
        Assert.InRange(MathF.Abs(sun.Y / sun.W), 0, 0.00001f);
    }

    [Fact]
    public void CameraTravelPreservesItsEndpointsAndNeverCrossesWorldCenter()
    {
        var world = new Vector3(2, 0, 0);
        var start = world + Vector3.UnitZ * 0.2f;
        var end = new Vector3(8, 8, 0);
        Assert.Equal(start, SystemSceneGeometry.TravelEye(start, end, world, 0));
        Assert.Equal(end, SystemSceneGeometry.TravelEye(start, end, world, 1));
        var previous = 0f;
        for (var frame = 0; frame <= 100; frame++)
        {
            var eye = SystemSceneGeometry.TravelEye(start, end, world, frame / 100f);
            var distance = Vector3.Distance(eye, world);
            Assert.True(float.IsFinite(eye.X) && float.IsFinite(eye.Y) && float.IsFinite(eye.Z));
            Assert.True(distance >= previous - 0.0001f);
            previous = distance;
        }
    }

    [Fact]
    public void OppositeCameraDirectionsDoNotCollapseAtMidpoint()
    {
        var direction = SystemSceneGeometry.RotateBetween(Vector3.UnitZ, -Vector3.UnitZ, 0.5f);
        Assert.InRange(direction.Length(), 0.99999f, 1.00001f);
        Assert.True(float.IsFinite(direction.X) && float.IsFinite(direction.Y) && float.IsFinite(direction.Z));
    }

    [Fact]
    public void PhysicalImageSizeUsesTheSamePerspectiveDistanceInEveryView()
    {
        var near = SystemSceneGeometry.ImagePixels(0.12f, 2, 2.4f, 900);
        var far = SystemSceneGeometry.ImagePixels(0.12f, 5, 2.4f, 900);
        Assert.InRange(near / far, 2.4999f, 2.5001f);
    }
}
