using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private void DrawTileInspection(int x, int y, GridPosition? position)
    {
        if (position is not { } tile)
        {
            DrawHudLines(x, y, "TILE", "Move the pointer over the map");
            return;
        }
        var lines = GetTileInspectionLines(tile);
        DrawHudLines(x, y, lines[0]);
        var available = Math.Max(1, GraphicsDevice.Viewport.Width / 5 - HudPadding * 2);
        for (var i = 1; i < lines.Length; i++)
        {
            var scale = i == 1 ? Math.Min(1f, Math.Max(1, available - 24) /
                Math.Max(1, _hudFont!.MeasureString(lines[i]).X)) : 1f;
            _spriteBatch!.DrawString(_hudFont!, lines[i], new Vector2(x, y + i * 17),
                UiText, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
            if (i == 1)
            {
                var iconX = x + (int)MathF.Ceiling(_hudFont!.MeasureString(lines[i]).X * scale) + 6;
                DrawTileInspectionIcon(tile, new Rectangle(iconX, y + 17, 16, 16));
            }
        }
    }

    private void DrawTileInspectionIcon(GridPosition tile, Rectangle bounds)
    {
        if (IsGasNavigationTile(tile))
        {
            _spriteBatch!.Draw(_pixel!, bounds, GiantSurfaceColor(tile));
            return;
        }
        var temperature = _world.GetTemperatureBand(tile);
        var color = GetTileColor(tile, UnfrozenBedTerrain(tile), _world.GetBiome(tile), temperature, useMapView: false);
        if (_world.GetSurfaceCover(tile) is SurfaceCover.Lava)
        {
            _spriteBatch!.Draw(_pixel!, bounds, color);
            return;
        }
        var water = _world.GetSurfaceWater(tile);
        if (IsIce3D(tile)) color = Color.Lerp(color, GetTerrainColor(Terrain.Ice, temperature), 210f / 255);
        else if (water is SurfaceWaterKind.FreshwaterLake)
            color = Color.Lerp(color, WaterSurfaceColor(tile), WaterSurfaceTintAlpha3D / 255f);
        else if (WaterElevation3D(tile) is { } surface && _world.GetElevation(tile) < surface)
            color = Color.Lerp(color, WaterSurfaceColor(tile), WaterSurfaceTintAlpha3D / 255f);
        _spriteBatch!.Draw(_pixel!, bounds, color);
        if (water is SurfaceWaterKind.River)
            DrawConnectionInspectionIcon(_world.GetRiverConnections(tile), bounds, GetSurfaceWaterColor(water));
    }

    private void DrawConnectionInspectionIcon(RiverConnection connections, Rectangle bounds, Color color)
    {
        var width = Math.Max(1, bounds.Width / 3);
        var centerX = bounds.X + bounds.Width / 2;
        var centerY = bounds.Y + bounds.Height / 2;
        _spriteBatch!.Draw(_pixel!, new Rectangle(centerX - width / 2, centerY - width / 2, width, width), color);
        DrawRiverConnections(connections, bounds.X, bounds.Y, centerX, centerY, width, color, bounds.Width);
    }
}
