using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SystemStarType _systemStarType;
    private bool _systemStarSelected;
    private bool _systemBinary,_starDraftBinary;
    private SystemStarType _systemCompanionType=SystemStarType.RedDwarf,_starDraftType,_starDraftCompanion=SystemStarType.RedDwarf;
    private RadiationSpectrum SystemStellarSpectrum(int slot)=>SystemStarSettings.Exposure(_systemStarType,RootOrbit(slot),_systemBinary,_systemCompanionType);
    private int SystemRadiationPower=>SystemStarSettings.RadiationPower(_systemStarType,_systemBinary,_systemCompanionType);
    private string SystemStarDescription=>SystemStarSettings.Name(_systemStarType)+(_systemBinary?$" + {SystemStarSettings.Name(_systemCompanionType)}":"");
    private Vector3 SystemCanonicalStar(int index)
    {
        if(!_systemBinary)return Vector3.Zero;
        var angle=(float)(SystemSceneSeconds*Math.Tau/45);
        var offset=new Vector3(MathF.Cos(angle),0,MathF.Sin(angle))*0.75f;
        return index==0?offset:-offset;
    }
    private void OpenSystemStarEditor()
    {
        ReorientSystemOverview();
        _starDraftType=_systemStarType;_starDraftBinary=_systemBinary;_starDraftCompanion=_systemCompanionType;
        _systemStarSelected=true;_systemSelectedSlot=-1;_systemLastClickedSlot=-1;_systemFocusSlot=-1;_systemZoomInWheelUnits=0;
        _systemCameraZoom=Math.Max(MinimumSystemCameraZoom,_systemCameraZoom);
    }
    private bool SystemOrbitAvailable(int slot) => RootOrbit(slot) >= SystemStarSettings.EngulfedOrbits(_systemStarType);
    private Color SystemStarTint=>StarTint(_systemStarType);
    private static Color StarTint(SystemStarType type)=>type switch
    {
        SystemStarType.OrangeStar=>new Color(255,180,95),SystemStarType.RedGiant=>new Color(255,85,55),SystemStarType.RedDwarf=>new Color(255,115,80),
        SystemStarType.Nebula=>new Color(140,125,220),SystemStarType.NeutronStar=>new Color(180,220,255),SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole=>Color.Black,SystemStarType.BrownDwarf=>new Color(125,58,32),
        SystemStarType.WhiteDwarf=>new Color(225,240,255),SystemStarType.BlueSupergiant=>new Color(150,205,255),
        _=>new Color(255,235,150),
    };
    private float StellarDaylight3D=>_capturingSystemPreview || !_dayNightCycleEnabled || _world.IsShellWorld || HasDarkHostCentralSun3D || ArtificialStarLightsWorld || _world.Body is WorldBody.ONeillCylinder
        ?1:SystemStarSettings.VisibleLight(_systemStarType,_systemBinary,_systemCompanionType);
    private void DrawSystemStarSprite(Vector2 center,float pixelSize,Color tint,float opacity,SystemStarType type)
    {
        if(type is SystemStarType.Nebula) { DrawNebulaSprite(center,pixelSize*10,opacity);return; }
        if(type is not (SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole))
        {
            DrawSunSprite(center,pixelSize,tint*opacity);
            if(type is SystemStarType.BrownDwarf)
            {
                // Broad cloud belts clipped to the existing stepped solar disc.
                foreach(var row in new[]{-4,-3,0,1,4,5})
                {
                    var half=(int)MathF.Floor(MathF.Sqrt(49-row*row));
                    var shade=new Color(tint.ToVector3()*(row is 0 or 1?0.42f:0.58f))*opacity;
                    _spriteBatch!.Draw(_pixel,new Vector2(center.X-half*pixelSize-pixelSize/2,center.Y+row*pixelSize-pixelSize/2),null,
                        shade,0,Vector2.Zero,new Vector2((2*half+1)*pixelSize,pixelSize),Microsoft.Xna.Framework.Graphics.SpriteEffects.None,0);
                }
            }
            return;
        }
        // A quiet black hole has no luminous accretion disk. A muted edge keeps it selectable.
        for(var row=-8;row<=8;row++)
        {
            var half=(int)MathF.Floor(MathF.Sqrt(64-row*row));
            _spriteBatch!.Draw(_pixel,new Vector2(center.X-half*pixelSize-pixelSize/2,center.Y+row*pixelSize-pixelSize/2),null,
                new Color(60,66,76)*opacity,0,Vector2.Zero,new Vector2((2*half+1)*pixelSize,pixelSize),Microsoft.Xna.Framework.Graphics.SpriteEffects.None,0);
        }
        for(var row=-7;row<=7;row++)
        {
            var half=(int)MathF.Floor(MathF.Sqrt(49-row*row));
            _spriteBatch!.Draw(_pixel,new Vector2(center.X-half*pixelSize-pixelSize/2,center.Y+row*pixelSize-pixelSize/2),null,
                Color.Black*opacity,0,Vector2.Zero,new Vector2((2*half+1)*pixelSize,pixelSize),Microsoft.Xna.Framework.Graphics.SpriteEffects.None,0);
        }
    }
    private float SystemStarPixelSize(float pixels,bool overview,SystemStarType? type=null)
    {
        var star=type??_systemStarType;
        if(star is SystemStarType.Nebula)
        {
            // Use the same physical cloud radius in the world sky and overview.
            // Distant galaxy-system markers retain their independent small size.
            var radius=SystemOrbitRadius(SystemStarSettings.EngulfedOrbits(star)-1)*1.4f;
            return pixels*radius/(SystemSceneGeometry.SunRadius*20);
        }
        var hugeScale=SystemSceneGeometry.WorldImageScale(WorldMapShape.Planetoid,WorldPreset.PlanetoidHuge);
        // Calibrate the shared physical sprite radius to the approved closest
        // overview size. Apply that same scale in the sky and throughout travel;
        // screen-size clamps would make nearby stars tiny and cause size pops.
        var nearDistance=SystemOrbitGeometry.OverviewDistance*MinimumSystemCameraZoom /
            Math.Max(0.3f,Math.Min(1,GraphicsDevice.Viewport.AspectRatio));
        var referencePixels=SystemSceneGeometry.ImagePixels(SystemSceneGeometry.SunRadius,nearDistance,
            1/MathF.Tan(MathHelper.PiOver4/2),GraphicsDevice.Viewport.Height);
        var nearSize=Math.Max(referencePixels*SystemSceneGeometry.WorldRadius*hugeScale/SystemSceneGeometry.SunRadius*1.15f,28*hugeScale*1.15f);
        var referenceSize=SystemStarSettings.SpritePixelScale(nearSize,star);
        return pixels*(referenceSize/referencePixels);
    }
    private Rectangle SystemStarPreviousBounds => new(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+40,28,28);
    private Rectangle SystemStarNextBounds => new(SystemSelectionBounds.Right-40,SystemSelectionBounds.Y+40,28,28);
    private Rectangle SystemBinaryBounds=>new(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+80,220,28);
    private Rectangle SystemCompanionPreviousBounds=>new(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+120,28,28);
    private Rectangle SystemCompanionNextBounds=>new(SystemSelectionBounds.Right-40,SystemSelectionBounds.Y+120,28,28);
    private Rectangle SystemStarApplyBounds=>new(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+160,100,28);
    private Rectangle SystemStarCancelBounds=>new(SystemSelectionBounds.X+124,SystemSelectionBounds.Y+160,100,28);
    private bool PointerOverSystemStar(Point pointer)
    {
        var (view,projection)=SharedSystemMatrices();
        for(var index=0;index<(_systemBinary?2:1);index++)
        {
            if(!ProjectCelestial(SystemScenePoint(SystemCanonicalStar(index)),view,projection,out var screen,out var sunDepth))continue;
            var pixels=CelestialImagePixels(SystemSceneGeometry.SunRadius*SystemSceneScale,sunDepth,projection);
            var size=SystemStarPixelSize(pixels,true,index==0?_systemStarType:_systemCompanionType);
            if(Vector2.DistanceSquared(pointer.ToVector2(),screen)>MathF.Pow(size*7.5f,2))continue;
            var covered=false;
            for(var slot=0;slot<_systemWorlds.Length;slot++)
                if(_systemWorlds[slot]?.Preview is not null && SystemWorldHitBounds(slot).Contains(pointer) &&
                    ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(slot)),view,projection,out _,out var depth) && depth<sunDepth)covered=true;
            if(!covered)return true;
        }
        return false;
    }
    private void HandleSystemStarEditor(Point pointer)
    {
        if(IsCentralGalaxySystem)
        {
            if(SystemStarApplyBounds.Contains(pointer)||SystemStarCancelBounds.Contains(pointer))_systemStarSelected=false;
            return;
        }
        var direction=SystemStarPreviousBounds.Contains(pointer)?-1:SystemStarNextBounds.Contains(pointer)?1:0;
        if(direction!=0)
        {
            var choices=_starDraftBinary?SystemStarSettings.SmallStars:SystemStarSettings.StartingStars;
            _starDraftType=choices[Mod(Array.IndexOf(choices,_starDraftType)+direction,choices.Length)];
        }
        else if(SystemBinaryBounds.Contains(pointer) && SystemStarSettings.AllowsBinary(_starDraftType))_starDraftBinary=!_starDraftBinary;
        else if(_starDraftBinary && (SystemCompanionPreviousBounds.Contains(pointer)||SystemCompanionNextBounds.Contains(pointer)))
        {
            var choices=SystemStarSettings.SmallStars;
            _starDraftCompanion=choices[Mod(Array.IndexOf(choices,_starDraftCompanion)+(SystemCompanionPreviousBounds.Contains(pointer)?-1:1),choices.Length)];
        }
        else if(SystemStarApplyBounds.Contains(pointer))SetSystemStarConfiguration(_starDraftType,_starDraftBinary,_starDraftCompanion);
        else if(SystemStarCancelBounds.Contains(pointer))_systemStarSelected=false;
    }
    private void DrawSystemStarPanel()
    {
        var bounds=SystemSelectionBounds;
        DrawUiPanel(bounds);
        _spriteBatch!.DrawString(_hudFont!,"EDIT STAR",new Vector2(bounds.X+12,bounds.Y+12),UiAccent);
        if(!IsCentralGalaxySystem)
        { DrawSystemButton(SystemStarPreviousBounds,"<");DrawSystemButton(SystemStarNextBounds,">"); }
        _spriteBatch.DrawString(_hudFont!,$"{SystemStarSettings.GroupName(_starDraftType)} / {SystemStarSettings.Name(_starDraftType)}",new Vector2(bounds.X+54,bounds.Y+46),UiText);
        var allowed=SystemStarSettings.AllowsBinary(_starDraftType);
        DrawSystemButton(SystemBinaryBounds,allowed?$"Binary: {(_starDraftBinary?"On":"Off")}":"Binary unavailable");
        if(_starDraftBinary)
        {
            DrawSystemButton(SystemCompanionPreviousBounds,"<");DrawSystemButton(SystemCompanionNextBounds,">");
            _spriteBatch.DrawString(_hudFont!,"Companion: "+SystemStarSettings.GroupName(_starDraftCompanion)+" / "+SystemStarSettings.Name(_starDraftCompanion),new Vector2(bounds.X+54,bounds.Y+126),UiText);
        }
        DrawSystemButton(SystemStarApplyBounds,"Apply");DrawSystemButton(SystemStarCancelBounds,"Cancel");
        var count=SystemStarSettings.EngulfedOrbits(_starDraftType);
        var note=count>0?$"Apply destroys worlds in {count} inner orbit{(count==1?"":"s")}":"Changes apply only when confirmed";
        _spriteBatch.DrawString(_hudFont!,note,new Vector2(bounds.X+12,bounds.Y+200),UiMuted);
        _spriteBatch.DrawString(_hudFont!,$"Radiation rating: {SystemStarSettings.RadiationPower(_starDraftType,_starDraftBinary,_starDraftCompanion)} / before protection",new Vector2(bounds.X+12,bounds.Y+226),UiAccent);
        for(var slot=0;slot<SystemOrbitCount;slot++)
        {
            var exposure=SystemStarSettings.Exposure(_starDraftType,slot,_starDraftBinary,_starDraftCompanion).Total;
            var available=slot>=count;
            var temperature=SystemStarSettings.Temperature(_starDraftType,slot,_starDraftBinary,_starDraftCompanion);
            _spriteBatch.DrawString(_hudFont!,$"Orbit {slot+1} / {temperature} / Rad {exposure}{(available?"":" / Engulfed")}",
                new Vector2(bounds.X+12,bounds.Y+250+slot*22),available?UiText:UiMuted);
        }
    }
    private void SetSystemStar(SystemStarType type)
    {
        SetSystemStarConfiguration(type,false,_systemCompanionType);
    }
    private void SetSystemStarConfiguration(SystemStarType type,bool binary,SystemStarType companion)
    {
        if(IsCentralGalaxySystem != (type is SystemStarType.SupermassiveBlackHole))return;
        if(!Enum.IsDefined(type)||!Enum.IsDefined(companion)||binary && (!SystemStarSettings.AllowsBinary(type)||!SystemStarSettings.AllowsBinary(companion)))throw new ArgumentOutOfRangeException(nameof(type));
        if(type==_systemStarType && binary==_systemBinary && (!binary || companion==_systemCompanionType))return;
        var previous=_systemStarType;var previousBinary=_systemBinary;var previousCompanion=_systemCompanionType;
        _systemStarType=type;_systemBinary=binary;_systemCompanionType=companion;
        for(var slot=0;slot<_systemWorlds.Length;slot++)
        {
            if(!SystemOrbitAvailable(slot)){DestroySystemWorld(slot);continue;}
            if(_systemWorlds[slot] is not {} saved)continue;
            var before=SystemStarSettings.Temperature(previous,RootOrbit(slot),previousBinary,previousCompanion);
            var after=SystemOrbitTemperature(slot);
            var delta=saved.World.UniformClimateTemperature is null
                ? SystemStarSettings.ClimateOffset(after)-SystemStarSettings.ClimateOffset(before)
                : SystemStarSettings.UniformTemperature(after)-SystemStarSettings.UniformTemperature(before);
            if(!saved.World.IsShellWorld && Math.Abs(delta)>0.00001f)ClimateSystem.AdjustGlobalTemperature(saved.World,delta);
            saved.World.SetOrbitalColdLevels(SystemStarSettings.ColdLevels(type,RootOrbit(slot),_systemBinary,_systemCompanionType));
            saved.World.ConfigureRadiation(SystemStellarSpectrum(slot),saved.World.Shielding);
        }
        _systemSelectedSlot=-1;
        _systemStarSelected=true;
        _skyWorldTravelSlot=-1;
        _systemVisitingSlot=-1;
        _systemTransition=1;
        _systemViewOpen=true;
        RefreshSystemWorldPreviews();
        if(_systemActiveSlot>=0)_generationTemperature=_world.ConfiguredTemperature;
    }
    private void RefreshSystemWorldPreviews()
    {
        var state=(_world,_preset,_seed,_mapType,_mapShape,_systemActiveSlot,_focus3D,_systemSkyFrameValid,_systemSunAligned);
        try
        {
            for(var slot=0;slot<_systemWorlds.Length;slot++)
            {
                if(!SystemOrbitAvailable(slot)||_systemWorlds[slot] is not {} saved)continue;
                _world=saved.World;_preset=saved.Preset;_seed=saved.Seed;_mapType=saved.Type;_mapShape=saved.Shape;
                _systemActiveSlot=slot;_focus3D=new Vector2(_world.Width/2f,_world.Height/2f);
                ReleaseTerrainChunks3D();
                CaptureSystemDeparture(new GameTime());
            }
        }
        finally
        {
            (_world,_preset,_seed,_mapType,_mapShape,_systemActiveSlot,_focus3D,_systemSkyFrameValid,_systemSunAligned)=state;
            _systemDepartureImage?.Dispose();_systemDepartureImage=null;
            _systemCapturePending=false;
            ReleaseTerrainChunks3D();
        }
    }
}
