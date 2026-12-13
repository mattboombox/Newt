using Newt.Game;
using System.Numerics;

namespace Newt.Simulation.Tests;

public sealed class SystemOrbitGeometryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void OrbitsAdvanceAtHalfThePreviousSpeed(int slot)
    {
        Assert.Equal(0.035f * 60 / (slot + 1), SystemOrbitGeometry.Angle(0, slot, 60), 5);
    }

    [Fact]
    public void OrbitDistancesDistinguishNearAndFarSunTransits()
    {
        var observer = SystemOrbitGeometry.Position(0, 2, 0);
        var near = SystemOrbitGeometry.Position(0, 0, 0);
        var far = SystemOrbitGeometry.Position(MathF.PI, 1, 0);
        var towardSun = Vector3.Normalize(-observer);
        Assert.InRange(Vector3.Distance(Vector3.Normalize(near - observer), towardSun), 0, 0.00001f);
        Assert.InRange(Vector3.Distance(Vector3.Normalize(far - observer), towardSun), 0, 0.00001f);
        Assert.True(Vector3.Distance(observer, near) < observer.Length());
        Assert.True(Vector3.Distance(observer, far) > observer.Length());
    }

    [Fact]
    public void MoreDistantWorldImagesAreSmaller()
    {
        Assert.True(SystemSceneGeometry.ImagePixels(0.12f, 2, 2.4f, 900) > SystemSceneGeometry.ImagePixels(0.12f, 5, 2.4f, 900));
        Assert.InRange(SystemSceneGeometry.ImagePixels(0.12f, 10000, 2.4f, 900), 0, 1);
    }

    [Fact]
    public void OrbitalCoordinatesAdvanceAtDifferentRatesWithoutChangingRadius()
    {
        var inner = SystemOrbitGeometry.Position(0, 0, 60);
        var outer = SystemOrbitGeometry.Position(0, 3, 60);
        Assert.InRange(inner.Length(), SystemOrbitGeometry.Radius(0) - 0.00001f, SystemOrbitGeometry.Radius(0) + 0.00001f);
        Assert.InRange(outer.Length(), SystemOrbitGeometry.Radius(3) - 0.00001f, SystemOrbitGeometry.Radius(3) + 0.00001f);
        Assert.NotEqual(new Vector3(SystemOrbitGeometry.Radius(0), 0, 0), inner);
        Assert.NotEqual(new Vector3(SystemOrbitGeometry.Radius(3), 0, 0), outer);
        Assert.Equal(SystemOrbitGeometry.Angle(0, 0, 60) / 4, SystemOrbitGeometry.Angle(0, 3, 60), 5);
    }

    [Fact]
    public void AdjacentOrbitsHaveRoomForHugePlanetoids()
    {
        var hugeDiameter = 2 * SystemSceneGeometry.WorldRadius *
            SystemSceneGeometry.WorldImageScale(Newt.Simulation.WorldMapShape.Planetoid, Newt.Simulation.WorldPreset.PlanetoidHuge);
        for (var slot = 0; slot < 4; slot++)
            Assert.True(SystemOrbitGeometry.Radius(slot + 1) - SystemOrbitGeometry.Radius(slot) > hugeDiameter * 1.5f);
    }
}
