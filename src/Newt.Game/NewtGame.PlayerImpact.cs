using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private enum PlayerImpactSurface { Dirt, Stone, Water, Ice, Snow, Vegetation, Sand, Metal, Gas, Lava }
    private PlayerImpactSurface _playerImpactSurface;
    private Color _playerImpactTint;
    private uint _playerImpactScatterSeed;

    private void CapturePlayerImpactSurface(GridPosition tile)
    {
        var terrain=_world.GetTerrain(tile);var biome=_world.GetBiome(tile);
        _playerImpactScatterSeed=unchecked((uint)tile.X*73856093u^(uint)tile.Y*19349663u^(uint)(_earthWormBurrowSeconds*1000));
        _playerImpactSurface=_playerImpactGas?PlayerImpactSurface.Gas:
            _worldExteriorArrival || terrain is Terrain.MegaWall?PlayerImpactSurface.Metal:
            _playerImpactWater?PlayerImpactSurface.Water:
            _world.IsMoltenTile(tile) || _world.GetSurfaceCover(tile) is SurfaceCover.Lava?PlayerImpactSurface.Lava:
            IsIce3D(tile)?PlayerImpactSurface.Ice:
            terrain is Terrain.Glacier || biome is Biome.Arctic ||
                terrain is Terrain.Mountain && _world.GetTemperatureBand(tile) is TemperatureBand.Freezing?PlayerImpactSurface.Snow:
            _world.GetSurfaceCover(tile) is SurfaceCover.Stone?PlayerImpactSurface.Stone:
            biome is Biome.Desert or Biome.Arid || terrain is Terrain.Beach?PlayerImpactSurface.Sand:
            biome is Biome.Grassland or Biome.Forest or Biome.Jungle or Biome.Swamp or Biome.Bog or
                Biome.Taiga or Biome.Tundra or Biome.Savannah?PlayerImpactSurface.Vegetation:
            terrain is Terrain.Mountain || LifeSystem.IsStoneBiome(_world,tile)?PlayerImpactSurface.Stone:PlayerImpactSurface.Dirt;
        // Save the original material before a meteor-strength impact excavates it.
        _playerImpactTint=_playerImpactSurface switch
        {
            PlayerImpactSurface.Gas=>GiantSurfaceColor(tile),
            PlayerImpactSurface.Vegetation=>Color.Lerp(GetBiomeLandColor(biome),new Color(70,150,65),.45f),
            PlayerImpactSurface.Stone=>StonePaletteColor(tile),
            _=>Color.White,
        };
    }

    private float PlayerImpactScatter(int particle,uint salt)
    {
        var value=unchecked(_playerImpactScatterSeed^(uint)particle*0x9E3779B9u^salt);
        value=unchecked((value^(value>>16))*0x7FEB352Du);
        value=unchecked((value^(value>>15))*0x846CA68Bu);
        return ((value^(value>>16))>>8)*(1f/16777216);
    }

    private (float Spread,float Rise,float Radius,Color Color,bool Spark) PlayerImpactParticle(int particle,float progress)
    {
        var spark=_playerImpactSurface is PlayerImpactSurface.Metal && particle%3==0;
        var spread=progress*(1+particle%3*.3f)*(spark?1.8f:1);
        var rise=WeatherVisuals.SpringRise(progress*.73f)*(1.2f+particle%4*.35f);
        var radius=.06f;
        var color=_playerImpactSurface switch
        {
            PlayerImpactSurface.Water=>particle%3==0?new Color(185,230,255):new Color(55,145,225),
            PlayerImpactSurface.Ice=>particle%3==0?new Color(215,250,255):new Color(100,205,255),
            PlayerImpactSurface.Snow=>particle%3==0?Color.White:new Color(225,237,245),
            PlayerImpactSurface.Metal=>spark?new Color(255,210,95):particle%2==0?new Color(153,162,172):new Color(91,102,115),
            PlayerImpactSurface.Sand=>particle%3==0?new Color(228,204,150):new Color(184,150,97),
            PlayerImpactSurface.Vegetation=>Color.Lerp(_playerImpactTint,new Color(105,180,65),particle%3*.2f),
            PlayerImpactSurface.Stone=>Color.Lerp(_playerImpactTint,new Color(150,153,157),particle%3*.2f),
            PlayerImpactSurface.Gas=>Color.Lerp(_playerImpactTint,new Color(230,237,245),.3f+particle%3*.1f),
            PlayerImpactSurface.Lava=>Color.Lerp(particle%3==0?new Color(255,228,80):new Color(255,100,25),
                new Color(105,37,20),progress*.7f),
            _=>particle%3==0?new Color(145,148,150):new Color(116,79,47),
        };
        var opacity=1-progress*.8f;
        if(_playerImpactSurface is PlayerImpactSurface.Ice)opacity*=.65f;
        if(_playerImpactSurface is PlayerImpactSurface.Gas)
        {radius=.1f+progress*.15f;rise=progress*(1+particle%4*.25f);opacity*=.4f;}
        if(spark)
        {
            spread*=.55f+PlayerImpactScatter(particle,1)*1.4f;
            rise*=.5f+PlayerImpactScatter(particle,2)*1.3f;
            radius=.025f+PlayerImpactScatter(particle,3)*.025f;
            opacity*=Math.Max(0,1-progress*(1.1f+PlayerImpactScatter(particle,4)));
        }
        return(spread,rise,radius,color*opacity,spark);
    }

    private void DrawPlayerFlightImpact(float age)
    {
        if(age<0 || age>.6f || _playerImpactTile is not {} tile)return;
        var bounds=Rectangle.Empty;
        if(!_view3D && !TryEarthWormBurrowBounds(new CritterSnapshot(default,CritterSpecies.EarthWorm,tile,1,1,false,false,false),out bounds))return;
        var (view,projection)=_view3D?Matrices3D():(Matrix.Identity,Matrix.Identity);
        var viewport=Viewport3D();var progress=age/.6f;
        for(var particle=0;particle<24;particle++)
        {
            var appearance=PlayerImpactParticle(particle,progress);
            var angle=appearance.Spark?PlayerImpactScatter(particle,5)*MathHelper.TwoPi:particle*MathHelper.TwoPi/24;
            Vector2 screen;float size;
            if(_view3D)
            {
                var point=_playerImpactPoint+(_playerImpactEast*MathF.Cos(angle)+_playerImpactSouth*MathF.Sin(angle))*appearance.Spread+
                    _playerImpactNormal*appearance.Rise;
                var projected=viewport.Project(point,projection,view,Matrix.Identity);
                var depth=-Vector3.Transform(point,view).Z;
                if(projected.Z<0 || projected.Z>1 || depth<=0)continue;
                screen=new(projected.X,projected.Y);
                size=Math.Clamp(SystemSceneGeometry.ImagePixels(appearance.Radius,depth,projection.M22,viewport.Height),1,12);
            }
            else
            {
                screen=new(bounds.Center.X+MathF.Cos(angle)*appearance.Spread*TileSize,
                    bounds.Center.Y+(MathF.Sin(angle)*appearance.Spread*.35f-appearance.Rise)*TileSize);
                size=Math.Clamp(appearance.Radius*TileSize*2,1,12);
            }
            if(_playerImpactSurface is PlayerImpactSurface.Gas)
            {
                // Layer small translucent pixel puffs instead of solid rock chunks.
                _spriteBatch!.Draw(_pixel!,screen,null,appearance.Color*.45f,0,new Vector2(.5f),new Vector2(size*1.6f,size*.65f),SpriteEffects.None,0);
                _spriteBatch.Draw(_pixel!,screen,null,appearance.Color,0,new Vector2(.5f),new Vector2(size*.85f,size),SpriteEffects.None,0);
            }
            else if(appearance.Spark)
                DrawPlayerImpactSpark(screen,size,appearance.Color,particle%2==0);
            else
                _spriteBatch!.Draw(_pixel!,screen,null,appearance.Color,0,new Vector2(.5f),new Vector2(size),SpriteEffects.None,0);
        }
    }

    private void DrawPlayerImpactSpark(Vector2 screen,float size,Color color,bool star)
    {
        var radius=Math.Clamp(size*1.6f,2,12);
        var strength=color.A/255f;
        // Zero alpha with nonzero RGB adds emitted light under premultiplied
        // AlphaBlend, without changing the enclosing interface batch/state.
        Shape(radius*1.8f,3,new Color(255,140,30,0)*(strength*.045f));
        Shape(radius*1.3f,2,new Color(255,190,65,0)*(strength*.12f));
        Shape(radius,1,color);
        _spriteBatch!.Draw(_pixel!,new Rectangle((int)screen.X,(int)screen.Y,1,1),Color.White*strength);

        void Shape(float reach,float thickness,Color tint)
        {
            var arms=star?4:2;
            for(var arm=0;arm<arms;arm++)
            {
                var rotation=arm*MathHelper.Pi/arms;
                _spriteBatch!.Draw(_pixel!,screen,null,tint,rotation,new Vector2(.5f),new Vector2(reach*2+1,thickness),SpriteEffects.None,0);
            }
        }
    }
}
