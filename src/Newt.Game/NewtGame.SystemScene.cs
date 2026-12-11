using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private Vector3 _systemSolarEast, _systemSolarSouth;
    private bool _systemSkyFrameValid;
    private Color _worldCelestialSkyTint = Color.White;
    private readonly List<(int Slot, float Distance)> _systemDepthOrder = [];

    private double SystemSceneSeconds => _systemOrbitSeconds +
        (!_systemViewOpen && !_paused ? _accumulator / SimulationStep / Newt.Simulation.SimulationWorld.TicksPerSecond : 0);

    private (Vector3 East, Vector3 South, Vector3 Up) SystemSceneAxes()
    {
        if (!_systemSkyFrameValid || _systemActiveSlot < 0) return (Vector3.Right, Vector3.Backward, Vector3.Up);
        var rotation = Matrix.Identity;
        var spins = _dayNightCycleEnabled && _mapShape is not Newt.Simulation.WorldMapShape.RingWorld;
        if (spins && !_systemViewOpen)
        {
            const int cycle = DayNightCycleSeconds3D * Newt.Simulation.SimulationWorld.TicksPerSecond;
            var ticks = (_world.Tick - _systemSunAlignmentTick) % cycle + _accumulator / SimulationStep;
            rotation = Matrix.CreateFromAxisAngle(_systemSunRotationAxis, (float)(ticks / cycle) * MathHelper.TwoPi);
        }
        else if (spins)
        {
            const int cycle = DayNightCycleSeconds3D * Newt.Simulation.SimulationWorld.TicksPerSecond;
            rotation = Matrix.CreateFromAxisAngle(_systemSunRotationAxis,
                (float)((_world.Tick - _systemSunAlignmentTick) % cycle) / cycle * MathHelper.TwoPi);
        }
        // Transform the shared celestial frame, leaving local tiles and camera coordinates intact.
        var tilt = !_world.SeasonsEnabled ? Matrix.Identity
            : IsPlanetoid3D ? Matrix.CreateRotationZ(MathHelper.ToRadians(-23.4f))
            : _mapShape is Newt.Simulation.WorldMapShape.Board ? Matrix.CreateRotationY(MathHelper.ToRadians(-23.4f))
            : Matrix.Identity;
        var east = Vector3.Transform(Vector3.Transform(_systemSolarEast, tilt), rotation);
        var south = Vector3.Transform(Vector3.Transform(_systemSolarSouth, tilt), rotation);
        return (east, south, Vector3.Normalize(Vector3.Cross(south, east)));
    }

    private Vector3 SystemSceneDirection(Vector3 direction)
    {
        var axes = SystemSceneAxes();
        return axes.East * direction.X + axes.Up * direction.Y + axes.South * direction.Z;
    }

    private Matrix SystemStarOrientation()
    {
        var axes = SystemSceneAxes();
        return Matrix.CreateWorld(Vector3.Zero, -axes.South, axes.Up);
    }

    private float SystemSceneScale => _systemActiveSlot >= 0
        ? SystemSceneGeometry.ReferenceWorldRadius / SystemSceneGeometry.WorldRadius : 1;
    private float SystemWorldImageScale(int slot) => _systemWorlds[slot] is { } world
        ? world.PreviewWorldSpan > 0 ? world.PreviewWorldSpan / (2 * SystemSceneGeometry.ReferenceWorldRadius)
            : SystemSceneGeometry.WorldImageScale(world.Shape, world.Preset)
        : SystemSceneGeometry.WorldImageScale(_mapShape, _preset);
    private int SystemWorldImagePixels(int slot, float pixels, Matrix projection)
    {
        var zoom = SystemSceneGeometry.SkyMagnification(projection.M22);
        var minimum = Math.Max(2, (int)MathF.Round(2 * zoom));
        return Math.Clamp((int)MathF.Round(pixels), minimum,
            Math.Max(minimum, (int)MathF.Round(28 * SystemWorldImageScale(slot) * zoom)));
    }
    private Vector3 SystemCanonicalWorld(int slot) => Framework(SystemOrbitGeometry.Position(_systemOrbitAngles[slot], slot, SystemSceneSeconds));
    private Vector3 SystemScenePoint(Vector3 point)
    {
        if (_systemActiveSlot < 0) return point;
        return SystemWorldSphere().Center + SystemSceneDirection(point - SystemCanonicalWorld(_systemActiveSlot)) * SystemSceneScale;
    }

    private (Matrix View, Matrix Projection) SharedSystemMatrices()
    {
        var overview = SystemSceneGeometry.OverviewCamera(_systemCameraYaw, _systemCameraPitch, GraphicsDevice.Viewport.AspectRatio);
        var sun = SystemScenePoint(Vector3.Zero);
        var endEye = SystemScenePoint(Framework(overview.Eye));
        var endUp = SystemSceneDirection(Framework(overview.Up));
        var eye = endEye; var up = endUp; var target = sun;
        var fov = MathHelper.PiOver4;
        var aspect = GraphicsDevice.Viewport.AspectRatio;
        var viewportScale = 1f;
        if (SystemCameraTraveling && _systemActiveSlot >= 0)
        {
            var start = Matrix.Invert(_systemDepartureStartView);
            var amount = SystemTravelBlend;
            eye = Framework(SystemSceneGeometry.TravelEye(Numerics(start.Translation), Numerics(endEye), Numerics(SystemWorldSphere().Center), amount));
            up = Framework(SystemSceneGeometry.RotateBetween(Numerics(start.Up), Numerics(endUp), amount));
            // Keep the world framed while nearby; pan toward the sun only once
            // the retreat has made enough room to reveal the wider system.
            var lookBlend = MathHelper.SmoothStep(0, 1, Math.Clamp((amount - 0.65f) / 0.35f, 0, 1));
            target = Vector3.Lerp(start.Translation + start.Forward * _systemDepartureStartDistance, sun, lookBlend);
            fov = MathHelper.Lerp(_systemDepartureStartFov, MathHelper.PiOver4, amount);
            var worldHeight = Math.Max(1, MapViewportHeight);
            aspect = MathHelper.Lerp(GraphicsDevice.Viewport.Width / (float)worldHeight, aspect, amount);
            viewportScale = MathHelper.Lerp(worldHeight / (float)GraphicsDevice.Viewport.Height, 1, amount);
        }
        var forward = Vector3.Normalize(target - eye);
        if (Vector3.Cross(forward, up).LengthSquared() < 0.0001f)
            up = Math.Abs(forward.Y) < 0.9f ? Vector3.Up : Vector3.Right;
        var far = Vector3.Distance(eye, sun) + SystemSceneScale * (SystemOrbitGeometry.Radius(3) + 2) + 32;
        var projection = Matrix.CreatePerspectiveFieldOfView(fov, aspect, 0.1f, far);
        // Preserve the world viewport as the HUD disappears, then expand to the
        // system viewport. This projection applies equally to every scene object.
        var viewportMapping = Matrix.Identity;
        viewportMapping.M22 = viewportScale;
        viewportMapping.M42 = 1 - viewportScale;
        return (Matrix.CreateLookAt(eye, target, up), projection * viewportMapping);
    }

    private bool ProjectCelestial(Vector3 position, Matrix view, Matrix projection, out Vector2 screen, out float depth)
    {
        var camera = Vector3.Transform(position, view);
        depth = -camera.Z;
        var clip = Vector4.Transform(new Vector4(position, 1), view * projection);
        if (clip.W <= 0.01f) { screen = new Vector2(-1000000); return false; }
        screen = new Vector2((clip.X / clip.W + 1) * GraphicsDevice.Viewport.Width / 2,
            (1 - clip.Y / clip.W) * GraphicsDevice.Viewport.Height / 2);
        return true;
    }

    private float CelestialImagePixels(float radius, float depth, Matrix projection) =>
        SystemSceneGeometry.ImagePixels(radius, depth, projection.M22, GraphicsDevice.Viewport.Height);

    // -1 is the sun; -2 is the live active-world render. Both views use this depth order.
    private void PrepareSystemDepthOrder(Vector3 eye, bool includeActiveWorld)
    {
        _systemDepthOrder.Clear();
        _systemDepthOrder.Add((-1, Vector3.Distance(eye, SystemScenePoint(Vector3.Zero))));
        for (var slot = 0; slot < _systemWorlds.Length; slot++)
        {
            if (slot == _systemActiveSlot && !includeActiveWorld) continue;
            if (_systemWorlds[slot]?.Preview is null && slot != _systemActiveSlot) continue;
            _systemDepthOrder.Add((slot == _systemActiveSlot && SystemCameraTraveling ? -2 : slot,
                Vector3.Distance(eye, SystemScenePoint(SystemCanonicalWorld(slot)))));
        }
        _systemDepthOrder.Sort(static (a, b) => b.Distance.CompareTo(a.Distance));
    }

    private void DrawCelestialBody(int slot, Matrix view, Matrix projection, float opacity, bool overview)
    {
        var canonical = slot < 0 ? Vector3.Zero : SystemCanonicalWorld(slot);
        if (!ProjectCelestial(SystemScenePoint(canonical), view, projection, out var screen, out var depth)) return;
        var radius = (slot < 0 ? SystemSceneGeometry.SunRadius : SystemSceneGeometry.WorldRadius * SystemWorldImageScale(slot)) * SystemSceneScale;
        var pixels = CelestialImagePixels(radius, depth, projection);
        if (slot < 0)
        {
            var hugeScale = SystemSceneGeometry.WorldImageScale(Newt.Simulation.WorldMapShape.Planetoid, Newt.Simulation.WorldPreset.PlanetoidHuge);
            var overviewPixels = Math.Max(pixels * SystemSceneGeometry.WorldRadius * hugeScale / SystemSceneGeometry.SunRadius * 1.15f,
                28 * hugeScale * 1.15f);
            var sunPixels = overview ? MathHelper.Lerp(pixels, overviewPixels, SystemCameraTraveling ? SystemTravelBlend : 1) : pixels;
            var pixelSize = Math.Clamp((int)MathF.Round(sunPixels / 15), 1, 64);
            if (screen.X < -pixelSize * 16 || screen.X > GraphicsDevice.Viewport.Width + pixelSize * 16 ||
                screen.Y < -pixelSize * 16 || screen.Y > GraphicsDevice.Viewport.Height + pixelSize * 16) return;
            var tint = Color.White;
            var atmosphere = overview ? SystemTravelDaylight : 1;
            if (atmosphere > 0 && _world.Body is not Newt.Simulation.WorldBody.ONeillCylinder)
            {
                var eye = Matrix.Invert(overview ? _systemDepartureStartView : view).Translation;
                var local = LocalPoint3D(eye);
                var up = IsPlanetoid3D ? Vector3.Normalize(eye) : SurfaceUp3D(_focus3D.X, _focus3D.Y);
                var outside = ThreeDGeometry.NexusSpaceView(_world, local.X, local.Y, local.Z) ||
                    IsRing3D && (local.Y < 0 || local.Z < 0 || local.Z > _world.Height);
                var space = outside ? 1 : SkySpaceBlend3D(eye, local.Y);
                tint = Color.Lerp(Color.White, SunColor3D(Vector3.Dot(AlignedSystemSunDirection(), up), space), atmosphere);
            }
            DrawSunSprite(screen, pixelSize, tint * opacity);
        }
        else if (_systemWorlds[slot]?.Preview is { } image && opacity > 0)
        {
            var size = SystemWorldImagePixels(slot, pixels, projection);
            if (screen.X + size < 0 || screen.X - size > GraphicsDevice.Viewport.Width ||
                screen.Y + size < 0 || screen.Y - size > GraphicsDevice.Viewport.Height) return;
            var tint = overview && !SystemCameraTraveling ? Color.White : _worldCelestialSkyTint;
            var bounds = new Rectangle((int)screen.X - size / 2, (int)screen.Y - size / 2, size, size);
            if (!overview && !_capturingSystemPreview)
                _skyWorldTargets.Add((slot, bounds, depth));
            _spriteBatch!.Draw(image, bounds, tint * opacity);
        }
    }

    private void DrawWorldCelestials(Matrix view, Matrix projection, bool inFrontOfWorld)
    {
        if (!inFrontOfWorld) _skyWorldTargets.Clear();
        if (!_systemSkyFrameValid || _systemActiveSlot < 0) return;
        var eye = Matrix.Invert(view).Translation;
        var worldDistance = Vector3.Distance(eye, SystemWorldSphere().Center);
        PrepareSystemDepthOrder(eye, includeActiveWorld: false);
        _spriteBatch!.Begin(samplerState: SamplerState.PointClamp, depthStencilState: DepthStencilState.None);
        foreach (var body in _systemDepthOrder)
            if ((body.Distance < worldDistance) == inFrontOfWorld) DrawCelestialBody(body.Slot, view, projection, 1, overview: false);
        _spriteBatch.End();
    }

    private void DrawSystemCelestials()
    {
        var (view, projection) = SharedSystemMatrices();
        PrepareSystemDepthOrder(Matrix.Invert(view).Translation, includeActiveWorld: true);
        foreach (var body in _systemDepthOrder)
        {
            if (body.Slot == -2)
            {
                var liveOpacity = 1 - Math.Clamp((SystemTravelProgress - 0.96f) / 0.04f, 0, 1);
                DrawCelestialBody(_systemActiveSlot, view, projection,
                    SystemOrbitLineOpacity * (1 - liveOpacity), overview: true);
                if (_systemDepartureImage is not null)
                    _spriteBatch!.Draw(_systemDepartureImage, GraphicsDevice.Viewport.Bounds,
                        Color.White * liveOpacity);
            }
            else DrawCelestialBody(body.Slot, view, projection,
                body.Slot == _systemActiveSlot ? SystemOrbitLineOpacity : 1, overview: true);
        }
    }
}

