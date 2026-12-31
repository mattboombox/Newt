using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private BasicEffect? _worldFlightFlameEffect;
    private readonly VertexPositionColor[] _worldFlightFlameVertices=new VertexPositionColor[96];

    private (Vector3 Point,float Radius,Color Color) FlightFlameParticle(Vector3 position,Vector3 forward,
        Vector3 up,Vector3 right,float radius,float power,int nozzle,int part,Vector3? exhaust=null)
    {
        var t=part/7f;
        var flicker=.9f+.1f*MathF.Sin(_flightVisualSeconds*35+part*2+nozzle);
        var direction=exhaust??Vector3.Normalize(-forward-up*.5f);
        var lateral=Vector3.Cross(direction,up);
        lateral=lateral.LengthSquared()>.001f?Vector3.Normalize(lateral):right;
        var point=position+lateral*(nozzle*radius*.4f)+direction*(radius*(.65f+t*1.8f*power));
        var color=t<.3f?new Color(255,243,160):t<.7f?new Color(255,145,40):new Color(225,60,25);
        return(point,radius*.3f*(1-t*.7f)*flicker,color*(.85f*(1-t*.45f)));
    }

    private void DrawFlightFlames(Matrix view,Matrix projection,Vector3 position,Vector3 forward,Vector3 up,float radius)
    {
        if(_playerView is not PlayerView.ThirdPerson)return;
        var power=_flightThrustPower;
        var brake=(_systemFlightActive || _galaxyFlightActive)?_flightBrakePower:0;
        if(power<=0 && brake<=0)return;
        var right=Vector3.Normalize(Vector3.Cross(forward,up));
        Vector3 SceneDirection(Vector3 direction)=>_galaxyFlightActive?direction:SystemSceneDirection(direction);
        if(power>0)
        for(var nozzle=-1;nozzle<=1;nozzle+=2)
        for(var part=7;part>=0;part--)
        {
            var thrustDirection=SceneDirection(_flightThrustDirection);
            var exhaust=thrustDirection.LengthSquared()>.000001f?-Vector3.Normalize(thrustDirection):-forward;
            var particle=FlightFlameParticle(position,forward,up,right,radius,power,nozzle,part,exhaust);
            DrawParticle(particle.Point,particle.Radius,particle.Color);
        }
        if(brake>0)
        for(var side=-1;side<=1;side+=2)
        for(var part=7;part>=0;part--)
        {
            var t=part/7f;
            var flicker=.9f+.1f*MathF.Sin(_flightVisualSeconds*35+part*2+side);
            var brakeDirection=SceneDirection(_flightBrakeDirection);
            var exhaust=brakeDirection.LengthSquared()>.000001f?Vector3.Normalize(brakeDirection):forward;
            var point=position+right*(side*radius*.55f)+exhaust*(radius*(.65f+t*1.5f*brake));
            var color=t<.3f?new Color(255,243,160):t<.7f?new Color(255,145,40):new Color(225,60,25);
            DrawParticle(point,radius*.24f*(1-t*.7f)*flicker,color*(brake*.85f*(1-t*.45f)));
        }
        void DrawParticle(Vector3 point,float particleRadius,Color color)
        {
            if(!ProjectCelestial(point,view,projection,out var screen,out var depth) || depth<=0)return;
            var size=Math.Max(1,CelestialImagePixels(particleRadius,depth,projection));
            _spriteBatch!.Draw(_pixel!,new Vector2(MathF.Round(screen.X-size/2),MathF.Round(screen.Y-size/2)),null,
                color,0,Vector2.Zero,new Vector2(MathF.Ceiling(size)),SpriteEffects.None,0);
        }
    }
    private void DrawWorldFlightFlames(Matrix view,Matrix projection,Vector3 center,float radius)
    {
        var eye=_worldExteriorArrival?Math.Abs(_firstPersonEyeHeight)+FirstPersonEyeOffset:_firstPersonEyeHeight;
        if(!ThreeDGeometry.WorldThrustersVisible(_firstPersonFlying,_firstPersonUnderIce,eye,
            _worldExteriorArrival?0:WalkingSurfaceHeight(_focus3D),_worldExteriorArrival?null:FirstPersonWaterSurface(_focus3D),FirstPersonEyeOffset,
            _flightThrustPower>0,_firstPersonFallVelocity>0))return;
        var camera=Matrix.Invert(view);var power=_flightThrustPower;
        var (east,surfaceUp,south)=SurfaceFrame3D(PlayerCameraX3D,_focus3D.Y);
        var thrust=east*_worldFlightThrustInput.X+surfaceUp*_worldFlightThrustInput.Y+south*_worldFlightThrustInput.Z;
        if(thrust.LengthSquared()<.000001f)return;
        var exhaust=-Vector3.Normalize(thrust);
        var count=0;
        for(var nozzle=-1;nozzle<=1;nozzle+=2)
        for(var part=7;part>=0;part--)
        {
            var particle=FlightFlameParticle(center,camera.Forward,camera.Up,camera.Right,radius,power,nozzle,part,exhaust);
            var right=camera.Right*particle.Radius;var up=camera.Up*particle.Radius;
            var a=new VertexPositionColor(particle.Point-right+up,particle.Color);
            var b=new VertexPositionColor(particle.Point+right+up,particle.Color);
            var c=new VertexPositionColor(particle.Point+right-up,particle.Color);
            var d=new VertexPositionColor(particle.Point-right-up,particle.Color);
            _worldFlightFlameVertices[count++]=a;_worldFlightFlameVertices[count++]=b;_worldFlightFlameVertices[count++]=c;
            _worldFlightFlameVertices[count++]=a;_worldFlightFlameVertices[count++]=c;_worldFlightFlameVertices[count++]=d;
        }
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
