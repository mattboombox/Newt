using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void DrawGalaxyDensityGlow(Matrix view,Matrix projection)
    {
        if(_galaxyGlowTexture is null)
        {
            const int size=128;
            var pixels=new Color[size*size];
            for(var y=0;y<size;y++)
            for(var x=0;x<size;x++)
            {
                var distance=new Vector2((x+.5f)/size*2-1,(y+.5f)/size*2-1).LengthSquared();
                var falloff=Math.Clamp(1-distance,0,1);
                pixels[y*size+x]=Color.White*(falloff*falloff*falloff);
            }
            _galaxyGlowTexture=new Texture2D(GraphicsDevice,size,size);
            _galaxyGlowTexture.SetData(pixels);
        }
        for(var i=0;i<_galaxyDensityGlow.Length;i++)
        {
            var strength=_galaxyDensityGlow[i];
            if(strength<=0 || !ProjectCelestial(_galaxySystems![i].Position,view,projection,out var screen,out var depth))continue;
            var diameter=CelestialImagePixels(_galaxyGlowRadius,depth,projection);
            // A subdued blue-violet haze builds naturally where nearby systems overlap.
            _spriteBatch!.Draw(_galaxyGlowTexture,screen,null,new Color(115,125,180)*(.045f*strength),
                0,new Vector2(64),diameter/128,SpriteEffects.None,0);
        }
    }
}
