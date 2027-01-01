using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private Vector3 _worldArrivalVelocity;
    private bool _worldArrivalActive;
    private GridPosition? _playerImpactTile;
    private double _playerImpactAt;
    private Vector3 _playerImpactPoint,_playerImpactNormal,_playerImpactEast,_playerImpactSouth;
    private Vector3 _cylinderEntryDirection;
    private Vector3 _shellEntryDirection;
    private bool _playerImpactGas;
    private bool _worldMomentumIsArrival;
    private Vector3 _worldLaunchVelocity;
    private bool _worldLaunchVelocityReady;
    private void BeginAirborneWorldMomentum(KeyboardState keyboard)
    {
        if(_worldArrivalActive || _firstPersonUnderIce || _playerTunnelRoute.Length>0)return;
        var outside=_playerBelowWorld || ThreeDGeometry.PlayerOutsideHabitat(_world,_focus3D.X,_focus3D.Y);
        var water=FirstPersonWaterSurface(_focus3D);
        var ground=WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset;
        if(!outside && (!_firstPersonFlying && _firstPersonEyeHeight<=ground+.05f ||
            water is {} surface && _firstPersonEyeHeight<=surface+FirstPersonEyeOffset))return;
        var (east,up,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
        var step=ThreeDGeometry.WalkingStep(_yaw3D,(keyboard.IsKeyDown(Keys.W)?1:0)-(keyboard.IsKeyDown(Keys.S)?1:0),
            (keyboard.IsKeyDown(Keys.D)?1:0)-(keyboard.IsKeyDown(Keys.A)?1:0),1,keyboard.IsKeyDown(Keys.LeftShift));
        var vertical=keyboard.IsKeyDown(Keys.Space)?ThreeDGeometry.WorldFlightThrustSpeed(keyboard.IsKeyDown(Keys.LeftShift),1):-_firstPersonFallVelocity;
        _worldArrivalVelocity=_worldLaunchVelocityReady?_worldLaunchVelocity:east*step.X+south*step.Y+up*vertical;
        _worldArrivalActive=true;_worldMomentumIsArrival=false;
        _firstPersonFlying=true;
    }

    private void ConfigureShellFlightEntry()
    {
        var radial=WorldPoint3D(new(_focus3D.X,0,_focus3D.Y));
        var entry=ShellGeometry.FlightEntry(_world.Width,radial.Y>=0,MathF.Atan2(radial.Z,radial.X),
            ThreeDGeometry.ColumnHeight(SimulationWorld.MaximumGroundElevation)+FirstPersonEyeOffset+1);
        var local=ShellGeometry.TilePosition(entry.Position,_world.Width);
        _focus3D=new(local.X,local.Z);_firstPersonEyeHeight=local.Y;
        _worldExteriorArrival=false;_playerBelowWorld=false;_shellEntryDirection=Framework(entry.Direction);
    }

    private void ConfigureCylinderFlightEntry()
    {
        _worldExteriorArrival=false;_playerBelowWorld=false;
        var farEnd=_focus3D.Y>_world.Height/2f;
        var ground=WalkingSurfaceHeight(new Vector2(_focus3D.X,_world.Height/2f))+FirstPersonEyeOffset;
        var entry=RingGeometry.CylinderFlightEntry(_focus3D.X,_world.Width,_world.Height,farEnd,ground);
        _focus3D=new(entry.Position.X,entry.Position.Z);_firstPersonEyeHeight=entry.Position.Y;
        _cylinderEntryDirection=Framework(entry.Direction);
    }

    private void BeginWorldFlightMomentum(Vector3 velocity)
    {
        _worldMomentumIsArrival=true;
        _worldArrivalVelocity=SystemSceneDirection(velocity)*SystemSceneScale;
        var entrySpeed=Math.Max(3,_worldArrivalVelocity.Length());
        if(IsRing3D)
        {
            var (_,up,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
            _worldArrivalVelocity=(up*_cylinderEntryDirection.Y+south*_cylinderEntryDirection.Z)*Math.Max(3,_worldArrivalVelocity.Length());
        }
        if(_world.IsShellWorld)
            _worldArrivalVelocity=_shellEntryDirection*Math.Max(3,_worldArrivalVelocity.Length());
        if(_worldExteriorArrival || _world.Body is WorldBody.Nexus)
        {
            // Enter at a real deck/hull contact rather than skimming through the
            // empty center of an engineered world's bounding image.
            var speed=_worldArrivalVelocity.Length();
            _worldArrivalVelocity=SurfaceUp3D(_focus3D.X,_focus3D.Y)*(_worldExteriorArrival?speed:-speed);
        }
        if(!IsRing3D && !_world.IsShellWorld)
            _worldArrivalVelocity=-SurfaceUp3D(_focus3D.X,_focus3D.Y)*entrySpeed;
        if(_world.IsShellWorld && _worldArrivalVelocity.LengthSquared()<1)
            _worldArrivalVelocity=SurfaceUp3D(_focus3D.X,_focus3D.Y)*3;
        _worldArrivalActive=_worldArrivalVelocity.LengthSquared()>.0001f;
    }

    private bool AdvanceWorldFlightMomentum(float seconds,KeyboardState keyboard)
    {
        if(!_worldArrivalActive)return false;
        var (east,up,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
        var horizontal=east*_worldFlightThrustInput.X+south*_worldFlightThrustInput.Z;
        if(horizontal.LengthSquared()>1)horizontal.Normalize();
        var desired=horizontal+up*((keyboard.IsKeyDown(Keys.Space) && !_firstPersonCrossing?1:0)-(keyboard.IsKeyDown(Keys.LeftControl)?1:0));
        var previousVelocity=_worldArrivalVelocity;
        var gravityUp=Framework(ThreeDGeometry.WorldGravityUp(_world,Numerics(up),Numerics(_worldArrivalVelocity),_worldMomentumIsArrival));
        var gravity=_worldMomentumIsArrival && IsRing3D && (_focus3D.Y<0 || _focus3D.Y>=_world.Height)?0:ThreeDGeometry.PlayerGravity(_world);
        _worldArrivalVelocity=Framework(ThreeDGeometry.AdvanceWorldVelocity(Numerics(_worldArrivalVelocity),Numerics(desired),
            Numerics(gravityUp),gravity,seconds,keyboard.IsKeyDown(Keys.LeftShift),keyboard.IsKeyDown(Keys.X),float.PositiveInfinity));
        if(keyboard.IsKeyDown(Keys.X))
        {
            _flightThrustPower=0;_flightBrakePower=1;
            var force=gravityUp*gravity+(seconds>0?(_worldArrivalVelocity-previousVelocity)/seconds:Vector3.Zero);
            _worldBrakeExhaust=force.LengthSquared()>.000001f?-Vector3.Normalize(force):-up;
        }
        var delta=(previousVelocity+_worldArrivalVelocity)*(seconds*.5f);
        if(delta.LengthSquared()<1e-12f)
        {CheckPlayerSystemHeight();return true;}
        if(_world.IsShellWorld)
        {
            AdvanceShellFlightContact(delta);
            CheckPlayerSystemHeight();
            return true;
        }
        if(IsRing3D)
        {
            AdvanceCylinderFlightContact(delta,up,south);
            CheckPlayerSystemHeight();
            return true;
        }
        if(IsPlanetoid3D)
        {
            AdvancePlanetoidFlightContact(delta);
            CheckPlayerSystemHeight();return true;
        }
        var previousLift=_world.Body is WorldBody.Nexus?NexusLift3D(_focus3D.X,_focus3D.Y):0;
        MoveCameraOnMap3D(new Vector2(Vector3.Dot(delta,east),Vector3.Dot(delta,south)));
        WrapCamera3D();
        if(_world.Body is WorldBody.Nexus)_firstPersonEyeHeight+=previousLift-NexusLift3D(_focus3D.X,_focus3D.Y);
        var before=_firstPersonEyeHeight;
        var vertical=Vector3.Dot(delta,up);
        var next=before+vertical;
        var below=_playerBelowWorld;
        _playerBelowWorld=false;
        var ground=WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset;
        _playerBelowWorld=below;
        var outside=ThreeDGeometry.PlayerOutsideHabitat(_world,_focus3D.X,_focus3D.Y);
        if(!IsPlanetoid3D && next<-.1f)_playerBelowWorld=true;
        if(_playerBelowWorld && !outside && vertical>0 && next>=.2f)_playerBelowWorld=false;
        var contact=!outside && !_playerBelowWorld?ThreeDGeometry.FlightSurfaceContact(before,next,ground,_worldExteriorArrival):null;
        if(contact is {} height)
        {
            var speed=_worldArrivalVelocity.Length();
            _firstPersonEyeHeight=height;
            _worldArrivalActive=false;_worldArrivalVelocity=Vector3.Zero;
            _worldLaunchVelocity=Vector3.Zero;_worldLaunchVelocityReady=false;
            _firstPersonFlying=false;
            _firstPersonFallVelocity=0;
            if(speed>=12)ShowPlayerFlightImpact(speed);
        }
        else
        {
            _firstPersonEyeHeight=next;
        }
        CheckPlayerSystemHeight();
        return true;
    }
    private void AdvancePlanetoidFlightContact(Vector3 delta)
    {
        var point=PlayerFlightHead3D();var steps=Math.Clamp((int)MathF.Ceiling(delta.Length()/.5f),1,256);
        for(var step=0;step<steps;step++)
        {
            var before=_firstPersonEyeHeight;point+=delta/steps;
            var local=LocalPoint3D(point);
            _yaw3D=PlanetoidGeometry.TransportYaw(new(_focus3D.X,_focus3D.Y),new(local.X,local.Z),_yaw3D,_world.Width);
            _focus3D=new(local.X,local.Z);_firstPersonEyeHeight=local.Y;
            var tile=MapTile3D((int)local.X,(int)local.Z);
            if(!ContainsTile3D(tile.X,tile.Y) && !IsGasNavigationTile(tile))continue;
            var ground=WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset;
            if(FirstPersonWaterSurface(_focus3D) is {} water)ground=Math.Max(ground,water+FirstPersonEyeOffset*.75f);
            if(local.Y>ground)continue;
            var speed=_worldArrivalVelocity.Length();
            _firstPersonEyeHeight=ground;_worldArrivalActive=false;_worldArrivalVelocity=Vector3.Zero;
            _worldLaunchVelocity=Vector3.Zero;_worldLaunchVelocityReady=false;
            _firstPersonFallVelocity=0;_firstPersonFlying=false;
            if(before>ground+.01f && speed>=12)ShowPlayerFlightImpact(speed);
            return;
        }
    }

    private void AdvanceCylinderFlightContact(Vector3 delta,Vector3 up,Vector3 south)
    {
        var steps=Math.Clamp((int)MathF.Ceiling(delta.Length()/.5f),1,256);
        var (east,_)=RingGeometry.Frame(_focus3D.X,_world.Width);
        var dx=Vector3.Dot(delta,Framework(east))/steps;
        var dz=Vector3.Dot(delta,south)/steps;
        var dy=Vector3.Dot(delta,up)/steps;
        for(var step=0;step<steps;step++)
        {
            var previous=_focus3D;var before=_firstPersonEyeHeight;
            MoveCameraOnMap3D(new Vector2(dx,dz));WrapCamera3D();
            var next=before+dy;
            if(!_worldMomentumIsArrival && !_firstPersonCrossing && before<ThreeDGeometry.RingFlightCeiling(_world.Width) && next>=ThreeDGeometry.RingFlightCeiling(_world.Width))
            {
                _ringCameraTurnStartOffset=PlayerCameraX3D-_focus3D.X-_world.Width/2f;
                _ringCameraTurnRemaining=RingCameraTurnDuration;
                _focus3D.X=ThreeDGeometry.WrapCamera(_focus3D.X+_world.Width/2f,_world.Width);
                _firstPersonEyeHeight=ThreeDGeometry.RingFlightCeiling(_world.Width);
                _firstPersonCrossing=true;return;
            }
            // There is no end cap across the opening. Test solid deck tiles only
            // after entering the cylinder, at the first surface crossing.
            var tile=MapTile3D((int)MathF.Floor(_focus3D.X),(int)MathF.Floor(_focus3D.Y));
            if(_focus3D.Y>=0 && _focus3D.Y<_world.Height && ContainsTile3D(tile.X,tile.Y))
            {
                var ground=WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset;
                if(next<=ground)
                {
                    var fraction=dy<0?Math.Clamp((ground-before)/dy,0,1):0;
                    _focus3D=previous+new Vector2(dx,dz)*fraction;
                    _firstPersonEyeHeight=Math.Max(ground,WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset);
                    var speed=_worldArrivalVelocity.Length();
                    _worldArrivalVelocity=Vector3.Zero;_worldArrivalActive=false;_firstPersonFallVelocity=0;
                    _worldLaunchVelocity=Vector3.Zero;_worldLaunchVelocityReady=false;
                    _firstPersonFlying=false;
                    if(speed>=12)ShowPlayerFlightImpact(speed);
                    return;
                }
            }
            _firstPersonEyeHeight=next;
        }
    }

    private void AdvanceShellFlightContact(Vector3 delta)
    {
        var point=PlayerFlightHead3D();
        var steps=Math.Clamp((int)MathF.Ceiling(delta.Length()/.5f),1,256);
        for(var step=0;step<steps;step++)
        {
            var previous=point;var before=_firstPersonEyeHeight;
            point+=delta/steps;
            if(!_worldMomentumIsArrival && !_firstPersonCrossing && Vector3.Dot(previous,point)<0)
            {
                _shellCameraTurnStart=Matrix.Invert(FirstPersonMatrices3D().View);
                _shellCameraTurnRemaining=RingCameraTurnDuration;_firstPersonCrossing=true;
            }
            var local=ShellGeometry.TilePosition(Numerics(point),_world.Width);
            _focus3D=new(local.X,local.Z);_firstPersonEyeHeight=local.Y;
            var tile=MapTile3D((int)MathF.Floor(local.X),(int)MathF.Floor(local.Z));
            if(!ContainsTile3D(tile.X,tile.Y) || ShellWorldLayout.IsOpening(_world,tile))continue;
            var ground=WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset;
            if(local.Y>ground)continue;
            var dy=local.Y-before;
            var fraction=dy<0?Math.Clamp((ground-before)/dy,0,1):1;
            local=ShellGeometry.TilePosition(Numerics(Vector3.Lerp(previous,point,fraction)),_world.Width);
            _focus3D=new(local.X,local.Z);
            _firstPersonEyeHeight=Math.Max(ground,WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset);
            var speed=_worldArrivalVelocity.Length();
            _worldArrivalActive=false;_worldArrivalVelocity=Vector3.Zero;_firstPersonFallVelocity=0;
            _worldLaunchVelocity=Vector3.Zero;_worldLaunchVelocityReady=false;
            _firstPersonFlying=false;
            _playerBelowWorld=false;
            if(speed>=12)ShowPlayerFlightImpact(speed);
            return;
        }
    }

    private void ShowPlayerFlightImpact(float speed)
    {
        var tile=MapTile3D((int)_focus3D.X,(int)_focus3D.Y);
        if(!_world.Contains(tile) || !ContainsTile3D(tile.X,tile.Y) && !IsGasNavigationTile(tile))return;
        _playerImpactGas=IsGasNavigationTile(tile);
        _playerImpactTile=tile;_playerImpactAt=_earthWormBurrowSeconds;
        var (east,up,south)=SurfaceFrame3D(_focus3D.X,_focus3D.Y);
        _playerImpactEast=east;_playerImpactSouth=south;_playerImpactNormal=_worldExteriorArrival?-up:up;
        var height=_worldExteriorArrival?-.1f:TileHeight3D(tile)+.03f;
        _playerImpactPoint=WorldPoint3D(new(_focus3D.X,height,_focus3D.Y),tile);
        PlayImpactSound(Math.Clamp(speed/80,.25f,.8f));
        if(speed>=120 && !_playerImpactGas)Impacts.CreateToolMeteorImpact(_world,tile,.1f);
    }

    private void DrawPlayerFlightImpact(float age)
    {
        if(age<0 || age>.6f)return;
        if(!_view3D)
        {
            if(_playerImpactTile is {} tile)
                DrawEarthWormDirt(new CritterSnapshot(default,CritterSpecies.EarthWorm,tile,1,1,false,false,false),age);
            return;
        }
        var (view,projection)=Matrices3D();var progress=age/.6f;
        for(var particle=0;particle<24;particle++)
        {
            var angle=particle*MathHelper.TwoPi/24;
            var spread=progress*(1+particle%3*.3f);
            var rise=WeatherVisuals.SpringRise(progress*.73f)*(1.2f+particle%4*.35f);
            var point=_playerImpactPoint+(_playerImpactEast*MathF.Cos(angle)+_playerImpactSouth*MathF.Sin(angle))*spread+
                _playerImpactNormal*rise;
            if(!ProjectCelestial(point,view,projection,out var screen,out var depth) || depth<=0)continue;
            var size=Math.Clamp(CelestialImagePixels(.06f,depth,projection),1,8);
            var color=_playerImpactGas
                ?particle%3==0?new Color(220,240,255):new Color(145,180,210)
                :particle%3==0?new Color(145,148,150):new Color(116,79,47);
            _spriteBatch!.Draw(_pixel!,new Rectangle((int)screen.X,(int)screen.Y,(int)size,(int)size),color*(1-progress*.8f));
        }
    }
}
