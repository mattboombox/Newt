using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly List<(int Slot, Rectangle Bounds, float Depth)> _skyWorldTargets = [];
    private double _skyWorldInputSeconds;
    private double _skyWorldLastClickSeconds = -1;
    private int _skyWorldLastClickedSlot = -1;
    private Point _skyWorldLastClickPosition;
    private int _skyWorldTravelSlot = -1;

    private bool HandleSkyWorldTravel(MouseState mouse, double elapsedSeconds, bool blocked)
    {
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
        var tile = PickTile3D(position.X, position.Y, out var terrainDepth);
        foreach (var target in _skyWorldTargets.OrderBy(t => t.Depth))
        {
            if (!target.Bounds.Contains(position)) continue;
            // A world behind the terrain is not a clickable sky image.
            if (tile is not null && terrainDepth <= target.Depth) continue;
            slot = target.Slot;
            break;
        }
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
