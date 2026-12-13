using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly List<VertexPositionColor> _cylinderCrossVertices=[];
    private (int Width,int Height) _cylinderCrossSize;
    private void DrawCylinderOpeningCrosses3D()
    {
        if(_world.Body is not WorldBody.ONeillCylinder)return;
        if(_cylinderCrossSize!=(_world.Width,_world.Height))
        {
            _cylinderCrossSize=(_world.Width,_world.Height);
            _cylinderCrossVertices.Clear();
            var radius=RingGeometry.Radius(_world.Width);
            var half=CylinderShieldLayout.BeamHalfWidth(_world.Width);
            foreach(var z in new[]{-_world.Height/2f,_world.Height/2f})
            {
                Box(new(-radius,radius-half,z-half),new(radius,radius+half,z+half));
                Box(new(-half,0,z-half),new(half,radius*2,z+half));
            }
        }
        DrawUnbufferedSurface3D(_cylinderCrossVertices,_terrainEffect3D!);
        void Box(Vector3 min,Vector3 max)
        {
            var a=new Vector3(min.X,min.Y,min.Z);var b=new Vector3(max.X,min.Y,min.Z);
            var c=new Vector3(max.X,max.Y,min.Z);var d=new Vector3(min.X,max.Y,min.Z);
            var e=new Vector3(min.X,min.Y,max.Z);var f=new Vector3(max.X,min.Y,max.Z);
            var g=new Vector3(max.X,max.Y,max.Z);var h=new Vector3(min.X,max.Y,max.Z);
            Face(a,b,c,d,1);Face(f,e,h,g,1);Face(e,a,d,h,0.8f);
            Face(b,f,g,c,0.8f);Face(d,c,g,h,0.95f);Face(e,f,b,a,0.65f);
        }
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float brightness)
        {
            var color=WithSpriteBrightness(MegaWallColor,brightness);
            _cylinderCrossVertices.AddRange([new(a,color),new(b,color),new(c,color),new(a,color),new(c,color),new(d,color)]);
        }
    }
}
