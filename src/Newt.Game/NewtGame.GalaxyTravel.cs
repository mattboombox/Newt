using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _galaxyHomeSystem, _galaxyStarterSystem;
    private bool _galaxyRegenerating;
    private bool SystemHasStarter => _galaxySystems is null || _currentGalaxySystem == _galaxyStarterSystem ||
        _galaxySystems[_currentGalaxySystem].HasStarter;
    private void ApplyStarterSetupDefaults(bool randomizeEnvironment = false)
    {
        if(!SystemHasStarter || SetupOrbitSlot!=SystemStarterSlot)return;
        var shape=MenuMapShapes[_menuMapShapeIndex];
        var types=SetupMapTypes(shape).Where(type=>type is not
            (WorldMapType.Earth or WorldMapType.Mars or WorldMapType.Moon or WorldMapType.Marble or
             WorldMapType.GasGiant or WorldMapType.IceGiant or WorldMapType.AllOcean or WorldMapType.DryWorld)).ToArray();
        if(!SetupGasPlatforms && !types.Contains(_menuMapType))_menuMapType=RandomWorldType(Random.Shared,types);
        if(!StartingWorldEnvironment.Megastructures.Contains(shape))
            _menuTemperature=SystemOrbitTemperature(SetupOrbitSlot);
        else if(randomizeEnvironment || !StartingWorldEnvironment.IsEngineeredStarterTemperature(_menuTemperature))
            _menuTemperature=StartingWorldEnvironment.StarterTemperature(Random.Shared,shape,SystemOrbitTemperature(SetupOrbitSlot));
        _menuAtmosphere=AtmosphereKind.Normal;
        if(SetupGasPlatforms)
        {
            _menuArtificialStar=false;_menuPlanetRings=false;
            EnsurePlatformEditorSettings();
            _menuPlatformSettings=_menuPlatformSettings!.Select(choice=>StartingWorldEnvironment.ConstrainStarterPlatform(Random.Shared,choice)).ToArray();
        }
        else if(shape is WorldMapShape.Planetoid && SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType))
        {
            _menuArtificialStar=true;_menuPlanetRings=false;
        }
        var exposure=SystemStellarSpectrum(SetupOrbitSlot);
        var parent=MoonParent(SetupOrbitSlot);
        var external=parent>=0?_systemWorlds[parent]!.World.Shielding:MagneticShielding.None;
        if(randomizeEnvironment || !StartingWorldEnvironment.IsSafeStarterShielding(_menuShielding,exposure,shape,external))
            _menuShielding=StartingWorldEnvironment.RegeneratedShielding(Random.Shared,exposure,shape,external);
        _menuMoisture=randomizeEnvironment
            ? StartingWorldEnvironment.Moisture(Random.Shared,true,_menuTemperature)
            : StartingWorldEnvironment.MinimumStarterMoisture(_menuMoisture);
        _menuLifeLevel=LifeLevel.Complex;
        _menuUniformClimate=false;
    }

    private void SelectUnprotectedSystemWorld()
    {
        var slots=Enumerable.Range(0,SystemOrbitCount).Where(SystemOrbitAvailable).ToArray();
        _systemStarterSlot=_systemActiveSlot=slots[Random.Shared.Next(slots.Length)];
        _mapShape=RandomStartingShape(Random.Shared,false);
        _mapType=RandomWorldType(Random.Shared,GetMenuMapTypes(_mapShape)
            .Where(type=>!WorldGenerator.IsGiantType(type) && type is not (WorldMapType.Moon or WorldMapType.DryWorld or WorldMapType.AllOcean)).ToArray());
        _preset=StartingSystemPreset(Random.Shared,_mapShape);
        _generationTemperature=SystemOrbitTemperature(_systemActiveSlot);
    }

    private void RegenerateVisitedGalaxyWorld()
    {
        EditVisitedWorld();
        RandomizeSetup();
        _setupRow=SetupGenerateRow;
        var previous=_previousKeyboard;
        _previousKeyboard=new KeyboardState();
        try { HandleSetupMenu(new KeyboardState(Keys.Enter),new MouseState()); }
        finally { _previousKeyboard=previous; }
        if (_galaxySystems is not null && _worldRegenerationSteps is null) StoreGalaxySystem();
    }

    private void RegenerateGalaxy(bool useEditedSettings = false)
    {
        _galaxyEditorOpen=false;
        if(!useEditedSettings)_galaxyShape=GalaxyGeometry.RandomShape(Random.Shared);
        DisposeGalaxyPreviews();
        _galaxySystems=null;_galaxyTargets.Clear();_skyGalaxyTargets.Clear();
        EnsureGalaxy();
        _galaxyGeneratingSystem=false;_galaxyRegenerating=true;_galaxyViewOpen=false;
        BeginSystemRegeneration(visitStarter:false);
    }

    private void DrawSystemWorldMarker(Rectangle bounds,int slot,float opacity,bool overlay=false)
    {
        var starter=SystemHasStarter && slot==SystemStarterSlot && _systemWorlds[slot] is not null;
        if(starter && !overlay)return;
        Vector2[] corners=starter
            ? [new(bounds.Center.X,bounds.Top-6),new(bounds.Right+6,bounds.Center.Y),new(bounds.Center.X,bounds.Bottom+6),new(bounds.Left-6,bounds.Center.Y)]
            : [new(bounds.Left,bounds.Top),new(bounds.Right,bounds.Top),new(bounds.Right,bounds.Bottom),new(bounds.Left,bounds.Bottom)];
        var color=_systemWorlds[slot]?.World.LifeLevel switch
        {
            LifeLevel.Complex=>new Color(90,235,115),
            LifeLevel.Simple=>new Color(155,205,160),
            _=>starter?Color.White:UiMuted,
        };
        for(var i=0;i<4;i++)DrawSystemLine(corners[i],corners[(i+1)%4],color*opacity);
    }

    private void DrawSkyGalaxySystems(Matrix viewProjection,Color sky,Vector3 sun,Vector3 up,float twilight,float dawn,Matrix? orientation,float sizeScale)
    {
        if(_galaxyViewOpen || _capturingSystemPreview || _drawingSystemDeparture)return;
        var travelOpacity=NeighborVoyageOpacity;
        if(travelOpacity<=0)return;
        EnsureGalaxy();
        var viewport=GraphicsDevice.Viewport;
        var pixels=Math.Max(1,(int)MathF.Round(sizeScale));
        foreach(var id in GalaxyGeometry.Neighbors(_galaxyLinks,_currentGalaxySystem))
        {
            var direction=Framework(GalaxyGeometry.Direction(Numerics(_galaxySystems![_currentGalaxySystem].Position),Numerics(_galaxySystems[id].Position)));
            if(orientation is {} frame)direction=Vector3.TransformNormal(direction,frame);
            var clip=Vector4.Transform(new Vector4(direction,0),viewProjection);
            if(clip.W<=0 || Math.Abs(clip.X)>=clip.W || Math.Abs(clip.Y)>=clip.W)continue;
            var localSky=TwilightColor3D(sky,Vector3.Dot(direction,sun),Vector3.Dot(direction,up),twilight,dawn);
            var opacity=StarOpacity3D(localSky)*travelOpacity;if(opacity<=0)continue;
            var x=(int)((clip.X/clip.W+1)*viewport.Width*0.5f);
            var y=(int)((1-clip.Y/clip.W)*viewport.Height*0.5f);
            var marker=DrawGalaxySystemMarker(id,new Vector2(x,y),pixels,opacity);
            if(_systemFlightActive && !_hudHidden)
            {
                var hit=marker;hit.Inflate(8,8);_flightLockTargets.Add((true,id,hit,float.MaxValue));
                if(_flightLockSystem==id)DrawFlightLockMarker(marker,id==_galaxyHomeSystem);
            }
            if(_systemViewOpen || _mapView is MapView.Orbital)
            {
                var side=Math.Max(marker.Width,marker.Height)+4*pixels;
                var box=new Rectangle(marker.Center.X-side/2,marker.Center.Y-side/2,side,side);
                var color=Color.White*(opacity*0.8f);
                DrawSystemLine(new(box.Left,box.Top),new(box.Right,box.Top),color);
                DrawSystemLine(new(box.Right,box.Top),new(box.Right,box.Bottom),color);
                DrawSystemLine(new(box.Right,box.Bottom),new(box.Left,box.Bottom),color);
                DrawSystemLine(new(box.Left,box.Bottom),new(box.Left,box.Top),color);
            }
            if(opacity>0.15f)_skyGalaxyTargets.Add((id,marker));
        }
    }

    private Rectangle DrawGalaxySystemMarker(int id, Vector2 center, float pixels, float opacity, float nebulaScale = 1, bool scaleStars = false)
    {
        var node=_galaxySystems![id];
        var x=(int)MathF.Round(center.X);var y=(int)MathF.Round(center.Y);
        var bounds=DrawStar(x-(node.Binary?3*pixels:0),y,node.Star);
        if(node.Binary)bounds=Rectangle.Union(bounds,DrawStar(x+3*pixels,y,node.Companion));
        if(node.Star is SystemStarType.Nebula)
        {
            var nebulaHalfWidth=(int)MathF.Ceiling(8*pixels*nebulaScale);
            var nebulaHalfHeight=(int)MathF.Ceiling(6*pixels*nebulaScale);
            return new Rectangle(x-nebulaHalfWidth,y-nebulaHalfHeight,nebulaHalfWidth*2,nebulaHalfHeight*2);
        }
        return bounds;

        Rectangle DrawStar(float sx,float sy,SystemStarType type)
        {
            if(type is SystemStarType.Nebula)
            {
                DrawNebulaSprite(new Vector2(sx,sy),8*pixels*nebulaScale,opacity,node.NebulaColor);
                return new Rectangle((int)MathF.Floor(sx-8*pixels),(int)MathF.Floor(sy-6*pixels),
                    (int)MathF.Ceiling(16*pixels),(int)MathF.Ceiling(12*pixels));
            }
            var size=pixels*(scaleStars || type is SystemStarType.SupermassiveBlackHole?SystemStarSettings.GalaxySize(type):1);
            void Draw(int dx,int dy,int width,int height,Color tint)=>
                _spriteBatch!.Draw(_pixel!,new Vector2(sx+dx*size,sy+dy*size),null,tint,0,Vector2.Zero,
                    new Vector2(width*size,height*size),SpriteEffects.None,0);
            var half=(int)MathF.Ceiling(5*size);
            var marker=new Rectangle((int)MathF.Floor(sx)-half,(int)MathF.Floor(sy)-half,2*half+(int)MathF.Ceiling(size),2*half+(int)MathF.Ceiling(size));
            var color=StarTint(type)*opacity;
            if(type is SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole)
            {
                Draw(-2,-2,5,5,UiBorder*opacity);
                Draw(-1,-1,3,3,Color.Black*opacity);
                return marker;
            }
            // Taper the halo toward the tips instead of revealing a square quad.
            for(var row=-4;row<=4;row++)
            {
                var halfWidth=4-Math.Abs(row);
                var strength=0.035f+0.09f*(1-Math.Abs(row)/4f);
                Draw(-halfWidth,row,halfWidth*2+1,1,color*strength);
            }
            Draw(-2,0,5,1,color);
            Draw(0,-2,1,5,color);
            Draw(-1,-1,3,3,color);
            return marker;
        }
    }

    private void DrawGalaxyHomeDiamond(Rectangle marker)
    {
        var radius=Math.Max(marker.Width,marker.Height)/2f+5;
        var center=new Vector2(marker.Center.X,marker.Center.Y);
        ReadOnlySpan<Vector2> points=[center-new Vector2(0,radius),center+new Vector2(radius,0),center+new Vector2(0,radius),center-new Vector2(radius,0)];
        for(var i=0;i<points.Length;i++)DrawSystemLine(points[i],points[(i+1)%points.Length],Color.White);
    }

    private int SkyGalaxySystemAt(Point pointer)
    {
        if(_galaxyViewOpen)return -1;
        if(_systemViewOpen)
        {
            if(SystemCameraTraveling || !GraphicsDevice.Viewport.Bounds.Contains(pointer) ||
                SystemOverviewBounds.Contains(pointer) || SystemSelectionBounds.Contains(pointer) || PointerOverSystemStar(pointer))return -1;
            for(var slot=0;slot<_systemWorlds.Length;slot++)
                if(_systemWorlds[slot] is not null && SystemWorldHitBounds(slot).Contains(pointer))return -1;
        }
        else
        {
            if(!_view3D || !Viewport3D().Bounds.Contains(pointer))return -1;
            if(PickTile3D(pointer.X,pointer.Y,out _) is not null)return -1;
            if(_skyWorldTargets.Any(world=>world.Bounds.Contains(pointer)) || _skyStarTargets.Any(star=>star.Bounds.Contains(pointer)))return -1;
        }
        foreach(var target in _skyGalaxyTargets)if(target.Bounds.Contains(pointer))return target.Id;
        return -1;
    }

    private bool DrawSkyGalaxyInspection(int x,int y,Point pointer)
    {
        var id=SkyGalaxySystemAt(pointer);
        if(id<0 || _galaxySystems is null)return false;
        var node=_galaxySystems[id];
        DrawHudLines(x,y,"STAR SYSTEM",$"System {id+1}",SystemStarSettings.Name(node.Star),
            node.Binary?$"Binary / {SystemStarSettings.Name(node.Companion)}":"Single star",
            node.State is {} state?$"Worlds {state.Worlds.Count(world=>world is not null)}":"Unvisited",
            "Double click to enter system");
        return true;
    }

    private bool HandleSkyGalaxyTravel(Point pointer)
    {
        var id=SkyGalaxySystemAt(pointer);
        if(id<0){_skyGalaxyLastClick=-1;return false;}
        var seconds=_systemViewOpen?_systemInputSeconds:_skyWorldInputSeconds;
        if(id==_skyGalaxyLastClick && seconds-_skyGalaxyLastClickSeconds<=0.45)
        {
            _skyGalaxyLastClick=-1;BeginGalaxyVoyage(id);
        }
        else {_skyGalaxyLastClick=id;_skyGalaxyLastClickSeconds=seconds;}
        return true;
    }
}
