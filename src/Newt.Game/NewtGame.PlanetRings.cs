using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _menuPlanetRings;
    private bool SetupAllowsPlanetRings=>!SetupIsMoon && MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.Planetoid &&
        !(GetSetupPreset(WorldMapShape.Planetoid).Width==WorldPreset.PlanetoidStandard.Width && MoonCount(SetupOrbitSlot)>0);
    private void ToggleMenuPlanetRings()
    {
        if(SetupAllowsPlanetRings)_menuPlanetRings=!_menuPlanetRings;
    }
    private Vector3? _systemTransferCenter;
    private float _systemTransferSavedZoom;
    private void FrameSystemTransfer(int destination)
    {
        var start=SystemCanonicalWorld(_systemActiveSlot);var end=SystemCanonicalWorld(destination);
        _systemTransferCenter=(start+end)/2;
        var body=Math.Max(SystemWorldImageScale(_systemActiveSlot),SystemWorldImageScale(destination))*SystemSceneGeometry.WorldRadius;
        var distance=Math.Max(Vector3.Distance(start,end)*1.6f,body*10);
        _systemTransferSavedZoom=_systemCameraZoom;
        _systemCameraZoom=Math.Clamp(distance/SystemOrbitGeometry.OverviewDistance,0.0125f,3);
    }
    private void FinishSystemTransfer()
    {
        if(_systemTransferCenter is null)return;
        _systemTransferCenter=null;_systemCameraZoom=_systemTransferSavedZoom;
    }
    private static Color PlanetRingColor(int band,ulong seed)
    {
        var colors=new[]{new Color(143,124,102),new Color(206,190,157),new Color(172,158,139),new Color(223,212,185)};
        var color=colors[(band+(int)(seed%4))%4];
        return band==5?color*0.16f:color*0.8f;
    }
    private Vector3 PlanetRingPoint(int slot,float radius,float angle)
    {
        var offset=Vector3.Transform(new Vector3(MathF.Cos(angle),0,MathF.Sin(angle))*radius,Matrix.CreateRotationZ(0.28f));
        return SystemScenePoint(SystemCanonicalWorld(slot)+offset);
    }
    // Draw the distant annulus in two halves around the planet's image.
    private void DrawPlanetRingImage(int slot,Matrix view,Matrix projection,float opacity,bool nearHalf)
    {
        if(_systemWorlds[slot] is not {HasRings:true,ParentSlot:<0} saved)return;
        var center=SystemScenePoint(SystemCanonicalWorld(slot));
        var eye=Matrix.Invert(view).Translation;
        var bodyRadius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot);
        const int segments=192,bands=12;
        for(var band=0;band<bands;band++)
        {
            var inner=bodyRadius*(1.45f+band*0.065f);var outer=inner+bodyRadius*0.065f;
            for(var segment=0;segment<segments;segment++)
            {
                var angle=segment*MathHelper.TwoPi/segments;var next=(segment+1)*MathHelper.TwoPi/segments;
                var point=PlanetRingPoint(slot,(inner+outer)/2,angle);
                if((Vector3.Dot(point-center,eye-center)>0)!=nearHalf)continue;
                if(!ProjectCelestial(point,view,projection,out var a,out _) ||
                   !ProjectCelestial(PlanetRingPoint(slot,(inner+outer)/2,next),view,projection,out var b,out _) ||
                   !ProjectCelestial(PlanetRingPoint(slot,inner,angle),view,projection,out var i,out _) ||
                   !ProjectCelestial(PlanetRingPoint(slot,outer,angle),view,projection,out var o,out _))continue;
                var delta=b-a;var length=delta.Length();if(length<0.001f)continue;
                var thickness=Math.Max(0.65f,Math.Abs((o.X-i.X)*delta.Y-(o.Y-i.Y)*delta.X)/length);
                _spriteBatch!.Draw(_pixel!,a,null,PlanetRingColor(band,saved.Seed)*opacity,
                    MathF.Atan2(delta.Y,delta.X),new Vector2(0,0.5f),new Vector2(length+0.5f,thickness),SpriteEffects.None,0);
            }
        }
    }
    private BasicEffect? _planetRingEffect;
    private readonly Dictionary<ulong,VertexPositionColor[]> _planetRingMeshes=[];
    private void DrawNearbyPlanetRings(Matrix view,Matrix projection,int slot)
    {
        if(slot<0 || _capturingSystemPreview || (_drawingSystemDeparture && slot!=_systemActiveSlot) || _systemWorlds[slot] is not {HasRings:true,ParentSlot:<0} saved)return;
        if(!_planetRingMeshes.TryGetValue(saved.Seed,out var mesh))
        {
            var vertices=new List<VertexPositionColor>();const int segments=256,bands=12;
            VertexPositionColor Vertex(float radius,float angle,int band)=>new(new Vector3(MathF.Cos(angle)*radius,0,MathF.Sin(angle)*radius),PlanetRingColor(band,saved.Seed));
            for(var band=0;band<bands;band++)for(var segment=0;segment<segments;segment++)
            {
                var angle=segment*MathHelper.TwoPi/segments;var next=(segment+1)*MathHelper.TwoPi/segments;
                var inner=1.45f+band*0.065f;var outer=inner+0.065f;
                var a=Vertex(inner,angle,band);var b=Vertex(outer,angle,band);var c=Vertex(outer,next,band);var d=Vertex(inner,next,band);
                vertices.AddRange([a,b,c,a,c,d]);
            }
            if(_planetRingMeshes.Count>=16)_planetRingMeshes.Clear();
            mesh=vertices.ToArray();_planetRingMeshes[saved.Seed]=mesh;
        }
        var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot)*SystemSceneScale;
        _planetRingEffect??=new BasicEffect(GraphicsDevice){VertexColorEnabled=true};
        _planetRingEffect.World=Matrix.CreateRotationZ(0.28f)*SystemStarOrientation()*Matrix.CreateScale(radius)*Matrix.CreateTranslation(SystemScenePoint(SystemCanonicalWorld(slot)));
        _planetRingEffect.View=view;_planetRingEffect.Projection=projection;
        var oldBlend=GraphicsDevice.BlendState;var oldDepth=GraphicsDevice.DepthStencilState;var oldRaster=GraphicsDevice.RasterizerState;
        GraphicsDevice.BlendState=BlendState.AlphaBlend;GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var pass in _planetRingEffect.CurrentTechnique.Passes){pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,mesh,0,mesh.Length/3);}
        GraphicsDevice.BlendState=oldBlend;GraphicsDevice.DepthStencilState=oldDepth;GraphicsDevice.RasterizerState=oldRaster;
    }
}
