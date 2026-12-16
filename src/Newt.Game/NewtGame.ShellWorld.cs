using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void TryCrossShellCenter(float previousHeight,bool rising)
    {
        if(!_world.IsShellWorld || !rising || _firstPersonCrossing || !_firstPersonFlying)return;
        var ceiling=ShellGeometry.FlightCeiling(_world.Width);
        if(previousHeight>=ceiling || _firstPersonEyeHeight<ceiling)return;
        _shellCameraTurnStart=Matrix.Invert(FirstPersonMatrices3D().View);
        var opposite=ShellGeometry.CrossCenter(new(_focus3D.X,_focus3D.Y),_yaw3D,_world.Width);
        _focus3D=new(opposite.Position.X,opposite.Position.Y);_yaw3D=opposite.Yaw;
        _firstPersonEyeHeight=ceiling;_firstPersonFallVelocity=0;
        _playerBelowWorld=false;_firstPersonUnderIce=false;
        _firstPersonCrossing=true;_shellCameraTurnRemaining=RingCameraTurnDuration;
    }
    private RenderTarget2D? _shellSunSprite;
    private AlphaTestEffect? _shellSunEffect;
    private readonly VertexPositionColorTexture[] _shellSunQuad=new VertexPositionColorTexture[6];
    private void PrepareShellSunSprite3D()
    {
        if(!_world.IsShellWorld || _capturingSystemPreview || _shellSunSprite is not null)return;
        var targets=GraphicsDevice.GetRenderTargets();var viewport=GraphicsDevice.Viewport;
        _shellSunSprite=new RenderTarget2D(GraphicsDevice,32,32);
        GraphicsDevice.SetRenderTarget(_shellSunSprite);GraphicsDevice.Clear(Color.Transparent);
        _spriteBatch!.Begin(blendState:BlendState.AlphaBlend,samplerState:SamplerState.PointClamp);
        DrawSunSprite(new Vector2(16),1,new Color(255,238,173));_spriteBatch.End();
        GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;
    }
    private void DrawShellSun3D(Matrix view,Matrix projection)
    {
        if(!_world.IsShellWorld || _capturingSystemPreview || _shellSunSprite is null)return;
        var camera=Matrix.Invert(view);
        var radius=Math.Max(1.2f,PlanetoidGeometry.Radius(_world.Width)*0.04f);
        var right=camera.Right*radius;var up=camera.Up*radius;
        var brightness=_dayNightCycleEnabled?SkyVisuals.CylinderRodBrightness(SkyPhase3D()):1;
        var color=new Color(new Vector3(brightness));
        var a=new VertexPositionColorTexture(-right+up,color,new Vector2(0,0));
        var b=new VertexPositionColorTexture(right+up,color,new Vector2(1,0));
        var c=new VertexPositionColorTexture(right-up,color,new Vector2(1,1));
        var d=new VertexPositionColorTexture(-right-up,color,new Vector2(0,1));
        _shellSunQuad[0]=a;_shellSunQuad[1]=b;_shellSunQuad[2]=c;_shellSunQuad[3]=a;_shellSunQuad[4]=c;_shellSunQuad[5]=d;
        _shellSunEffect??=new AlphaTestEffect(GraphicsDevice){VertexColorEnabled=true,ReferenceAlpha=1,AlphaFunction=CompareFunction.Greater};
        _shellSunEffect.World=Matrix.Identity;_shellSunEffect.View=view;_shellSunEffect.Projection=projection;_shellSunEffect.Texture=_shellSunSprite;
        var blend=GraphicsDevice.BlendState;var depth=GraphicsDevice.DepthStencilState;var raster=GraphicsDevice.RasterizerState;
        GraphicsDevice.BlendState=BlendState.AlphaBlend;GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var pass in _shellSunEffect.CurrentTechnique.Passes){pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_shellSunQuad,0,2);}
        GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depth;GraphicsDevice.RasterizerState=raster;
    }
}
