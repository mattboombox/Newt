using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly List<(int Slot, Rectangle Bounds, float Depth)> _skyWorldTargets = [];
    private readonly List<(int Slot, Rectangle Bounds, float Depth)> _skyStarTargets = [];
    private double _skyWorldInputSeconds;
    private double _skyWorldLastClickSeconds = -1;
    private int _skyWorldLastClickedSlot = -1;
    private Point _skyWorldLastClickPosition;
    private int _skyWorldTravelSlot = -1;

    private bool HandleSkyWorldTravel(MouseState mouse, double elapsedSeconds, bool blocked)
    {
        if(SettlementCommandActive)return false;
        _skyWorldInputSeconds += elapsedSeconds;
        if (blocked || !_view3D)
        {
            _skyWorldLastClickedSlot = -1;
            return false;
        }
        if (mouse.LeftButton != ButtonState.Pressed || _previousMouse.LeftButton != ButtonState.Released)
            return false;

        var slot = -1;
        var position = IsWalkingCamera && (!_playerCursorFree || CurrentTool is WorldTool.Teleport)
            ? new Point(Viewport3D().Width / 2, Viewport3D().Height / 2)
            : mouse.Position;
        if (HandleSkyGalaxyTravel(position)) return true;
        if(SkyStarAt(position) is not null)
        {
            _skyWorldLastClickedSlot=_skyWorldTravelSlot=-1;
            OpenSystemView();
            _systemCameraZoom=MinimumSystemCameraZoom;
            _systemSelectedSlot=-1;_systemFocusSlot=-1;_systemFocusCenter=Vector3.Zero;
            ReorientSystemOverview();
            return true;
        }
        slot = SkyWorldAt(position);
        if (slot < 0) { _skyWorldLastClickedSlot = -1; return false; }
        if (CurrentTool is WorldTool.Teleport)
        {
            TeleportToSystemWorld(slot);
            return true;
        }
        var delta = position - _skyWorldLastClickPosition;
        if (_skyWorldLastClickedSlot == slot && _skyWorldInputSeconds - _skyWorldLastClickSeconds <= 0.45 &&
            delta.X * delta.X + delta.Y * delta.Y <= 100)
        {
            _skyWorldLastClickedSlot = -1;
            OpenSystemView();
            FrameSystemTransfer(slot);
            _skyWorldTravelSlot = slot;
        }
        else
        {
            _skyWorldLastClickedSlot = slot;
            _skyWorldLastClickSeconds = _skyWorldInputSeconds;
            _skyWorldLastClickPosition = position;
        }
        // Clicking a sky world must not also use the selected world tool.
        return true;
    }

    private int SkyWorldAt(Point position)
    {
        if(!_view3D || _systemViewOpen || !Viewport3D().Bounds.Contains(position))return -1;
        var tile = PickTile3D(position.X, position.Y, out var terrainDepth);
        foreach(var target in _skyWorldTargets.OrderBy(target=>target.Depth))
        {
            if(!target.Bounds.Contains(position) || _systemWorlds[target.Slot] is null)continue;
            if(tile is not null && terrainDepth<=target.Depth)continue;
            if(NearbyMoonTargetOccluded(target.Slot,position))continue;
            if(_skyStarTargets.Any(star=>star.Bounds.Contains(position) && star.Depth<target.Depth))continue;
            return target.Slot;
        }
        return -1;
    }

    private bool DrawSkyWorldInspection(int x,int y,Point pointer)
    {
        var slot=SkyWorldAt(pointer);
        if(slot<0 || _systemWorlds[slot] is not {} saved)return false;
        var world=saved.World;
        string[] lines=["WORLD",SystemOrbitLabel(slot),
            $"{GetMapShapeName(saved.Shape)} / {GetWorldSizeName(saved.Preset)} / {GetMapTypeName(saved.Type)}",
            $"Temp {ConfiguredWorldTemperature(world)}",
            $"Atmosphere {world.Atmosphere} / Moisture {Newt.Simulation.WorldMoistureSettings.Name(world.MoistureLevel)}",
            $"Shield {world.EffectiveMagneticShielding} / Rad {world.BackgroundRadiation}",
            $"Critters {world.CritterCount} / {world.LifeLevel}",
            world.SeasonsEnabled?"Seasons":"Seasonless"];
        DrawHudLines(x,y,lines[0]);
        var available=Math.Max(1,GraphicsDevice.Viewport.Width/5-HudPadding*2);
        for(var i=1;i<lines.Length;i++)
        {
            var scale=Math.Min(1f,available/Math.Max(1,_hudFont!.MeasureString(lines[i]).X));
            _spriteBatch!.DrawString(_hudFont,lines[i],new Vector2(x,y+i*17),UiText,0,Vector2.Zero,scale,Microsoft.Xna.Framework.Graphics.SpriteEffects.None,0);
        }
        return true;
    }

    private int? SkyStarAt(Point pointer)
    {
        if(!_view3D || _systemViewOpen || !Viewport3D().Bounds.Contains(pointer))return null;
        var tile=PickTile3D(pointer.X,pointer.Y,out var terrainDepth);
        foreach(var target in _skyStarTargets.OrderBy(star=>star.Depth))
        {
            if(!target.Bounds.Contains(pointer) || tile is not null && terrainDepth<=target.Depth)continue;
            if(_skyWorldTargets.Any(world=>world.Bounds.Contains(pointer) && world.Depth<target.Depth))continue;
            return target.Slot;
        }
        return null;
    }

    private bool DrawSkyStarInspection(int x,int y,Point pointer)
    {
        if(SkyStarAt(pointer) is not {} slot)return false;
        var star=slot==-3?_systemCompanionType:_systemStarType;
        var power=SystemStarSettings.RadiationPower(star);
        var hottestOrbit=Enumerable.Range(0,SystemOrbitCount).First(SystemOrbitAvailable);
        DrawHudLines(x,y,"STAR",SystemStarSettings.Name(star),
            _systemBinary?"Binary system":"Single star",
            $"Radiation rating: {power}",
            $"System rating: {SystemRadiationPower}",
            $"Hottest orbit: {SystemOrbitTemperature(hottestOrbit)}",
            $"Orbit radiation: {SystemStellarSpectrum(hottestOrbit).Total}");
        return true;
    }

    private void TeleportToSystemWorld(int slot)
    {
        if (_systemWorlds[slot] is null) return;
        _skyWorldLastClickedSlot = _skyWorldTravelSlot = -1;
        if (_heldCritterId.IsValid) _heldCritterWorld ??= _world;
        EnsureSystemSceneFrame();
        StoreSystemWorld();
        EnterSystemWorld(slot);
        ResetSystemWorldCamera();
        if (IsWalkingCamera) PlacePlayerOnMap3D();
        AlignSystemWorldSun(slot);
        StoreSystemWorld();
        _skyBoundaryFade = new SkyBoundaryFade();
        _systemTransition = _systemVisitProgress = 1;
        _systemVisitingSlot = -1;
        _systemCapturePending = false;
        _systemZoomOutWheelUnits = 0;
        _waitingForInputRelease = true;
        IsMouseVisible = !IsWalkingCamera || _playerCursorFree;
    }
}
