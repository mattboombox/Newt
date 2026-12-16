using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const int MaximumMoons=3;
    private int MoonCapacity(int parent)=>parent>=0 && parent<_systemWorlds.Length && _systemWorlds[parent] is {} saved && saved.ParentSlot<0
        ?saved.HasRings && saved.Preset.Width==WorldPreset.PlanetoidStandard.Width?0:MoonOrbitGeometry.Capacity(saved.Shape,saved.Preset):0;
    private int MoonCount(int parent)=>_systemWorlds.Count(world=>world?.ParentSlot==parent);
    private int _creatingMoonParent=-1;
    private int _startingMoonCount;
    private int GenerationWorldCount=>StartingWorldCount+_startingMoonCount;
    private int MoonParent(int slot)=>slot>=0 && slot<_systemWorlds.Length && _systemWorlds[slot] is {} saved
        ?saved.ParentSlot:slot==_systemCreatingSlot?_creatingMoonParent:-1;
    private int RootOrbit(int slot)=>MoonParent(slot) is var parent && parent>=0?parent:slot;
    private bool SetupIsMoon=>MoonParent(SetupOrbitSlot)>=0;
    private int ReserveMoonSlot()
    {
        for(var slot=SystemOrbitCount;slot<_systemWorlds.Length;slot++)if(_systemWorlds[slot] is null)return slot;
        var next=_systemWorlds.Length;Array.Resize(ref _systemWorlds,next+1);return next;
    }
    private void AddSystemMoon(int parent)
    {
        if(MoonCount(parent)>=MoonCapacity(parent))return;
        _creatingMoonParent=parent;
        CreateSystemWorld(ReserveMoonSlot());
        _menuMapShapeIndex=Array.IndexOf(MenuMapShapes,WorldMapShape.Planetoid);
        _menuMapType=WorldMapType.Continents;
        _menuRingSizeIndex=Array.IndexOf(PlanetoidMenuSizes,WorldPreset.PlanetoidSmall);
        LockMoonSetup();
    }
    private void LockMoonSetup()
    {
        if(SetupIsMoon)_menuPlanetRings=false;
        if(!SetupIsMoon)
        {
            var count=MoonCount(SetupOrbitSlot);
            if(count>0)
            {
                if (MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.ShellWorld)
                    _menuRingSizeIndex = Math.Clamp(Math.Max(_menuRingSizeIndex, count > 1 ? 1 : 0), 0, 1);
                else
                {
                    _menuMapShapeIndex=Array.IndexOf(MenuMapShapes,WorldMapShape.Planetoid);
                    _menuRingSizeIndex=Math.Max(_menuRingSizeIndex,count+1);
                    if(count==1 && _menuRingSizeIndex==2)_menuPlanetRings=false;
                }
            }
            return;
        }
        _menuRingSizeIndex=Math.Clamp(_menuRingSizeIndex,0,2);
        _menuMapShapeIndex=Array.IndexOf(MenuMapShapes,WorldMapShape.Planetoid);
        if(WorldGenerator.IsGiantType(_menuMapType))_menuMapType=WorldMapType.Continents;
    }
    private WorldMapType[] SetupMapTypes(WorldMapShape shape)=>SetupIsMoon
        ?GetMenuMapTypes(WorldMapShape.Planetoid).Where(type=>!WorldGenerator.IsGiantType(type)).ToArray():GetMenuMapTypes(shape);
    private void UpdateMoonShielding(int slot)
    {
        if(_systemWorlds[slot] is not {} saved)return;
        var parent=MoonParent(slot);
        saved.World.SetExternalMagneticShielding(parent>=0 && _systemWorlds[parent] is {} giant?giant.World.Shielding:MagneticShielding.None);
    }
    private float MoonOrbitRadius(int slot)
    {
        var parent=MoonParent(slot);
        return MoonOrbitGeometry.Radius(SystemSceneGeometry.WorldRadius*SystemWorldImageScale(parent),SystemSceneGeometry.WorldRadius,_systemWorlds[slot]?.MoonOrder??0);
    }
    private Vector3 MoonOrbitPoint(int slot,float angle)
    {
        var radius=MoonOrbitRadius(slot);
        return Framework(MoonOrbitGeometry.Position(Numerics(SystemCanonicalWorld(MoonParent(slot))),radius,angle));
    }
    private Rectangle SystemAddMoonBounds=>new(SystemSelectionBounds.X+12,SystemSelectionBounds.Bottom-76,128,28);
    private void DrawSystemMoonOrbits()
    {
        for(var slot=SystemOrbitCount;slot<_systemWorlds.Length;slot++)
        {
            if(_systemWorlds[slot] is null || !SystemOrbitAvailable(slot))continue;
            var (view,projection)=SharedSystemMatrices();
            bool Project(float angle,out Vector2 point)=>ProjectCelestial(SystemScenePoint(MoonOrbitPoint(slot,angle)),view,projection,out point,out _);
            var lastVisible=Project(0,out var last);
            for(var segment=1;segment<=64;segment++)
            {
                var visible=Project(segment*MathHelper.TwoPi/64,out var next);
                if(visible && lastVisible)DrawSystemLine(last,next,SystemOrbitColor(slot,UiMuted)*SystemOrbitLineOpacity);
                last=next;lastVisible=visible;
            }
            var bounds=SystemWorldBounds(slot);
            var color=UiMuted*SystemOrbitLineOpacity;
            DrawSystemLine(new(bounds.Left,bounds.Top),new(bounds.Right,bounds.Top),color);
            DrawSystemLine(new(bounds.Right,bounds.Top),new(bounds.Right,bounds.Bottom),color);
            DrawSystemLine(new(bounds.Right,bounds.Bottom),new(bounds.Left,bounds.Bottom),color);
            DrawSystemLine(new(bounds.Left,bounds.Bottom),new(bounds.Left,bounds.Top),color);
            var parentBounds=SystemWorldBounds(MoonParent(slot));
            var labelSize=_hudFont!.MeasureString(SystemOrbitLabel(slot));
            var labelX=bounds.Center.X<parentBounds.Center.X?bounds.Left-labelSize.X-12:bounds.Right+12;
            var labelY=bounds.Top-24-(_systemWorlds[slot]!.MoonOrder*20);
            var parentLabel=_hudFont.MeasureString(SystemOrbitLabel(MoonParent(slot)));
            var parentText=new Rectangle(parentBounds.Right+7,parentBounds.Y,(int)parentLabel.X,(int)parentLabel.Y);
            if(new Rectangle((int)labelX,labelY,(int)labelSize.X,(int)labelSize.Y).Intersects(parentText))
                labelY=parentBounds.Top-28-_systemWorlds[slot]!.MoonOrder*20;
            _spriteBatch!.DrawString(_hudFont,SystemOrbitLabel(slot),new Vector2(labelX,labelY),color);
        }
    }

    private void DrawMoonOrbitalPaths3D(Matrix viewProjection)
    {
        var viewport=GraphicsDevice.Viewport;
        for(var slot=SystemOrbitCount;slot<_systemWorlds.Length;slot++)
        {
            if(_systemWorlds[slot] is null || !SystemOrbitAvailable(slot))continue;
            Vector4 Clip(float angle)=>Vector4.Transform(new Vector4(SystemScenePoint(MoonOrbitPoint(slot,angle)),1),viewProjection);
            var previous=Clip(0);
            for(var segment=1;segment<=128;segment++)
            {
                var next=Clip(segment*MathHelper.TwoPi/128);
                if(OrbitalViewGeometry.ClipSegment(new(previous.X,previous.Y,previous.Z,previous.W),new(next.X,next.Y,next.Z,next.W),out var first,out var last))
                    DrawSystemLine(new((first.X+1)*viewport.Width/2,(1-first.Y)*viewport.Height/2),new((last.X+1)*viewport.Width/2,(1-last.Y)*viewport.Height/2),SystemOrbitColor(slot,UiMuted)*0.65f);
                previous=next;
            }
        }
    }

    private Matrix MoonSceneProjection(Matrix view,Matrix projection)
    {
        var parent=MoonParent(_systemActiveSlot);
        if(parent<0 || _capturingSystemPreview || _drawingSystemDeparture)return projection;
        var center=SystemScenePoint(SystemCanonicalWorld(parent));
        var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(parent)*SystemSceneScale;
        var extent=_systemWorlds[parent]?.HasRings is true?MoonOrbitGeometry.RingOuterRadius(radius):radius;
        var required=Vector3.Distance(Matrix.Invert(view).Translation,center)+extent+32;
        var eye=Matrix.Invert(view).Translation;
        foreach(var sibling in Enumerable.Range(SystemOrbitCount,_systemWorlds.Length-SystemOrbitCount))
            if(MoonParent(sibling)==parent && sibling!=_systemActiveSlot)
                required=Math.Max(required,Vector3.Distance(eye,SystemScenePoint(SystemCanonicalWorld(sibling)))+SystemSceneGeometry.WorldRadius*SystemWorldImageScale(sibling)*SystemSceneScale+32);
        var near=projection.M43/projection.M33;
        var far=projection.M43/(projection.M33+1);
        if(required<=far)return projection;
        projection.M33=required/(near-required);projection.M43=near*required/(near-required);
        return projection;
    }

    private BasicEffect? _nearbyGiantEffect;
    private SimulationWorld? _nearbyGiantWorld;
    private StonePalette _nearbyGiantPalette;
    private TemperatureBand _nearbyGiantTemperature;
    private VertexPositionColor[] _nearbyGiantBase=[],_nearbyGiantShaded=[];
    private Vector3 _nearbyGiantLightDirection;
    private Color _nearbyGiantLightTint;
    private float _nearbyGiantLightStrength=-1;
    private void DrawMoonParent3D(Matrix view,Matrix projection)
    {
        var parent=MoonParent(_systemActiveSlot);
        if(parent<0 || _systemWorlds[parent] is not {} saved || !saved.World.IsGasGiant)return;
        if(_capturingSystemPreview || _drawingSystemDeparture)return;
        var giant=saved.World;
        if(_nearbyGiantWorld!=giant || _nearbyGiantPalette!=giant.AtmosphereColor || _nearbyGiantTemperature!=giant.EffectiveTemperature)
        {
            var vertices=new List<VertexPositionColor>();const int latitudeCount=128,longitudeCount=256;
            VertexPositionColor Vertex(int latitude,int longitude)
            {
                var lat=-MathHelper.PiOver2+MathHelper.Pi*latitude/latitudeCount;
                var lon=MathHelper.TwoPi*longitude/longitudeCount;
                var direction=new Vector3(MathF.Cos(lat)*MathF.Cos(lon),MathF.Sin(lat),MathF.Cos(lat)*MathF.Sin(lon));
                var atlas=PlanetoidLayout.AtlasPosition(Numerics(direction),PlanetoidLayout.FaceSize(giant.Width));
                var tile=new GridPosition(Math.Clamp((int)atlas.X,0,giant.Width-1),Math.Clamp((int)atlas.Y,0,giant.Height-1));
                return new(direction,GiantCloudBandColor(tile,Numerics(direction),giant));
            }
            for(var lat=0;lat<latitudeCount;lat++)for(var lon=0;lon<longitudeCount;lon++)
            {
                var a=Vertex(lat,lon);var b=Vertex(lat+1,lon);var c=Vertex(lat+1,lon+1);var d=Vertex(lat,lon+1);
                vertices.AddRange([a,b,c,a,c,d]);
            }
            _nearbyGiantBase=vertices.ToArray();_nearbyGiantShaded=new VertexPositionColor[_nearbyGiantBase.Length];
            _nearbyGiantLightStrength=-1;
            _nearbyGiantWorld=giant;_nearbyGiantPalette=giant.AtmosphereColor;_nearbyGiantTemperature=giant.EffectiveTemperature;
        }
        var center=SystemScenePoint(SystemCanonicalWorld(parent));
        var radius=SystemSceneGeometry.WorldRadius*SystemWorldImageScale(parent)*SystemSceneScale;
        var rotation=Matrix.CreateRotationY((float)(SystemSceneSeconds*0.04))*SystemStarOrientation();
        var sunlight=Vector3.TransformNormal(Vector3.Normalize(SystemScenePoint(SystemCanonicalStar(0))-center),Matrix.Transpose(rotation));
        if(Vector3.DistanceSquared(sunlight,_nearbyGiantLightDirection)>0.000025f || _nearbyGiantLightTint!=_worldCelestialSkyTint || Math.Abs(_nearbyGiantLightStrength-StellarDaylight3D)>0.005f)
        {
        _nearbyGiantLightDirection=sunlight;_nearbyGiantLightTint=_worldCelestialSkyTint;_nearbyGiantLightStrength=StellarDaylight3D;
        for(var i=0;i<_nearbyGiantBase.Length;i++)
        {
            var vertex=_nearbyGiantBase[i];
            var light=0.16f+0.84f*Math.Max(0,Vector3.Dot(vertex.Position,sunlight))*StellarDaylight3D;
            vertex.Color=new Color(vertex.Color.ToVector3()*_worldCelestialSkyTint.ToVector3()*light);
            _nearbyGiantShaded[i]=vertex;
        }
        }
        _nearbyGiantEffect??=new BasicEffect(GraphicsDevice){VertexColorEnabled=true};
        _nearbyGiantEffect.World=rotation*Matrix.CreateScale(radius)*Matrix.CreateTranslation(center);
        _nearbyGiantEffect.View=view;_nearbyGiantEffect.Projection=projection;
        GraphicsDevice.BlendState=BlendState.Opaque;GraphicsDevice.DepthStencilState=DepthStencilState.Default;
        GraphicsDevice.RasterizerState=RasterizerState.CullNone;
        foreach(var pass in _nearbyGiantEffect.CurrentTechnique.Passes)
        {pass.Apply();GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList,_nearbyGiantShaded,0,_nearbyGiantShaded.Length/3);}
        if(ProjectCelestial(center,view,projection,out var screen,out var depth))
        {
            var size=CelestialImagePixels(radius,depth,projection);
            _skyWorldTargets.Add((parent,new Rectangle((int)(screen.X-size/2),(int)(screen.Y-size/2),Math.Max(1,(int)size),Math.Max(1,(int)size)),depth));
        }
    }
}
