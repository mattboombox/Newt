using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private CritterId _heldCritterId;
    private SimulationWorld? _heldCritterWorld;
    private SimulationWorld HeldCritterWorld => _heldCritterWorld ?? _world;
    private bool _preparingTravelCritter;
    private Vector2 _heldMousePosition;
    private RenderTarget2D? _heldCritterSprite;
    private float _heldSwingAngle, _heldSwingVelocity;
    private float _heldStringStretch, _heldStretchVelocity;
    private string _pickUpToolStatus = "L pick up a critter; click again to place";

    private bool PickUpUsesCrosshair => !_systemViewOpen && !_galaxyViewOpen && !GalaxyVoyageActive &&
        _view3D && IsWalkingCamera && !_playerCursorFree;

    private Point PickUpScreenPosition(MouseState mouse) => PickUpUsesCrosshair
        ? new Point(GraphicsDevice.Viewport.Width / 2, MapViewportHeight / 2)
        : mouse.Position;

    private void UsePickUpTool(GridPosition tile, MouseState mouse)
    {
        if (_heldCritterId.IsValid)
        {
            if (!HeldCritterWorld.TryTransferHeldCritterTo(_world, _heldCritterId, tile, out _, ignoreEnvironment: true))
            {
                _pickUpToolStatus = "Choose an empty tile with enough space for this critter";
                return;
            }
            _heldCritterId = default;
            _heldCritterWorld = null;
            _pickUpToolStatus = "Placed! L pick up another critter";
        }
        else if (_world.TryPickUpCritter(tile, out var id))
        {
            _heldCritterId = id;
            _heldCritterWorld = _world;
            _heldMousePosition = PickUpScreenPosition(mouse).ToVector2();
            _heldSwingAngle = _heldSwingVelocity = 0;
            _heldStringStretch = _heldStretchVelocity = 0;
            _pickUpToolStatus = "Holding: energy protected; L place on an empty tile";
        }
        else _pickUpToolStatus = "No critter here; click a critter to pick it up";
    }

    private void UpdateHeldCritter(float seconds)
    {
        if (!_heldCritterId.IsValid) return;
        if (!HeldCritterWorld.IsCritterHeld(_heldCritterId))
        {
            _heldCritterId = default;
            _heldCritterWorld = null;
            _pickUpToolStatus = "L pick up a critter; click again to place";
            return;
        }
        var mouse = Mouse.GetState();
        var next = PickUpScreenPosition(mouse).ToVector2();
        // A damped pendulum reacts to horizontal mouse impulses and settles
        // naturally when the mouse stops, independently of simulation speed.
        _heldSwingVelocity -= Math.Clamp(next.X - _heldMousePosition.X, -150, 150) * 0.025f;
        _heldStretchVelocity -= Math.Clamp(next.Y - _heldMousePosition.Y, -150, 150) * 0.2f;
        _heldMousePosition = next;
        var remaining = Math.Clamp(seconds, 0, 0.1f);
        while (remaining > 0)
        {
            var step = Math.Min(remaining, 1f / 120);
            _heldSwingVelocity += (-30 * MathF.Sin(_heldSwingAngle) - 4 * _heldSwingVelocity) * step;
            _heldSwingAngle = Math.Clamp(_heldSwingAngle + _heldSwingVelocity * step, -1.1f, 1.1f);
            _heldStretchVelocity += (-70 * _heldStringStretch - 10 * _heldStretchVelocity) * step;
            _heldStringStretch = Math.Clamp(_heldStringStretch + _heldStretchVelocity * step, -8, 12);
            remaining -= step;
        }
    }

    private void PrepareHeldCritterSprite()
    {
        var current = _world;
        _preparingTravelCritter = !ReferenceEquals(current, HeldCritterWorld);
        _world = HeldCritterWorld;
        try { PrepareHeldCritterSpriteInWorld(); }
        finally { _world = current; _preparingTravelCritter = false; }
    }

    private void PrepareHeldCritterSpriteInWorld()
    {
        if (!_heldCritterId.IsValid || _spriteBatch is null ||
            !_world.TryGetCritter(_heldCritterId, out var critter) || !critter.IsHeld) return;
        var brightness = 1f;
        if (_view3D && !_systemViewOpen && !_preparingTravelCritter)
        {
            var (view, _) = Matrices3D();
            var eye = Matrix.Invert(view).Translation;
            var (_, sun, _) = SkyAtCamera3D(eye);
            var up = IsPlanetoid3D ? Vector3.Normalize(eye) : SurfaceUp3D(_focus3D.X, _focus3D.Y);
            brightness = (_world.IsShellWorld || HasDarkHostCentralSun3D) && _dayNightCycleEnabled?SkyVisuals.InternalLightBrightness(SkyPhase3D()):UsePlanetoidDaylight3D ? PlanetoidTileBrightness3D(critter.Position, sun)
                : _dayNightCycleEnabled ? MathHelper.SmoothStep(0.34f, 1f, (Vector3.Dot(sun, up) + 0.28f) / 0.50f) : 1f;
            // This sprite is prepared before the scene's cursor-light footprint.
            // Use its current cursor position, rather than the critter's pickup tile.
            if (!IsWalkingCamera && !MapViewActive && !_galaxyViewOpen && !GalaxyVoyageActive &&
                !_capturingScreenShot && !_capturingSystemPreview && !_drawingSystemDeparture &&
                !CursorLightPointerOverUi())
            {
                var pointer = Mouse.GetState();
                if (PickTile3D(pointer.X, pointer.Y) is not null)
                    brightness += ThreeDGeometry.CursorLightBoost(brightness, 0);
            }
        }
        _heldCritterSprite ??= new RenderTarget2D(GraphicsDevice, 32, 32);
        var viewport = GraphicsDevice.Viewport;
        var sceneTargets = GraphicsDevice.GetRenderTargets();
        GraphicsDevice.SetRenderTarget(_heldCritterSprite);
        GraphicsDevice.Clear(Color.Transparent);
        var wasDrawingAtlas = _drawing3DAtlas;
        _drawing3DAtlas = true;
        try
        {
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp,
                transformMatrix: Matrix.CreateTranslation(-MapOffsetX, -MapOffsetY, 0));
            if (critter.Species is CritterSpecies.Sandworm && _sandwormHead is not null)
                _spriteBatch.Draw(_sandwormHead, new Rectangle(MapOffsetX, MapOffsetY, 32, 32),
                    WithSpriteBrightness(Color.White, brightness));
            else DrawCritter(critter, 0, 0, brightness, drawHeld: true);
            _spriteBatch.End();
        }
        finally
        {
            _drawing3DAtlas = wasDrawingAtlas;
            GraphicsDevice.SetRenderTargets(sceneTargets);
            GraphicsDevice.Viewport = viewport;
        }
    }

    private float HeldCritterSpriteSize(Point anchor)
    {
        if (_systemViewOpen || _galaxyViewOpen || GalaxyVoyageActive || !ReferenceEquals(HeldCritterWorld, _world)) return 32;
        if (!_view3D) return TileSize;
        // Reproject every frame so zoom and camera movement cannot leave the
        // carried sprite at its pickup-time pixel size.
        var tile = PickTile3D(anchor.X, anchor.Y) ?? MapTile3D((int)_focus3D.X, (int)_focus3D.Y);
        var (view, projection) = Matrices3D();
        var camera = Matrix.Invert(view);
        var scale = SpriteScale3D * (IsWalkingCamera ? WalkingSpriteScale3D : 1f);
        var x = _world.Body == WorldBody.Nexus ? tile.X : tile.X +
            MathF.Round((_focus3D.X - tile.X) / _world.Width) * _world.Width;
        var center = WorldPoint3D(new Vector3(x + 0.5f, TileHeight3D(tile) + 0.025f, tile.Y + 0.5f)) +
            SurfaceUp3D(x, tile.Y) * (0.5f * scale);
        var viewport = Viewport3D();
        var left = viewport.Project(center - camera.Right * (0.5f * scale), projection, view, Matrix.Identity);
        var right = viewport.Project(center + camera.Right * (0.5f * scale), projection, view, Matrix.Identity);
        var size = Vector2.Distance(new(left.X, left.Y), new(right.X, right.Y));
        // Keep carried critters visible at a distance and bounded up close.
        return float.IsFinite(size) && left.Z >= 0 && left.Z <= 1
            ? Math.Clamp(size, 32f, Math.Max(32f, Math.Min(viewport.Width, viewport.Height) * 0.5f))
            : 32f;
    }

    private void DrawHeldCritter()
    {
        if (!_heldCritterId.IsValid || _spriteBatch is null || _heldCritterSprite is null ||
            !HeldCritterWorld.TryGetCritter(_heldCritterId, out var critter) || !critter.IsHeld) return;
        var mouse = Mouse.GetState();
        var screenPosition = PickUpScreenPosition(mouse);
        var anchor = screenPosition.ToVector2();
        var bob = anchor + new Vector2(MathF.Sin(_heldSwingAngle), MathF.Cos(_heldSwingAngle)) * (32 + _heldStringStretch);
        _spriteBatch.Draw(_heldCritterSprite, bob, null, Color.White, -_heldSwingAngle,
            new Vector2(16, 0), HeldCritterSpriteSize(screenPosition) / 32f, SpriteEffects.None, 0);
    }

    private void DrawTravelCritterOverlay()
    {
        if (!_heldCritterId.IsValid || _spriteBatch is null || _heldCritterSprite is null ||
            _capturingSystemPreview || _drawingSystemDeparture) return;
        // Draw once above the composed scene, never into either voyage frame.
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        DrawHeldCritter();
        _spriteBatch.End();
    }
}
