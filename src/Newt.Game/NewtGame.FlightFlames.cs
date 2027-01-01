using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private BasicEffect? _worldFlightFlameEffect;
    private float _flightThrustFadePower,_flightBoostFadePower,_flightBrakeFadePower,_flightRollFadePower;
    private Vector3 _worldFlightFlameInput,_worldBoostFlameInput,_boostFlightThrustDirection,_normalFlightThrustDirection;
    private Vector2 _flightLockTurnInput,_flightLockSideInput,_flightLockTurnFade,_flightLockSideFade;
    private void AdvanceFlightFlameFade(float seconds)
    {
        _flightThrustFadePower=SystemFlightGeometry.FadeFlame(_flightThrustFadePower,_flightBoosting?0:_flightThrustPower,seconds);
        _flightBoostFadePower=SystemFlightGeometry.FadeFlame(_flightBoostFadePower,_flightBoosting?_flightThrustPower:0,seconds);
        _flightBrakeFadePower=SystemFlightGeometry.FadeFlame(_flightBrakeFadePower,_flightBrakePower,seconds);
        _flightRollFadePower=_flightRollPower!=0?_flightRollPower:
            MathF.Sign(_flightRollFadePower)*SystemFlightGeometry.FadeFlame(Math.Abs(_flightRollFadePower),0,seconds);
        _flightLockTurnFade=FadeAdjustment(_flightLockTurnFade,_flightLockTurnInput);
        _flightLockSideFade=FadeAdjustment(_flightLockSideFade,_flightLockSideInput);
        if(_flightThrustPower>0)
        {
            if(_flightBoosting){_worldBoostFlameInput=_worldFlightThrustInput;_boostFlightThrustDirection=_flightThrustDirection;}
            else {_worldFlightFlameInput=_worldFlightThrustInput;_normalFlightThrustDirection=_flightThrustDirection;}
        }
        Vector2 FadeAdjustment(Vector2 previous,Vector2 active)=>new(Axis(previous.X,active.X),Axis(previous.Y,active.Y));
        float Axis(float previous,float active)=>Math.Abs(active)>.005f?Math.Clamp(active,-1,1):
            MathF.Sign(previous)*SystemFlightGeometry.FadeFlame(Math.Abs(previous),0,seconds);
    }
    private readonly VertexPositionColor[] _worldFlightFlameVertices=new VertexPositionColor[144];
    private static Vector3 VisibleExhaust(Vector3 direction,Vector3 forward,Vector3 up)
    {
        var alignment=Vector3.Dot(direction,forward);
        return Vector3.Normalize(direction+up*(Math.Abs(alignment)>.7f?MathF.Sign(alignment)*.4f:0));
    }
    private Color FlightFlameColor(float t,bool boosted=false)=>boosted
        ?t<.3f?new Color(225,250,255):t<.7f?new Color(70,190,255):new Color(40,85,245)
        :t<.3f?new Color(255,243,160):t<.7f?new Color(255,145,40):new Color(225,60,25);

    private (Vector3 Point,float Radius,Color Color) FlightFlameParticle(Vector3 position,Vector3 forward,
        Vector3 up,Vector3 right,float radius,float power,int nozzle,int part,Vector3? exhaust=null,bool boosted=false)
    {
        var t=part/7f;
        var flicker=.9f+.1f*MathF.Sin(_flightVisualSeconds*35+part*2+nozzle);
        var direction=exhaust??Vector3.Normalize(-forward-up*.5f);
        var lateral=Vector3.Cross(direction,up);
        lateral=lateral.LengthSquared()>.001f?Vector3.Normalize(lateral):right;
        var point=position+lateral*(nozzle*radius*.4f)+direction*(radius*(.65f+t*1.8f*power));
        var color=FlightFlameColor(t,boosted);
        return(point,radius*.3f*(boosted?1.65f:1)*(1-t*.7f)*flicker,color*(.85f*(1-t*.45f)));
    }

    private void DrawFlightFlames(Matrix view,Matrix projection,Vector3 position,Vector3 forward,Vector3 up,float radius,bool front=false)
    {
        if(_playerView is not PlayerView.ThirdPerson)return;
        var brake=(_systemFlightActive || _galaxyFlightActive)?_flightBrakeFadePower:0;
        var rolling=Math.Abs(_flightRollFadePower);
        var right=Vector3.Normalize(Vector3.Cross(forward,up));
        Vector3 SceneDirection(Vector3 direction)=>_galaxyFlightActive?direction:SystemSceneDirection(direction);
        if(_systemFlightActive || _galaxyFlightActive)
        for(var axisIndex=0;axisIndex<2;axisIndex++)
        {
            var axis=axisIndex==0?right:up;
            var turn=axisIndex==0?_flightLockTurnFade.X:_flightLockTurnFade.Y;
            var correction=axisIndex==0?_flightLockSideFade.X:_flightLockSideFade.Y;
            if(Math.Abs(turn)>.005f)
            for(var side=-1;side<=1;side+=2)
            for(var part=7;part>=0;part--)
            {
                var t=part/7f;var power=Math.Abs(turn);
                var exhaust=axis*(-side*MathF.Sign(turn));
                var point=position+forward*(side*radius*.65f)+exhaust*(radius*(.5f+t*1.3f*power));
                DrawParticle(point,radius*.17f*(1-t*.7f),FlightFlameColor(t)*(power*.85f*(1-t*.5f)));
            }
            if(Math.Abs(correction)>.005f)
            for(var part=7;part>=0;part--)
            {
                // Small corrections used to emit inside the avatar's sprite and
                // multiply their opacity almost to zero. Put the nozzle beyond
                // its silhouette and make low-power corrections readable.
                var t=part/7f;var power=Math.Clamp(MathF.Sqrt(Math.Abs(correction))*1.8f,0,1);
                var exhaust=-axis*MathF.Sign(correction);
                var point=position+exhaust*(radius*(1.15f+t*(.75f+1.5f*power)));
                DrawParticle(point,radius*.3f*(1-t*.65f),FlightFlameColor(t)*(power*(1-t*.4f)));
            }
        }
        for(var mode=0;mode<2;mode++)
        {
        var boosted=mode==1;var power=boosted?_flightBoostFadePower:_flightThrustFadePower;
        if(power<=0)continue;
        for(var nozzle=boosted?0:-1;nozzle<=1;nozzle+=2)
        for(var part=7;part>=0;part--)
        {
            var thrustDirection=SceneDirection(boosted?_boostFlightThrustDirection:_normalFlightThrustDirection);
            var exhaust=thrustDirection.LengthSquared()>.000001f?-Vector3.Normalize(thrustDirection):-forward;
            exhaust=VisibleExhaust(exhaust,forward,up);
            var particle=FlightFlameParticle(position,forward,up,right,radius,power,nozzle,part,exhaust,boosted);
            particle.Color*=Math.Min(1,power);
            DrawParticle(particle.Point,particle.Radius,particle.Color);
        }
        }
        if(brake>0)
        for(var side=-1;side<=1;side+=2)
        for(var part=7;part>=0;part--)
        {
            var t=part/7f;
            var flicker=.9f+.1f*MathF.Sin(_flightVisualSeconds*35+part*2+side);
            var brakeDirection=SceneDirection(_flightBrakeDirection);
            var exhaust=brakeDirection.LengthSquared()>.000001f?Vector3.Normalize(brakeDirection):forward;
            exhaust=VisibleExhaust(exhaust,forward,up);
            var point=position+right*(side*radius*.55f)+exhaust*(radius*(.65f+t*1.5f*brake));
            var color=FlightFlameColor(t);
            DrawParticle(point,radius*.24f*(1-t*.7f)*flicker,color*(brake*.85f*(1-t*.45f)));
        }
        if(rolling>0)
        for(var side=-1;side<=1;side+=2)
        for(var part=7;part>=0;part--)
        {
            var t=part/7f;
            var point=position+right*(side*radius*.75f)+up*(side*_flightRollFadePower*radius*(.4f+t*1.4f));
            DrawParticle(point,radius*.2f*(1-t*.7f),FlightFlameColor(t)*(rolling*.85f*(1-t*.45f)));
        }
        void DrawParticle(Vector3 point,float particleRadius,Color color)
        {
            if((Vector3.Dot(point-position,forward)<0)!=front)return;
            if(!ProjectCelestial(point,view,projection,out var screen,out var depth) || depth<=0)return;
            var size=Math.Max(1,CelestialImagePixels(particleRadius,depth,projection));
            _spriteBatch!.Draw(_pixel!,new Vector2(MathF.Round(screen.X-size/2),MathF.Round(screen.Y-size/2)),null,
                color,0,Vector2.Zero,new Vector2(MathF.Ceiling(size)),SpriteEffects.None,0);
        }
    }
    private void DrawWorldFlightFlames(Matrix view,Matrix projection,Vector3 center,float radius)
    {
        var outside=_worldExteriorArrival || _playerBelowWorld ||
            ThreeDGeometry.PlayerOutsideHabitat(_world,_focus3D.X,_focus3D.Y);
        var visible=ThreeDGeometry.WorldThrustersVisible(_firstPersonFlying,_firstPersonUnderIce,_firstPersonEyeHeight,
            WalkingSurfaceHeight(_focus3D),FirstPersonWaterSurface(_focus3D),FirstPersonEyeOffset,
            _flightThrustFadePower>0 || _flightBoostFadePower>0,false,outside);
        var camera=Matrix.Invert(view);
        var (east,surfaceUp,south)=SurfaceFrame3D(PlayerCameraX3D,_focus3D.Y);
        var count=0;
        if(visible)
        for(var mode=0;mode<2;mode++)
        {
        var boosted=mode==1;var power=boosted?_flightBoostFadePower:_flightThrustFadePower;
        if(power<=0)continue;
        var input=boosted?_worldBoostFlameInput:_worldFlightFlameInput;
        var thrust=east*input.X+surfaceUp*input.Y+south*input.Z;
        var exhaust=thrust.LengthSquared()>.000001f?VisibleExhaust(-Vector3.Normalize(thrust),camera.Forward,camera.Up):-camera.Forward;
        for(var nozzle=boosted?0:-1;nozzle<=1;nozzle+=2)
        for(var part=7;part>=0;part--)
        {
            var particle=FlightFlameParticle(center,camera.Forward,camera.Up,camera.Right,radius,power,nozzle,part,exhaust,boosted);
            particle.Color*=Math.Min(1,power);
            var right=camera.Right*particle.Radius;var up=camera.Up*particle.Radius;
            var a=new VertexPositionColor(particle.Point-right+up,particle.Color);
            var b=new VertexPositionColor(particle.Point+right+up,particle.Color);
            var c=new VertexPositionColor(particle.Point+right-up,particle.Color);
            var d=new VertexPositionColor(particle.Point-right-up,particle.Color);
            _worldFlightFlameVertices[count++]=a;_worldFlightFlameVertices[count++]=b;_worldFlightFlameVertices[count++]=c;
            _worldFlightFlameVertices[count++]=a;_worldFlightFlameVertices[count++]=c;_worldFlightFlameVertices[count++]=d;
        }
        }
        if(count==0)return;
        _worldFlightFlameEffect??=new BasicEffect(GraphicsDevice){VertexColorEnabled=true};
        _worldFlightFlameEffect.World=Matrix.Identity;_worldFlightFlameEffect.View=view;_worldFlightFlameEffect.Projection=projection;
        var blend=GraphicsDevice.BlendState;var depth=GraphicsDevice.DepthStencilState;var raster=GraphicsDevice.RasterizerState;
        try
        {
            GraphicsDevice.BlendState=BlendState.AlphaBlend;GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;
            GraphicsDevice.RasterizerState=RasterizerState.CullNone;
            foreach(var pass in _worldFlightFlameEffect.CurrentTechnique.Passes)
            {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_worldFlightFlameVertices,0,count/3);}
        }
        finally{GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depth;GraphicsDevice.RasterizerState=raster;}
    }
}
