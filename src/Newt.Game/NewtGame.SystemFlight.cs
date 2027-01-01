using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _systemFlightActive;
    private Vector3 _systemFlightPosition,_systemFlightVelocity;
    private Vector3 _systemFlightForward=Vector3.Forward,_systemFlightUp=Vector3.Up;
    private int _systemFlightOrigin=-1;
    private Vector3 _surfaceFlightFrameStart;
    private float _surfaceFlightFrameSeconds;
    private float _flightThrustPower,_flightBrakePower,_flightVisualSeconds;
    private float _flightRollPower;
    private bool _flightAwaitingThrustRelease;
    private bool _flightBoosting;
    private float _worldExitFlightSeconds=float.PositiveInfinity;
    private Vector3 _flightThrustDirection,_flightBrakeDirection,_worldFlightThrustInput;
    private void HandleSpaceshipZoom(MouseState mouse)=>
        HandleWalkingWheelZoom(mouse.ScrollWheelValue-_previousMouse.ScrollWheelValue);

    private Vector3 PlayerFlightHead3D()=>WorldPoint3D(new(PlayerCameraX3D,_firstPersonEyeHeight,_focus3D.Y));

    private void BeginFlightFromOverview(bool galaxy)
    {
        ClearFlightLock();
        // Start at the overview eye, preserving its heading rather than jumping
        // back to the last surface avatar or carrying its old velocity.
        var camera=Matrix.Invert((galaxy?GalaxyMatrices():SharedSystemMatrices()).View);
        _systemFlightPosition=galaxy?camera.Translation:CanonicalScenePoint(camera.Translation);
        _systemFlightForward=Vector3.Normalize(galaxy?camera.Forward:CanonicalSceneDirection(camera.Forward));
        _systemFlightUp=Vector3.Normalize(galaxy?camera.Up:CanonicalSceneDirection(camera.Up));
        _systemFlightVelocity=Vector3.Zero;_flightThrustPower=0;_flightBrakePower=0;
        _flightRollPower=0;
        _flightAwaitingThrustRelease=false;
        _worldExitFlightSeconds=float.PositiveInfinity;
        _systemFlightOrigin=-1;_galaxyFlightOrigin=-1;
        _systemFlightActive=!galaxy;_galaxyFlightActive=galaxy;
        _playerView=PlayerView.FirstPerson;_playerCursorFree=false;
        _controlsWindowOpen=false;_firstPersonMouseReady=false;
        SetViewZoom3D(0);
        RandomizePlayerGhostSprite();IsMouseVisible=false;
    }

    private void BeginSystemFlight()
    {
        if(_systemFlightActive)return;
        ClearFlightLock();
        _flightRollPower=0;
        _flightAwaitingThrustRelease=false;
        _worldExitFlightSeconds=0;
        _flightBrakePower=0;
        EnsureSystemSceneFrame();
        var camera=Matrix.Invert(FirstPersonMatrices3D().View);
        var point=PlayerFlightHead3D();
        var position=CanonicalScenePoint(point);
        var velocity=_surfaceFlightFrameSeconds>0
            ?CanonicalSceneDirection((point-_surfaceFlightFrameStart)/_surfaceFlightFrameSeconds)/SystemSceneScale:Vector3.Zero;
        var forward=Vector3.Normalize(CanonicalSceneDirection(camera.Forward));
        var up=Vector3.Normalize(CanonicalSceneDirection(camera.Up));
        BeginSpaceshipCrossfade(fromWorld:true);
        OpenSystemView();
        var departure=SystemFlightGeometry.Departure(Numerics(SystemCanonicalWorld(_systemActiveSlot)),Numerics(position),Numerics(velocity),
            SystemSceneGeometry.WorldRadius*SystemWorldImageScale(_systemActiveSlot),
            _playerView is PlayerView.ThirdPerson?_thirdPersonDistance/SystemSceneScale:0);
        _systemFlightPosition=Framework(departure.Position);_systemFlightVelocity=Framework(departure.Velocity);
        _systemFlightForward=forward;_systemFlightUp=up;_systemFlightOrigin=_systemActiveSlot;
        _systemFlightActive=true;_systemTransition=1;_systemVisitingSlot=-1;
        _systemArrivalOverviewView=null;_systemOrbitLineFade=1;
        _firstPersonMouseReady=false;IsMouseVisible=_playerCursorFree;
    }

    private (Matrix View,Matrix Projection) SystemFlightMatrices()
    {
        var forward=Vector3.Normalize(SystemSceneDirection(_systemFlightForward));
        var up=Vector3.Normalize(SystemSceneDirection(_systemFlightUp));
        var eye=SystemScenePoint(_systemFlightPosition);
        if(_playerView is PlayerView.ThirdPerson)eye-=forward*_thirdPersonDistance;
        return (Matrix.CreateLookAt(eye,eye+forward,up),Matrix.CreatePerspectiveFieldOfView(
            ViewFieldOfView3D,GraphicsDevice.Viewport.AspectRatio,.03f,SystemOverviewDistance*SystemSceneScale*20));
    }

    private void EndSystemFlightToMap()
    {
        ClearFlightLock();
        CancelSpaceshipCrossfade();
        _systemFlightActive=false;_systemFlightOrigin=-1;
        _systemTransition=1;_systemVisitingSlot=-1;_firstPersonMouseReady=false;
        AlignSystemOverviewToDeparture();IsMouseVisible=true;
    }

    private void UpdateSystemFlight(GameTime time,KeyboardState keyboard,MouseState mouse,bool acceptInput)
    {
        _flightLockSideInput=Vector2.Zero;
        _accumulator=TimeSpan.Zero;
        if(!acceptInput){_firstPersonMouseReady=false;_flightThrustPower=0;_flightBrakePower=0;_flightRollPower=0;AdvanceFlightFlameFade((float)time.ElapsedGameTime.TotalSeconds);return;}
        if(WasPressed(keyboard,Keys.M) || WasPressed(keyboard,Keys.Escape) || WasPressed(keyboard,Keys.V))
        {if(_galaxyFlightActive)EndGalaxyFlightToMap();else EndSystemFlightToMap();return;}
        if(WasPressed(keyboard,Keys.N))
        {if(_galaxyFlightActive){EndGalaxyFlightToMap();RegenerateGalaxy();}else{EndSystemFlightToMap();RegenerateSystem();}return;}
        if(WasPressed(keyboard,Keys.C))TogglePlayerPerspective();
        if(WasPressed(keyboard,Keys.Z))CycleViewZoom3D();
        if(_galaxyFlightActive)HandleGalacticFlightConnections(keyboard,mouse);
        HandleSpaceshipZoom(mouse);
        HandlePlayerCursorToggle(mouse);
        HandleFlightLock(keyboard,mouse);
        var seconds=Math.Clamp((float)time.ElapsedGameTime.TotalSeconds,0,.1f);
        _spaceshipFadeAge=Math.Min(SpaceshipFadeSeconds,_spaceshipFadeAge+seconds);
        if(!_galaxyFlightActive)_systemOrbitSeconds+=seconds;
        _flightVisualSeconds+=seconds;
        var captured=PlayerMouseCaptured;IsMouseVisible=!captured;
        var centerX=GraphicsDevice.Viewport.Width/2;var centerY=GraphicsDevice.Viewport.Height/2;
        var yaw=((keyboard.IsKeyDown(Keys.Left)?1:0)-(keyboard.IsKeyDown(Keys.Right)?1:0))*seconds*1.5f;
        var pitch=((keyboard.IsKeyDown(Keys.Down)?1:0)-(keyboard.IsKeyDown(Keys.Up)?1:0))*seconds*1.5f;
        if(captured && _firstPersonMouseReady)
        {yaw-=(mouse.X-centerX)*.003f*ViewMouseSensitivityScale3D;pitch+=(mouse.Y-centerY)*.003f*ViewMouseSensitivityScale3D;}
        var turn=Matrix.CreateFromAxisAngle(_systemFlightUp,yaw);
        _systemFlightForward=Vector3.Normalize(Vector3.TransformNormal(_systemFlightForward,turn));
        var right=Vector3.Normalize(Vector3.Cross(_systemFlightForward,_systemFlightUp));
        turn=Matrix.CreateFromAxisAngle(right,-pitch);
        _systemFlightForward=Vector3.Normalize(Vector3.TransformNormal(_systemFlightForward,turn));
        _systemFlightUp=Vector3.Normalize(Vector3.TransformNormal(_systemFlightUp,turn));
        var roll=((keyboard.IsKeyDown(Keys.E)?1:0)-(keyboard.IsKeyDown(Keys.Q)?1:0))*seconds*1.5f;
        _flightRollPower=roll==0?0:MathF.Sign(roll);
        _systemFlightUp=Framework(SystemFlightGeometry.RollUp(Numerics(_systemFlightForward),Numerics(_systemFlightUp),roll));
        AimFlightLock(seconds);
        right=Vector3.Normalize(Vector3.Cross(_systemFlightForward,_systemFlightUp));
        if(captured)Mouse.SetPosition(centerX,centerY);
        _firstPersonMouseReady=captured;
        var thrust=_systemFlightForward*((keyboard.IsKeyDown(Keys.W)?1:0)-(keyboard.IsKeyDown(Keys.S)?1:0))+
            right*((keyboard.IsKeyDown(Keys.D)?1:0)-(keyboard.IsKeyDown(Keys.A)?1:0))+
            _systemFlightUp*((keyboard.IsKeyDown(Keys.Space)?1:0)-(keyboard.IsKeyDown(Keys.LeftControl)?1:0));
        if(_flightAwaitingThrustRelease)
        {
            if(!keyboard.IsKeyDown(Keys.W) && !keyboard.IsKeyDown(Keys.S) &&
                !keyboard.IsKeyDown(Keys.A) && !keyboard.IsKeyDown(Keys.D) &&
                !keyboard.IsKeyDown(Keys.Space) && !keyboard.IsKeyDown(Keys.LeftControl))
                _flightAwaitingThrustRelease=false;
            thrust=Vector3.Zero;
        }
        var guidedApproach=false;
        var manualThrust=keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.A) ||
            keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.LeftControl);
        if(!_galaxyFlightActive && _flightLockWorld>=0 && !_flightAwaitingThrustRelease &&
            keyboard.IsKeyDown(Keys.W) && !keyboard.IsKeyDown(Keys.S) && !keyboard.IsKeyDown(Keys.X))
        {
            guidedApproach=true;
            thrust=Framework(SystemFlightGeometry.LockGuidanceThrust(Numerics(SystemCanonicalWorld(_flightLockWorld)-_systemFlightPosition),
                Numerics(_systemFlightVelocity),Numerics(LockedWorldVelocity()),
                SystemFlightGeometry.FlightAcceleration,
                keyboard.IsKeyDown(Keys.LeftShift)?SystemFlightGeometry.MaximumBoostFlightSpeed:6));
            thrust+=right*((keyboard.IsKeyDown(Keys.D)?1:0)-(keyboard.IsKeyDown(Keys.A)?1:0))+
                _systemFlightUp*((keyboard.IsKeyDown(Keys.Space)?1:0)-(keyboard.IsKeyDown(Keys.LeftControl)?1:0));
            _flightLockSideInput=new(Vector3.Dot(thrust,right),Vector3.Dot(thrust,_systemFlightUp));
        }
        else if(HasFlightLock && !_flightAwaitingThrustRelease && !keyboard.IsKeyDown(Keys.X) && FlightLockDirection() is {} offset)
        {
            var targetVelocity=!_galaxyFlightActive && _flightLockWorld>=0?LockedWorldVelocity():Vector3.Zero;
            var correction=Framework(SystemFlightGeometry.LockLateralThrust(Numerics(offset),Numerics(_systemFlightVelocity),Numerics(targetVelocity)));
            // Manual strafing/vertical input overrides assistance on that axis.
            if(keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.D))correction-=right*Vector3.Dot(correction,right);
            if(keyboard.IsKeyDown(Keys.Space) || keyboard.IsKeyDown(Keys.LeftControl))correction-=_systemFlightUp*Vector3.Dot(correction,_systemFlightUp);
            thrust+=correction;
            _flightLockSideInput=new(Vector3.Dot(correction,right),Vector3.Dot(correction,_systemFlightUp));
        }
        var previous=_systemFlightPosition;
        _flightBoosting=keyboard.IsKeyDown(Keys.LeftShift);
        _flightThrustPower=manualThrust && thrust.LengthSquared()>0?(keyboard.IsKeyDown(Keys.LeftShift)?1.5f:1):0;
        _flightBrakePower=keyboard.IsKeyDown(Keys.X)?Math.Clamp(_systemFlightVelocity.Length()/2,0,1):0;
        if(thrust.LengthSquared()>0)_flightThrustDirection=Vector3.Normalize(thrust);
        if(_flightBrakePower>0)_flightBrakeDirection=Vector3.Normalize(_systemFlightVelocity);
        var exitSpeedLimit=_galaxyFlightActive || !float.IsFinite(_worldExitFlightSeconds)
            ?float.PositiveInfinity:SystemFlightGeometry.DepartureSpeedLimit(_worldExitFlightSeconds);
        var moved=SystemFlightGeometry.Advance(Numerics(previous),Numerics(_systemFlightVelocity),Numerics(thrust),seconds,
            keyboard.IsKeyDown(Keys.LeftShift) && manualThrust,keyboard.IsKeyDown(Keys.X),exitSpeedLimit);
        if(guidedApproach)
        {
            var braked=SystemFlightGeometry.BrakeLockedApproach(Numerics(SystemCanonicalWorld(_flightLockWorld))-moved.Position,
                moved.Velocity,Numerics(LockedWorldVelocity()),SystemSceneGeometry.WorldRadius*SystemWorldImageScale(_flightLockWorld),
                SystemFlightGeometry.FlightAcceleration,seconds);
            var brakeSpeedLimit=Math.Min(SystemFlightGeometry.MaximumBoostFlightSpeed,exitSpeedLimit);
            if(braked.LengthSquared()>brakeSpeedLimit*brakeSpeedLimit)
                braked=System.Numerics.Vector3.Normalize(braked)*brakeSpeedLimit;
            var correction=moved.Velocity-braked;
            if(correction.LengthSquared()>.000001f)
            {
                _flightBrakePower=Math.Clamp(correction.Length()/Math.Max(.001f,seconds*SystemFlightGeometry.FlightBrakingRate),0,1);
                _flightBrakeDirection=Framework(System.Numerics.Vector3.Normalize(correction));
            }
            moved=(moved.Position+(braked-moved.Velocity)*(seconds*.5f),braked);
        }
        AdvanceFlightFlameFade(seconds);
        if(!_flightAwaitingThrustRelease)_worldExitFlightSeconds+=seconds;
        if(_worldExitFlightSeconds>=11)_worldExitFlightSeconds=float.PositiveInfinity;
        _systemFlightPosition=Framework(moved.Position);_systemFlightVelocity=Framework(moved.Velocity);
        if(!_galaxyFlightActive && !HasFlightLock && _systemFlightOrigin<0 && thrust.LengthSquared()==0 && !keyboard.IsKeyDown(Keys.X))
            _systemFlightVelocity=Framework(SystemFlightGeometry.OrbitDrift(Numerics(_systemFlightPosition),
                Numerics(_systemFlightVelocity),System.Numerics.Vector3.Zero,Numerics(_systemFlightUp),seconds));
        if(_galaxyFlightActive){CheckGalaxyFlightEntry(previous);return;}
        var destination=-1;var earliest=2f;
        for(var slot=0;slot<_systemWorlds.Length;slot++)
        {
            if(_systemWorlds[slot]?.Preview is null)continue;
            var center=SystemCanonicalWorld(slot);
            var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot);
            if(slot==_systemFlightOrigin)
            {
                if(SystemFlightGeometry.DepartureWorldCleared(Numerics(previous-center),radius))_systemFlightOrigin=-1;
                continue;
            }
            var previousCenter=SystemCanonicalWorldAt(slot,SystemSceneSeconds-seconds);
            if(SystemFlightGeometry.EntryFraction(Numerics(previous-previousCenter),Numerics(_systemFlightPosition-center),System.Numerics.Vector3.Zero,radius) is {} hit && hit<earliest)
            {destination=slot;earliest=hit;}
        }
        if(destination>=0)EnterWorldFromSystemFlight(destination,Vector3.Lerp(previous,_systemFlightPosition,earliest));
        else if(_systemFlightPosition.Length()>SystemFlightExitDistance &&
            _systemFlightPosition.LengthSquared()>previous.LengthSquared())BeginGalaxyFlight();
    }

    private void EnterWorldFromSystemFlight(int slot,Vector3 approachPoint)
    {
        ClearFlightLock();
        CancelSpaceshipCrossfade();
        var direction=_systemFlightForward;var up=_systemFlightUp;
        var entryVelocity=_systemFlightVelocity;
        _systemFlightActive=false;_systemFlightOrigin=-1;
        EnterSystemWorld(slot);ResetSystemWorldCamera();
        if(IsPlanetoid3D)
        {
            var radial=Vector3.Normalize(SystemScenePoint(approachPoint)-SystemWorldSphere().Center);
            var atlas=PlanetoidLayout.AtlasPosition(Numerics(radial),PlanetoidLayout.FaceSize(_world.Width));
            _focus3D=new(atlas.X,atlas.Y);
        }
        else if(IsRing3D)
        {
            var local=RingGeometry.StripPosition(Numerics(SystemScenePoint(approachPoint)),_world.Width,_world.Height);
            _focus3D=new(local.X,Math.Clamp(local.Z,.5f,_world.Height-.5f));
        }
        else if(_world.Body is WorldBody.Nexus)
        {
            var local=LocalPoint3D(SystemScenePoint(approachPoint));
            var spawn=ThreeDGeometry.PlayerSpawnPosition(_world,new(local.X,local.Z));
            _focus3D=new(spawn.X,spawn.Y);
        }
        if(_mapShape is WorldMapShape.Board)
        {
            var inset=ThreeDGeometry.InsetBoardFlightPosition(new(_focus3D.X,_focus3D.Y),_world.Width,_world.Height);
            _focus3D=new(inset.X,inset.Y);
        }
        ConfigureSmoothArrival(approachPoint,direction,up);
        _firstPersonEyeHeight=ThreeDGeometry.FarthestWorldArrivalHeight(_world,
            _world.Body is WorldBody.Nexus?NexusLift3D(_focus3D.X,_focus3D.Y):0);
        if(!_world.IsShellWorld && !IsRing3D)
            _firstPersonEyeHeight=Math.Max(_firstPersonEyeHeight,WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset+12);
        _worldExteriorArrival=_world.IsShellWorld || IsRing3D;
        _playerBelowWorld=_worldExteriorArrival;
        if(IsRing3D)ConfigureCylinderFlightEntry();
        if(_world.IsShellWorld)ConfigureShellFlightEntry();
        BeginWorldFlightMomentum(entryVelocity);
        if(_worldArrivalVelocity.LengthSquared()>.0001f)
        {
            var (east,surfaceUp,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
            var heading=_worldArrivalVelocity.LengthSquared()>.0001f?Vector3.Normalize(_worldArrivalVelocity):SystemSceneDirection(direction);
            _pitch3D=Math.Clamp(MathF.Asin(Math.Clamp(-Vector3.Dot(heading,surfaceUp),-1,1)),
                -MathHelper.PiOver2+.02f,MathHelper.PiOver2-.02f);
            _yaw3D=MathF.Atan2(-Vector3.Dot(heading,east),-Vector3.Dot(heading,south));
        }
        _systemTransition=1;_systemVisitingSlot=-1;_systemCapturePending=false;
        _firstPersonFlying=true;_firstPersonMouseReady=false;
        _waitingForInputRelease=false;IsMouseVisible=_playerCursorFree;
    }

    private void DrawSystemFlight(GameTime time)
    {
        if(_spaceshipDepartureWasGalaxy || _spaceshipDepartureWasWorld)
            DrawSpaceshipTransition(time,toGalaxy:false);
        else DrawSystemFlightScene(time);
    }
    private void DrawSystemFlightScene(GameTime time)
    {
        _flightLockTargets.Clear();
        if(_systemCapturePending)CaptureSystemDeparture(time);
        _worldCelestialSkyTint=Color.White;GraphicsDevice.Clear(Color.Black);
        var (view,projection)=SystemFlightMatrices();
        DrawStars3D(view*projection,Color.Black,Vector3.Up,Vector3.Up,0,0,SystemStarOrientation(),SystemSceneGeometry.SkyMagnification(projection.M22));
        _spriteBatch!.Begin(samplerState:SamplerState.PointClamp);
        for(var orbit=0;orbit<SystemOrbitCount;orbit++)
        {
            if(_systemWorlds[orbit] is null)continue;
            var radius=SystemOrbitRadius(orbit);
            for(var segment=0;segment<128;segment++)
            {
                Vector3 Point(int s)=>SystemScenePoint(new Vector3(MathF.Cos(s*MathHelper.TwoPi/128),0,MathF.Sin(s*MathHelper.TwoPi/128))*radius);
                if(ProjectCelestial(Point(segment),view,projection,out var a,out var az) && az>.03f &&
                    ProjectCelestial(Point(segment+1),view,projection,out var b,out var bz) && bz>.03f &&
                    Vector2.Distance(a,b)<Math.Max(GraphicsDevice.Viewport.Width,GraphicsDevice.Viewport.Height)*4)
                    DrawSystemLine(a,b,SystemOrbitColor(orbit,new Color(45,60,76)));
            }
        }
        DrawSystemCelestials();
        if(!_hudHidden)
            for(var slot=0;slot<_systemWorlds.Length;slot++)
                if(_systemWorlds[slot] is not null &&
                    ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(slot)),view,projection,out var label,out var labelDepth) &&
                    labelDepth>0 && GraphicsDevice.Viewport.Bounds.Contains(label.ToPoint()))
                {
                    var bounds=SystemWorldBounds(slot);
                    DrawSystemWorldMarker(bounds,slot,.7f,overlay:true);
                    var hit=bounds;hit.Inflate(7,7);
                    _flightLockTargets.Add((false,slot,hit,labelDepth));
                    if(_flightLockWorld==slot)DrawFlightLockMarker(bounds,SystemHasStarter && slot==SystemStarterSlot);
                    _spriteBatch.DrawString(_hudFont!,SystemOrbitLabel(slot),new Vector2(bounds.Right+7,bounds.Y),UiMuted);
                }
        if(_playerView is PlayerView.ThirdPerson && _playerGhostSprite is {} sprite &&
            ProjectCelestial(SystemScenePoint(_systemFlightPosition),view,projection,out var screen,out var depth))
        {
            DrawFlightFlames(view,projection,SystemScenePoint(_systemFlightPosition),SystemSceneDirection(_systemFlightForward),
                SystemSceneDirection(_systemFlightUp),SpriteScale3D*WalkingSpriteScale3D*.5f);
            var size=CelestialImagePixels(SpriteScale3D*WalkingSpriteScale3D*.5f,depth,projection);
            _spriteBatch.Draw(sprite,screen,null,new Color(110,180,255)*.8f,0,new Vector2(sprite.Width,sprite.Height)/2,
                new Vector2(size/sprite.Width,size/sprite.Height),SpriteEffects.None,0);
            DrawFlightFlames(view,projection,SystemScenePoint(_systemFlightPosition),SystemSceneDirection(_systemFlightForward),
                SystemSceneDirection(_systemFlightUp),SpriteScale3D*WalkingSpriteScale3D*.5f,front:true);
        }
        if(!_hudHidden)
        {
            DrawFlightHud(view,projection);
            _spriteBatch.Draw(_pixel!,new Rectangle(GraphicsDevice.Viewport.Width/2-3,GraphicsDevice.Viewport.Height/2,7,1),Color.White);
            _spriteBatch.Draw(_pixel!,new Rectangle(GraphicsDevice.Viewport.Width/2,GraphicsDevice.Viewport.Height/2-3,1,7),Color.White);
        }
        _spriteBatch.End();
    }
}
