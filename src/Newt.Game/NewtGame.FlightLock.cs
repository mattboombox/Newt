using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _flightLockWorld=-1,_flightLockSystem=-1;
    private readonly List<(bool System,int Id,Rectangle Bounds,float Depth)> _flightLockTargets=[];
    private SoundEffect? _flightLockBeep;
    private Rectangle FlightHudBounds=>new(12,12,Math.Min(720,GraphicsDevice.Viewport.Width-24),112);
    private bool HasFlightLock=>_flightLockWorld>=0 || _flightLockSystem>=0;
    private void ClearFlightLock(bool beep=false)
    {
        var wasLocked=HasFlightLock;_flightLockWorld=_flightLockSystem=-1;
        _flightLockTurnInput=_flightLockSideInput=Vector2.Zero;
        _flightLockTargets.Clear();
        if(beep && wasLocked)PlayFlightLockBeep(false);
    }
    private void PlayFlightLockBeep(bool locked)
    {
        try
        {
            if(_flightLockBeep is null)
            {
                const int rate=22050,count=2205;var samples=new byte[count*2];
                for(var i=0;i<count;i++)
                {
                    var envelope=Math.Sin(Math.PI*i/count);
                    var sample=(short)(Math.Sin(Math.Tau*740*i/rate)*envelope*short.MaxValue*.22);
                    samples[i*2]=(byte)(sample&255);samples[i*2+1]=(byte)(sample>>8);
                }
                _flightLockBeep=new SoundEffect(samples,rate,AudioChannels.Mono);
            }
            _flightLockBeep.Play(.55f,locked?.25f:-.3f,0);
        }
        catch(NoAudioHardwareException) { }
    }
    private void HandleFlightLock(KeyboardState keyboard,MouseState mouse)
    {
        var key=WasPressed(keyboard,Keys.T);
        if(key && HasFlightLock){ClearFlightLock(beep:true);return;}
        if(_hudHidden || !key && (mouse.LeftButton is not ButtonState.Pressed || _previousMouse.LeftButton is not ButtonState.Released))return;
        var pointer=!key && _playerCursorFree?mouse.Position:new Point(GraphicsDevice.Viewport.Width/2,GraphicsDevice.Viewport.Height/2);
        if(!key && _playerCursorFree && (FlightHudBounds.Contains(pointer) || _galaxyFlightActive && GalacticFlightConnectionsBounds.Contains(pointer)))return;
        foreach(var target in _flightLockTargets.OrderBy(target=>target.Depth))
        {
            if(!target.Bounds.Contains(pointer))continue;
            if(target.System?_flightLockSystem==target.Id:_flightLockWorld==target.Id){ClearFlightLock(beep:true);return;}
            _flightLockWorld=target.System?-1:target.Id;_flightLockSystem=target.System?target.Id:-1;
            PlayFlightLockBeep(true);return;
        }
    }
    private Vector3? FlightLockDirection()
    {
        if(_galaxyFlightActive)
            return _flightLockSystem>=0 && _galaxySystems is {} systems && _flightLockSystem<systems.Length
                ?systems[_flightLockSystem].Position-_systemFlightPosition:null;
        if(_flightLockWorld>=0 && _flightLockWorld<_systemWorlds.Length && _systemWorlds[_flightLockWorld] is not null)
            return SystemCanonicalWorld(_flightLockWorld)-_systemFlightPosition;
        if(_flightLockSystem>=0 && _galaxySystems is {} galaxy && _flightLockSystem<galaxy.Length)
        {
            var direction=Framework(GalaxyGeometry.Direction(Numerics(galaxy[_currentGalaxySystem].Position),Numerics(galaxy[_flightLockSystem].Position)));
            return CanonicalSceneDirection(Vector3.TransformNormal(direction,SystemStarOrientation()));
        }
        return null;
    }
    private void AimFlightLock(float seconds)
    {
        if(FlightLockDirection() is not {} direction){if(HasFlightLock)ClearFlightLock();return;}
        if(!_galaxyFlightActive && _flightLockWorld>=0)
            direction=LockedWorldLeadPoint()-_systemFlightPosition;
        var aimed=SystemFlightGeometry.AimAt(Numerics(_systemFlightForward),Numerics(_systemFlightUp),Numerics(direction),seconds);
        if(seconds>0)
        {
            var right=Vector3.Normalize(Vector3.Cross(_systemFlightForward,_systemFlightUp));
            var turn=(Framework(aimed.Forward)-_systemFlightForward)/(seconds*2.5f);
            _flightLockTurnInput=new(Vector3.Dot(turn,right),Vector3.Dot(turn,_systemFlightUp));
        }
        _systemFlightForward=Framework(aimed.Forward);_systemFlightUp=Framework(aimed.Up);
    }
    private Vector3 LockedWorldVelocity()=>
        (SystemCanonicalWorldAt(_flightLockWorld,SystemSceneSeconds+.05)-SystemCanonicalWorldAt(_flightLockWorld,SystemSceneSeconds-.05))/.1f;
    private Vector3 LockedWorldLeadPoint()
    {
        var target=SystemCanonicalWorld(_flightLockWorld);
        var lead=SystemFlightGeometry.InterceptTime(Numerics(target-_systemFlightPosition),Numerics(LockedWorldVelocity()),Math.Max(.75f,_systemFlightVelocity.Length()));
        return SystemCanonicalWorldAt(_flightLockWorld,SystemSceneSeconds+lead);
    }
    private void DrawFlightLeadIndicator(Matrix view,Matrix projection)
    {
        if(_galaxyFlightActive || _flightLockWorld<0 || _systemWorlds[_flightLockWorld] is null)return;
        if(!ProjectCelestial(SystemScenePoint(LockedWorldLeadPoint()),view,projection,out var lead,out var depth) || depth<=0 ||
            !GraphicsDevice.Viewport.Bounds.Contains(lead.ToPoint()))return;
        const float radius=8;
        if(ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(_flightLockWorld)),view,projection,out var world,out var worldDepth) && worldDepth>0)
        {
            var delta=lead-world;var length=delta.Length();
            if(length>radius && length<Math.Max(GraphicsDevice.Viewport.Width,GraphicsDevice.Viewport.Height)*4)
                DrawSystemLine(world,lead-delta/length*radius,UiMuted);
        }
        for(var segment=0;segment<32;segment++)
        {
            Vector2 Point(int index)=>lead+new Vector2(MathF.Cos(index*MathHelper.TwoPi/32),MathF.Sin(index*MathHelper.TwoPi/32))*radius;
            DrawSystemLine(Point(segment),Point(segment+1),Color.White);
        }
    }
    private void DrawFlightLockMarker(Rectangle bounds,bool diamond)
    {
        var center=new Vector2(bounds.Center.X,bounds.Center.Y);
        var radius=Math.Max(10,Math.Max(bounds.Width,bounds.Height)/2f+6);
        Vector2[] corners=diamond?[new(0,-1),new(1,0),new(0,1),new(-1,0)]:[new(-1,-1),new(1,-1),new(1,1),new(-1,1)];
        for(var i=0;i<4;i++)
        {
            var offset=corners[i]*radius;var start=center+offset;
            DrawSystemLine(start,center+corners[(i+1)%4]*radius,Color.White);
            DrawSystemLine(start,start+Vector2.Normalize(offset)*9,Color.White);
        }
    }
    private void DrawFlightHud(Matrix view,Matrix projection)
    {
        DrawFlightLeadIndicator(view,projection);
        var panel=FlightHudBounds;DrawUiPanel(panel);
        _spriteBatch!.DrawString(_hudFont!,_galaxyFlightActive?"GALACTIC FLIGHT":"SYSTEM FLIGHT",new Vector2(panel.X+12,panel.Y+8),UiAccent);
        var speed=$"Speed {_systemFlightVelocity.Length():0.00} units/s";
        _spriteBatch.DrawString(_hudFont!,speed,new Vector2(panel.X+12,panel.Y+30),UiText);
        if(HasFlightLock)
        {
            var name=_flightLockWorld>=0?SystemOrbitLabel(_flightLockWorld):$"System {_flightLockSystem+1}";
            var distance=_flightLockSystem>=0 && !_galaxyFlightActive
                ?Vector3.Distance(_galaxySystems![_currentGalaxySystem].Position,_galaxySystems[_flightLockSystem].Position)
                :FlightLockDirection()?.Length()??0;
            _spriteBatch.DrawString(_hudFont!,$" | Lock: {name} | {distance:0.00} units",new Vector2(panel.X+12+_hudFont!.MeasureString(speed).X,panel.Y+30),UiAccent);
        }
        _spriteBatch.DrawString(_hudFont!,"WASD move | Space/Ctrl up/down | Q/E roll | Shift boost | X brake",new Vector2(panel.X+12,panel.Y+54),UiText);
        _spriteBatch.DrawString(_hudFont!,"Click / T: lock/unlock | C view | M map | Middle click: free mouse",new Vector2(panel.X+12,panel.Y+78),UiMuted);
        DrawFlightLockArrow(view);
    }
    private void DrawFlightLockArrow(Matrix view)
    {
        if(FlightLockDirection() is not {} direction || direction.LengthSquared()<1e-12f)return;
        var scene=_galaxyFlightActive?direction:SystemSceneDirection(direction);
        var local=Vector3.TransformNormal(scene,view);
        var width=GraphicsDevice.Viewport.Width;var height=GraphicsDevice.Viewport.Height;
        // A direction projection works for points behind the camera too.
        var fov=MathF.Tan(ViewFieldOfView3D/2);var z=-local.Z;
        if(z>0 && Math.Abs(local.X)<z*fov*width/height && Math.Abs(local.Y)<z*fov)return;
        var arrow=new Vector2(local.X,-local.Y);
        if(arrow.LengthSquared()<1e-8f)arrow=Vector2.UnitY;
        arrow.Normalize();var half=new Vector2(width/2f-24,height/2f-24);
        var scale=Math.Min(half.X/Math.Max(.0001f,Math.Abs(arrow.X)),half.Y/Math.Max(.0001f,Math.Abs(arrow.Y)));
        var tip=new Vector2(width/2f,height/2f)+arrow*scale;
        var side=new Vector2(-arrow.Y,arrow.X);
        DrawSystemLine(tip,tip-arrow*13+side*7,Color.White);
        DrawSystemLine(tip,tip-arrow*13-side*7,Color.White);
    }
}
