using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static string TerraformOffsetText(int offset)=>offset==0?"":$" ({offset:+0;-0})";
    private readonly Dictionary<TerraformBuildingKind,Texture2D> _terraformSprites=[];
    private Texture2D? _geothermalGlowSprite;
    private readonly List<VertexPositionColor> _geothermalLightVertices=[];
    private float GeothermalPulse=>0.5f+0.5f*MathF.Sin((float)_environmentAnimationSeconds*MathHelper.TwoPi/8);
    private static TerraformBuildingKind? TerraformToolKind(WorldTool tool)=>tool switch
    {
        WorldTool.GeothermalHeater=>TerraformBuildingKind.GeothermalHeater,WorldTool.HeatExtractor=>TerraformBuildingKind.HeatExtractor,
        WorldTool.FieldGenerator=>TerraformBuildingKind.FieldGenerator,WorldTool.FieldDampener=>TerraformBuildingKind.FieldDampener,
        WorldTool.AtmosphereGenerator=>TerraformBuildingKind.AtmosphereGenerator,WorldTool.AtmosphericScrubber=>TerraformBuildingKind.AtmosphericScrubber,WorldTool.Terraformer=>TerraformBuildingKind.Terraformer,_=>null,
    };
    private static string TerraformBuildingEffect(TerraformBuildingKind kind)=>kind switch
    {
        TerraformBuildingKind.GeothermalHeater=>"Temperature +1",TerraformBuildingKind.HeatExtractor=>"Temperature -1",
        TerraformBuildingKind.FieldGenerator=>"Magnetic field +1",TerraformBuildingKind.FieldDampener=>"Magnetic field -1",
        TerraformBuildingKind.AtmosphereGenerator=>"Atmosphere +1",TerraformBuildingKind.Terraformer=>"Spreads biomes",_=>"Atmosphere -1",
    };
    private void DrawTerraformBuilding(int x,int y,GridPosition tile)
    {
        if(_world.GetTerraformBuilding(tile) is {} kind)
            DrawTerraformSprite(kind,new(MapOffsetX+x*TileSize,MapOffsetY+y*TileSize,TileSize,TileSize));
    }
    private Texture2D TerraformSprite(TerraformBuildingKind kind)
    {
        if(_terraformSprites.TryGetValue(kind,out var sprite))return sprite;
        var assetName=kind switch
        {
            TerraformBuildingKind.GeothermalHeater=>"geothermal-generator",
            TerraformBuildingKind.AtmosphereGenerator=>"atmosphere-generator",
            _=>null,
        };
        if(assetName is not null && _buildingSprites.TryGetValue(assetName,out sprite))
            return sprite;
        var pixels=new Color[32*32];
        var steel=new Color(112,126,136);var dark=new Color(48,57,66);var light=new Color(192,204,210);
        var accent=kind switch
        {
            TerraformBuildingKind.GeothermalHeater=>new Color(255,145,40),TerraformBuildingKind.HeatExtractor=>new Color(245,75,35),
            TerraformBuildingKind.FieldGenerator=>new Color(70,205,245),TerraformBuildingKind.FieldDampener=>new Color(165,110,220),
            TerraformBuildingKind.AtmosphereGenerator=>new Color(220,235,240),TerraformBuildingKind.Terraformer=>new Color(85,220,95),_=>new Color(105,190,155),
        };
        Block(3,27,26,4,dark);Block(5,22,22,5,steel);Block(8,12,16,12,dark);Block(10,10,12,13,steel);
        if(kind is TerraformBuildingKind.FieldGenerator or TerraformBuildingKind.FieldDampener)
        {
            Block(14,3,4,20,light);
            for(var y=6;y<=18;y+=4){Block(7,y,18,2,accent);Block(6,y,2,3,dark);Block(24,y,2,3,dark);}
            if(kind is TerraformBuildingKind.FieldDampener)Block(12,10,8,3,dark);
        }
        else if(kind is TerraformBuildingKind.Terraformer)
        {
            Block(6,8,20,15,light);Block(8,10,16,11,dark);Block(14,6,4,15,accent);
            Block(10,11,12,4,accent);Block(12,3,8,4,accent);Block(5,24,22,2,accent);
        }
        else if(kind is TerraformBuildingKind.AtmosphereGenerator)
        {Block(7,4,6,17,steel);Block(20,7,5,15,steel);Block(6,3,8,3,light);Block(19,6,7,3,light);}
        else if(kind is TerraformBuildingKind.AtmosphericScrubber)
        {
            Block(7,8,18,14,dark);Block(9,10,14,10,accent);Block(15,10,2,10,light);Block(9,14,14,2,light);Block(14,13,4,4,dark);
        }
        else
        {
            for(var x=9;x<=21;x+=4)Block(x,15,2,7,accent);
            if(kind is TerraformBuildingKind.HeatExtractor){Block(14,2,4,12,steel);Block(11,2,10,3,accent);}
            else{Block(5,8,5,15,dark);Block(22,8,5,15,dark);Block(6,6,3,4,accent);Block(23,6,3,4,accent);}
        }
        sprite=new Texture2D(GraphicsDevice,32,32);sprite.SetData(pixels);_terraformSprites.Add(kind,sprite);return sprite;
        void Block(int x,int y,int width,int height,Color color)
        {for(var yy=y;yy<y+height;yy++)for(var xx=x;xx<x+width;xx++)pixels[yy*32+xx]=color;}
    }
    private void DrawTerraformSprite(TerraformBuildingKind kind,Rectangle bounds,bool glow=true)
    {
        _spriteBatch!.Draw(RadOverlaySprite(TerraformSprite(kind)),bounds,RadSpriteTint);
        if(kind is not TerraformBuildingKind.GeothermalHeater || MapViewActive || !glow || _drawing3DAtlas)return;
        _spriteBatch.Draw(GeothermalGlowSprite(),bounds,Color.White*(GeothermalPulse*0.85f));
    }
    private Texture2D GeothermalGlowSprite()
    {
        if(_geothermalGlowSprite is null)
        {
            var sprite=TerraformSprite(TerraformBuildingKind.GeothermalHeater);
            var pixels=new Color[sprite.Width*sprite.Height];
            sprite.GetData(pixels);
            for(var i=0;i<pixels.Length;i++)
            {
                var p=pixels[i];
                if(!BuildingGlow.IsEmissive("geothermal-generator",p.R,p.G,p.B,p.A))pixels[i]=Color.Transparent;
            }
            _geothermalGlowSprite=new Texture2D(GraphicsDevice,sprite.Width,sprite.Height);
            _geothermalGlowSprite.SetData(pixels);
        }
        return _geothermalGlowSprite;
    }

    private IEnumerable<(GridPosition Tile,Vector3 Offset,float Size,Color Color,bool Line)> TerraformEffectParticles()
    {
        foreach(var(tile,kind) in _world.TerraformBuildings)
        {
            var time=(float)_environmentAnimationSeconds+tile.X*0.37f+tile.Y*0.61f;
            if(kind is TerraformBuildingKind.HeatExtractor)
            {
                var phase=time%7;
                if(phase<0.7f)yield return(tile,new(0,14,0),0.05f,new Color(255,90,25)*MathF.Sin(phase/0.7f*MathHelper.Pi),true);
            }
            else if(kind is TerraformBuildingKind.AtmosphereGenerator)
            {
                // The same expanding square smoke puffs used by meteors/nuclear blooms.
                for(var i=0;i<20;i++)
                {
                    var age=(time+i*0.25f)%5;var spread=0.1f+age*0.22f;
                    var offset=new Vector3(MathF.Sin(i*2.4f)*spread,age*1.5f,MathF.Cos(i*1.7f)*spread);
                    yield return(tile,offset,0.13f+age*0.23f,Color.White*((1-age/5)*0.28f),false);
                }
            }
            else if(kind is TerraformBuildingKind.AtmosphericScrubber)
            {
                for(var i=0;i<8;i++)
                {
                    var phase=(time+i*0.21f)%2;
                    if(phase>0.35f)continue;
                    var angle=i*2.4f;var radius=3*(1-phase/0.35f);
                    yield return(tile,new(MathF.Cos(angle)*radius,0.4f+radius*0.5f,MathF.Sin(angle)*radius),0.01f,
                        new Color(220,235,235)*(MathF.Sin(phase/0.35f*MathHelper.Pi)*0.55f),true);
                }
            }
        }
    }
    private void DrawTerraformEffects3D(Matrix camera)
    {
        DrawGeothermalSpriteGlow3D(camera);
        foreach(var particle in TerraformEffectParticles())
        {
            // SpriteBatch uses premultiplied colors; the 3D smoke pass uses ordinary alpha blending.
            var color=particle.Color.A==0?Color.Transparent:new Color(new Vector4(
                particle.Color.ToVector3()*(255f/particle.Color.A),particle.Color.A/255f));
            var origin=ProjectileTarget3D(particle.Tile);
            var(east,up,south)=SurfaceFrame3D(particle.Tile.X+0.5f,particle.Tile.Y+0.5f);
            origin+=up*0.8f;
            var center=origin+east*particle.Offset.X+up*particle.Offset.Y+south*particle.Offset.Z;
            if(particle.Line)
            {
                var tip=_world.GetTerraformBuilding(particle.Tile) is TerraformBuildingKind.AtmosphericScrubber
                    ?Vector3.Lerp(center,origin,0.2f):origin;
                _rifleLineVertices[0]=new(center,color);_rifleLineVertices[1]=new(tip,color);
                foreach(var pass in _projectileEffect3D!.CurrentTechnique.Passes)
                {pass.Apply();DrawRadEffectPrimitives(PrimitiveType.LineList,_rifleLineVertices,0,1);}
                continue;
            }
            var right=camera.Right*particle.Size;var vertical=camera.Up*particle.Size;
            _rifleGlowVertices[0]=new(center-right-vertical,color);_rifleGlowVertices[1]=new(center+right-vertical,color);
            _rifleGlowVertices[2]=new(center+right+vertical,color);_rifleGlowVertices[3]=_rifleGlowVertices[0];
            _rifleGlowVertices[4]=_rifleGlowVertices[2];_rifleGlowVertices[5]=new(center-right+vertical,color);
            foreach(var pass in _projectileEffect3D!.CurrentTechnique.Passes)
            {pass.Apply();DrawRadEffectPrimitives(PrimitiveType.TriangleList,_rifleGlowVertices,0,2);}
        }
    }
    private void DrawGeothermalSpriteGlow3D(Matrix camera)
    {
        if(MapViewActive || !_world.TerraformBuildings.Values.Contains(TerraformBuildingKind.GeothermalHeater))return;
        _itemEffect??=new BasicEffect(GraphicsDevice){TextureEnabled=true,VertexColorEnabled=true};
        _itemEffect.World=Matrix.Identity;_itemEffect.View=_projectileEffect3D!.View;_itemEffect.Projection=_projectileEffect3D.Projection;
        _itemEffect.Texture=GeothermalGlowSprite();_itemEffect.DiffuseColor=Vector3.One;
        foreach(var(tile,kind) in _world.TerraformBuildings)
        {
            if(kind is not TerraformBuildingKind.GeothermalHeater)continue;
            var scale=SpriteScale3D*(IsWalkingCamera?WalkingSpriteScale3D:1f);
            var up=SurfaceUp3D(tile.X+0.5f,tile.Y+0.5f);
            // Match the building cutout's seabed/ice anchor. Projectile targets
            // sit on the water surface and detach the glow from submerged heaters.
            var height=TileHeight3D(tile);
            if(IsIce3D(tile))height=Math.Max(height,ThreeDGeometry.ColumnHeight(WaterElevation3D(tile)??_world.GetElevation(tile)))+0.035f;
            var center=WorldPoint3D(new(tile.X+0.5f,height+StructureTileLift3D,tile.Y+0.5f),tile)+up*(0.5f*scale);
            var right=camera.Right*(0.5f*scale);var vertical=camera.Up*(0.5f*scale);
            var color=new Color(255,255,255,(int)(255*GeothermalPulse*0.85f));
            VertexPositionColorTexture Vertex(Vector3 p,float u,float v)=>new(p,color,new(u,v));
            var a=Vertex(center-right+vertical,0,0);var b=Vertex(center+right+vertical,1,0);
            var c=Vertex(center+right-vertical,1,1);var d=Vertex(center-right-vertical,0,1);
            foreach(var pass in _itemEffect.CurrentTechnique.Passes)
            {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,new[]{a,b,c,a,c,d},0,2);}
        }
    }
    private void DrawTerraformEffects2D()
    {
        foreach(var p in TerraformEffectParticles())
        {
            var map=MapLocation2D(p.Tile);
            var origin=new Vector2(MapOffsetX+(map.X+0.5f-_cameraX)*TileSize,MapOffsetY+(map.Y+0.5f-_cameraY-0.8f)*TileSize);
            var center=origin+new Vector2(p.Offset.X,p.Offset.Z*0.4f-p.Offset.Y)*TileSize;
            if(p.Line)
            {
                var end=_world.GetTerraformBuilding(p.Tile) is TerraformBuildingKind.AtmosphericScrubber?Vector2.Lerp(center,origin,0.2f):origin;
                var delta=end-center;
                _spriteBatch!.Draw(_pixel,center,null,RadOverlayColor(p.Color),MathF.Atan2(delta.Y,delta.X),Vector2.Zero,new Vector2(delta.Length(),1),SpriteEffects.None,0);
            }
            else _spriteBatch!.Draw(_pixel,center,null,RadOverlayColor(p.Color),0,new Vector2(0.5f),new Vector2(p.Size*TileSize*2),SpriteEffects.None,0);
        }
    }
    private void DrawGeothermalGroundLight3D(float daylight,Vector3 sunDirection)
    {
        _geothermalLightVertices.Clear();
        if(MapViewActive)return;
        foreach(var(source,kind) in _world.TerraformBuildings)
        {
            if(kind is not TerraformBuildingKind.GeothermalHeater)continue;
            var brightness=UsePlanetoidDaylight3D?PlanetoidTileBrightness3D(source,sunDirection):daylight;
            var night=Math.Clamp((1-brightness)/0.66f,0,1);
            if(night<=0)continue;
            var seen=new HashSet<GridPosition>();
            for(var dy=-3;dy<=3;dy++)for(var dx=-3;dx<=3;dx++)
            {
                var distance=MathF.Sqrt(dx*dx+dy*dy);if(distance>=4)continue;
                var tile=IsPlanetoid3D?PlanetoidLayout.Offset(source,dx,dy,PlanetoidLayout.FaceSize(_world.Width)):
                    new GridPosition(_world.Body is WorldBody.Nexus?source.X+dx:ThreeDGeometry.WrapTile(source.X+dx,_world.Width),source.Y+dy);
                if(!_world.Contains(tile)||!seen.Add(tile)||_world.GetTerrain(tile) is Terrain.MegaWall)continue;
                var height=TileHeight3D(tile)+0.025f;
                var color=new Color(255,110,35)*(night*GeothermalPulse*0.18f*(1-distance/4));
                Vector3 Point(float x,float y)=>WorldPoint3D(new(tile.X+x,height,tile.Y+y),tile);
                var a=Point(0,0);var b=Point(1,0);var c=Point(1,1);var d=Point(0,1);
                _geothermalLightVertices.AddRange([new(a,color),new(b,color),new(c,color),new(a,color),new(c,color),new(d,color)]);
            }
        }
        var previous=GraphicsDevice.BlendState;
        var previousDepth=GraphicsDevice.DepthStencilState;
        GraphicsDevice.BlendState=BlendState.Additive;
        GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;
        DrawUnbufferedSurface3D(_geothermalLightVertices,_projectileEffect3D!);
        GraphicsDevice.BlendState=previous;
        GraphicsDevice.DepthStencilState=previousDepth;
    }
}
