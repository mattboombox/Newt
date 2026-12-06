using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color EconomyFoodColor = new(110, 210, 110);
    private static readonly Color EconomyWoodColor = new(190, 135, 80);
    private static readonly Color EconomyUpkeepColor = new(240, 95, 85);
    private GridPosition? EconomyHoveredVillage => _mapView is MapView.Economy &&
        !_settlementHoverFromPopulationChart && _hoveredSettlement is { } owner &&
        _world.GetApeStructure(owner) is ApeStructureKind.Village ? owner : null;

    private void DrawEconomyLabels()
    {
        if (EconomyHoveredVillage is not { } village || _spriteBatch is null || _pixel is null ||
            _hudFont is null || FoldingPlanetoid) return;
        var matrices = _view3D ? Matrices3D() : default;
        var labels = new List<(GridPosition Tile, string Text, Color Tint)>();
        foreach (var district in _world.GetApeVillageResidentialDistricts(village))
            labels.Add((district, $"+{SimulationWorld.ApeResidentialDistrictTax}", Color.Gold));
        for (var index = 0; index < _world.CritterCount; index++)
        {
            var critter = _world.GetCritter(index);
            if (critter.IsHeld || _world.GetSettlementMemberHome(critter.Id) != village) continue;
            if (critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)
            {
                labels.Add((critter.Position, _world.GetApeTraderCarriedWealth(critter.Id).ToString(), Color.Gold));
                continue;
            }
            var upkeep = _world.GetCritterWealthUpkeep(critter.Id);
            if (upkeep == 0) continue;
            labels.Add((critter.Position, $"-{upkeep}", EconomyUpkeepColor));
        }
        foreach (var label in labels)
        {
            Vector2 position;
            if (_view3D)
            {
                var tile = label.Tile;
                var x = tile.X + 0.5f;
                if (!HasCurvedSurface3D && _world.Body is not WorldBody.Nexus)
                    x += MathF.Round((_focus3D.X - x) / _world.Width) * _world.Width;
                var height = TileHeight3D(tile);
                if (WaterElevation3D(tile) is { } surface)
                    height = Math.Max(height, ThreeDGeometry.ColumnHeight(surface));
                var local = new Vector3(x, height, tile.Y + 0.5f);
                var ground = WorldPoint3D(local);
                if (HasCurvedSurface3D && Vector3.Dot(Matrix.Invert(matrices.View).Translation - ground,
                    SurfaceUp3D(local.X, local.Z)) <= 0) continue;
                var projected = Viewport3D().Project(WorldPoint3D(local + Vector3.Up * 1.55f),
                    matrices.Projection, matrices.View, Matrix.Identity);
                if (projected.Z is < 0 or > 1) continue;
                position = new(projected.X, projected.Y);
            }
            else
            {
                var location = MapLocation2D(label.Tile);
                position = new(MapOffsetX + (WrappedScreenX(location.X) + 0.5f) * TileSize,
                    MapOffsetY + (location.Y - _cameraY) * TileSize - 3);
            }
            if (position.X < 0 || position.X >= GraphicsDevice.Viewport.Width ||
                position.Y < 0 || position.Y >= MapViewportHeight) continue;
            var text = label.Text;
            var size = _hudFont.MeasureString(text);
            var origin = position - new Vector2(size.X / 2, size.Y);
            _spriteBatch.Draw(_pixel, new Rectangle((int)origin.X - 3, (int)origin.Y - 1,
                (int)MathF.Ceiling(size.X) + 6, (int)MathF.Ceiling(size.Y) + 2), MenuBackgroundColor * 0.9f);
            _spriteBatch.DrawString(_hudFont, text, origin, label.Tint);
        }
    }

    private void DrawEconomyHover()
    {
        if (EconomyHoveredVillage is not { } village || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var taxes = _world.GetApeVillageTaxIncome(village);
        var wages = _world.GetApeVillageWages(village);
        string[] lines =
        [
            _world.GetApeSettlementName(village),
            $"Food {_world.GetApeVillageFood(village)}/{_world.GetApeVillageFoodCapacity(village)}   Production +{_world.GetApeVillageFoodPerMinute(village):0.#}/min",
            $"Wood {_world.GetApeVillageWood(village)}/{_world.GetApeVillageWoodCapacity(village)}   Production +{_world.GetApeVillageWoodPerMinute(village):0.#}/min",
            $"Wealth {_world.GetApeVillageWealth(village)}/{SimulationWorld.ApeVillageWealthCapacity}   Net {taxes - wages:+0;-0;0}/min",
            $"Taxes +{taxes}/min   Upkeep -{wages}/min",
        ];
        var width = (int)MathF.Ceiling(lines.Max(line => _hudFont.MeasureString(line).X)) + 20;
        var height = lines.Length * 19 + 14;
        var mouse = Mouse.GetState();
        var bounds = new Rectangle(Math.Clamp(mouse.X + 16, 0, Math.Max(0, GraphicsDevice.Viewport.Width - width)),
            Math.Clamp(mouse.Y + 20, 0, Math.Max(0, MapViewportHeight - height)), width, height);
        _spriteBatch.Draw(_pixel, bounds, MenuBackgroundColor);
        _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), Color.Gold);
        for (var row = 0; row < lines.Length; row++)
        {
            var position = new Vector2(bounds.X + 10, bounds.Y + 7 + row * 19);
            if (row == 4)
            {
                var taxText = $"Taxes +{taxes}/min   ";
                _spriteBatch.DrawString(_hudFont, taxText, position, Color.Gold);
                _spriteBatch.DrawString(_hudFont, $"Upkeep -{wages}/min",
                    position + new Vector2(_hudFont.MeasureString(taxText).X, 0), EconomyUpkeepColor);
                continue;
            }
            _spriteBatch.DrawString(_hudFont, lines[row], position,
                row switch { 1 => EconomyFoodColor, 2 => EconomyWoodColor, 3 => Color.Gold, _ => Color.White });
        }
    }
}
