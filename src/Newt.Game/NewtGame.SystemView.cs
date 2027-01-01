using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    // Worlds remain in memory during this first system-view step. Only the visited
    // world is assigned to the simulation loop; nothing advances in this view.
    private sealed class SystemWorld(SimulationWorld world, WorldPreset preset, ulong seed,
        WorldMapType type, WorldMapShape shape, Action restore)
    {
        public readonly SimulationWorld World = world;
        public readonly WorldPreset Preset = preset;
        public readonly ulong Seed = seed;
        public readonly WorldMapType Type = type;
        public readonly WorldMapShape Shape = shape;
        public readonly Action Restore = restore;
        public int ParentSlot=-1, MoonOrder;
        public float MoonAngle;
        public bool HasRings;
        public int Number;
        public string? Name;
        public Texture2D? Preview;
        public float PreviewWorldSpan;
    }

    private const int SystemOrbitCount = SystemStarSettings.OrbitCount;
    private int _systemStarterSlot=SystemStarSettings.StarterSlot;
    private int SystemStarterSlot=>_systemStarterSlot;
    private int StartingWorldCount=5;
    private SystemWorld?[] _systemWorlds = new SystemWorld?[SystemOrbitCount];
    private readonly float[] _systemOrbitAngles = Enumerable.Range(0, SystemOrbitCount)
        .Select(_ => Random.Shared.NextSingle() * MathHelper.TwoPi).ToArray();
    private TemperatureBand SystemOrbitTemperature(int slot) => SystemStarSettings.Temperature(_systemStarType,RootOrbit(slot),_systemBinary,_systemCompanionType);
    private Color SystemOrbitColor(int slot,Color baseColor)
    {
        if(SystemOrbitTemperature(slot) is TemperatureBand.Infernal)return new Color(220,45,30);
        var temperature=SystemStarSettings.UniformTemperature(SystemOrbitTemperature(slot));
        var (r,g,b)=MapViewScale.Color(MapView.Temperature,MapViewScale.Normalize(MapView.Temperature,temperature));
        return Color.Lerp(baseColor,new Color(r,g,b),0.4f);
    }
    private string SystemOrbitLabel(int slot)
    {
        if (_systemWorlds[slot] is not { } world) return SystemOrbitTemperature(slot).ToString();
        if (!string.IsNullOrWhiteSpace(world.Name)) return world.Name;
        if(world.ParentSlot>=0)return $"{SystemOrbitLabel(world.ParentSlot)} Moon {world.MoonOrder+1}";
        var shape = GetMapShapeName(world.Shape);
        var count = _systemWorlds.Count(other => other?.Shape == world.Shape);
        var number = _systemWorlds.Take(slot + 1).Count(other => other?.Shape == world.Shape);
        return count > 1 ? $"{shape} {number}" : shape;
    }
    private bool _systemViewOpen, _systemCapturePending;
    private bool _capturingSystemPreview;
    private float _systemCameraYaw, _systemCameraPitch = 1.05f;
    private const float MinimumSystemCameraZoom=0.25f;
    private float _systemCameraZoom = 1f;
    private int _systemZoomInWheelUnits;
    private float FocusedSystemMinimumZoom=>_systemFocusSlot>=0 && _systemFocusSlot<_systemWorlds.Length && _systemWorlds[_systemFocusSlot] is not null
        ?SystemSceneGeometry.WorldRadius*SystemWorldImageScale(_systemFocusSlot)*5/SystemOverviewDistance:MinimumSystemCameraZoom;
    private void ZoomSystemCamera(int wheelDelta)
    {
        if (wheelDelta < 0 && _systemCameraZoom >= 2.999f)
        {
            _systemGalaxyWheelUnits -= wheelDelta;
            if (_systemGalaxyWheelUnits >= 3 * 120) BeginSystemToGalaxyZoom();
            return;
        }
        _systemGalaxyWheelUnits = 0;
        var minimum=FocusedSystemMinimumZoom;
        if(wheelDelta<0 || _systemFocusSlot<0)_systemZoomInWheelUnits=0;
        if(wheelDelta>0 && _systemFocusSlot>=0 && _systemCameraZoom<=minimum*1.001f)
        {
            _systemZoomInWheelUnits+=wheelDelta;
            if(_systemZoomInWheelUnits>=4*120)
            {
                _systemZoomInWheelUnits=0;VisitSystemWorld(_systemFocusSlot);return;
            }
        }
        _systemCameraZoom=Math.Clamp(_systemCameraZoom*MathF.Pow(0.85f,Math.Clamp(wheelDelta/120f,-20,20)),minimum,3f);
    }
    private int _systemRenameSlot = -1, _systemVisitingSlot = -1;
    private string _systemRenameText = "";
    private float _systemVisitProgress;
    private float _systemVisitDuration=SystemSceneGeometry.CameraTravelSeconds;
    private float _systemOrbitLineFade;
    private float SystemOrbitLineOpacity => MathHelper.SmoothStep(0, 1, _systemOrbitLineFade) *
        (_systemVisitingSlot >= 0 ? 1 - MathHelper.SmoothStep(0, 1, Math.Min(1, _systemVisitProgress / 0.1f)) : 1);
    private int _systemActiveSlot = SystemStarSettings.StarterSlot, _systemSelectedSlot = -1, _systemCreatingSlot = -1;
    private int _systemEditingSlot = -1;
    private float _systemTransition;
    private double _systemOrbitSeconds;
    private RenderTarget2D? _systemDepartureImage;
    private int _systemNextWorldNumber = 1;
    private int _systemLastClickedSlot = -1;
    private double _systemInputSeconds, _systemLastClickSeconds = -1;
    private Point _systemLastClickPosition;
    private bool _drawingSystemDeparture;
    private Matrix _systemDepartureStartView;
    private float _systemDepartureStartDistance;
    private float _systemDepartureStartFov;
    private int _systemZoomOutWheelUnits;
    private Vector3 _systemTravelSunDirection;
    private Color _systemTravelSky;
    private Vector3 _systemTravelSkyUp;
    private float _systemTravelTwilight, _systemTravelDawn;
    private float SystemTravelDaylight => !SystemCameraTraveling ? 0 : SkyVisuals.TravelDaylight(
        _systemVisitingSlot >= 0 ? _systemVisitProgress : _systemTransition, _systemVisitingSlot >= 0);

    private bool SystemCameraTraveling => _systemVisitingSlot >= 0 || _systemTransition < 1;
    private float SystemTravelProgress => _systemVisitingSlot >= 0 ? 1 - Math.Min(1, _systemVisitProgress) : _systemTransition;
    private float SystemTravelBlend => MathHelper.SmoothStep(0, 1, SystemTravelProgress);
    private void SetSystemTravelWorldCamera(bool useVisibleSky = false)
    {
        _systemDepartureStartView = (_view3D ? Matrices3D() : SystemPreviewMatrices()).View;
        _systemDepartureStartDistance = IsWalkingCamera ? 1 : Math.Max(1, _distance3D);
        _systemDepartureStartFov = ViewFieldOfView3D;
        var eye = Matrix.Invert(_systemDepartureStartView).Translation;
        var localEye = LocalPoint3D(eye);
        var sky = SkyAtCamera3D(eye);
        _systemTravelSunDirection = sky.Sun;
        _systemTravelSkyUp = _world.IsShellWorld?Matrix.Invert(_systemDepartureStartView).Up:IsPlanetoid3D ? Vector3.Normalize(eye) : SurfaceUp3D(_focus3D.X, _focus3D.Y);
        var outside = ThreeDGeometry.NexusSpaceView(_world, localEye.X, localEye.Y, localEye.Z) ||
            IsRing3D && (localEye.Z < 0 || localEye.Z > _world.Height || localEye.Y < 0);
        var blend = outside ? 1 : SkySpaceBlend3D(eye, localEye.Y);
        _systemTravelSky = Color.Lerp(sky.Sky, Color.Black, blend);
        if (useVisibleSky && _skyBoundaryFade.CurrentSky is { } visibleSky)
            _systemTravelSky = new Color(Framework(visibleSky));
        _systemTravelTwilight = TwilightStrength3D(Vector3.Dot(sky.Sun, _systemTravelSkyUp), blend);
        _systemTravelDawn = sky.Dawn;
    }

    private void OpenSystemView()
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        if (_systemViewOpen) return;
        _systemStarSelected=false;
        _systemFocusSlot=-1;_systemFocusCenter=Vector3.Zero;
        _systemCameraZoom=Math.Max(MinimumSystemCameraZoom,_systemCameraZoom);
        _systemTransferCenter=null;_systemArrivalOverviewView=null;
        if (_heldCritterId.IsValid) _heldCritterWorld ??= _world;
        _systemZoomOutWheelUnits = _systemZoomInWheelUnits = 0;
        EnsureSystemSceneFrame();
        StoreSystemWorld();
        SetSystemTravelWorldCamera(useVisibleSky: true);
        _systemLastClickedSlot = -1;
        _systemViewOpen = true;
        _systemCapturePending = true;
        _systemTransition = 0;
        _systemOrbitLineFade = 0;
        AlignSystemOverviewToDeparture();
        _systemSelectedSlot = _systemActiveSlot;
        _toolMenuOpen = _viewMenuOpen = _worldSettingsOpen = _controlsWindowOpen = false;
        _specialViewOpen = _marketHistoryOpen = _warHistoryOpen = false;
        _populationWindowMode = 0;
        _mapView = MapView.Normal;
        _screenShotRequested = false;
        ResetToolRepeat();
        CancelChartCameraPan();
        IsMouseVisible = true;
        _firstPersonMouseReady = false;
        _accumulator = TimeSpan.Zero;
    }

    private bool TryOpenSystemFromZoom(bool atMaximumZoomOut, int wheelDelta, bool allowMouseInput)
    {
        if (!allowMouseInput || !atMaximumZoomOut || wheelDelta > 0)
        {
            _systemZoomOutWheelUnits = 0;
            return false;
        }
        if (wheelDelta >= 0) return false;
        _systemZoomOutWheelUnits -= wheelDelta;
        if (_systemZoomOutWheelUnits < 4 * 120) return false;
        OpenSystemView();
        return true;
    }

    private void StoreSystemWorld()
    {
        if (_systemActiveSlot < 0) return;
        var previous = _systemWorlds[_systemActiveSlot];
        var shots = _rifleShots.ToArray(); var drops = _itemDrops.ToArray();
        var arrivals = _teleportArrivals.ToArray(); var teleportSeconds = _teleportEffectSeconds;
        var lightning3D = _lightningBolts3D.ToArray(); var lightning2D = _lightningBolts2D.ToArray();
        var animation = _environmentAnimationSeconds;
        var life = _lifeEnabled; var sentience = _sentienceEnabled;
        var solarEast = _systemSolarEast; var solarSouth = _systemSolarSouth;
        var solarAxis = _systemSunRotationAxis; var solarTick = _systemSunAlignmentTick;
        var solarValid = _systemSkyFrameValid;
        var slot = new SystemWorld(_world, _preset, _seed, _mapType, _mapShape, () =>
        {
            _rifleShots.Clear(); _rifleShots.AddRange(shots);
            _itemDrops.Clear(); _itemDrops.AddRange(drops);
            _teleportArrivals.Clear(); foreach (var pair in arrivals) _teleportArrivals.Add(pair.Key, pair.Value);
            _teleportEffectSeconds = teleportSeconds;
            _lightningBolts3D.Clear(); _lightningBolts3D.AddRange(lightning3D);
            _lightningBolts2D.Clear(); _lightningBolts2D.AddRange(lightning2D);
            _environmentAnimationSeconds = animation;
            _lifeEnabled = life; _sentienceEnabled = sentience;
            _systemSolarEast = solarEast; _systemSolarSouth = solarSouth;
            _systemSunRotationAxis = solarAxis; _systemSunAlignmentTick = solarTick;
            _systemSkyFrameValid = _systemSunAligned = solarValid;
        }) { Preview = previous?.Preview, PreviewWorldSpan = previous?.PreviewWorldSpan ?? 0,
            HasRings=_mapShape is WorldMapShape.Planetoid && MoonParent(_systemActiveSlot)<0 && (_systemActiveSlot==_systemCreatingSlot?_menuPlanetRings:previous?.HasRings??false),
            ParentSlot=previous?.ParentSlot??(_systemActiveSlot==_systemCreatingSlot?_creatingMoonParent:-1),
            MoonOrder=previous?.MoonOrder??(_creatingMoonParent>=0?Enumerable.Range(0,MaximumMoons).First(order=>!_systemWorlds.Any(other=>other?.ParentSlot==_creatingMoonParent && other.MoonOrder==order)):0),
            MoonAngle=previous?.MoonAngle??Random.Shared.NextSingle()*MathHelper.TwoPi,
            Number = previous?.Number ?? _systemNextWorldNumber++, Name = previous?.Name };
        _systemWorlds[_systemActiveSlot] = slot;
        RefreshSystemOrbitSpacing();
        UpdateMoonShielding(_systemActiveSlot);
        foreach(var child in Enumerable.Range(SystemOrbitCount,_systemWorlds.Length-SystemOrbitCount).Where(child=>_systemWorlds[child]?.ParentSlot==_systemActiveSlot))UpdateMoonShielding(child);
    }

    private void VisitSystemWorld(int slot)
    {
        _systemStarSelected=false;
        if (_systemWorlds[slot] is null || _systemVisitingSlot >= 0) return;
        var overviewCamera=Matrix.Invert(SharedSystemMatrices().View);
        var overviewEye=CanonicalScenePoint(overviewCamera.Translation);
        var overviewForward=CanonicalSceneDirection(overviewCamera.Forward);
        var overviewUp=CanonicalSceneDirection(overviewCamera.Up);
        EnterSystemWorld(slot);
        _skyBoundaryFade = new SkyBoundaryFade();
        ResetSystemWorldCamera();
        ConfigureSmoothArrival(overviewEye,overviewForward,overviewUp);
        AlignSystemWorldSun(slot);
        StoreSystemWorld();
        SetSystemTravelWorldCamera();
        var arrivalEye=SystemScenePoint(overviewEye);
        _systemArrivalOverviewView=Matrix.CreateLookAt(arrivalEye,arrivalEye+SystemSceneDirection(overviewForward),SystemSceneDirection(overviewUp));
        _systemVisitDuration=SystemSceneGeometry.VisitDuration(Vector3.Distance(arrivalEye,Matrix.Invert(_systemDepartureStartView).Translation),SystemWorldSphere().Radius);
        _systemViewOpen = true;
        _systemCapturePending = false;
        _systemTransition = 1;
        _systemVisitingSlot = slot;
        _systemVisitProgress = 0;
        IsMouseVisible = true;
    }

    private Vector2 RandomWorldArrivalPosition()
    {
        bool Suitable(GridPosition tile, bool dry) => _world.Contains(tile) &&
            _world.GetTerrain(tile) is not Terrain.MegaWall &&
            !ThreeDGeometry.PlayerUsesOpenAirMovement(_world, tile) &&
            _world.GetSurfaceCover(tile) is not SurfaceCover.Lava &&
            (!dry || _world.GetTerrain(tile) is not (Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows) &&
                _world.GetSurfaceWater(tile) is SurfaceWaterKind.None);
        for (var attempt = 0; attempt < 256; attempt++)
        {
            var tile = new GridPosition(Random.Shared.Next(_world.Width), Random.Shared.Next(_world.Height));
            if (Suitable(tile, dry: true)) return new Vector2(tile.X + 0.5f, tile.Y + 0.5f);
        }
        // Handle tiny islands and all-ocean worlds without landing in a wall or Nexus gap.
        foreach (var dry in new[] { true, false })
        {
            var count = 0;
            var chosen = Vector2.Zero;
            for (var y = 0; y < _world.Height; y++)
            for (var x = 0; x < _world.Width; x++)
            {
                var tile = new GridPosition(x,y);
                if (Suitable(tile,dry) && Random.Shared.Next(++count) == 0)
                    chosen = new Vector2(x + 0.5f,y + 0.5f);
            }
            if (count > 0) return chosen;
        }
        var fallback = ThreeDGeometry.PlayerSpawnPosition(_world, new(_world.Width / 2f,_world.Height / 2f));
        return new Vector2(fallback.X,fallback.Y);
    }

    private void ResetSystemWorldCamera()
    {
        _view3D = true;
        _focus3D = RandomWorldArrivalPosition();
        _yaw3D = MathHelper.PiOver4; _pitch3D = IsWalkingCamera ? 0.45f : 0.85f;
        _distance3D = _world.IsShellWorld?Math.Clamp(SystemWorldSphere().Radius*0.45f,8,40):Math.Clamp(SystemWorldSphere().Radius * 2, 80, MaximumDistance3D);
        _viewZoomStep3D = 0; _cameraX = _cameraY = 0;
        _firstPersonFlying = _firstPersonUnderIce = false;
        _playerBelowWorld = false;
        _firstPersonFallVelocity = 0;
        _playerTunnelRoute = [];
        _firstPersonCrossing = false;
        _ringCameraTurnRemaining = _ringCameraTurnStartOffset = 0;
        _shellCameraTurnRemaining=0;
        if (IsWalkingCamera)
        {
            PlacePlayerOnMap3D();
            var surfaceEye = _firstPersonEyeHeight;
            var arrivalHeight = _world.IsShellWorld?Math.Min(PlanetoidGeometry.Radius(_world.Width)*0.45f,Math.Max(12,surfaceEye+8)):Math.Max(32, surfaceEye + 24);
            if (IsRing3D)
                arrivalHeight = Math.Min(arrivalHeight, Math.Max(surfaceEye, ThreeDGeometry.RingFlightCeiling(_world.Width) * 0.8f));
            _firstPersonEyeHeight = arrivalHeight;
            _firstPersonFlying = true;
        }
        _firstPersonMouseReady = false;
    }

    private void EnterSystemWorld(int slot)
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        if (_systemWorlds[slot] is not { } saved) return;
        if (slot != _systemActiveSlot)
        {
            _preset = saved.Preset; _seed = saved.Seed; _mapType = saved.Type; _mapShape = saved.Shape;
            GenerateWorld(saved.World);
            saved.Restore();
        }
        foreach (var tile in _world.ConsumeBanishArrivals())
            _teleportArrivals[tile] = (_teleportEffectSeconds, WaveKind.BanishArrival);
        _systemActiveSlot = slot;
        _world.SetOrbitalColdLevels(SystemStarSettings.ColdLevels(_systemStarType,RootOrbit(slot),_systemBinary,_systemCompanionType));
        UpdateMoonShielding(slot);
        _world.ConfigureRadiation(SystemStellarSpectrum(slot),_world.Shielding);
        AlignOrbitalSeasons(refreshClimate: true);
        _systemViewOpen = false;
        _systemSelectedSlot = -1;
        _setupMenuOpen = false;
        _accumulator = TimeSpan.Zero;
        _firstPersonMouseReady = false;
        _waitingForInputRelease = true;
        IsMouseVisible = !IsWalkingCamera || _playerCursorFree;
    }

    private void DestroySystemWorld(int slot)
    {
        foreach(var child in Enumerable.Range(SystemOrbitCount,_systemWorlds.Length-SystemOrbitCount).Where(child=>_systemWorlds[child]?.ParentSlot==slot).ToArray())DestroySystemWorld(child);
        _systemWorlds[slot]?.Preview?.Dispose();
        _systemWorlds[slot] = null;
        RefreshSystemOrbitSpacing();
        if (_systemActiveSlot == slot) _systemActiveSlot = -1;
        _systemSelectedSlot = -1;
        _systemDepartureImage?.Dispose(); _systemDepartureImage = null;
        _systemTransition = 1;
    }

    private void CreateSystemWorld(int slot)
    {
        if(!SystemOrbitAvailable(slot))return;
        if(slot<SystemOrbitCount)_creatingMoonParent=-1;
        _systemStarSelected=false;
        _systemEditingSlot = -1;
        _systemCreatingSlot = slot;
        OpenMapSelector();
        _seed = CreateRandomSeed();
        FinishSeedTyping();
    }

    private void EditVisitedWorld()
    {
        if(SettlementCommandActive)return;
        if (_systemActiveSlot < 0) return;
        StoreSystemWorld();
        EditSystemWorld(_systemActiveSlot);
        _viewMenuOpen = false;
        _uiMouseCaptured = true;
    }

    private void GenerateVisitedWorldInPlace(SimulationWorld? generated=null)
    {
        var camera = (_focus3D, _yaw3D, _pitch3D, _distance3D, _cameraX, _cameraY,
            _firstPersonEyeHeight, _firstPersonFallVelocity, _firstPersonFlying,
            _firstPersonUnderIce, _playerBelowWorld, _firstPersonCrossing,
            _ringCameraTurnRemaining, _ringCameraTurnStartOffset, _distantCameraTracking);
        GenerateWorld(generated,newlyGenerated:generated is not null);
        (_focus3D, _yaw3D, _pitch3D, _distance3D, _cameraX, _cameraY,
            _firstPersonEyeHeight, _firstPersonFallVelocity, _firstPersonFlying,
            _firstPersonUnderIce, _playerBelowWorld, _firstPersonCrossing,
            _ringCameraTurnRemaining, _ringCameraTurnStartOffset, _distantCameraTracking) = camera;
        if(_world.IsGasGiant && IsWalkingCamera)
        {
            _firstPersonUnderIce=false;
            _firstPersonEyeHeight=Math.Max(_firstPersonEyeHeight,SimulationWorld.GasGiantNavigationHeight+FirstPersonEyeOffset);
        }
    }

    private bool _completeVisitedEditAfterTransition;
    private bool _visitedEditNeedsClimateRefresh=true;
    private void CompleteVisitedWorldEdit()
    {
        _systemActiveSlot = _systemCreatingSlot;
        StoreSystemWorld();
        _systemCreatingSlot = -1;
        _creatingMoonParent=-1;
        if(_visitedEditNeedsClimateRefresh)
        {
            _lightningBolts2D.Clear(); _lightningBolts3D.Clear();
            AlignOrbitalSeasons(refreshClimate:true);
            AlignSystemWorldSun(_systemActiveSlot);
        }
        _visitedEditNeedsClimateRefresh=true;
        StoreSystemWorld();
        CaptureSystemDeparture(new GameTime());
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _systemSelectedSlot = -1;
        _waitingForInputRelease = true;
        IsMouseVisible = !IsWalkingCamera || _playerCursorFree;
    }

    private void EditSystemWorld(int slot)
    {
        if (_systemWorlds[slot] is not { } saved) return;
        var original = (_world, _mapShape, _mapType, _preset, _seed);
        _systemCreatingSlot = -1;
        _systemEditingSlot = slot;
        _systemRenameSlot = -1;
        _world = saved.World; _mapShape = saved.Shape; _mapType = saved.Type; _preset = saved.Preset; _seed = saved.Seed;
        try
        {
            OpenMapSelector();
            _menuTemperature = saved.World.ConfiguredTemperature;
        }
        finally { (_world, _mapShape, _mapType, _preset, _seed) = original; }
        _setupOriginalSettings.Seed = _seed;
        _seed = saved.Seed;
    }

    private void CompleteSystemWorldCreation()
    {
        _systemActiveSlot = _systemCreatingSlot;
        StoreSystemWorld();
        _systemCreatingSlot = -1;
        _creatingMoonParent=-1;
        _lightningBolts2D.Clear(); _lightningBolts3D.Clear();
        StoreSystemWorld();
        VisitSystemWorld(_systemActiveSlot);
        _systemCapturePending = true;
    }

    private Vector2 SystemScreenCenter => new(GraphicsDevice.Viewport.Width / 2f, GraphicsDevice.Viewport.Height / 2f);
    private Vector2 SystemSunCenter => SystemSunAppearance().Position;
    private Vector2 SystemOrbitPosition(int slot)
    {
        var (view, projection) = SharedSystemMatrices();
        ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(slot)), view, projection, out var screen, out _);
        return screen;
    }
    private Vector2 SystemProjectOrbit(float radius, float angle)
    {
        var (view, projection) = SharedSystemMatrices();
        ProjectCelestial(SystemScenePoint(new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius)),
            view, projection, out var screen, out _);
        return screen;
    }
    private Rectangle SystemWorldBounds(int slot)
    {
        var point = SystemOrbitPosition(slot);
        const int size = 28;
        return new((int)point.X - size / 2, (int)point.Y - size / 2, size, size);
    }
    private Rectangle SystemWorldHitBounds(int slot)
    {
        var marker = SystemWorldBounds(slot);
        if (_systemWorlds[slot] is null) return marker;
        var (view, projection) = SharedSystemMatrices();
        if (!ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(slot)), view, projection, out var screen, out var depth)) return marker;
        var pixels = CelestialImagePixels(SystemSceneGeometry.WorldRadius * SystemWorldImageScale(slot) * SystemSceneScale, depth, projection);
        var size = Math.Max(1,(int)MathF.Ceiling(SystemWorldImagePixels(pixels)));
        return Rectangle.Union(marker, new((int)screen.X - size / 2, (int)screen.Y - size / 2, size, size));
    }
    private string SystemOverviewTitle=>$"SYSTEM{(_galaxySystems is null ? "" : $" {_currentGalaxySystem+1}")} / {SystemStarDescription}";
    private int SystemWorldCount=>_systemWorlds.Count(world=>world is not null);
    private Rectangle SystemOverviewBounds=>new(12,12,
        Math.Min(GraphicsDevice.Viewport.Width-24,Math.Max(360,(int)MathF.Ceiling(_hudFont?.MeasureString(SystemOverviewTitle).X??0)+24)),180);
    private bool SystemStarterAvailable=>SystemHasStarter && SystemStarterSlot>=0 &&
        SystemStarterSlot<_systemWorlds.Length && _systemWorlds[SystemStarterSlot] is not null;
    private Rectangle SystemStarterBounds=>new(SystemOverviewBounds.X+12,SystemOverviewBounds.Y+142,112,28);
    private Rectangle SystemGalaxyButtonBounds=>new(SystemOverviewBounds.Right-130,SystemOverviewBounds.Y+142,118,28);
    private Rectangle SystemReturnButtonBounds=>new(SystemOverviewBounds.Right-148,SystemOverviewBounds.Y+106,136,28);
    private Rectangle SystemRegenerateButtonBounds=>new(SystemOverviewBounds.X+12,SystemOverviewBounds.Y+106,190,28);
    private bool HandleSystemOverviewInput(KeyboardState keyboard, MouseState mouse)
    {
        var clicked = mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if (WasPressed(keyboard, Keys.G) || (clicked && SystemGalaxyButtonBounds.Contains(mouse.Position)))
        {
            BeginSystemToGalaxyZoom();
            return true;
        }
        if (WasPressed(keyboard, Keys.H) || (SystemStarterAvailable && clicked && SystemStarterBounds.Contains(mouse.Position)))
        {
            if(SystemStarterAvailable)FocusSystemWorld(SystemStarterSlot);
            return true;
        }
        if (!clicked || !SystemOverviewBounds.Contains(mouse.Position)) return false;
        if(SystemRegenerateButtonBounds.Contains(mouse.Position))RegenerateSystem();
        else if(_systemActiveSlot>=0 && SystemReturnButtonBounds.Contains(mouse.Position))VisitSystemWorld(_systemActiveSlot);
        return true;
    }
    private void DrawSystemOverview()
    {
        var bounds=SystemOverviewBounds;
        DrawUiPanel(bounds);
        _spriteBatch!.DrawString(_hudFont!,SystemOverviewTitle,new Vector2(bounds.X+12,bounds.Y+10),UiAccent);
        _spriteBatch.DrawString(_hudFont!,$"Worlds: {SystemWorldCount} | Neighboring systems: {GalaxyGeometry.Neighbors(_galaxyLinks,_currentGalaxySystem).Count()}",new Vector2(bounds.X+12,bounds.Y+34),UiText);
        _spriteBatch.DrawString(_hudFont!,"Empty slot: new world; zoom out: galaxy",new Vector2(bounds.X+12,bounds.Y+57),UiMuted);
        _spriteBatch.DrawString(_hudFont!,"Arrows / drag: orbit; wheel or +/-: zoom",new Vector2(bounds.X+12,bounds.Y+78),UiMuted);
        if(SystemStarterAvailable)DrawSystemButton(SystemStarterBounds,"H: Starter");
        DrawSystemButton(SystemGalaxyButtonBounds,"G: Galaxy View");
        DrawSystemButton(SystemRegenerateButtonBounds,"N: regenerate system");
        if(_systemActiveSlot>=0)DrawSystemButton(SystemReturnButtonBounds,"M / Esc: return");
    }
    private bool SystemWorldDetailsSelected => !_systemStarSelected && _systemSelectedSlot>=0 && _systemSelectedSlot<_systemWorlds.Length &&
        _systemWorlds[_systemSelectedSlot] is not null;
    private int SystemSelectionHeight => _systemStarSelected?250+SystemOrbitCount*22+16:SystemWorldDetailsSelected?(MoonCapacity(_systemSelectedSlot)>0?192:156):116;
    private Rectangle SystemSelectionBounds => new(16,GraphicsDevice.Viewport.Height-SystemSelectionHeight-16,
        Math.Min(640,GraphicsDevice.Viewport.Width-32),SystemSelectionHeight);
    private Rectangle SystemVisitBounds => new(SystemSelectionBounds.Right-392,SystemSelectionBounds.Bottom-40,88,28);
    private Rectangle SystemEditBounds => new(SystemSelectionBounds.Right-296,SystemSelectionBounds.Bottom-40,88,28);
    private Rectangle SystemRenameBounds => new(SystemSelectionBounds.Right-200,SystemSelectionBounds.Bottom-40,88,28);
    private Rectangle SystemDestroyBounds => new(SystemSelectionBounds.Right-104,SystemSelectionBounds.Bottom-40,88,28);

    private (string Field, string Exposure) SystemWorldRadiationDetails(int slot, SimulationWorld world)
    {
        var field = $"Magnetic field: {world.EffectiveMagneticShielding}{(MoonParent(slot)>=0?" (parent protection)":"")} / Atmosphere: {world.Atmosphere}";
        return (field, $"Exposure: {world.StellarRadiation.Total}");
    }

    private void UpdateSystemView(GameTime time, KeyboardState keyboard, MouseState mouse, bool acceptInput)
    {
        if(_systemFlightActive){UpdateSystemFlight(time,keyboard,mouse,acceptInput);return;}
        _systemInputSeconds += time.ElapsedGameTime.TotalSeconds;
        UpdateSystemFocus((float)time.ElapsedGameTime.TotalSeconds);
        if (_systemVisitingSlot >= 0)
        {
            if (IsActive) _systemVisitProgress += (float)time.ElapsedGameTime.TotalSeconds / _systemVisitDuration;
            if (_systemVisitProgress >= 1)
            {
                _systemVisitingSlot = -1;
                FinishSystemTransfer();
                _systemArrivalOverviewView=null;
                _systemViewOpen = false;
                _waitingForInputRelease = true;
                IsMouseVisible = !IsWalkingCamera || _playerCursorFree;
            }
            return;
        }
        if (IsActive)
        {
            if (_systemTransition >= 1 && _skyWorldTravelSlot >= 0)
            {
                var destination = _skyWorldTravelSlot;
                _skyWorldTravelSlot = -1;
                VisitSystemWorld(destination);
                return;
            }
            if (_systemTransition >= 1)
            {
                _systemOrbitSeconds += time.ElapsedGameTime.TotalSeconds;
                _systemOrbitLineFade = Math.Min(1, _systemOrbitLineFade + (float)time.ElapsedGameTime.TotalSeconds / 0.35f);
            }
            _systemTransition = Math.Min(1, _systemTransition + (float)time.ElapsedGameTime.TotalSeconds / SystemSceneGeometry.CameraTravelSeconds);
        }
        ResetToolMenuKeyRepeat(); ResetToolRepeat();
        _accumulator = TimeSpan.Zero;
        if (!acceptInput) return;
        if (_setupMenuOpen) { HandleSetupMenu(keyboard, mouse); return; }
        if (_systemRenameSlot >= 0)
        {
            if (WasPressed(keyboard, Keys.Escape)) _systemRenameSlot = -1;
            else if (WasPressed(keyboard, Keys.Enter) || mouse.LeftButton == ButtonState.Pressed &&
                _previousMouse.LeftButton == ButtonState.Released && SystemRenameBounds.Contains(mouse.Position))
                FinishSystemRename();
            return;
        }
        if(HandleSystemOverviewInput(keyboard,mouse))return;
        if(WasPressed(keyboard,Keys.V) && _systemTransition>=1)
        {BeginFlightFromOverview(false);return;}
        if (WasPressed(keyboard, Keys.N))
        {
            RegenerateSystem();
            return;
        }
        if (_systemTransition >= 1)
        {
            ZoomSystemCamera(CameraZoomDelta(mouse, ZoomKeyStep(keyboard, time.ElapsedGameTime.TotalSeconds)));
            if(_systemVisitingSlot>=0)return;
            var rotation = (float)time.ElapsedGameTime.TotalSeconds * 1.2f;
            if (keyboard.IsKeyDown(Keys.Left)) _systemCameraYaw -= rotation;
            if (keyboard.IsKeyDown(Keys.Right)) _systemCameraYaw += rotation;
            if (keyboard.IsKeyDown(Keys.Up)) _systemCameraPitch += rotation;
            if (keyboard.IsKeyDown(Keys.Down)) _systemCameraPitch -= rotation;
            if (mouse.MiddleButton == ButtonState.Pressed && _previousMouse.MiddleButton == ButtonState.Pressed)
            {
                _systemCameraYaw += (mouse.X - _previousMouse.X) * 0.006f;
                _systemCameraPitch += (mouse.Y - _previousMouse.Y) * 0.006f;
            }
            // Wrap complete turns rather than stopping at the orbital plane or poles.
            _systemCameraPitch = MathHelper.WrapAngle(_systemCameraPitch);
            _systemCameraYaw = MathHelper.WrapAngle(_systemCameraYaw);
            if (mouse.MiddleButton == ButtonState.Pressed) return;
        }
        if (WasPressed(keyboard, Keys.Escape) && _systemStarSelected){_systemStarSelected=false;return;}
        if (WasPressed(keyboard, Keys.Escape) || WasPressed(keyboard, Keys.M))
        {
            if (_systemActiveSlot >= 0) VisitSystemWorld(_systemActiveSlot);
            return;
        }
        if (_systemTransition < 1 || mouse.LeftButton != ButtonState.Pressed || _previousMouse.LeftButton != ButtonState.Released) return;
        if(_systemStarSelected && SystemSelectionBounds.Contains(mouse.Position))
        {
            HandleSystemStarEditor(mouse.Position);
            return;
        }
        if (_systemSelectedSlot >= 0 && _systemSelectedSlot < _systemWorlds.Length && _systemWorlds[_systemSelectedSlot] is not null)
        {
            if (MoonCapacity(_systemSelectedSlot)>0 && SystemAddMoonBounds.Contains(mouse.Position)){AddSystemMoon(_systemSelectedSlot);return;}
            if (SystemVisitBounds.Contains(mouse.Position)) { VisitSystemWorld(_systemSelectedSlot); return; }
            if (SystemEditBounds.Contains(mouse.Position)) { EditSystemWorld(_systemSelectedSlot); return; }
            if (SystemRenameBounds.Contains(mouse.Position))
            {
                _systemRenameSlot = _systemSelectedSlot;
                _systemRenameText = SystemOrbitLabel(_systemSelectedSlot);
                return;
            }
            if (SystemDestroyBounds.Contains(mouse.Position)) { DestroySystemWorld(_systemSelectedSlot); return; }
            if (SystemSelectionBounds.Contains(mouse.Position)) return;
        }
        if(PointerOverSystemStar(mouse.Position))
        {
            OpenSystemStarEditor();
            return;
        }
        _systemStarSelected=false;
        foreach(var slot in Enumerable.Range(0,_systemWorlds.Length).OrderBy(slot=>slot<SystemOrbitCount?1:0))
        {
            if (slot>=SystemOrbitCount && _systemWorlds[slot] is null)continue;
            if (SystemOrbitAvailable(slot) && SystemWorldHitBounds(slot).Contains(mouse.Position))
            {
                if (_systemWorlds[slot] is null) CreateSystemWorld(slot);
                else
                {
                    ReorientSystemOverview();
                    var delta = mouse.Position - _systemLastClickPosition;
                    if (_systemLastClickedSlot == slot && _systemInputSeconds - _systemLastClickSeconds <= 0.45 &&
                        delta.X * delta.X + delta.Y * delta.Y <= 100)
                    {
                        _systemLastClickedSlot = -1;
                        VisitSystemWorld(slot);
                    }
                    else
                    {
                        FocusSystemWorld(slot);
                        _systemLastClickedSlot = slot;
                        _systemLastClickSeconds = _systemInputSeconds;
                        _systemLastClickPosition = mouse.Position;
                    }
                }
                return;
            }
        }
        if(HandleSkyGalaxyTravel(mouse.Position))return;
        _systemSelectedSlot = -1;
    }

    private void CaptureSystemDeparture(GameTime time)
    {
        _systemCapturePending = false;
        _systemDepartureImage?.Dispose();
        var viewport = GraphicsDevice.Viewport;
        var targets = GraphicsDevice.GetRenderTargets();
        var previousSystemView = _systemViewOpen;
        var image = new RenderTarget2D(GraphicsDevice, viewport.Width, viewport.Height, false,
            SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        _systemDepartureImage = image;
        if (_systemActiveSlot >= 0 && _systemWorlds[_systemActiveSlot] is { } slot)
        {
            slot.Preview?.Dispose();
            using var isolated = new RenderTarget2D(GraphicsDevice, viewport.Width, viewport.Height, false,
                SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousView = _view3D;
            var previousPlayerView = _playerView;
            _view3D = true; _playerView = PlayerView.FreeCamera;
            _systemViewOpen = false; _capturingScreenShot = true; _capturingSystemPreview = true;
            try
            {
                GraphicsDevice.SetRenderTarget(isolated);
                DrawFrame(time);
            }
            finally
            {
                GraphicsDevice.SetRenderTargets(targets); GraphicsDevice.Viewport = viewport;
                _systemViewOpen = previousSystemView; _capturingScreenShot = false; _capturingSystemPreview = false;
                _view3D = previousView; _playerView = previousPlayerView;
            }
            var pixels = new Color[isolated.Width * isolated.Height];
            isolated.GetData(pixels);
            var left = isolated.Width; var top = isolated.Height; var right = -1; var bottom = -1;
            for (var y = 0; y < isolated.Height; y++)
            for (var x = 0; x < isolated.Width; x++)
            {
                if (pixels[y * isolated.Width + x].A == 0) continue;
                left = Math.Min(left, x); top = Math.Min(top, y);
                right = Math.Max(right, x); bottom = Math.Max(bottom, y);
            }
            var source = right >= left ? new Rectangle(left, top, right - left + 1, bottom - top + 1) : isolated.Bounds;
            // Crop-to-fit thumbnails must retain their world-units-per-pixel scale.
            slot.PreviewWorldSpan = Math.Max(source.Width, source.Height) * SystemWorldSphere().Radius * 2.15f / isolated.Height;
            const int width = 256, height = 256;
            var preview = new RenderTarget2D(GraphicsDevice, width, height);
            GraphicsDevice.SetRenderTarget(preview); GraphicsDevice.Clear(Color.Transparent);
            _spriteBatch!.Begin(samplerState: SamplerState.PointClamp);
            var scale = Math.Min(248f / source.Width, 248f / source.Height);
            var imageWidth = Math.Max(1, (int)(source.Width * scale));
            var imageHeight = Math.Max(1, (int)(source.Height * scale));
            _spriteBatch.Draw(isolated, new Rectangle((width - imageWidth) / 2, (height - imageHeight) / 2,
                imageWidth, imageHeight), source, Color.White);
            _spriteBatch.End(); GraphicsDevice.SetRenderTargets(targets); GraphicsDevice.Viewport = viewport;
            slot.Preview = preview;
            RefreshSystemOrbitSpacing();
        }
    }

    private void AcceptSystemNameCharacter(char character)
    {
        if (!_systemViewOpen || _systemRenameSlot < 0) return;
        if (character == '\b')
        {
            if (_systemRenameText.Length > 0) _systemRenameText = _systemRenameText[..^1];
        }
        else if (!char.IsControl(character) && _systemRenameText.Length < 40)
            _systemRenameText += character;
    }

    private void FinishSystemRename()
    {
        if (_systemRenameSlot >= 0 && _systemWorlds[_systemRenameSlot] is { } world &&
            !string.IsNullOrWhiteSpace(_systemRenameText)) world.Name = _systemRenameText.Trim();
        _systemRenameSlot = -1;
    }

    private (Vector3 Center, float Radius) SystemWorldSphere()
    {
        Vector3 center;
        float radius;
        if(_world.FloatingPlatforms is not null)
        {
            center=Vector3.Zero;
            radius=PlanetoidGeometry.Radius(_world.Width)+FloatingPlatformLayout.HeightOffset+16;
        }
        else if (IsPlanetoid3D)
        {
            center = Vector3.Zero;
            radius = PlanetoidGeometry.Radius(_world.Width) + (_world.IsShellWorld?1:14);
        }
        else if (IsRing3D)
        {
            var ringRadius = RingGeometry.Radius(_world.Width);
            center = new Vector3(0, ringRadius, 0);
            radius = MathF.Sqrt((ringRadius + 14) * (ringRadius + 14) + _world.Height * _world.Height / 4f);
        }
        else
        {
            var lift = _world.Body is WorldBody.Nexus ? ThreeDGeometry.NexusMaximumPetalLift(NexusLayout.Radius(_world)) : 0;
            center = new Vector3(_world.Width / 2f, lift / 2, _world.Height / 2f);
            radius = MathF.Sqrt((float)_world.Width * _world.Width + (float)_world.Height * _world.Height + lift * lift) / 2 + 14;
        }
        return (center, radius);
    }

    private (Matrix View, Matrix Projection) SystemPreviewMatrices()
    {
        var (center, radius) = SystemWorldSphere();
        // Keep the polar opening prominent, tilted enough to reveal inner terrain.
        var direction = _world.IsShellWorld ? Vector3.Normalize(new Vector3(.25f,1,.15f)) : Vector3.Normalize(new Vector3(1, 0.9f, 1.4f));
        var imageUp = _world.IsShellWorld ? Vector3.Backward : Vector3.Up;
        var eye = center + direction * radius * 3;
        var span = radius * 2.15f;
        return (Matrix.CreateLookAt(eye, center, imageUp),
            Matrix.CreateOrthographic(span * GraphicsDevice.Viewport.AspectRatio, span, 0.1f, radius * 6));
    }

    private (Matrix View, Matrix Projection) SystemDepartureMatrices() => SharedSystemMatrices();

    private void DrawSystemDepartureScene()
    {
        var viewport = GraphicsDevice.Viewport;
        if (_systemDepartureImage is null || _systemDepartureImage.Width != viewport.Width || _systemDepartureImage.Height != viewport.Height)
        {
            _systemDepartureImage?.Dispose();
            _systemDepartureImage = new RenderTarget2D(GraphicsDevice, viewport.Width, viewport.Height, false,
                SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        }
        var targets = GraphicsDevice.GetRenderTargets();
        var playerView = _playerView;
        _playerView = PlayerView.FreeCamera;
        _drawingSystemDeparture = true; _capturingScreenShot = true;
        try
        {
            GraphicsDevice.SetRenderTarget(_systemDepartureImage);
            DrawWorld3D(_environmentAnimationSeconds);
        }
        finally
        {
            GraphicsDevice.SetRenderTargets(targets); GraphicsDevice.Viewport = viewport;
            _playerView = playerView;
            _drawingSystemDeparture = false; _capturingScreenShot = false;
        }
    }

    private void DrawSystemView(GameTime time)
    {
        if(_systemFlightActive){DrawSystemFlight(time);return;}
        if (_systemCapturePending) CaptureSystemDeparture(time);
        if (SystemCameraTraveling && _systemActiveSlot >= 0) DrawSystemDepartureScene();
        var daylight = SystemTravelDaylight;
        var transitionSky = Color.Lerp(Color.Black, _systemTravelSky, daylight);
        _worldCelestialSkyTint = new Color(Framework(SkyVisuals.SkyWorldTint(Numerics(transitionSky.ToVector3()))));
        GraphicsDevice.Clear(transitionSky);
        var viewport = GraphicsDevice.Viewport;
        var (skyView, skyProjection) = SharedSystemMatrices();
        if (SystemCameraTraveling && _systemTravelTwilight > 0 && daylight > 0)
        {
            var (worldView, worldProjection) = SystemDepartureMatrices();
            DrawTwilight3D(worldView, worldProjection, transitionSky, _systemTravelSunDirection,
                _systemTravelSkyUp, _systemTravelTwilight * daylight, _systemTravelDawn);
        }
        DrawStars3D(skyView * skyProjection, transitionSky, Vector3.Up, Vector3.Up, 0, 0, SystemStarOrientation(), SystemSceneGeometry.SkyMagnification(skyProjection.M22));
        _spriteBatch!.Begin(samplerState: SamplerState.PointClamp);
        var center = SystemSunCenter;
        var orbitOpacity = SystemOrbitLineOpacity;
        for (var slot = 0; slot < SystemOrbitCount; slot++)
        {
            if(!SystemOrbitAvailable(slot))continue;
            var radius = SystemOrbitRadius(slot);
            var last = SystemProjectOrbit(radius, 0);
            for (var segment = 1; segment <= 128 && SystemOrbitLineOpacity > 0 && _systemWorlds[slot] is not null; segment++)
            {
                var angle = segment * MathHelper.TwoPi / 128;
                var next = SystemProjectOrbit(radius, angle);
                DrawSystemLine(last, next, SystemOrbitColor(slot, new Color(45, 60, 76)) * SystemOrbitLineOpacity); last = next;
            }
            var bounds = SystemWorldBounds(slot);
            if (_systemWorlds[slot] is null)
                _spriteBatch.DrawString(_hudFont!, "+", new Vector2(bounds.X + 10, bounds.Y + 6), UiAccent * orbitOpacity);
            if (orbitOpacity > 0)
            {
                DrawSystemWorldMarker(bounds,slot,orbitOpacity);
                _spriteBatch.DrawString(_hudFont!, SystemOrbitLabel(slot),
                    new Vector2(bounds.Right + 7, bounds.Y), UiMuted * orbitOpacity);
            }
        }
        DrawSystemMoonOrbits();
        DrawSystemCelestials();
        if (SystemHasStarter && SystemStarterSlot >= 0 && SystemStarterSlot < _systemWorlds.Length &&
            _systemWorlds[SystemStarterSlot] is not null && orbitOpacity > 0)
            DrawSystemWorldMarker(SystemWorldHitBounds(SystemStarterSlot),SystemStarterSlot,orbitOpacity,overlay:true);
        if (GalaxyVoyageActive) { _spriteBatch.End();return; }
        DrawSystemOverview();
        if (_systemSelectedSlot >= 0 && _systemSelectedSlot < _systemWorlds.Length && _systemWorlds[_systemSelectedSlot] is { } selected)
        {
            DrawUiPanel(SystemSelectionBounds);
            var name = _systemRenameSlot >= 0 ? $"Name: {_systemRenameText}_" : SystemOrbitLabel(_systemSelectedSlot);
            _spriteBatch.DrawString(_hudFont!, name, new Vector2(SystemSelectionBounds.X + 12, SystemSelectionBounds.Y + 12), UiText);
            var details = WorldDescription(selected.World, selected.Shape, selected.Preset, selected.Type);
            _spriteBatch.DrawString(_hudFont!, details, new Vector2(SystemSelectionBounds.X + 12, SystemSelectionBounds.Y + 40), UiMuted);
            var radiation=SystemWorldRadiationDetails(_systemSelectedSlot,selected.World);
            _spriteBatch.DrawString(_hudFont!,radiation.Field,new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+62),UiText);
            _spriteBatch.DrawString(_hudFont!,radiation.Exposure,new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+82),UiMuted);
            if(MoonCapacity(_systemSelectedSlot)>0)DrawSystemButton(SystemAddMoonBounds,MoonCount(_systemSelectedSlot)>=MoonCapacity(_systemSelectedSlot)?$"Moons {MoonCount(_systemSelectedSlot)}/{MoonCapacity(_systemSelectedSlot)}":"Add Moon");
            DrawSystemButton(SystemVisitBounds, "Visit");
            DrawSystemButton(SystemEditBounds, "Edit");
            DrawSystemButton(SystemRenameBounds, _systemRenameSlot >= 0 ? "Done" : "Rename");
            DrawSystemButton(SystemDestroyBounds, "Destroy");
        }
        if(_systemStarSelected)DrawSystemStarPanel();
        if (_setupMenuOpen) DrawSetupMenu();
        _spriteBatch.End();
    }

    private void DrawSystemLine(Vector2 from, Vector2 to, Color color)
    {
        var delta = to - from;
        _spriteBatch!.Draw(_pixel!, from, null, color, MathF.Atan2(delta.Y, delta.X), Vector2.Zero,
            new Vector2(Math.Max(1, delta.Length()), 1), SpriteEffects.None, 0);
    }
    private void DrawSystemButton(Rectangle bounds, string text)
    {
        _spriteBatch!.Draw(_pixel!, bounds, bounds.Contains(Mouse.GetState().Position) ? UiHover : UiButton);
        _spriteBatch.DrawString(_hudFont!, text, new Vector2(bounds.X + 12, bounds.Y + 6), UiText);
    }
}
