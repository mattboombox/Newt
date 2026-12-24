using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly HashSet<GridPosition> _springSourceTiles = [];

    private void RefreshSpringSourceTiles()
    {
        _springSourceTiles.Clear();
        var sources = _world.SpringSources;
        for (var i = 0; i < sources.Count; i++) _springSourceTiles.Add(sources[i].Position);
    }

    private void AddSpringSpray3D(GridPosition tile, int x, int y, float surface, Color water, double seconds)
    {
        var phase = (tile.X * 0.37 + tile.Y * 0.23) % 1;
        for (var drop = 0; drop < 6; drop++)
        {
            var age = WeatherVisuals.WaterfallDropAge(seconds, phase, drop);
            var spread = Math.Clamp(age / 0.73f, 0, 1);
            var angle = drop * MathHelper.TwoPi / 6 + (float)phase;
            var across = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            var center = new Vector3(x + 0.5f, surface + 0.02f + WeatherVisuals.SpringRise(age), y + 0.5f)
                + across * (spread * 0.12f);
            var halfHeight = age < 0.73f ? 0.035f : 0.012f;
            var halfWidth = age < 0.73f ? 0.020f : 0.032f;
            var lower = center - Vector3.Up * Math.Min(halfHeight, center.Y - surface);
            var upper = center + Vector3.Up * halfHeight;
            var color = Color.Lerp(water, new Color(215, 240, 251), age < 0.73f ? 0.70f : 0.35f);
            var a = new VertexPositionColor(WorldPoint3D(lower - across * halfWidth, tile), color);
            var b = new VertexPositionColor(WorldPoint3D(lower + across * halfWidth, tile), color);
            var c = new VertexPositionColor(WorldPoint3D(upper + across * halfWidth, tile), color);
            var d = new VertexPositionColor(WorldPoint3D(upper - across * halfWidth, tile), color);
            _terrainVertices3D.Add(a); _terrainVertices3D.Add(b); _terrainVertices3D.Add(c);
            _terrainVertices3D.Add(a); _terrainVertices3D.Add(c); _terrainVertices3D.Add(d);
        }
    }

    private void DrawSpringSpray2D(GridPosition tile, int originX, int originY, Color water, double seconds)
    {
        if (_view3D || _drawing3DAtlas || !_springSourceTiles.Contains(tile) || IsIce3D(tile)) return;
        var phase = (tile.X * 0.37 + tile.Y * 0.23) % 1;
        var size = Math.Max(1, TileSize / 16);
        var color = Color.Lerp(water, new Color(215, 240, 251), 0.70f);
        for (var drop = 0; drop < 6; drop++)
        {
            var age = WeatherVisuals.WaterfallDropAge(seconds, phase, drop);
            var spread = (drop % 3 - 1) * age * 0.12f;
            var px = originX + (int)((0.5f + spread) * TileSize);
            var py = originY + (int)((0.5f - WeatherVisuals.SpringRise(age)) * TileSize);
            _spriteBatch!.Draw(_pixel!, new Rectangle(px, py, size, size), color);
        }
    }
}
