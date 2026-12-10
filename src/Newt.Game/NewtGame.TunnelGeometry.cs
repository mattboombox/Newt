using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private Texture2D? _openTunnelSprite3D;
    private float[] _tunnelRoofProfile = [];

    private void PrepareOpenTunnelSprite3D(Texture2D sprite)
    {
        var pixels = new Color[sprite.Width * sprite.Height];
        sprite.GetData(pixels);
        _tunnelRoofProfile = new float[sprite.Width];
        for (var x = 0; x < sprite.Width; x++)
        for (var y = 0; y < sprite.Height; y++)
        {
            var i = y * sprite.Width + x;
            var pixel = pixels[i];
            if (pixel.A == 0 || Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) > 90) continue;
            _tunnelRoofProfile[x] = Math.Max(_tunnelRoofProfile[x],
                (sprite.Height - y) / (float)sprite.Height * ThreeDGeometry.TunnelHeight);
            pixels[i] = Color.Transparent;
        }
        _openTunnelSprite3D = new Texture2D(GraphicsDevice, sprite.Width, sprite.Height);
        _openTunnelSprite3D.SetData(pixels);
    }

    private (RoadTunnelEntrance Mouth, GridPosition Direction, int Index, int Count)? TunnelSection3D(GridPosition tile)
    {
        var mouths = _world.GetRoadTunnelPathEntrances(tile);
        if (mouths.Count == 0) return null;
        var mouth = mouths[0];
        var route = ThreeDGeometry.TunnelRoute(_world, mouth);
        var index = Array.IndexOf(route, tile);
        if (index < 1 || index >= route.Length - 1) return null;
        return (mouth, ThreeDGeometry.DirectionToNeighbor(_world, tile, route[index + 1]), index, route.Length - 1);
    }

    private bool AddHollowTunnelColumn3D(GridPosition tile, float height, Color color, List<VertexPositionColor> vertices)
    {
        var mapTile = MapTile3D(tile.X, tile.Y);
        if (_tunnelRoofProfile.Length == 0 || TunnelSection3D(mapTile) is not { } section) return false;
        var alongX = section.Direction.X != 0;
        var sign = alongX ? section.Direction.X : section.Direction.Y;
        var f0 = ThreeDGeometry.TunnelFloor(_world, section.Mouth, (section.Index - 0.5f) / section.Count);
        var f1 = ThreeDGeometry.TunnelFloor(_world, section.Mouth, (section.Index + 0.5f) / section.Count);
        if (sign < 0) (f0, f1) = (f1, f0);
        var scale0 = ThreeDGeometry.TunnelOpeningHeight(_world, mapTile, f0) / ThreeDGeometry.TunnelHeight;
        var scale1 = ThreeDGeometry.TunnelOpeningHeight(_world, mapTile, f1) / ThreeDGeometry.TunnelHeight;
        for (var i = 0; i < _tunnelRoofProfile.Length; i++)
        {
            var left = i / (float)_tunnelRoofProfile.Length;
            var right = (i + 1f) / _tunnelRoofProfile.Length;
            var roof = _tunnelRoofProfile[i];
            if (roof <= 0) Solid(left, right, 0, 0, height, height);
            else
            {
                Solid(left, right, 0, 0, f0, f1);
                Solid(left, right, f0 + roof * scale0, f1 + roof * scale1, height, height);
            }
        }
        return true;

        Vector3 Point(float across, float along, float up) => WorldPoint3D(alongX
            ? new(tile.X + along, up, tile.Y + across)
            : new Vector3(tile.X + across, up, tile.Y + along), tile);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shade)
        {
            var tint = new Color(color.ToVector3() * shade);
            vertices.AddRange([new(a, tint), new(b, tint), new(c, tint), new(a, tint), new(c, tint), new(d, tint)]);
        }

        void Solid(float left, float right, float bottom0, float bottom1, float top0, float top1)
        {
            var a = Point(left, 0, bottom0); var b = Point(right, 0, bottom0);
            var c = Point(right, 1, bottom1); var d = Point(left, 1, bottom1);
            var e = Point(left, 0, top0); var f = Point(right, 0, top0);
            var g = Point(right, 1, top1); var h = Point(left, 1, top1);
            Quad(e, f, g, h, 1); Quad(a, d, c, b, 0.5f);
            Quad(a, b, f, e, 0.68f); Quad(d, c, g, h, 0.8f);
            Quad(a, d, h, e, 0.6f); Quad(b, c, g, f, 0.75f);
        }
    }

    private bool InsideTunnel3D(Vector3 local, float clearance = 0)
    {
        if (!ContainsTile3D((int)MathF.Floor(local.X), (int)MathF.Floor(local.Z))) return false;
        var tile = MapTile3D((int)MathF.Floor(local.X), (int)MathF.Floor(local.Z));
        if (TunnelSection3D(tile) is not { } section || _tunnelRoofProfile.Length == 0) return false;
        var alongX = section.Direction.X != 0;
        var along = alongX ? local.X - MathF.Floor(local.X) : local.Z - MathF.Floor(local.Z);
        var across = alongX ? local.Z - MathF.Floor(local.Z) : local.X - MathF.Floor(local.X);
        var sign = alongX ? section.Direction.X : section.Direction.Y;
        var floor = ThreeDGeometry.TunnelFloor(_world, section.Mouth,
            (section.Index - 0.5f + (sign > 0 ? along : 1 - along)) / section.Count);
        var index = Math.Clamp((int)(across * _tunnelRoofProfile.Length), 0, _tunnelRoofProfile.Length - 1);
        var scale = ThreeDGeometry.TunnelOpeningHeight(_world, tile, floor) / ThreeDGeometry.TunnelHeight;
        return local.Y > floor + clearance && local.Y < floor + _tunnelRoofProfile[index] * scale - clearance;
    }
}
