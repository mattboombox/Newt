using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool IsGasNavigationTile(GridPosition tile)=>_world.IsAtmosphericTile(tile);
    private bool GasNavigationToolAllowed=>CurrentToolCategory is ToolCategory.Weapons or ToolCategory.Magic || CurrentTool is
        WorldTool.Meteor or WorldTool.Comet or WorldTool.Inspect or WorldTool.Teleport or WorldTool.MassTeleport or WorldTool.PickUp or WorldTool.AltSprite or
        WorldTool.Teleporter or WorldTool.FieldGenerator or WorldTool.FieldDampener or WorldTool.Custodian or
        WorldTool.Temperature or WorldTool.Seasons or WorldTool.DayNightCycle or WorldTool.NaturalEvents or WorldTool.ScreenShot;
    private SimulationWorld? _floatingGasHost;
    private Texture2D? _floatingGasTexture;
    private BasicEffect? _floatingGasEffect;
    private VertexPositionNormalTexture[] _floatingGasVertices=[];

    private void DrawFloatingPlatformLabels(Matrix view,Matrix projection)
    {
        if(_world.FloatingPlatforms is not {} platforms || _hudHidden || IsWalkingCamera ||
            _capturingSystemPreview || _drawingSystemDeparture)return;
        var blend=GraphicsDevice.BlendState;var depthState=GraphicsDevice.DepthStencilState;
        var raster=GraphicsDevice.RasterizerState;var sampler=GraphicsDevice.SamplerStates[0];
        _spriteBatch!.Begin(samplerState:SamplerState.PointClamp);
        for(var i=0;i<platforms.Centers.Count;i++)
        {
            var tile=platforms.Centers[i];
            var point=WorldPoint3D(new Vector3(tile.X+.5f,TileHeight3D(tile)+2,tile.Y+.5f));
            if(ProjectCelestial(point,view,projection,out var screen,out var depth) && depth>0)
            {
                _spriteBatch.Draw(_pixel!,new Rectangle((int)screen.X-14,(int)screen.Y-3,28,20),Color.Black*.7f);
                _spriteBatch.DrawString(_hudFont!,$"P{i+1}",screen-new Vector2(9,0),UiAccent);
            }
        }
        _spriteBatch.End();
        GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depthState;
        GraphicsDevice.RasterizerState=raster;GraphicsDevice.SamplerStates[0]=sampler;
    }

    private void DrawFloatingPlatformHost(Matrix view,Matrix projection,Vector3 sun)
    {
        if(_world.GasGiantHost is not {} host)return;
        if(_floatingGasHost!=host || _floatingGasTexture is null)
        {
            _floatingGasTexture?.Dispose();
            const int width=256,height=128;
            var pixels=new Color[width*height];
            for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            {
                var latitude=-MathHelper.PiOver2+MathHelper.Pi*y/(height-1);
                var longitude=MathHelper.TwoPi*x/(width-1);
                var direction=new Vector3(MathF.Cos(latitude)*MathF.Cos(longitude),MathF.Sin(latitude),MathF.Cos(latitude)*MathF.Sin(longitude));
                var atlas=PlanetoidLayout.AtlasPosition(Numerics(direction),PlanetoidLayout.FaceSize(host.Width));
                var tile=new GridPosition(Math.Clamp((int)atlas.X,0,host.Width-1),Math.Clamp((int)atlas.Y,0,host.Height-1));
                pixels[y*width+x]=GiantCloudBandColor(tile,Numerics(direction),host);
            }
            _floatingGasTexture=new Texture2D(GraphicsDevice,width,height);_floatingGasTexture.SetData(pixels);
            const int rows=48,columns=96;
            _floatingGasVertices=new VertexPositionNormalTexture[rows*columns*6];var index=0;
            VertexPositionNormalTexture Vertex(int y,int x)
            {
                var latitude=-MathHelper.PiOver2+MathHelper.Pi*y/rows;var longitude=MathHelper.TwoPi*x/columns;
                var normal=new Vector3(MathF.Cos(latitude)*MathF.Cos(longitude),MathF.Sin(latitude),MathF.Cos(latitude)*MathF.Sin(longitude));
                return new(normal,normal,new Vector2(x/(float)columns,y/(float)rows));
            }
            for(var y=0;y<rows;y++)for(var x=0;x<columns;x++)
            {
                var a=Vertex(y,x);var b=Vertex(y+1,x);var c=Vertex(y+1,x+1);var d=Vertex(y,x+1);
                _floatingGasVertices[index++]=a;_floatingGasVertices[index++]=b;_floatingGasVertices[index++]=c;
                _floatingGasVertices[index++]=a;_floatingGasVertices[index++]=c;_floatingGasVertices[index++]=d;
            }
            _floatingGasHost=host;
        }
        var radius=PlanetoidGeometry.Radius(_world.Width)+SimulationWorld.GasGiantNavigationHeight;
        _floatingGasEffect??=new BasicEffect(GraphicsDevice){TextureEnabled=true,LightingEnabled=true,AmbientLightColor=new Vector3(.2f)};
        _floatingGasEffect.Texture=_floatingGasTexture;
        _floatingGasEffect.World=Matrix.CreateScale(radius);
        _floatingGasEffect.View=view;_floatingGasEffect.Projection=projection;
        _floatingGasEffect.DirectionalLight0.Enabled=true;_floatingGasEffect.DirectionalLight0.Direction=-sun;
        _floatingGasEffect.DirectionalLight0.DiffuseColor=new Vector3(.8f);
        var blend=GraphicsDevice.BlendState;var depth=GraphicsDevice.DepthStencilState;var raster=GraphicsDevice.RasterizerState;
        var sampler=GraphicsDevice.SamplerStates[0];
        try
        {
            GraphicsDevice.BlendState=BlendState.Opaque;GraphicsDevice.DepthStencilState=DepthStencilState.Default;
            GraphicsDevice.RasterizerState=RasterizerState.CullNone;GraphicsDevice.SamplerStates[0]=SamplerState.PointClamp;
            foreach(var pass in _floatingGasEffect.CurrentTechnique.Passes)
            {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_floatingGasVertices,0,_floatingGasVertices.Length/3);}
        }
        finally
        {
            GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depth;
            GraphicsDevice.RasterizerState=raster;GraphicsDevice.SamplerStates[0]=sampler;
        }
    }
}
