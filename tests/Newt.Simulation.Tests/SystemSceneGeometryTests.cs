using Newt.Game;
using System.Numerics;

namespace Newt.Simulation.Tests;

public sealed class SystemSceneGeometryTests
{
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
        Assert.InRange(eye.Length(), 11.9999f, 12.0001f);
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
