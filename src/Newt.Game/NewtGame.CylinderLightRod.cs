using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly List<VertexPositionColor> _cylinderLightRodVertices=[];
    private (int Width,int Height) _cylinderLightRodSize;
    private float CylinderLightRodBrightness=>_capturingSystemPreview || !_dayNightCycleEnabled?1:SkyVisuals.CylinderRodBrightness(SkyPhase3D());
    private void DrawCylinderLightRod3D()
    {
        if(_world.Body is not WorldBody.ONeillCylinder)return;
        if(_cylinderLightRodSize!=(_world.Width,_world.Height))
        {
            _cylinderLightRodSize=(_world.Width,_world.Height);
            _cylinderLightRodVertices.Clear();
            var radius=RingGeometry.Radius(_world.Width);
            var half=Math.Clamp(radius*0.006f,0.15f,0.7f);
            var near=-_world.Height/2f;var far=_world.Height/2f;
            var a=new Vector3(-half,radius-half,near);var b=new Vector3(half,radius-half,near);
            var c=new Vector3(half,radius+half,near);var d=new Vector3(-half,radius+half,near);
            var e=new Vector3(-half,radius-half,far);var f=new Vector3(half,radius-half,far);
            var g=new Vector3(half,radius+half,far);var h=new Vector3(-half,radius+half,far);
            Face(a,b,c,d);Face(f,e,h,g);Face(e,a,d,h);Face(b,f,g,c);Face(d,c,g,h);Face(e,f,b,a);
        }
        var effect=_terrainEffect3D!;
        var tint=effect.DiffuseColor;
        effect.DiffuseColor=new Vector3(CylinderLightRodBrightness);
        DrawUnbufferedSurface3D(_cylinderLightRodVertices,effect);
        effect.DiffuseColor=tint;
        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)=>_cylinderLightRodVertices.AddRange(
            [new(a,Color.White),new(b,Color.White),new(c,Color.White),new(a,Color.White),new(c,Color.White),new(d,Color.White)]);
    }
}
