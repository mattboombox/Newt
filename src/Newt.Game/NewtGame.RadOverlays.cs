using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private VertexPositionColor[] _radEffectVertices=[];
    private void DrawRadEffectPrimitives(PrimitiveType kind,VertexPositionColor[] vertices,int start,int count)
    {
        if(!RadiationMapView) { GraphicsDevice.DrawUserPrimitives(kind,vertices,start,count);return; }
        var length=kind is PrimitiveType.TriangleList?count*3:kind is PrimitiveType.LineList?count*2:count+1;
        if(_radEffectVertices.Length<length)_radEffectVertices=new VertexPositionColor[length];
        for(var i=0;i<length;i++)
        {
            _radEffectVertices[i]=vertices[start+i];
            _radEffectVertices[i].Color=RadOverlayColor(vertices[start+i].Color);
        }
        GraphicsDevice.DrawUserPrimitives(kind,_radEffectVertices,0,count);
    }
}
