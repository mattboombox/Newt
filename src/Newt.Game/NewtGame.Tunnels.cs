using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color TunnelOpeningColor = new(12, 12, 14);
    private static readonly Color TunnelArchColor = new(155, 155, 150);
    private readonly List<(GridPosition Tile, VertexPositionColorTexture[] Vertices)> _tunnelSpriteFaces3D = [];

    private GridPosition TunnelFaceDirection(RoadTunnelEntrance mouth) => ThreeDGeometry.TunnelOpeningDirection(_world, mouth);

    private void DrawTunnelEntrances2D(int screenX, int screenY, GridPosition tile)
    {
        foreach (var mouth in _world.GetRoadTunnelEntrances(tile))
        {
            var direction = TunnelFaceDirection(mouth);
            var size = Math.Max(2, TileSize / 2);
            var centerX = MapOffsetX + (screenX + 0.5f + direction.X * 0.25f) * TileSize;
            var centerY = MapOffsetY + (screenY + 0.5f + direction.Y * 0.25f) * TileSize;
            DrawTunnelArchSprite(new((int)centerX - size / 2, (int)centerY - size / 2, size, size));
        }
    }

    private void DrawTunnelArchSprite(Rectangle bounds)
    {
        if (TryDrawBuildingSprite("tunnel-entrance", bounds)) return;
        var border = Math.Max(1, bounds.Width / 8);
        var shoulder = Math.Max(1, bounds.Height / 4);
        var outer = new Rectangle(bounds.X, bounds.Y + shoulder, bounds.Width, bounds.Height - shoulder);
        _spriteBatch!.Draw(_pixel!, outer, TunnelArchColor);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + border, bounds.Y, Math.Max(1, bounds.Width - 2 * border), shoulder), TunnelArchColor);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + border, bounds.Y + shoulder,
            Math.Max(1, bounds.Width - 2 * border), Math.Max(1, bounds.Height - shoulder)), TunnelOpeningColor);
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + 2 * border, bounds.Y + border,
            Math.Max(1, bounds.Width - 4 * border), Math.Max(1, shoulder)), TunnelOpeningColor);
    }

    private void AddTunnelEntrances3D(GridPosition tile, int x, int y)
    {
        foreach (var mouth in _world.GetRoadTunnelEntrances(tile))
        {
            var direction = TunnelFaceDirection(mouth);
            var floor = ThreeDGeometry.TunnelFloor(_world, mouth, 0.5f / (mouth.Length + 1));
            var openingHeight = ThreeDGeometry.TunnelOpeningHeight(_world, mouth.Mountain, floor);
            if (_buildingSprites.ContainsKey("tunnel-entrance"))
            {
                var a = new VertexPositionColorTexture(Point(0, 0, 0.01f), Color.White, new(0, 1));
                var b = new VertexPositionColorTexture(Point(1, 0, 0.01f), Color.White, new(1, 1));
                var c = new VertexPositionColorTexture(Point(1, 1, 0.01f), Color.White, new(1, 0));
                var d = new VertexPositionColorTexture(Point(0, 1, 0.01f), Color.White, new(0, 0));
                _tunnelSpriteFaces3D.Add((tile, [a, b, c, a, c, d]));
                continue;
            }
            const float height = 1f;
            const int strips = 12;
            for (var i = 0; i < strips; i++)
            {
                var left = 0.18f + i * 0.64f / strips;
                var right = left + 0.64f / strips;
                var arc = MathF.Sqrt(Math.Max(0, 1 - MathF.Pow((i + 0.5f) / strips * 2 - 1, 2)));
                var top = height * (0.65f + 0.35f * arc);
                Quad(left, 0, right, top, TunnelArchColor, 0.006f);
                if (i > 0 && i < strips - 1)
                    Quad(left, 0, right, Math.Max(0.05f, top - 0.08f), TunnelOpeningColor, 0.009f);
            }

            void Quad(float left, float bottom, float right, float top, Color color, float offset)
            {
                var a = Point(left, bottom, offset);
                var b = Point(right, bottom, offset);
                var c = Point(right, top, offset);
                var d = Point(left, top, offset);
                _terrainVertices3D.AddRange([new(a, color), new(b, color), new(c, color), new(a, color), new(c, color), new(d, color)]);
            }

            Vector3 Point(float across, float up, float offset)
            {
                var point = direction.X != 0
                    ? new Vector3(x + (direction.X > 0 ? 1 + offset : -offset), floor + up * openingHeight, y + across)
                    : new Vector3(x + across, floor + up * openingHeight, y + (direction.Y > 0 ? 1 + offset : -offset));
                return WorldPoint3D(point, new(x, y));
            }
        }
    }

    private void DrawTunnelSprites3D(float brightness, Vector3 sunDirection)
    {
        if (!_buildingSprites.TryGetValue("tunnel-entrance", out var sprite) || _cutoutEffect3D is null) return;
        _cutoutEffect3D.Texture = RadOverlaySprite(_openTunnelSprite3D ?? sprite);
        if(RadiationMapView)
        {
            _cutoutEffect3D.Alpha=0.65f;
            GraphicsDevice.BlendState=BlendState.NonPremultiplied;
            GraphicsDevice.DepthStencilState=DepthStencilState.DepthRead;
        }
        foreach (var face in _tunnelSpriteFaces3D)
        {
            _cutoutEffect3D.DiffuseColor = MapViewActive ? Vector3.One : new Vector3(
                UsePlanetoidDaylight3D ? PlanetoidTileBrightness3D(face.Tile, sunDirection) : brightness);
            foreach (var pass in _cutoutEffect3D.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, face.Vertices, 0, 2);
            }
        }
        _cutoutEffect3D.DiffuseColor = Vector3.One;
        _cutoutEffect3D.Alpha=1;
        if(RadiationMapView)
        {
            GraphicsDevice.BlendState=BlendState.Opaque;
            GraphicsDevice.DepthStencilState=DepthStencilState.Default;
        }
    }
}
