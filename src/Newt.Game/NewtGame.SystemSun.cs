using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _systemSunAligned;
    private Vector3 _systemSunRotationAxis;
    private long _systemSunAlignmentTick;

    private void AlignOrbitalSeasons(bool refreshClimate = false)
    {
        if ((!IsPlanetoid3D && _mapShape is not WorldMapShape.Board) || _systemActiveSlot < 0) return;
        SeasonSystem.AlignWithOrbit(_world,
            SystemOrbitGeometry.Angle(_systemOrbitAngles[RootOrbit(_systemActiveSlot)], RootOrbit(_systemActiveSlot), _systemOrbitSeconds),
            SystemOrbitGeometry.PeriodSeconds(RootOrbit(_systemActiveSlot)), refreshClimate);
    }

    private void EnsureSystemSceneFrame()
    {
        if (_systemSkyFrameValid || _systemActiveSlot < 0) return;
        if (IsPlanetoid3D || _mapShape is WorldMapShape.Board or WorldMapShape.RingWorld or WorldMapShape.Nexus or WorldMapShape.ONeillCylinder)
        {
            // A sphere's north is +Y; board/Nexus map north
            // is -Z. Ring and cylinder axes instead lie in the orbital plane.
            // Ring and cylinder habitats spin around their local longitudinal Z axis.
            var board = !IsPlanetoid3D && _mapShape is not (WorldMapShape.ONeillCylinder or WorldMapShape.RingWorld);
            _systemSolarEast = Vector3.Right;
            _systemSolarSouth = board ? Vector3.Up : Vector3.Backward;
            _systemSunRotationAxis = _world.IsRingHabitat ? Vector3.Backward : board ? Vector3.Backward : Vector3.Down;
            _systemSunAlignmentTick = _world.Tick;
            _systemSkyFrameValid = _systemSunAligned = true;
            return;
        }
        var camera = Matrix.Invert(Matrices3D().View);
        var sun = Vector3.Normalize(SkyAtCamera3D(camera.Translation).Sun);
        var up = IsPlanetoid3D ? Vector3.Normalize(camera.Translation) : SurfaceUp3D(_focus3D.X, _focus3D.Y);
        var normal = up - sun * Vector3.Dot(up, sun);
        if (normal.LengthSquared() < 0.0001f) normal = camera.Right - sun * Vector3.Dot(camera.Right, sun);
        normal.Normalize();
        var tangent = Vector3.Normalize(Vector3.Cross(sun, normal));
        var angle = SystemOrbitGeometry.Angle(_systemOrbitAngles[RootOrbit(_systemActiveSlot)], RootOrbit(_systemActiveSlot), SystemSceneSeconds);
        _systemSolarEast = -sun * MathF.Cos(angle) + tangent * MathF.Sin(angle);
        _systemSolarSouth = -sun * MathF.Sin(angle) - tangent * MathF.Cos(angle);
        var spin = Vector3.Cross(up, sun);
        _systemSunRotationAxis = spin.LengthSquared() > 0.0001f ? Vector3.Normalize(spin) : camera.Right;
        _systemSunAlignmentTick = _world.Tick;
        _systemSkyFrameValid = _systemSunAligned = true;
    }

    private void AlignSystemOrbitToWorldSun()
    {
        var position = SystemCanonicalWorld(_systemActiveSlot);
        _systemCameraYaw = MathF.Atan2(position.X, position.Z);
        _systemCameraPitch = 0.85f;
    }

    private (Vector2 Position, float PixelSize) SystemSunAppearance()
    {
        var (view, projection) = SharedSystemMatrices();
        if (!ProjectCelestial(SystemScenePoint(SystemCanonicalStar(0)), view, projection, out var screen, out var depth)) return (screen, 1);
        var pixels = CelestialImagePixels(SystemSceneGeometry.SunRadius * SystemSceneScale, depth, projection);
        return (screen,SystemStarPixelSize(pixels,overview:true));
    }

    private void AlignSystemWorldSun(int slot) => EnsureSystemSceneFrame();

    private Vector3 AlignedSystemSunDirection() => Vector3.Normalize(SystemScenePoint(Vector3.Zero) - SystemWorldSphere().Center);

    private float SkySpaceBlend3D(Vector3 eye, float height)
    {
        if (_world.IsShellWorld || _world.IsGasGiant) return 1;
        var blend = _world.Atmosphere is AtmosphereKind.Thick
            ? MathHelper.SmoothStep(0,1,(height-CloudBaseHeight3D-CloudThickness3D)/3f)
            : ThreeDGeometry.SkyBlackBlend(height, _world.Body);
        if (_mapShape is WorldMapShape.Board)
        {
            var localEye = LocalPoint3D(eye);
            if (ThreeDGeometry.BoardSpaceView(_world.Width, _world.Height, localEye.X, localEye.Y, localEye.Z)) return 1;
            var sphere = SystemWorldSphere();
            blend = Math.Max(blend, ThreeDGeometry.BoardDistanceSkyBlackBlend(Vector3.Distance(eye, sphere.Center), sphere.Radius));
        }
        return blend;
    }

    private (Color Sky, Vector3 Sun, float Dawn) AlignedSystemSkyAtCamera(Vector3 eye, bool nexusSpace)
    {
        var sun = AlignedSystemSunDirection();
        if (nexusSpace) return (Color.Black, sun, 0);
        var up = IsPlanetoid3D ? Vector3.Normalize(eye) : SurfaceUp3D(_focus3D.X, _focus3D.Y);
        var afternoon = Vector3.Dot(up, Vector3.Cross(_systemSunRotationAxis, sun)) < 0;
        var phase = ThreeDGeometry.PlanetoidSkyPhase(Math.Clamp(Vector3.Dot(up, sun), -1, 1), afternoon);
        return (GetDayNightSkyColor3D(phase), sun, afternoon ? 0 : 1);
    }
}
