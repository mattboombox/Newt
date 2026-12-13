using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SystemStarType _systemStarType;
    private bool _systemStarSelected;
    private bool SystemOrbitAvailable(int slot) => slot >= SystemStarSettings.EngulfedOrbits(_systemStarType);
    private Color SystemStarTint => _systemStarType switch
    {
        SystemStarType.RedGiant => new Color(255,85,55),
        SystemStarType.RedDwarf => new Color(255,115,80),
        SystemStarType.BlueSupergiant => new Color(150,205,255),
        _ => Color.White,
    };
    private float SystemStarPixelSize(float pixels,bool overview)
    {
        var hugeScale=SystemSceneGeometry.WorldImageScale(WorldMapShape.Planetoid,WorldPreset.PlanetoidHuge);
        var large=Math.Max(pixels*SystemSceneGeometry.WorldRadius*hugeScale/SystemSceneGeometry.SunRadius*1.15f,28*hugeScale*1.15f);
        var size=overview?MathHelper.Lerp(pixels,large,SystemCameraTraveling?SystemTravelBlend:1):pixels;
        return SystemStarSettings.SpritePixelScale(size,_systemStarType);
    }
    private Rectangle SystemStarPreviousBounds => new(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+40,28,28);
    private Rectangle SystemStarNextBounds => new(SystemSelectionBounds.Right-40,SystemSelectionBounds.Y+40,28,28);
    private bool PointerOverSystemStar(Point pointer)
    {
        var appearance=SystemSunAppearance();
        if(Vector2.DistanceSquared(pointer.ToVector2(),appearance.Position)>MathF.Pow(appearance.PixelSize*7.5f,2))return false;
        var (view,projection)=SharedSystemMatrices();
        ProjectCelestial(SystemScenePoint(Vector3.Zero),view,projection,out _,out var sunDepth);
        for(var slot=0;slot<_systemWorlds.Length;slot++)
            if(_systemWorlds[slot]?.Preview is not null && SystemWorldHitBounds(slot).Contains(pointer) &&
                ProjectCelestial(SystemScenePoint(SystemCanonicalWorld(slot)),view,projection,out _,out var depth) && depth<sunDepth)
                return false;
        return true;
    }
    private void DrawSystemStarPanel()
    {
        DrawUiPanel(SystemSelectionBounds);
        _spriteBatch!.DrawString(_hudFont!,"STAR",new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+12),UiAccent);
        DrawSystemButton(SystemStarPreviousBounds,"<");
        DrawSystemButton(SystemStarNextBounds,">");
        _spriteBatch.DrawString(_hudFont!,SystemStarSettings.Name(_systemStarType),
            new Vector2(SystemSelectionBounds.X+54,SystemSelectionBounds.Y+46),UiText);
        var count=SystemStarSettings.EngulfedOrbits(_systemStarType);
        var note=count>0?$"Engulfs {count} inner orbit{(count==1?"":"s")}":"Changes orbital temperatures";
        _spriteBatch.DrawString(_hudFont!,note,new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+82),UiMuted);
        _spriteBatch.DrawString(_hudFont!,"Radiation per orbit (before shielding / atmosphere)",
            new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+108),UiAccent);
        for(var slot=0;slot<_systemWorlds.Length;slot++)
        {
            var exposure=RadiationSystem.StellarExposure(SystemStarSettings.RadiationPower(_systemStarType),slot);
            var engulfed=SystemOrbitAvailable(slot)?"":" / Engulfed";
            _spriteBatch.DrawString(_hudFont!,$"Orbit {slot+1} / {SystemOrbitTemperature(slot)}: {exposure}{engulfed}",
                new Vector2(SystemSelectionBounds.X+12,SystemSelectionBounds.Y+132+slot*22),
                SystemOrbitAvailable(slot)?UiText:UiMuted);
        }
    }
    private void SetSystemStar(SystemStarType type)
    {
        if(type==_systemStarType)return;
        var previous=_systemStarType;
        _systemStarType=type;
        for(var slot=0;slot<_systemWorlds.Length;slot++)
        {
            if(!SystemOrbitAvailable(slot)){DestroySystemWorld(slot);continue;}
            if(_systemWorlds[slot] is not {} saved)continue;
            var before=SystemStarSettings.Temperature(previous,slot);
            var after=SystemOrbitTemperature(slot);
            var delta=saved.World.UniformClimateTemperature is null
                ? SystemStarSettings.ClimateOffset(after)-SystemStarSettings.ClimateOffset(before)
                : SystemStarSettings.UniformTemperature(after)-SystemStarSettings.UniformTemperature(before);
            if(Math.Abs(delta)>0.00001f)ClimateSystem.AdjustGlobalTemperature(saved.World,delta);
            saved.World.ConfigureRadiation(RadiationSystem.StellarExposure(SystemStarSettings.RadiationPower(type),slot),saved.World.Shielding);
        }
        _systemSelectedSlot=-1;
        _systemStarSelected=true;
        _skyWorldTravelSlot=-1;
        _systemVisitingSlot=-1;
        _systemTransition=1;
        _systemViewOpen=true;
        RefreshSystemWorldPreviews();
        if(_systemActiveSlot>=0)_generationTemperature=ConfiguredWorldTemperature(_world);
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
