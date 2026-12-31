using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private sealed class GalaxySystem(Vector3 position, SystemStarType star, bool binary, SystemStarType companion)
    {
        public Vector3 Position = position;
        public SystemStarType Star = star, Companion = companion;
        public bool Binary = binary;
        public bool HasStarter;
        public int NebulaColor = Random.Shared.Next(6);
        public GalaxySystemState? State;
    }
    private sealed record GalaxySystemState(SystemWorld?[] Worlds, float[] Angles, int ActiveSlot, int StarterSlot,
        int NextWorldNumber, int WorldCount, int MoonCount, double Seconds);
    private GalaxySystem[]? _galaxySystems;
    private (int A, int B)[] _galaxyLinks = [];
    private float[] _galaxyDensityGlow = [];
    private float _galaxyGlowRadius;
    private Texture2D? _galaxyGlowTexture;
    private int _currentGalaxySystem;
    private bool _galaxyViewOpen, _galaxyGeneratingSystem;
    private bool _galaxyConnectionsVisible;
    private PlayerView _galaxyArrivalPlayerView;
    private bool _galaxyArrivalCursorFree;
    private const float GalaxyRotationSeconds = 600f;
    private float _galaxyYaw = 0.2f, _galaxyPitch = 0.55f, _galaxyZoom = 1;
    private int _systemGalaxyWheelUnits;
    private int _galaxyZoomInWheelUnits;
    private int _galaxySelectedSystem=-1,_galaxyLastClickedSystem=-1;
    private Vector3 _galaxyFocusCenter;
    private double _galaxyInputSeconds,_galaxyLastClickSeconds;
    private Point _galaxyLastClickPosition;
    private readonly List<(int Id, Rectangle Bounds)> _galaxyTargets = [], _skyGalaxyTargets = [];
    private int _skyGalaxyLastClick = -1;
    private double _skyGalaxyLastClickSeconds;

    private void EnsureGalaxy()
    {
        _galaxyShape=GalaxyGeometry.NormalizeShape(_galaxyShape);
        if (_galaxySystems is not null) return;
        _galaxySystemCount=Math.Max(GalaxyGeometry.MinimumSystems,_galaxySystemCount);
        var positions = GalaxyGeometry.Positions(Random.Shared, _galaxySystemCount, _galaxyShape);
        _galaxyGlowRadius=12*MathF.Sqrt(GalaxyGeometry.Extent(_galaxySystemCount,_galaxyShape));
        _galaxyDensityGlow=GalaxyGeometry.DensityGlow(positions,_galaxyGlowRadius);
        _galaxySystems = positions.Select(position =>
        {
            var (star,binary,companion) = SystemStarSettings.RandomConfiguration(Random.Shared);
            return new GalaxySystem(Framework(position),star,binary,companion);
        }).ToArray();
        _galaxySystems[0].Star=SystemStarType.SupermassiveBlackHole;
        _galaxySystems[0].Binary=false;
        _currentGalaxySystem = Random.Shared.Next(1,_galaxySystems.Length);
        _galaxyStarterSystem = _galaxyHomeSystem = _currentGalaxySystem;
        _galaxySystems[_currentGalaxySystem].HasStarter=true;
        _galaxyLinks = GalaxyGeometry.Links(positions,Random.Shared);
        if(_systemStarType is SystemStarType.SupermassiveBlackHole)
            (_systemStarType,_systemBinary,_systemCompanionType)=SystemStarSettings.RandomConfiguration(Random.Shared);
        SyncGalaxyStar();
    }

    private bool IsCentralGalaxySystem=>_galaxySystems is not null && _currentGalaxySystem==0;

    private void SyncGalaxyStar()
    {
        if (_galaxySystems is null) return;
        var system = _galaxySystems[_currentGalaxySystem];
        system.Star = _systemStarType; system.Binary = _systemBinary; system.Companion = _systemCompanionType;
    }

    private void StoreGalaxySystem()
    {
        EnsureGalaxy();
        if (_systemActiveSlot >= 0) StoreSystemWorld();
        SyncGalaxyStar();
        _galaxySystems![_currentGalaxySystem].State = new(_systemWorlds, (float[])_systemOrbitAngles.Clone(),
            _systemActiveSlot,_systemStarterSlot,_systemNextWorldNumber,StartingWorldCount,_startingMoonCount,_systemOrbitSeconds);
    }

    private void OpenGalaxyView()
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        EnsureGalaxy(); StoreGalaxySystem();
        _galaxyViewOpen = true; _systemViewOpen = true;
        _galaxySelectedSystem=_currentGalaxySystem;_galaxyLastClickedSystem=-1;_galaxyFocusCenter=_galaxySystems![_currentGalaxySystem].Position;_galaxyZoom=1;
        _galaxyTargets.Clear(); _systemGalaxyWheelUnits = _galaxyZoomInWheelUnits = 0;
        _systemSelectedSlot = -1; _systemStarSelected = false; _viewMenuOpen = _toolMenuOpen = _setupMenuOpen = false;
        _accumulator = TimeSpan.Zero; IsMouseVisible = true;
    }

    private void OpenGalaxySystem(int id)
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        EnsureGalaxy();
        if (id < 0 || id >= _galaxySystems!.Length || _systemGenerationSteps is not null) return;
        _galaxyArrivalPlayerView = _playerView; _galaxyArrivalCursorFree = _playerCursorFree;
        if (_heldCritterId.IsValid) _heldCritterWorld ??= _world;
        StoreGalaxySystem();
        _galaxyViewOpen = false;
        if (id == _currentGalaxySystem) { FinishGalaxyArrival(); return; }
        _currentGalaxySystem = id;
        var destination = _galaxySystems[id];
        _systemStarType = destination.Star; _systemBinary = destination.Binary; _systemCompanionType = destination.Companion;
        _systemSelectedSlot = _systemFocusSlot = _systemCreatingSlot = _systemEditingSlot = _systemVisitingSlot = _systemRenameSlot = -1;
        _systemFocusCenter = Vector3.Zero; _systemStarSelected = false; _setupMenuOpen = false;
        _systemSkyFrameValid = false; _systemArrivalOverviewView = null; _systemTransferCenter = null;
        _systemDepartureImage?.Dispose(); _systemDepartureImage = null; _planetRingMeshes.Clear();
        _skyWorldTargets.Clear(); _skyStarTargets.Clear(); _skyGalaxyTargets.Clear(); _systemDepthOrder.Clear();
        _systemCapturePending = false; _systemViewOpen = true;
        _systemActiveSlot = -1;
        if (destination.State is not { } state)
        {
            _systemWorlds = new SystemWorld?[SystemOrbitCount];
            _galaxyGeneratingSystem = true;
            BeginSystemRegeneration(visitStarter:false);
            return;
        }
        _systemWorlds = state.Worlds; Array.Copy(state.Angles,_systemOrbitAngles,SystemOrbitCount);
        _systemStarterSlot = state.StarterSlot; _systemNextWorldNumber = state.NextWorldNumber;
        StartingWorldCount = state.WorldCount; _startingMoonCount = state.MoonCount; _systemOrbitSeconds = state.Seconds;
        RefreshSystemOrbitSpacing();
        var active = state.ActiveSlot >= 0 && state.ActiveSlot < _systemWorlds.Length && _systemWorlds[state.ActiveSlot] is not null
            ? state.ActiveSlot : Array.FindIndex(_systemWorlds, world => world is not null);
        if (active >= 0) EnterSystemWorld(active);
        FinishGalaxyArrival();
    }

    private void FinishGalaxyArrival()
    {
        _playerView = _galaxyArrivalPlayerView; _playerCursorFree = _galaxyArrivalCursorFree;
        if (_systemActiveSlot >= 0 && !_galaxyFlightArrivalPending) ResetSystemWorldCamera();
        _systemViewOpen = true; _galaxyViewOpen = false; _systemTransition = 1; _systemCapturePending = false;
        _systemVisitingSlot = _systemSelectedSlot = _systemFocusSlot = -1; _systemFocusCenter = Vector3.Zero;
        _systemOrbitLineFade = 1; _systemCameraZoom = 1; _systemGalaxyWheelUnits = _systemZoomInWheelUnits = 0;
        ReorientSystemOverview(); _accumulator = TimeSpan.Zero; _waitingForInputRelease = true; IsMouseVisible = true;
        if(_galaxyFlightArrivalPending)FinishFlightSystemArrival();
    }

    private Rectangle GalaxyOverviewBounds => new(12,12,Math.Min(350,GraphicsDevice.Viewport.Width-24),_galaxyEditorOpen?228:210);
    private Rectangle GalaxyHomeBounds => new(24,174,112,26);
    private Rectangle GalaxyConnectionsBounds => new(144,174,204,26);
    private Rectangle GalaxyEditBounds => new(24,140,64,26);
    private Rectangle GalaxyVisitBounds => new(212,103,136,26);
    private Rectangle GalaxyReturnBounds => new(24,103,180,26);
    private float _galaxyCameraRoll;
    private void AlignGalaxyCameraToSystem()
    {
        // Both scenes use the same canonical celestial axes. Keep their camera
        // basis identical so the constellation does not rotate during pullback.
        _galaxyYaw = _systemCameraYaw;
        _galaxyPitch = _systemCameraPitch;
        _galaxyCameraRoll = _systemOverviewRoll;
    }
    private (Matrix View, Matrix Projection) GalaxyMatrices()
    {
        if(_galaxyFlightActive)return GalaxyFlightMatrices();
        var direction = new Vector3(MathF.Sin(_galaxyYaw)*MathF.Cos(_galaxyPitch), MathF.Sin(_galaxyPitch), MathF.Cos(_galaxyYaw)*MathF.Cos(_galaxyPitch));
        var up = new Vector3(-MathF.Sin(_galaxyYaw)*MathF.Sin(_galaxyPitch), MathF.Cos(_galaxyPitch), -MathF.Cos(_galaxyYaw)*MathF.Sin(_galaxyPitch));
        up = Vector3.Transform(up,Matrix.CreateFromAxisAngle(-direction,_galaxyCameraRoll));
        return (Matrix.CreateLookAt(_galaxyFocusCenter+direction*85*GalaxyExtent*_galaxyZoom,_galaxyFocusCenter,up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4,GraphicsDevice.Viewport.AspectRatio,0.1f,1000*GalaxyExtent));
    }

    private void UpdateGalaxyView(GameTime time, KeyboardState keyboard, MouseState mouse, bool acceptInput)
    {
        if(_galaxyFlightActive){UpdateSystemFlight(time,keyboard,mouse,acceptInput);return;}
        _galaxyInputSeconds+=time.ElapsedGameTime.TotalSeconds;
        var focusTarget=_galaxySelectedSystem>=0?_galaxySystems![_galaxySelectedSystem].Position:Vector3.Zero;
        _galaxyFocusCenter=Vector3.Lerp(_galaxyFocusCenter,focusTarget,1-MathF.Exp(-5/SystemSceneGeometry.CameraTravelSeconds*(float)Math.Max(0,time.ElapsedGameTime.TotalSeconds)));
        _accumulator = TimeSpan.Zero; ResetToolRepeat();
        if (!acceptInput) return;
        if (_galaxyEditorOpen) { UpdateGalaxyEditor(keyboard,mouse); return; }
        if(WasPressed(keyboard,Keys.V)){BeginFlightFromOverview(true);return;}
        if (WasPressed(keyboard,Keys.N)) { RegenerateGalaxy(); return; }
        if (WasPressed(keyboard,Keys.M) || WasPressed(keyboard,Keys.Escape)) { BeginGalaxySystemZoom(_currentGalaxySystem); return; }
        var elapsed = (float)time.ElapsedGameTime.TotalSeconds;
        if (mouse.MiddleButton == ButtonState.Released && mouse.LeftButton == ButtonState.Released &&
            !keyboard.IsKeyDown(Keys.Left) && !keyboard.IsKeyDown(Keys.Right) &&
            !keyboard.IsKeyDown(Keys.Up) && !keyboard.IsKeyDown(Keys.Down))
            _galaxyYaw = MathHelper.WrapAngle(_galaxyYaw + MathHelper.TwoPi * elapsed / GalaxyRotationSeconds);
        var speed = elapsed * 1.2f;
        if (keyboard.IsKeyDown(Keys.Left)) _galaxyYaw -= speed;
        if (keyboard.IsKeyDown(Keys.Right)) _galaxyYaw += speed;
        if (keyboard.IsKeyDown(Keys.Up)) _galaxyPitch += speed;
        if (keyboard.IsKeyDown(Keys.Down)) _galaxyPitch -= speed;
        if (mouse.MiddleButton is ButtonState.Pressed && _previousMouse.MiddleButton is ButtonState.Pressed)
        { _galaxyYaw -= (mouse.X-_previousMouse.X)*0.006f; _galaxyPitch += (mouse.Y-_previousMouse.Y)*0.006f; }
        _galaxyPitch = MathHelper.WrapAngle(_galaxyPitch);
        var clicked = mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if (WasPressed(keyboard, Keys.H) || (clicked && GalaxyHomeBounds.Contains(mouse.Position)))
        {
            _galaxySelectedSystem = _galaxyHomeSystem;
            _galaxyLastClickedSystem = -1;
            _galaxyZoomInWheelUnits = 0;
            return;
        }
        if (ZoomGalaxyCamera(CameraZoomDelta(mouse, ZoomKeyStep(keyboard, time.ElapsedGameTime.TotalSeconds)))) return;
        if (WasPressed(keyboard, Keys.C) || (clicked && GalaxyConnectionsBounds.Contains(mouse.Position)))
        {
            _galaxyConnectionsVisible=!_galaxyConnectionsVisible;
            _galaxyLastClickedSystem=-1;
            return;
        }
        if (!clicked) return;
        if (GalaxyReturnBounds.Contains(mouse.Position)) { BeginGalaxySystemZoom(_currentGalaxySystem); return; }
        if (_galaxySelectedSystem>=0 && GalaxyVisitBounds.Contains(mouse.Position)) { BeginGalaxySystemZoom(_galaxySelectedSystem);return; }
        if(GalaxyEditBounds.Contains(mouse.Position))
        { _galaxyEditorCount=_galaxySystems!.Length;_galaxyEditorShape=GalaxyGeometry.NormalizeShape(_galaxyShape);_galaxyEditorOpen=true;_galaxyLastClickedSystem=-1;return; }
        // Panel clicks must not select stars behind it.
        if(GalaxyOverviewBounds.Contains(mouse.Position))return;
        var lastDelta=mouse.Position-_galaxyLastClickPosition;
        if(_galaxyLastClickedSystem>=0 && _galaxySelectedSystem==_galaxyLastClickedSystem &&
            _galaxyInputSeconds-_galaxyLastClickSeconds<=0.45 && lastDelta.X*lastDelta.X+lastDelta.Y*lastDelta.Y<=100)
        { var id=_galaxyLastClickedSystem;_galaxyLastClickedSystem=-1;BeginGalaxySystemZoom(id);return; }
        foreach (var target in _galaxyTargets)
            if (target.Bounds.Contains(mouse.Position))
            {
                var delta=mouse.Position-_galaxyLastClickPosition;
                if(_galaxyLastClickedSystem==target.Id && _galaxyInputSeconds-_galaxyLastClickSeconds<=0.45 && delta.X*delta.X+delta.Y*delta.Y<=100)
                { _galaxyLastClickedSystem=-1;BeginGalaxySystemZoom(target.Id);return; }
                _galaxySelectedSystem=target.Id;_galaxyLastClickedSystem=target.Id;
                _galaxyLastClickSeconds=_galaxyInputSeconds;_galaxyLastClickPosition=mouse.Position;
                _galaxyZoomInWheelUnits=0;
                return;
            }
    }

    private float MinimumGalaxyZoom=>0.08f/GalaxyExtent;
    private float GalaxyDepartureZoom=>0.35f/GalaxyExtent;
    private bool ZoomGalaxyCamera(int wheelDelta)
    {
        if(wheelDelta<0 || _galaxySelectedSystem<0)_galaxyZoomInWheelUnits=0;
        if(wheelDelta>0 && _galaxySelectedSystem>=0 && _galaxyZoom<=MinimumGalaxyZoom*1.001f)
        {
            _galaxyZoomInWheelUnits+=wheelDelta;
            if(_galaxyZoomInWheelUnits>=4*120)
            {
                _galaxyZoomInWheelUnits=0;
                BeginGalaxySystemZoom(_galaxySelectedSystem);
                return true;
            }
        }
        _galaxyZoom=Math.Clamp(_galaxyZoom*MathF.Pow(0.85f,Math.Clamp(wheelDelta/120f,-20,20)),MinimumGalaxyZoom,3);
        return false;
    }

    private void DrawGalaxyView()
    {
        if(_galaxyFlightActive){DrawGalaxyFlight();return;}
        EnsureGalaxy(); GraphicsDevice.Clear(Color.Black);
        var (view, projection) = GalaxyMatrices();
        DrawStars3D(view*projection,Color.Black,Vector3.Up,Vector3.Up,0,0);
        var pointer=Mouse.GetState().Position;
        var previousHover=_galaxyTargets.Where(target=>target.Bounds.Contains(pointer)).Select(target=>target.Id).FirstOrDefault(-1);
        _galaxyTargets.Clear();
        _spriteBatch!.Begin(samplerState:SamplerState.PointClamp);
        DrawGalaxyDensityGlow(view,projection);
        var focusedSystem=_galaxySelectedSystem>=0?_galaxySelectedSystem:_currentGalaxySystem;
        foreach (var (a,b) in _galaxyLinks)
        {
            if(!_galaxyConnectionsVisible && a!=focusedSystem && b!=focusedSystem)continue;
            if (!ProjectCelestial(_galaxySystems![a].Position,view,projection,out var start,out _) ||
                !ProjectCelestial(_galaxySystems[b].Position,view,projection,out var end,out _)) continue;
            var delta = end-start; var length=delta.Length(); if(length<1)continue;
            for(var d=0f;d<length;d+=14)
                DrawSystemLine(start+delta*(d/length),start+delta*(Math.Min(d+7,length)/length),Color.White*0.65f);
        }
        var labels=new List<(int Id,Vector2 Screen,Rectangle Marker,string Text,string Description)>();
        foreach (var id in Enumerable.Range(0,_galaxySystems!.Length).OrderByDescending(id=>Vector3.Distance(Matrix.Invert(view).Translation,_galaxySystems[id].Position)))
        {
            var system=_galaxySystems[id];
            if(!ProjectCelestial(system.Position,view,projection,out var screen,out var depth))continue;
            var pixelSize=Math.Min(150*MathF.Sqrt(GalaxyExtent)/depth,3.6f);
            var bounds=DrawGalaxySystemMarker(id,screen,pixelSize,1,nebulaScale:1.5f,scaleStars:true);
            if(id==_galaxyHomeSystem)DrawGalaxyHomeDiamond(bounds);
            bounds.Inflate(5,5);
            _galaxyTargets.Insert(0,(id,bounds));
            var text=$"System {id+1}{(id==_galaxyHomeSystem?" / home":"")}{(id==_currentGalaxySystem?" / here":"")}";
            var description=SystemStarSettings.Name(system.Star)+(system.Binary?" binary":"");
            labels.Add((id,screen,bounds,text,description));
        }
        var hoveredSystem=GalaxyOverviewBounds.Contains(pointer)?-1:
            _galaxyTargets.Where(target=>target.Bounds.Contains(pointer)).Select(target=>target.Id).FirstOrDefault(previousHover);
        var placedLabels=new List<Rectangle>{GalaxyOverviewBounds};
        var markerBounds=_galaxyTargets.Select(target=>target.Bounds).ToArray();
        foreach(var item in labels.Where(item=>item.Id==focusedSystem || item.Id==hoveredSystem))
        {
            var labelWidth=(int)MathF.Ceiling(Math.Max(_hudFont!.MeasureString(item.Text).X,_hudFont.MeasureString(item.Description).X))+6;
            var candidates=new List<Point>
            {
                new(item.Marker.Right+4,(int)item.Screen.Y-10),
                new(item.Marker.Left-labelWidth-4,(int)item.Screen.Y-10),
                new((int)item.Screen.X-labelWidth/2,item.Marker.Top-38),
                new((int)item.Screen.X-labelWidth/2,item.Marker.Bottom+4),
            };
            for(var step=1;step<=5;step++)
            {
                candidates.Add(new(item.Marker.Right+4,(int)item.Screen.Y-10-step*38));
                candidates.Add(new(item.Marker.Right+4,(int)item.Screen.Y-10+step*38));
            }
            var label=new Rectangle(candidates[0].X,candidates[0].Y,labelWidth,34);
            foreach(var point in candidates)
            {
                var candidate=new Rectangle(Math.Clamp(point.X,4,Math.Max(4,GraphicsDevice.Viewport.Width-labelWidth-4)),
                    Math.Clamp(point.Y,4,Math.Max(4,GraphicsDevice.Viewport.Height-38)),labelWidth,34);
                if(markerBounds.Any(marker=>candidate.Intersects(marker)) || placedLabels.Any(other=>candidate.Intersects(other)))continue;
                label=candidate;break;
            }
            placedLabels.Add(label);
            _spriteBatch.Draw(_pixel!,label,Color.Black*0.9f);
            _spriteBatch.DrawString(_hudFont!,item.Text,new Vector2(label.X+3,label.Y+2),item.Id==_currentGalaxySystem?UiAccent:UiText);
            _spriteBatch.DrawString(_hudFont!,item.Description,new Vector2(label.X+3,label.Y+19),UiMuted);
            _galaxyTargets.Add((item.Id,label));
        }
        if (GalaxyVoyageActive) { _spriteBatch.End();return; }
        DrawUiPanel(GalaxyOverviewBounds);
        _spriteBatch.DrawString(_hudFont!,$"GALAXY / {GalaxyGeometry.ShapeName(_galaxyShape)} / {_galaxySystems.Length}",new Vector2(24,23),UiAccent);
        if (_galaxyEditorOpen) { DrawGalaxyEditor();_spriteBatch.End();return; }
        _spriteBatch.DrawString(_hudFont!,"Click: focus; double click: enter",new Vector2(24,48),UiText);
        _spriteBatch.DrawString(_hudFont!,"Arrows / middle drag: rotate",new Vector2(24,68),UiMuted);
        _spriteBatch.DrawString(_hudFont!,"Wheel or +/-: zoom; zoom in to enter",new Vector2(24,85),UiMuted);
        DrawSystemButton(GalaxyHomeBounds,"H: Home");
        DrawSystemButton(GalaxyConnectionsBounds, _galaxyConnectionsVisible ? "C: Hide connections" : "C: Show connections");
        DrawSystemButton(GalaxyEditBounds,"Edit");
        _spriteBatch.DrawString(_hudFont!,"System count / shape",new Vector2(98,146),UiMuted);
        DrawSystemButton(GalaxyReturnBounds,"M / Esc: current system");
        if(_galaxySelectedSystem>=0)DrawSystemButton(GalaxyVisitBounds,$"Enter system {_galaxySelectedSystem+1}");
        _spriteBatch.End();
    }

    private void DisposeGalaxyPreviews()
    {
        if(_galaxySystems is null)return;
        foreach(var node in _galaxySystems)
            if(node.State is {} state && !ReferenceEquals(state.Worlds,_systemWorlds))
                foreach(var world in state.Worlds)world?.Preview?.Dispose();
    }
}
