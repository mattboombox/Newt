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
    private bool HasDarkHostCentralSun3D=>_world.FloatingPlatforms is null && _world.Body is WorldBody.Nexus or WorldBody.RingWorld &&
        SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType);
    private Vector3 CentralSunPosition3D=>_world.IsShellWorld?Vector3.Zero:
        _world.Body is WorldBody.RingWorld?new Vector3(0,RingGeometry.Radius(_world.Width),0):
        new Vector3(_world.Width/2f,ThreeDGeometry.ColumnHeight(SimulationWorld.MegaWallElevation)+
            ThreeDGeometry.NexusMaximumPetalLift(NexusLayout.Radius(_world))+4,_world.Height/2f);
    private float NexusArtificialSunBrightness=>!_dayNightCycleEnabled || _capturingSystemPreview?1:
        SkyVisuals.ArtificialSunBrightness(SkyPhase3D());
    private float InternalWorldLightBrightness3D=>HasDarkHostCentralSun3D && _world.Body is WorldBody.Nexus?
        MathHelper.Lerp(.34f,1,NexusArtificialSunBrightness):SkyVisuals.InternalLightBrightness(SkyPhase3D());
    private void PrepareShellSunSprite3D()
    {
        if((!_world.IsShellWorld && !HasDarkHostCentralSun3D && !_world.HasArtificialStar) ||
            (_capturingSystemPreview && !HasDarkHostCentralSun3D) || _shellSunSprite is not null)return;
        var targets=GraphicsDevice.GetRenderTargets();var viewport=GraphicsDevice.Viewport;
        _shellSunSprite=new RenderTarget2D(GraphicsDevice,32,32);
        GraphicsDevice.SetRenderTarget(_shellSunSprite);GraphicsDevice.Clear(Color.Transparent);
        _spriteBatch!.Begin(blendState:BlendState.AlphaBlend,samplerState:SamplerState.PointClamp);
        DrawSunSprite(new Vector2(16),1,Color.White);_spriteBatch.End();
        GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;
    }
    private void DrawShellSun3D(Matrix view,Matrix projection)
    {
        if(_world.HasArtificialStar && !_capturingSystemPreview)
        {
            DrawArtificialSunBillboard3D(view,projection,OrbitingArtificialStarPosition3D,
                ArtificialStarRadius(SystemWorldSphere().Radius,_world.ArtificialStarHeat),OrbitingArtificialStarBrightness(Matrix.Invert(view).Translation),ArtificialStarColor(_world.ArtificialStarHeat));
            return;
        }
        if((!_world.IsShellWorld && !HasDarkHostCentralSun3D) ||
            (_capturingSystemPreview && !HasDarkHostCentralSun3D) || _shellSunSprite is null)return;
        var radius=Math.Max(1.2f,PlanetoidGeometry.Radius(_world.Width)*0.04f);
        var brightness=_world.Body is WorldBody.Nexus?NexusArtificialSunBrightness:
            _dayNightCycleEnabled?SkyVisuals.CylinderRodBrightness(SkyPhase3D()):1;
        DrawArtificialSunBillboard3D(view,projection,CentralSunPosition3D,radius,brightness);
    }
    private void DrawArtificialSunBillboard3D(Matrix view,Matrix projection,Vector3 center,float radius,float brightness,Color? tint=null)
    {
        if(brightness<=0 || _shellSunSprite is null)return;
        var camera=Matrix.Invert(view);
        var right=camera.Right*radius;var up=camera.Up*radius;
        var color=(tint??new Color(255,238,173))*brightness;
        var a=new VertexPositionColorTexture(center-right+up,color,new Vector2(0,0));
        var b=new VertexPositionColorTexture(center+right+up,color,new Vector2(1,0));
        var c=new VertexPositionColorTexture(center+right-up,color,new Vector2(1,1));
        var d=new VertexPositionColorTexture(center-right-up,color,new Vector2(0,1));
        _shellSunQuad[0]=a;_shellSunQuad[1]=b;_shellSunQuad[2]=c;_shellSunQuad[3]=a;_shellSunQuad[4]=c;_shellSunQuad[5]=d;
        _shellSunEffect??=new AlphaTestEffect(GraphicsDevice){VertexColorEnabled=true,ReferenceAlpha=1,AlphaFunction=CompareFunction.Greater};
        _shellSunEffect.World=Matrix.Identity;_shellSunEffect.View=view;_shellSunEffect.Projection=projection;_shellSunEffect.Texture=_shellSunSprite;
        var blend=GraphicsDevice.BlendState;var depth=GraphicsDevice.DepthStencilState;var raster=GraphicsDevice.RasterizerState;
        GraphicsDevice.BlendState=BlendState.AlphaBlend;GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var pass in _shellSunEffect.CurrentTechnique.Passes){pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_shellSunQuad,0,2);}
        GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depth;GraphicsDevice.RasterizerState=raster;
    }
}
