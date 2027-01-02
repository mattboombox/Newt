using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _menuPlanetRings;
    private bool _menuArtificialStar;
    private bool _generationArtificialStar;
    private bool _menuGasPlatforms,_generationGasPlatforms;
    private WorldMapType _menuPlatformMapType=WorldMapType.Continents,_generationPlatformMapType=WorldMapType.Continents;
    private FloatingPlatformSettings[]? _menuPlatformSettings,_generationPlatformSettings;
    private bool SetupGasPlatforms=>SetupIsGasGiant && _menuGasPlatforms && !SetupIsMoon;
    private int _menuArtificialStarHeat=1,_generationArtificialStarHeat=1;
    private bool SetupAllowsArtificialStar=>!SetupIsMoon && MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.Planetoid or WorldMapShape.Board;
    private bool SetupArtificialStar=>SetupAllowsArtificialStar && _menuArtificialStar;
    private bool SetupAllowsPlanetRings=>!SetupIsMoon && MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.Planetoid &&
        !(GetSetupPreset(WorldMapShape.Planetoid).Width==WorldPreset.PlanetoidStandard.Width && MoonCount(SetupOrbitSlot)>0);
    private void ToggleMenuPlanetRings(int direction=1)
    {
        var choices=new List<int>{0};
        if(SetupAllowsPlanetRings)choices.Add(1);
        if(SetupAllowsArtificialStar)choices.AddRange([2,3,4,5]);
        if(SetupIsGasGiant && !SetupIsMoon)choices.Add(6);
        var current=SetupGasPlatforms?6:SetupArtificialStar?1+_menuArtificialStarHeat:_menuPlanetRings && SetupAllowsPlanetRings?1:0;
        var next=choices[(choices.IndexOf(current)+direction+choices.Count)%choices.Count];
        var wasPlatforms=SetupGasPlatforms;
        _menuPlanetRings=next==1;_menuArtificialStar=next is >=2 and <=5;_menuGasPlatforms=next==6;
        if(!SetupGasPlatforms)_platformEditorOpen=false;
        if(SetupGasPlatforms && !wasPlatforms)
        {
            _platformEditorOpen=true;
            _menuAtmosphere=AtmosphereKind.Normal;_menuMoisture=WorldMoisture.Normal;_menuLifeLevel=LifeLevel.Complex;
            _menuPlatformSettings=Enumerable.Repeat(new FloatingPlatformSettings(_menuPlatformMapType,_menuMoisture),FloatingPlatformLayout.CountForSeed(_seed)).ToArray();
        }
        if(_menuArtificialStar)_menuArtificialStarHeat=next-1;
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
        _systemCameraZoom=Math.Clamp(distance/SystemOverviewDistance,0.0125f,3);
    }
    private void FinishSystemTransfer()
    {
        if(_systemTransferCenter is null)return;
        _systemTransferCenter=null;_systemCameraZoom=_systemTransferSavedZoom;
    }
    private static readonly Color[][] PlanetRingPalettes=
    [
        [new(143,124,102),new(206,190,157),new(172,158,139),new(223,212,185)], // Sand and ivory
        [new(117,74,58),new(192,130,91),new(153,99,72),new(222,174,125)],  // Copper dust
        [new(128,88,97),new(207,157,164),new(166,118,128),new(230,194,190)], // Rose quartz
        [new(100,91,126),new(176,161,200),new(139,126,164),new(211,201,223)], // Lavender ice
        [new(77,103,127),new(150,185,206),new(111,146,171),new(202,222,231)], // Blue-gray ice
        [new(88,112,101),new(163,187,157),new(125,151,130),new(210,220,186)], // Sage and pale ice
        [new(135,106,57),new(210,179,103),new(173,140,75),new(235,217,164)], // Ochre and gold
        [new(66,69,78),new(149,155,167),new(105,111,124),new(204,207,211)], // Charcoal and silver
    ];
    private static Color PlanetRingColor(int band,ulong seed)
    {
        var colors=PlanetRingPalettes[(int)(seed%(ulong)PlanetRingPalettes.Length)];
        var offset=(int)((seed/(ulong)PlanetRingPalettes.Length)%4);
        var color=colors[(band+offset)%colors.Length];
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
    private RenderTarget2D? _activeRingOverlay3D;
    private BasicEffect? _ringOccluderEffect3D;
    private AlphaTestEffect? _ringMoonOccluderEffect3D;
    private readonly VertexPositionColorTexture[] _ringMoonOccluderQuad=new VertexPositionColorTexture[6];
    private BlendState? _ringDepthOnlyBlend3D;
    private VertexPositionColor[]? _ringGiantOccluder3D;
    private bool _activeRingOverlayReady3D;
    private void PrepareActiveRingOverlay3D(Matrix view,Matrix projection)
    {
        _activeRingOverlayReady3D=false;
        if(_capturingSystemPreview || _systemActiveSlot<0 || _systemWorlds[_systemActiveSlot] is not {HasRings:true,ParentSlot:<0})return;
        var viewport=GraphicsDevice.Viewport;var targets=GraphicsDevice.GetRenderTargets();
        if(_activeRingOverlay3D is null || _activeRingOverlay3D.Width!=viewport.Width || _activeRingOverlay3D.Height!=viewport.Height)
        {
            _activeRingOverlay3D?.Dispose();
            _activeRingOverlay3D=new RenderTarget2D(GraphicsDevice,viewport.Width,viewport.Height,false,SurfaceFormat.Color,DepthFormat.Depth24Stencil8);
        }
        _ringOccluderEffect3D??=new BasicEffect(GraphicsDevice){VertexColorEnabled=true};
        _ringOccluderEffect3D.View=view;_ringOccluderEffect3D.Projection=projection;_ringOccluderEffect3D.World=Matrix.Identity;
        _ringDepthOnlyBlend3D??=new BlendState{ColorWriteChannels=ColorWriteChannels.None};
        var blend=GraphicsDevice.BlendState;var depth=GraphicsDevice.DepthStencilState;var raster=GraphicsDevice.RasterizerState;
        try
        {
            GraphicsDevice.SetRenderTarget(_activeRingOverlay3D);
            GraphicsDevice.Clear(ClearOptions.Target|ClearOptions.DepthBuffer,Color.Transparent,1,0);
            GraphicsDevice.BlendState=_ringDepthOnlyBlend3D;GraphicsDevice.DepthStencilState=DepthStencilState.Default;GraphicsDevice.RasterizerState=RasterizerState.CullNone;
            // Build a cloud-free depth mask from the existing terrain buffers. Clouds
            // can then cover the sky without hiding rings or exposing the far side through land.
            if(!_world.IsGasGiant)
            {
                DrawTerrainChunks3D(static chunk=>chunk.Terrain,_ringOccluderEffect3D);
                DrawUnbufferedSurface3D(_terrainVertices3D,_ringOccluderEffect3D);
                DrawTerrainChunks3D(static chunk=>chunk.Water,_ringOccluderEffect3D);
                DrawTerrainChunks3D(static chunk=>chunk.Ice,_ringOccluderEffect3D);
            }
            else
            {
                if(_ringGiantOccluder3D is null)
                {
                    var vertices=new List<VertexPositionColor>();const int rows=32,columns=64;
                    VertexPositionColor Vertex(int y,int x)
                    {
                        var latitude=-MathHelper.PiOver2+y*MathHelper.Pi/rows;var longitude=x*MathHelper.TwoPi/columns;
                        return new(new Vector3(MathF.Cos(latitude)*MathF.Cos(longitude),MathF.Sin(latitude),MathF.Cos(latitude)*MathF.Sin(longitude)),Color.White);
                    }
                    for(var y=0;y<rows;y++)for(var x=0;x<columns;x++)
                    {var a=Vertex(y,x);var b=Vertex(y+1,x);var c=Vertex(y+1,x+1);var d=Vertex(y,x+1);vertices.AddRange([a,b,c,a,c,d]);}
                    _ringGiantOccluder3D=vertices.ToArray();
                }
                _ringOccluderEffect3D.World=Matrix.CreateScale(PlanetoidGeometry.Radius(_world.Width)+SimulationWorld.GasGiantNavigationHeight-0.25f);
                foreach(var pass in _ringOccluderEffect3D.CurrentTechnique.Passes)
                {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_ringGiantOccluder3D,0,_ringGiantOccluder3D.Length/3);}
                _ringOccluderEffect3D.World=Matrix.Identity;
            }
            _ringMoonOccluderEffect3D??=new AlphaTestEffect(GraphicsDevice){VertexColorEnabled=true,ReferenceAlpha=8,AlphaFunction=CompareFunction.Greater};
            _ringMoonOccluderEffect3D.World=Matrix.Identity;_ringMoonOccluderEffect3D.View=view;_ringMoonOccluderEffect3D.Projection=projection;
            var camera=Matrix.Invert(view);
            for(var slot=SystemOrbitCount;slot<_systemWorlds.Length;slot++)
            {
                if(MoonParent(slot)!=_systemActiveSlot || _systemWorlds[slot]?.Preview is not {} texture)continue;
                var center=SystemScenePoint(SystemCanonicalWorld(slot));var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(slot)*SystemSceneScale;
                var right=camera.Right*radius;var up=camera.Up*radius;
                var a=new VertexPositionColorTexture(center-right+up,Color.White,new Vector2(0,0));
                var b=new VertexPositionColorTexture(center+right+up,Color.White,new Vector2(1,0));
                var c=new VertexPositionColorTexture(center+right-up,Color.White,new Vector2(1,1));
                var d=new VertexPositionColorTexture(center-right-up,Color.White,new Vector2(0,1));
                _ringMoonOccluderQuad[0]=a;_ringMoonOccluderQuad[1]=b;_ringMoonOccluderQuad[2]=c;
                _ringMoonOccluderQuad[3]=a;_ringMoonOccluderQuad[4]=c;_ringMoonOccluderQuad[5]=d;
                _ringMoonOccluderEffect3D.Texture=texture;
                foreach(var pass in _ringMoonOccluderEffect3D.CurrentTechnique.Passes)
                {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_ringMoonOccluderQuad,0,2);}
            }
            GraphicsDevice.BlendState=BlendState.AlphaBlend;
            DrawNearbyPlanetRings(view,projection,_systemActiveSlot);
            _activeRingOverlayReady3D=true;
        }
        finally
        {
            GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;
            GraphicsDevice.BlendState=blend;GraphicsDevice.DepthStencilState=depth;GraphicsDevice.RasterizerState=raster;
        }
    }
    private void DrawActiveRingOverlay3D()
    {
        if(!_activeRingOverlayReady3D || _activeRingOverlay3D is null)return;
        _spriteBatch!.Begin(blendState:BlendState.AlphaBlend,samplerState:SamplerState.LinearClamp,depthStencilState:DepthStencilState.None);
        _spriteBatch.Draw(_activeRingOverlay3D,Vector2.Zero,Color.White);_spriteBatch.End();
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
