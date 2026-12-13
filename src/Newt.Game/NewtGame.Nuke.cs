using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _nukeMegatons=1;
    private bool _nukeBombMode;
    private void DropNuclearBomb(GridPosition tile)
    {
        if(_paused || _missileCooldownRemaining>0.0001)return;
        _missileCooldownRemaining=GuidedMissileFlight.FireIntervalSeconds;
        var target=ProjectileTarget3D(tile);
        var(_,up,_)=SurfaceFrame3D(tile.X+0.5f,tile.Y+0.5f);
        var map=MapLocation2D(tile);
        var mapTarget=new Vector2(map.X+0.5f,map.Y+0.5f);
        _rifleShots.Add(new(tile,_view3D,target+up*24,target,mapTarget,mapTarget,
            new(24,travelSeconds:2.4f)) { NuclearMegatons=_nukeMegatons,NuclearBomb=true });
    }
    private Color NuclearBombTint(GridPosition tile,float terrainBrightness,Vector3 sunDirection) =>
        WithSpriteBrightness(Color.White,MapViewActive?1f:UsePlanetoidDaylight3D
            ?PlanetoidTileBrightness3D(tile,sunDirection):terrainBrightness);
    private void DrawNuclearBomb3D(RifleShot shot,Matrix view,Matrix projection,Matrix camera,float terrainBrightness,Vector3 sunDirection)
    {
        if(!_itemSprites.TryGetValue("bomb",out var sprite))return;
        _itemEffect??=new BasicEffect(GraphicsDevice) {TextureEnabled=true,VertexColorEnabled=true};
        _itemEffect.World=Matrix.Identity;_itemEffect.View=view;_itemEffect.Projection=projection;_itemEffect.Texture=RadOverlaySprite(sprite);
        GraphicsDevice.SamplerStates[0]=SamplerState.PointClamp;
        var center=MeteorPosition3D(shot,shot.Timing.Progress);
        var right=camera.Right*0.5f;var up=camera.Up*0.5f;
        var tint=RadiationMapView?RadSpriteTint*0.65f:NuclearBombTint(shot.ImpactTile,terrainBrightness,sunDirection);
        VertexPositionColorTexture Vertex(Vector3 p,float u,float v)=>new(p,tint,new(u,v));
        var a=Vertex(center-right+up,0,0);var b=Vertex(center+right+up,1,0);
        var c=Vertex(center+right-up,1,1);var d=Vertex(center-right-up,0,1);
        foreach(var pass in _itemEffect.CurrentTechnique.Passes)
        {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,new[]{a,b,c,a,c,d},0,2);}
    }
    private void DrawNuclearBomb2D(RifleShot shot)
    {
        if(!_itemSprites.TryGetValue("bomb",out var sprite))return;
        var p=shot.Timing.Progress;
        var center=new Vector2(MapOffsetX+(shot.MapTarget.X-_cameraX)*TileSize,
            MapOffsetY+(shot.MapTarget.Y-_cameraY-24*(1-p*p))*TileSize);
        _spriteBatch!.Draw(RadOverlaySprite(sprite),center,null,RadSpriteTint,0,new Vector2(sprite.Width,sprite.Height)*0.5f,
            new Vector2(TileSize/(float)sprite.Width,TileSize/(float)sprite.Height),SpriteEffects.None,0);
    }
    private sealed class NuclearBloom(SimulationWorld world,GridPosition tile,int megatons)
    {
        public SimulationWorld World { get; }=world;
        public GridPosition Tile { get; }=tile;
        public float Scale { get; }=MathF.Cbrt(megatons);
        public float Age;
    }
    private readonly List<NuclearBloom> _nuclearBlooms=[];
    private void AdvanceNuclearBlooms(float seconds)
    {
        foreach(var bloom in _nuclearBlooms)bloom.Age+=seconds;
        _nuclearBlooms.RemoveAll(b=>b.Age>12 || b.World!=_world);
    }
    private static bool NuclearPuff(NuclearBloom bloom,int index,out Vector3 offset,out float size,out Color color)
    {
        var age=bloom.Age-index*0.018f;
        var growth=Math.Clamp(age/2,0,1);
        var angle=index*2.39996f;
        var cap=index>=20;
        var spread=(cap?1.4f+(index%7)*0.24f:0.3f)*growth*bloom.Scale;
        var height=(cap?4.5f:index*0.21f)*growth*bloom.Scale+Math.Max(0,age)*0.35f;
        offset=new(MathF.Cos(angle)*spread,height,MathF.Sin(angle)*spread);
        size=(cap?1.2f:0.65f)*bloom.Scale*(0.4f+growth)+Math.Max(0,age)*0.09f;
        var gray=new Color(58+index%4*6,62+index%4*6,66+index%4*6);
        color=age<0.35f?Color.White:age<1.2f?Color.Lerp(Color.White,new Color(255,65,15),(age-0.35f)/0.85f):
            age<3?Color.Lerp(new Color(255,110,25),gray,(age-1.2f)/1.8f):gray;
        color*=Math.Clamp((12-age)/4,0,0.7f);
        return age>=0 && age<12;
    }
    private void DrawNuclearBlooms3D(Matrix camera)
    {
        foreach(var bloom in _nuclearBlooms)
        {
            if(bloom.World!=_world)continue;
            var origin=ProjectileTarget3D(bloom.Tile);
            var(east,up,south)=SurfaceFrame3D(bloom.Tile.X+0.5f,bloom.Tile.Y+0.5f);
            for(var i=0;i<48;i++)
            {
                if(!NuclearPuff(bloom,i,out var offset,out var size,out var color))continue;
                var center=origin+east*offset.X+up*offset.Y+south*offset.Z;
                var right=camera.Right*size;var vertical=camera.Up*size;
                _rifleGlowVertices[0]=new(center-right-vertical,color);
                _rifleGlowVertices[1]=new(center+right-vertical,color);
                _rifleGlowVertices[2]=new(center+right+vertical,color);
                _rifleGlowVertices[3]=new(center-right-vertical,color);
                _rifleGlowVertices[4]=new(center+right+vertical,color);
                _rifleGlowVertices[5]=new(center-right+vertical,color);
                foreach(var pass in _projectileEffect3D!.CurrentTechnique.Passes)
                {pass.Apply();DrawRadEffectPrimitives(PrimitiveType.TriangleList,_rifleGlowVertices,0,2);}
            }
        }
    }
    private void DrawNuclearBlooms2D()
    {
        foreach(var bloom in _nuclearBlooms)
        {
            if(bloom.World!=_world)continue;
            var map=MapLocation2D(bloom.Tile);
            for(var i=0;i<48;i++)
            {
                if(!NuclearPuff(bloom,i,out var offset,out var size,out var color))continue;
                var center=new Vector2(MapOffsetX+(map.X+0.5f+offset.X-_cameraX)*TileSize,
                    MapOffsetY+(map.Y+0.5f+offset.Z*0.4f-offset.Y-_cameraY)*TileSize);
                _spriteBatch!.Draw(_pixel,center,null,RadOverlayColor(color),i*2.4f,new Vector2(0.5f),new Vector2(size*TileSize*2),SpriteEffects.None,0);
            }
        }
    }
}

