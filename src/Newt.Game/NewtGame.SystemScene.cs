using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private float[] _systemOrbitRadii=Enumerable.Range(0,SystemOrbitCount).Select(SystemOrbitGeometry.Radius).ToArray();
    private float SystemOrbitRadius(int slot)=>_systemOrbitRadii[slot];
    private float SystemOverviewDistance=>SystemOrbitGeometry.OverviewDistance*Math.Max(1,(_systemOrbitRadii[^1]+12)/(SystemOrbitGeometry.Radius(SystemOrbitCount-1)+12));
    private void RefreshSystemOrbitSpacing()
    {
        var extents=new float[SystemOrbitCount];
        for(var parent=0;parent<SystemOrbitCount;parent++)
        {
            if(_systemWorlds[parent] is not {} saved)continue;
            var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(parent);
            extents[parent]=saved.HasRings?MoonOrbitGeometry.RingOuterRadius(radius):saved.World.HasArtificialStar?radius*1.75f:radius;
            for(var slot=SystemOrbitCount;slot<_systemWorlds.Length;slot++)
                if(MoonParent(slot)==parent)extents[parent]=Math.Max(extents[parent],MoonOrbitRadius(slot)+SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot));
        }
        _systemOrbitRadii=MoonOrbitGeometry.SolarRadii(extents);
    }
    private Vector3 SolarOrbitPoint(int slot)
    {
        var angle=SystemOrbitGeometry.Angle(_systemOrbitAngles[slot],slot,SystemSceneSeconds);
        return new Vector3(MathF.Cos(angle),0,MathF.Sin(angle))*SystemOrbitRadius(slot);
    }
    private int _systemFocusSlot=-1;
    private Vector3 _systemFocusCenter;
    private void UpdateSystemFocus(float seconds)
    {
        var target=_systemFocusSlot>=0 && _systemFocusSlot<_systemWorlds.Length && _systemWorlds[_systemFocusSlot] is not null
            ?SystemCanonicalWorld(_systemFocusSlot):Vector3.Zero;
        _systemFocusCenter=Vector3.Lerp(_systemFocusCenter,target,1-MathF.Exp(-5/SystemSceneGeometry.CameraTravelSeconds*Math.Max(0,seconds)));
    }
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
        var habitat=_mapShape is Newt.Simulation.WorldMapShape.RingWorld or Newt.Simulation.WorldMapShape.ONeillCylinder;
        var spins = _dayNightCycleEnabled || habitat;
        // The local Z axis runs through both habitat openings. Keep that axis
        // fixed while the inhabited circumference rotates around it.
        var rotationAxis=habitat?Vector3.Normalize(_systemSolarSouth):_systemSunRotationAxis;
        if (spins && !_systemViewOpen)
        {
            const int cycle = DayNightCycleSeconds3D * Newt.Simulation.SimulationWorld.TicksPerSecond;
            var ticks = (_world.Tick - _systemSunAlignmentTick) % cycle + _accumulator / SimulationStep;
            rotation = Matrix.CreateFromAxisAngle(rotationAxis, (float)(ticks / cycle) * MathHelper.TwoPi);
        }
        else if (spins)
        {
            const int cycle = DayNightCycleSeconds3D * Newt.Simulation.SimulationWorld.TicksPerSecond;
            rotation = Matrix.CreateFromAxisAngle(rotationAxis,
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
    private float SystemWorldImagePixels(float pixels)=>Math.Max(0.25f,pixels);
    private Vector3 SystemCanonicalWorld(int slot)=>SystemCanonicalWorldAt(slot,SystemSceneSeconds);
    private Vector3 SystemCanonicalWorldAt(int slot,double seconds)
    {
        if(MoonParent(slot)>=0)
        {
            var angle=(_systemWorlds[slot]?.MoonAngle??0)+(float)(seconds*.035/(1+(_systemWorlds[slot]?.MoonOrder??0)));
            return Framework(MoonOrbitGeometry.Position(Numerics(SystemCanonicalWorldAt(MoonParent(slot),seconds)),MoonOrbitRadius(slot),angle));
        }
        var solarAngle=SystemOrbitGeometry.Angle(_systemOrbitAngles[slot],slot,seconds);
        return new Vector3(MathF.Cos(solarAngle),0,MathF.Sin(solarAngle))*SystemOrbitRadius(slot);
    }
    private Vector3 SystemScenePoint(Vector3 point)
    {
        if (_systemActiveSlot < 0) return point;
        return SystemWorldSphere().Center + SystemSceneDirection(point - SystemCanonicalWorld(_systemActiveSlot)) * SystemSceneScale;
    }

    private (Matrix View, Matrix Projection) SharedSystemMatrices()
    {
        if(_systemFlightActive)return SystemFlightMatrices();
        var overview = SystemSceneGeometry.OverviewCamera(_systemCameraYaw, _systemCameraPitch, GraphicsDevice.Viewport.AspectRatio);
        var sun = SystemScenePoint(Vector3.Zero);
        var focus=SystemScenePoint(_systemTransferCenter??_systemFocusCenter);
        var endEye = focus + SystemSceneDirection(Framework(overview.Eye) * (_systemCameraZoom*SystemOverviewDistance/SystemOrbitGeometry.OverviewDistance)) * SystemSceneScale;
        var endUp = SystemSceneDirection(Vector3.Transform(Framework(overview.Up),Quaternion.CreateFromAxisAngle(Vector3.Normalize(-Framework(overview.Eye)),_systemOverviewRoll)));
        var eye = endEye; var up = endUp; var target = focus;
        var fov = MathHelper.PiOver4;
        var aspect = GraphicsDevice.Viewport.AspectRatio;
        var viewportScale = 1f;
        if (SystemCameraTraveling && _systemActiveSlot >= 0)
        {
            var worldCamera=Matrix.Invert(_systemDepartureStartView);
            var overviewCamera=_systemArrivalOverviewView is {} savedOverview && _systemVisitingSlot>=0
                ?Matrix.Invert(savedOverview):Matrix.Invert(Matrix.CreateLookAt(endEye,focus,endUp));
            var visiting=_systemVisitingSlot>=0;
            var amount=MathHelper.SmoothStep(0,1,visiting?Math.Min(1,_systemVisitProgress):_systemTransition);
            var from=visiting?overviewCamera:worldCamera;var to=visiting?worldCamera:overviewCamera;
            eye=Vector3.Lerp(from.Translation,to.Translation,amount);
            var orientation=Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(from),Quaternion.CreateFromRotationMatrix(to),amount);
            if (_galaxyVoyagePhase is GalaxyVoyagePhase.PlanetToSystem && !visiting)
            {
                // A sky-triggered voyage starts looking away from the world.
                // Frame the departing body early so the slow pullback reveals it.
                var body=SystemWorldSphere().Center;
                var bodyUp=Vector3.Transform(Vector3.Up,orientation);
                var toward=body-eye;
                if(toward.LengthSquared()>0.0001f)
                {
                    if(Vector3.Cross(toward,bodyUp).LengthSquared()<0.0001f)
                        bodyUp=Math.Abs(Vector3.Normalize(toward).Y)<0.9f?Vector3.Up:Vector3.Right;
                    var bodyCamera=Matrix.Invert(Matrix.CreateLookAt(eye,body,bodyUp));
                    orientation=Quaternion.Slerp(orientation,Quaternion.CreateFromRotationMatrix(bodyCamera),VoyageEase(_systemTransition*4));
                }
            }
            up=Vector3.Transform(Vector3.Up,orientation);
            target=eye+Vector3.Transform(Vector3.Forward,orientation);
            var overviewBlend=visiting?1-amount:amount;
            fov=MathHelper.Lerp(_systemDepartureStartFov,MathHelper.PiOver4,overviewBlend);
            var worldHeight=Math.Max(1,MapViewportHeight);
            aspect=MathHelper.Lerp(GraphicsDevice.Viewport.Width/(float)worldHeight,aspect,overviewBlend);
            viewportScale=MathHelper.Lerp(worldHeight/(float)GraphicsDevice.Viewport.Height,1,overviewBlend);
        }
        var forward = Vector3.Normalize(target - eye);
        if (Vector3.Cross(forward, up).LengthSquared() < 0.0001f)
            up = Math.Abs(forward.Y) < 0.9f ? Vector3.Up : Vector3.Right;
        var far = Vector3.Distance(eye, sun) + SystemSceneScale * (SystemOrbitRadius(SystemOrbitCount - 1) + 12) + 32;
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
        _systemDepthOrder.Add((-1, Vector3.Distance(eye, SystemScenePoint(SystemCanonicalStar(0)))));
        if(_systemBinary)_systemDepthOrder.Add((-3,Vector3.Distance(eye,SystemScenePoint(SystemCanonicalStar(1)))));
        for (var slot = 0; slot < _systemWorlds.Length; slot++)
        {
            if (!includeActiveWorld && (slot == _systemActiveSlot || !ShowEffect(WorldEffect.Planets))) continue;
            if(!includeActiveWorld && IsNearbySisterMoon(slot))continue;
            if(!includeActiveWorld && slot==MoonParent(_systemActiveSlot) && _systemWorlds[slot]?.World.IsGasGiant is true)continue;
            if (_systemWorlds[slot]?.Preview is null && slot != _systemActiveSlot) continue;
            _systemDepthOrder.Add((slot == _systemActiveSlot && SystemCameraTraveling ? -2 : slot,
                Vector3.Distance(eye, SystemScenePoint(SystemCanonicalWorld(slot)))));
        }
        _systemDepthOrder.Sort(static (a, b) => b.Distance.CompareTo(a.Distance));
    }

    private void DrawCelestialBody(int slot, Matrix view, Matrix projection, float opacity, bool overview)
    {
        var canonical = slot < 0 ? SystemCanonicalStar(slot==-3?1:0) : SystemCanonicalWorld(slot);
        if (!ProjectCelestial(SystemScenePoint(canonical), view, projection, out var screen, out var depth)) return;
        var radius = (slot < 0 ? SystemSceneGeometry.SunRadius : SystemSceneGeometry.WorldRadius * SystemWorldImageScale(slot)) * SystemSceneScale;
        var pixels = CelestialImagePixels(radius, depth, projection);
        if (slot < 0)
        {
            var starType=slot==-3?_systemCompanionType:_systemStarType;
            var pixelSize=SystemStarPixelSize(pixels,overview,starType);
            if (screen.X < -pixelSize * 16 || screen.X > GraphicsDevice.Viewport.Width + pixelSize * 16 ||
                screen.Y < -pixelSize * 16 || screen.Y > GraphicsDevice.Viewport.Height + pixelSize * 16) return;
            var tint = Color.White;
            var atmosphere = _world.IsGasGiant ? 0 :
                Newt.Simulation.AtmosphereSettings.SkyStrength(_world.Atmosphere) * (overview ? SystemTravelDaylight : 1);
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
            tint=new Color(tint.ToVector3()*StarTint(starType).ToVector3());
            DrawSystemStarSprite(screen,pixelSize,tint,opacity,starType);
            if(!overview && !_capturingSystemPreview && opacity>0)
            {
                var diameter=Math.Max(1,(int)MathF.Ceiling(pixelSize*17));
                _skyStarTargets.Add((slot,new Rectangle((int)(screen.X-diameter/2f),(int)(screen.Y-diameter/2f),diameter,diameter),depth));
            }
        }
        else if (_systemWorlds[slot]?.Preview is { } image && opacity > 0)
        {
            var size = SystemWorldImagePixels(pixels);
            if (screen.X + size < 0 || screen.X - size > GraphicsDevice.Viewport.Width ||
                screen.Y + size < 0 || screen.Y - size > GraphicsDevice.Viewport.Height) return;
            var tint = overview && !SystemCameraTraveling ? Color.White : _worldCelestialSkyTint;
            var left=screen.X-size/2;var top=screen.Y-size/2;
            var bounds = new Rectangle((int)MathF.Floor(left),(int)MathF.Floor(top),
                Math.Max(1,(int)MathF.Ceiling(left+size)-(int)MathF.Floor(left)),
                Math.Max(1,(int)MathF.Ceiling(top+size)-(int)MathF.Floor(top)));
            if (!overview && !_capturingSystemPreview)
                _skyWorldTargets.Add((slot, bounds, depth));
            DrawPlanetRingImage(slot,view,projection,opacity,nearHalf:false);
            DrawOrbitingArtificialStarImage(slot,view,projection,opacity,nearHalf:false);
            _spriteBatch!.Draw(image,new Vector2(left,top),null,tint*opacity,0,Vector2.Zero,
                new Vector2(size/image.Width,size/image.Height),SpriteEffects.None,0);
            DrawPlanetRingImage(slot,view,projection,opacity,nearHalf:true);
            DrawOrbitingArtificialStarImage(slot,view,projection,opacity,nearHalf:true);
        }
    }

    private void DrawWorldCelestials(Matrix view, Matrix projection, bool inFrontOfWorld)
    {
        if (!inFrontOfWorld)
        {
            _skyWorldTargets.Clear();_skyStarTargets.Clear();
            _skyTargetView=view;_skyTargetProjection=projection;_skyTargetViewport=GraphicsDevice.Viewport;
        }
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
                if((_systemWorlds[_systemActiveSlot]?.HasRings is true || _world.HasArtificialStar || _galaxyVoyagePhase is GalaxyVoyagePhase.PlanetToSystem) &&
                   ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(_systemActiveSlot)),view,projection,out _,out var bodyDepth))
                {
                    var pixels=CelestialImagePixels(SystemSceneGeometry.WorldRadius*SystemWorldImageScale(_systemActiveSlot)*SystemSceneScale,bodyDepth,projection);
                    // Subpixel 3D bands disappear before the world becomes a thumbnail.
                    // Crossfade to its projected rings while the live geometry is still visible.
                    var cinematic=_galaxyVoyagePhase is GalaxyVoyagePhase.PlanetToSystem;
                    liveOpacity=Math.Min(liveOpacity,MathHelper.SmoothStep(0,1,Math.Clamp((pixels-(cinematic?16:8))/(cinematic?32:16),0,1)));
                }
                DrawCelestialBody(_systemActiveSlot, view, projection,
                    1 - liveOpacity, overview: true);
                if (_systemDepartureImage is not null)
                    _spriteBatch!.Draw(_systemDepartureImage, GraphicsDevice.Viewport.Bounds,
                        Color.White * liveOpacity);
            }
            else DrawCelestialBody(body.Slot, view, projection,
                1, overview: true);
        }
    }
}

