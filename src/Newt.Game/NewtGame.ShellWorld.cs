using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _shellMeshWidth;
    private VertexPositionColor[] _shellExteriorMesh=[];
    private BasicEffect? _shellExteriorEffect;
    private void DrawShellExterior3D(Matrix view,Matrix projection)
    {
        if(!_world.IsShellWorld)return;
        if(_shellMeshWidth!=_world.Width)
        {
            _shellMeshWidth=_world.Width;
            var vertices=new List<VertexPositionColor>();const int rows=48,columns=128;
            var radius=PlanetoidGeometry.Radius(_world.Width)+0.6f;
            var limit=MathF.Asin(ShellWorldLayout.OpeningCosine);
            Vector3 Point(float latitude,float longitude,float distance)=>new(MathF.Cos(latitude)*MathF.Cos(longitude)*distance,MathF.Sin(latitude)*distance,MathF.Cos(latitude)*MathF.Sin(longitude)*distance);
            void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>vertices.AddRange([new(a,MegaWallColor),new(b,MegaWallColor),new(c,MegaWallColor),new(a,MegaWallColor),new(c,MegaWallColor),new(d,MegaWallColor)]);
            for(var row=0;row<rows;row++)for(var column=0;column<columns;column++)
            {
                var latitude=-limit+2*limit*row/rows;var nextLatitude=-limit+2*limit*(row+1)/rows;
                var longitude=MathHelper.TwoPi*column/columns;var nextLongitude=MathHelper.TwoPi*(column+1)/columns;
                Face(Point(latitude,longitude,radius),Point(nextLatitude,longitude,radius),Point(nextLatitude,nextLongitude,radius),Point(latitude,nextLongitude,radius));
                if(row==0 || row==rows-1)
                {
                    var lip=row==0?-limit:limit;
                    Face(Point(lip,longitude,radius),Point(lip,nextLongitude,radius),Point(lip,nextLongitude,radius-5),Point(lip,longitude,radius-5));
                }
            }
            _shellExteriorMesh=vertices.ToArray();
        }
        _shellExteriorEffect??=new BasicEffect(GraphicsDevice){VertexColorEnabled=true};
        _shellExteriorEffect.World=Matrix.Identity;_shellExteriorEffect.View=view;_shellExteriorEffect.Projection=projection;
        GraphicsDevice.BlendState=BlendState.Opaque;GraphicsDevice.DepthStencilState=DepthStencilState.Default;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var pass in _shellExteriorEffect.CurrentTechnique.Passes)
        {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_shellExteriorMesh,0,_shellExteriorMesh.Length/3);}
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
        var color=Color.White*brightness;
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
