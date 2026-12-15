using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool NearbyGasGiantScene=>!_capturingSystemPreview && !_drawingSystemDeparture &&
        MoonParent(_systemActiveSlot) is var parent && parent>=0 && _systemWorlds[parent]?.World.IsGasGiant is true;
    private bool IsNearbySisterMoon(int slot)=>NearbyGasGiantScene && slot!=_systemActiveSlot && MoonParent(slot)==MoonParent(_systemActiveSlot);
    private Matrix _skyTargetView=Matrix.Identity,_skyTargetProjection=Matrix.Identity;
    private Viewport _skyTargetViewport;
    private AlphaTestEffect? _sisterMoonEffect;
    private readonly VertexPositionColorTexture[] _sisterMoonQuad=new VertexPositionColorTexture[6];
    private void DrawNearbySisterMoons(Matrix view,Matrix projection)
    {
        if(!NearbyGasGiantScene)return;
        var camera=Matrix.Invert(view);var eye=camera.Translation;
        _sisterMoonEffect??=new AlphaTestEffect(GraphicsDevice){VertexColorEnabled=true,ReferenceAlpha=8,AlphaFunction=CompareFunction.Greater};
        _sisterMoonEffect.World=Matrix.Identity;_sisterMoonEffect.View=view;_sisterMoonEffect.Projection=projection;
        var oldBlend=GraphicsDevice.BlendState;var oldDepth=GraphicsDevice.DepthStencilState;var oldRaster=GraphicsDevice.RasterizerState;
        GraphicsDevice.BlendState=BlendState.AlphaBlend;GraphicsDevice.DepthStencilState=DepthStencilState.Default;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var slot in Enumerable.Range(SystemOrbitCount,_systemWorlds.Length-SystemOrbitCount).Where(IsNearbySisterMoon)
            .OrderByDescending(slot=>Vector3.DistanceSquared(eye,SystemScenePoint(SystemCanonicalWorld(slot)))))
        {
            if(_systemWorlds[slot]?.Preview is not {} texture)continue;
            var center=SystemScenePoint(SystemCanonicalWorld(slot));
            var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot)*SystemSceneScale;
            var right=camera.Right*radius;var up=camera.Up*radius;
            var toSun=Vector3.Normalize(SystemScenePoint(SystemCanonicalStar(0))-center);
            var phase=Math.Clamp((1+Vector3.Dot(Vector3.Normalize(eye-center),toSun))/2,0,1);
            var tint=new Color(_worldCelestialSkyTint.ToVector3()*(0.16f+0.84f*phase*StellarDaylight3D));
            var a=new VertexPositionColorTexture(center-right+up,tint,new Vector2(0,0));
            var b=new VertexPositionColorTexture(center+right+up,tint,new Vector2(1,0));
            var c=new VertexPositionColorTexture(center+right-up,tint,new Vector2(1,1));
            var d=new VertexPositionColorTexture(center-right-up,tint,new Vector2(0,1));
            _sisterMoonQuad[0]=a;_sisterMoonQuad[1]=b;_sisterMoonQuad[2]=c;_sisterMoonQuad[3]=a;_sisterMoonQuad[4]=c;_sisterMoonQuad[5]=d;
            _sisterMoonEffect.Texture=texture;
            foreach(var pass in _sisterMoonEffect.CurrentTechnique.Passes){pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_sisterMoonQuad,0,2);}
            if(ProjectCelestial(center,view,projection,out var screen,out var depth))
            {
                var size=CelestialImagePixels(radius,depth,projection);
                _skyWorldTargets.Add((slot,new Rectangle((int)(screen.X-size/2),(int)(screen.Y-size/2),Math.Max(1,(int)size),Math.Max(1,(int)size)),depth));
            }
        }
        GraphicsDevice.BlendState=oldBlend;GraphicsDevice.DepthStencilState=oldDepth;GraphicsDevice.RasterizerState=oldRaster;
    }
    private bool NearbyMoonTargetOccluded(int slot,Point pointer)
    {
        if(!NearbyGasGiantScene)return false;
        var parent=MoonParent(_systemActiveSlot);
        if(slot!=parent && !IsNearbySisterMoon(slot))return false;
        var view=_skyTargetView;var projection=_skyTargetProjection;var viewport=_skyTargetViewport;
        var origin=viewport.Unproject(new Vector3(pointer.X,pointer.Y,0),projection,view,Matrix.Identity);
        var end=viewport.Unproject(new Vector3(pointer.X,pointer.Y,0.5f),projection,view,Matrix.Identity);
        var direction=Vector3.Normalize(end-origin);
        float? Hit(int id)=>MoonOrbitGeometry.RaySphereDistance(Numerics(origin),Numerics(direction),Numerics(SystemScenePoint(SystemCanonicalWorld(id))),
            SystemSceneGeometry.WorldRadius*SystemWorldImageScale(id)*SystemSceneScale);
        var hit=Hit(slot);if(hit is null)return true;
        var parentHit=slot==parent?null:Hit(parent);
        return parentHit is {} obstruction && obstruction<hit.Value;
    }
}
