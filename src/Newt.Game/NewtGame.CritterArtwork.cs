using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    // Keys describe rendered pixels, rather than a creature's identity or location.
    // Lighting is included so emissive eyes and every special-view tint stay exact.
    private readonly record struct CritterArtworkKey(Texture2D? Sprite, Texture2D? FlashSprite,
        CritterSpecies Species, MapView View, Color Brightness, Color Damage, Color Settlement,
        Color Fallback, bool Flashing, bool Dim, bool Inhabitant);
    private readonly Dictionary<int, CritterSnapshot> _visibleCritters3D = [];
    private readonly Dictionary<CritterArtworkKey, int> _critterArtworkSlots3D = [];
    private readonly Dictionary<int, int> _frameCritterArtwork3D = [];
    private readonly List<(Vector3 Position, GridPosition Tile, int Critter, bool Ground)> _frameArtwork3D = [];
    private readonly Dictionary<(GridPosition Tile, int Critter, bool Ground), int> _frameArtworkSlots3D = [];
    private readonly Dictionary<int, int> _frameSharedCritterSlots3D = [];
    private readonly List<(CritterSnapshot Critter, float Brightness, int Slot)> _newCritterArtwork3D = [];
    private RenderTarget2D? _critterArtworkAtlas3D;

    private static Rectangle CritterArtworkBounds3D(int slot) =>
        new(slot % AtlasColumns3D * 32, slot / AtlasColumns3D * 32, 32, 32);

    private void PrepareCritterArtwork3D(Vector3 sunDirection, float terrainBrightness)
    {
        _frameCritterArtwork3D.Clear();
        _newCritterArtwork3D.Clear();
        // Bounded cache, including transient damage flashes and daylight variants.
        if (_critterArtworkSlots3D.Count >= AtlasCapacity3D) _critterArtworkSlots3D.Clear();
        foreach (var (index, critter) in _visibleCritters3D)
        {
            // Hover outlines depend on transient UI state; draw those normally.
            if (_commandSelection.Contains(critter.Id) || _hoveredWarMembers.Contains(critter.Id) || IsHoveredSettlementMember(critter)) continue;
            var brightness = UsePlanetoidDaylight3D
                ? PlanetoidTileBrightness3D(critter.Position, sunDirection) : terrainBrightness;
            brightness = CursorLitBrightness(critter.Position, brightness);
            var (sprite, flashSprite) = GetCritterDrawSprites(critter);
            var damage = critter.IsDamageFlashing ? GetDamageFlashColor(critter) : Color.White;
            var key = new CritterArtworkKey(sprite, flashSprite, critter.Species, _mapView,
                WithSpriteBrightness(damage, brightness), damage,
                EconomyMapView ? _warTypeHoverTints.GetValueOrDefault(critter.Id, SettlementCritterColor(critter))
                    : _mapView is MapView.Nutrient ? _warTypeHoverTints.GetValueOrDefault(critter.Id, Color.White) : Color.White,
                sprite is null ? WithSpriteBrightness(GetCritterColor(critter), brightness) : Color.White,
                critter.IsDamageFlashing, brightness < 1f, EconomyMapView && IsSettlementCritter(critter));
            if (!_critterArtworkSlots3D.TryGetValue(key, out var slot))
            {
                if (_critterArtworkSlots3D.Count >= AtlasCapacity3D) continue;
                slot = _critterArtworkSlots3D.Count;
                _critterArtworkSlots3D.Add(key, slot);
                _newCritterArtwork3D.Add((critter, brightness, slot));
            }
            _frameCritterArtwork3D[index] = slot;
        }
        if (_newCritterArtwork3D.Count == 0) return;
        _critterArtworkAtlas3D ??= new RenderTarget2D(GraphicsDevice, AtlasSize3D, AtlasSize3D,
            false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        var targets = GraphicsDevice.GetRenderTargets();
        var viewport = GraphicsDevice.Viewport;
        _drawing3DAtlas = true;
        try
        {
            GraphicsDevice.SetRenderTarget(_critterArtworkAtlas3D);
            // Overwrite recycled cells, including their transparent pixels.
            _spriteBatch!.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.PointClamp);
            foreach (var item in _newCritterArtwork3D)
                _spriteBatch.Draw(_pixel!, CritterArtworkBounds3D(item.Slot), Color.Transparent);
            _spriteBatch.End();
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            foreach (var item in _newCritterArtwork3D)
                DrawCritter(item.Critter, item.Slot % AtlasColumns3D, item.Slot / AtlasColumns3D, item.Brightness);
            _spriteBatch.End();
        }
        finally
        {
            _drawing3DAtlas = false;
            GraphicsDevice.SetRenderTargets(targets);
            GraphicsDevice.Viewport = viewport;
        }
    }
}
