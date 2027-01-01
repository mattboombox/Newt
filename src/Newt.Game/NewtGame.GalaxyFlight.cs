using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _galaxyFlightActive,_galaxyFlightArrivalPending;
    private int _galaxyFlightOrigin=-1;
    private Vector3 _galaxyFlightApproach;
    private const float GalaxyFlightSystemRadius=1.25f;
    private float SystemFlightExitDistance=>SystemFlightGeometry.SystemExitDistance(_systemOrbitRadii);
    private Rectangle GalacticFlightConnectionsBounds=>new(12,132,190,28);
    private void HandleGalacticFlightConnections(KeyboardState keyboard,MouseState mouse)
    {
        var clicked=_playerCursorFree && !_hudHidden && GalacticFlightConnectionsBounds.Contains(mouse.Position) &&
            mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if(WasPressed(keyboard,Keys.L) || clicked)_galaxyConnectionsVisible=!_galaxyConnectionsVisible;
    }

    private void BeginGalaxyFlight()
    {
        if(_flightLockWorld>=0)ClearFlightLock();
        EnsureGalaxy();
        var position=_systemFlightPosition;
        BeginSpaceshipCrossfade();
        OpenGalaxyView();
        _systemFlightActive=false;_galaxyFlightActive=true;
        _systemFlightPosition=Framework(SystemFlightGeometry.GalaxyDeparture(Numerics(_galaxySystems![_currentGalaxySystem].Position),Numerics(position),GalaxyFlightSystemRadius));
        _galaxyFlightOrigin=_currentGalaxySystem;_firstPersonMouseReady=false;
        IsMouseVisible=_playerCursorFree;
    }
    private void EndGalaxyFlightToMap()
    {
        ClearFlightLock();
        CancelSpaceshipCrossfade();
        _galaxyFlightActive=false;_systemFlightActive=false;_galaxyFlightArrivalPending=false;
        OpenGalaxyView();_firstPersonMouseReady=false;IsMouseVisible=true;
    }
    private (Matrix View,Matrix Projection) GalaxyFlightMatrices()
    {
        var eye=_systemFlightPosition;
        if(_playerView is PlayerView.ThirdPerson)eye-=_systemFlightForward*GalaxyFlightChaseDistance;
        return(Matrix.CreateLookAt(eye,eye+_systemFlightForward,_systemFlightUp),Matrix.CreatePerspectiveFieldOfView(
            ViewFieldOfView3D,GraphicsDevice.Viewport.AspectRatio,.01f,1000*GalaxyExtent));
    }
    private float GalaxyFlightChaseDistance=>.3f+_thirdPersonDistance*.05f;
    private void CheckGalaxyFlightEntry(Vector3 previous)
    {
        var destination=-1;var earliest=2f;
        for(var id=0;id<_galaxySystems!.Length;id++)
        {
            var center=_galaxySystems[id].Position;
            if(id==_galaxyFlightOrigin)
            {
                if(Vector3.Distance(previous,center)>GalaxyFlightSystemRadius*1.5f)_galaxyFlightOrigin=-1;
                else continue;
            }
            if(SystemFlightGeometry.EntryFraction(Numerics(previous),Numerics(_systemFlightPosition),Numerics(center),GalaxyFlightSystemRadius) is {} fraction && fraction<earliest)
            {destination=id;earliest=fraction;}
        }
        if(destination<0)return;
        ClearFlightLock();
        _systemFlightPosition=Vector3.Lerp(previous,_systemFlightPosition,earliest);
        var approach=_systemFlightPosition-_galaxySystems[destination].Position;
        _galaxyFlightApproach=approach.LengthSquared()>.000001f?Vector3.Normalize(approach):-_systemFlightForward;
        BeginSpaceshipCrossfade(fromGalaxy:true);
        _galaxyFlightArrivalPending=true;_galaxyFlightActive=false;
        OpenGalaxySystem(destination);
    }
    private void FinishFlightSystemArrival()
    {
        _worldExitFlightSeconds=float.PositiveInfinity;
        if(_spaceshipDepartureWasGalaxy)_spaceshipFadeAge=0;else CancelSpaceshipCrossfade();
        _galaxyFlightArrivalPending=false;_galaxyFlightActive=false;_systemFlightActive=true;
        _galaxyViewOpen=false;_systemViewOpen=true;_systemTransition=1;
        _systemFlightPosition=_galaxyFlightApproach*(SystemFlightExitDistance*.85f);
        _systemFlightOrigin=-1;_firstPersonMouseReady=false;
        _waitingForInputRelease=false;IsMouseVisible=_playerCursorFree;
    }
    private void DrawGalaxyFlight()
    {
        DrawSpaceshipTransition(new GameTime(),toGalaxy:true);
    }
    private void DrawGalaxyFlightScene()
    {
        _flightLockTargets.Clear();
        EnsureGalaxy();GraphicsDevice.Clear(Color.Black);
        var (view,projection)=GalaxyFlightMatrices();
        DrawStars3D(view*projection,Color.Black,Vector3.Up,Vector3.Up,0,0);
        _spriteBatch!.Begin(samplerState:SamplerState.PointClamp);
        DrawGalaxyDensityGlow(view,projection);
        if(_galaxyConnectionsVisible)
        foreach(var (a,b) in _galaxyLinks)
        {
            if(!ProjectCelestial(_galaxySystems![a].Position,view,projection,out var start,out var az) || az<=0 ||
                !ProjectCelestial(_galaxySystems[b].Position,view,projection,out var end,out var bz) || bz<=0)continue;
            var delta=end-start;var length=delta.Length();
            if(length<1 || length>Math.Max(GraphicsDevice.Viewport.Width,GraphicsDevice.Viewport.Height)*4)continue;
            for(var d=0f;d<length;d+=14)
                DrawSystemLine(start+delta*(d/length),start+delta*(Math.Min(d+7,length)/length),Color.White*.5f);
        }
        var aim=-1;var aimDistance=24f;
        var crosshair=new Vector2(GraphicsDevice.Viewport.Width/2f,GraphicsDevice.Viewport.Height/2f);
        foreach(var id in Enumerable.Range(0,_galaxySystems!.Length).OrderByDescending(id=>Vector3.DistanceSquared(_systemFlightPosition,_galaxySystems[id].Position)))
        {
            if(!ProjectCelestial(_galaxySystems[id].Position,view,projection,out var screen,out var depth) || depth<=0)continue;
            var size=CelestialImagePixels(GalaxyFlightSystemRadius,depth,projection)/8;
            var margin=size*24;
            if(screen.X < -margin || screen.X>GraphicsDevice.Viewport.Width+margin ||
                screen.Y < -margin || screen.Y>GraphicsDevice.Viewport.Height+margin)continue;
            var marker=DrawGalaxySystemMarker(id,screen,size,1,nebulaScale:1.5f,scaleStars:true);
            if(id==_galaxyHomeSystem)DrawGalaxyHomeDiamond(marker);
            var hit=marker;hit.Inflate(8,8);_flightLockTargets.Add((true,id,hit,depth));
            if(!_hudHidden && _flightLockSystem==id)DrawFlightLockMarker(marker,id==_galaxyHomeSystem);
            var distance=Vector2.Distance(crosshair,screen);
            if(distance<aimDistance){aim=id;aimDistance=distance;}
        }
        if(_playerView is PlayerView.ThirdPerson && _playerGhostSprite is {} sprite &&
            ProjectCelestial(_systemFlightPosition,view,projection,out var avatar,out var avatarDepth))
        {
            var radius=SpriteScale3D*WalkingSpriteScale3D*.5f*GalaxyFlightChaseDistance/_thirdPersonDistance;
            DrawFlightFlames(view,projection,_systemFlightPosition,_systemFlightForward,_systemFlightUp,radius);
            var size=CelestialImagePixels(radius,avatarDepth,projection);
            _spriteBatch.Draw(sprite,avatar,null,new Color(110,180,255)*.8f,0,new Vector2(sprite.Width,sprite.Height)/2,
                new Vector2(size/sprite.Width,size/sprite.Height),SpriteEffects.None,0);
            DrawFlightFlames(view,projection,_systemFlightPosition,_systemFlightForward,_systemFlightUp,radius,front:true);
        }
        if(!_hudHidden)
        {
            DrawFlightHud(view,projection);
            DrawSystemButton(GalacticFlightConnectionsBounds,$"L: Connections {(_galaxyConnectionsVisible?"On":"Off")}");
            if(aim>=0)_spriteBatch.DrawString(_hudFont!,$"System {aim+1} / {SystemStarSettings.Name(_galaxySystems[aim].Star)}",crosshair+new Vector2(12,12),UiText);
            _spriteBatch.Draw(_pixel!,new Rectangle((int)crosshair.X-3,(int)crosshair.Y,7,1),Color.White);
            _spriteBatch.Draw(_pixel!,new Rectangle((int)crosshair.X,(int)crosshair.Y-3,1,7),Color.White);
        }
        _spriteBatch.End();
    }
}
