using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class OrbitalViewGeometryTests
{
    [Fact]
    public void OrbitalViewKeepsNormalTerrainRenderingAndCyclesAfterEconomy()
    {
        Assert.False(MapViewScale.IsDataView(MapView.Orbital));
        Assert.Equal(MapView.Orbital, MapViewScale.Next(MapView.Economy));
        Assert.Equal(MapView.Radiation, MapViewScale.Next(MapView.Orbital));
        Assert.Equal(MapView.Normal, MapViewScale.Next(MapView.Radiation));
        Assert.Equal(MapViewScale.SurfaceOverlay(MapView.Normal, true, false),
            MapViewScale.SurfaceOverlay(MapView.Orbital, true, false));
    }

    [Fact]
    public void VisibleOrbitSegmentRetainsItsProjectedPositions()
    {
        Assert.True(OrbitalViewGeometry.ClipSegment(new(-0.5f,0,0.5f,1),new(0.5f,0,0.5f,1),out var a,out var b));
        Assert.Equal(new Vector2(-0.5f,0),a);
        Assert.Equal(new Vector2(0.5f,0),b);
    }

    [Fact]
    public void OrbitSegmentBehindCameraDoesNotDrawAnInvertedLine()
    {
        Assert.False(OrbitalViewGeometry.ClipSegment(new(0,0,-2,-1),new(1,0,-2,-1),out _,out _));
    }

    [Fact]
    public void CrossingCameraEdgeIsClippedToTheViewport()
    {
        Assert.True(OrbitalViewGeometry.ClipSegment(new(-2,0,0.5f,1),new(2,0,0.5f,1),out var a,out var b));
        Assert.Equal(new Vector2(-1,0),a);
        Assert.Equal(new Vector2(1,0),b);
    }

    [Fact]
    public void SkyOrbitsRemainVisibleBeyondTerrainFarDistance()
    {
        Assert.True(OrbitalViewGeometry.ClipSegment(new(-0.5f,0,50,1),new(0.5f,0,50,1),out _,out _));
    }

    [Fact]
    public void CrossingNearPlaneProducesFiniteScreenCoordinates()
    {
        Assert.True(OrbitalViewGeometry.ClipSegment(new(0,0,-0.5f,0.1f),new(0.5f,0,0.5f,1),out var a,out var b));
        Assert.True(float.IsFinite(a.X)&&float.IsFinite(a.Y)&&float.IsFinite(b.X)&&float.IsFinite(b.Y));
        Assert.InRange(a.X,-1,1);Assert.InRange(b.X,-1,1);
    }
}
