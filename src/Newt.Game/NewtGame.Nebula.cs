using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly Texture2D?[] _nebulaSprites = new Texture2D?[6];
    private void DrawNebulaSprite(Vector2 center, float radius, float opacity, int variant = -1)
    {
        if(variant<0)variant=_galaxySystems?[_currentGalaxySystem].NebulaColor??0;
        variant%= _nebulaSprites.Length;
        if (_nebulaSprites[variant] is null)
        {
            const int width=512, height=384;
            var colors=new Color[width*height];
            (Color A,Color B)[] palettes =
            [
                (new(74,118,205),new(151,85,197)),
                (new(52,172,164),new(80,112,210)),
                (new(210,105,151),new(137,84,198)),
                (new(188,70,91),new(216,145,85)),
                (new(205,164,98),new(135,98,163)),
                (new(112,166,127),new(129,103,181))
            ];
            var palette=palettes[variant];
            for(var y=0;y<height;y++)
            for(var x=0;x<width;x++)
            {
                var u=(x+.5f-width/2f)/(width/2f);var v=(y+.5f-height/2f)/(height/2f);
                var a=MathF.Exp(-((u+.27f)*(u+.27f)*7+(v-.12f)*(v-.12f)*9));
                var b=MathF.Exp(-((u-.25f)*(u-.25f)*10+(v+.2f)*(v+.2f)*7));
                var c=MathF.Exp(-(u*u*5+v*v*13));
                var edge=Math.Clamp((1-u*u-v*v)*4,0,1);
                var density=Math.Clamp((a*.55f+b*.6f+c*.35f)*edge,0,1);
                var tint=Color.Lerp(palette.A,palette.B,Math.Clamp(.5f+u*.6f+v*.25f,0,1));
                colors[y*width+x]=tint*(density*.85f);
            }
            _nebulaSprites[variant]=new Texture2D(GraphicsDevice,width,height);
            _nebulaSprites[variant]!.SetData(colors);
        }
        var sprite=_nebulaSprites[variant]!;
        _spriteBatch!.Draw(sprite,center,null,Color.White*opacity,0,
            new Vector2(sprite.Width/2f,sprite.Height/2f),radius*2/sprite.Width,SpriteEffects.None,0);
    }
}
