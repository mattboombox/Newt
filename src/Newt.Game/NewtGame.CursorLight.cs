using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly Dictionary<GridPosition, Vector2> _cursorLightTiles = [];
    private readonly List<VertexPositionColor> _cursorLightVertices = new(600);
    private VertexPositionColor[] _cursorLightBuffer = [];

    private bool CursorLightPointerOverUi()
    {
        if (_setupMenuOpen) return true;
        var mouse = Mouse.GetState();
        if(IsPointerOverCommandPanel(mouse.Position))return true;
        return mouse.X < 0 || mouse.X >= GraphicsDevice.Viewport.Width || mouse.Y < 0 || mouse.Y >= MapViewportHeight ||
            IsPointerOverMapViewChart(mouse) || IsPointerOverWarCharts(mouse) ||
            (!_hudHidden && IsPointerOverToolMenu(mouse)) ||
            IsPointerOverCritterpedia(mouse) ||
            (PopulationChartVisible && _populationUiBounds.Contains(mouse.Position)) ||
            (MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position)) ||
            (WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position)) ||
            (_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position));
    }

    private void PrepareCursorLight3D(GridPosition? hovered)
    {
        _cursorLightTiles.Clear();
        if (!_view3D || IsWalkingCamera || MapViewActive || _systemViewOpen || _galaxyViewOpen ||
            _capturingScreenShot || _capturingSystemPreview || _drawingSystemDeparture || hovered is not { } origin) return;
        for (var dy = -2; dy <= 2; dy++)
        for (var dx = -2; dx <= 2; dx++)
        {
            var tile = IsPlanetoid3D
                ? PlanetoidLayout.Offset(origin, dx, dy, PlanetoidLayout.FaceSize(_world.Width))
                : new GridPosition(_world.Body is WorldBody.Nexus || _mapShape is WorldMapShape.Board
                    ? origin.X + dx : ThreeDGeometry.WrapTile(origin.X + dx, _world.Width), origin.Y + dy);
            if (!_world.Contains(tile) || !ContainsTile3D(tile.X, tile.Y)) continue;
            var offset = new Vector2(dx, dy);
            // Tiny wrapped worlds can map several offsets onto the same tile.
            if (!_cursorLightTiles.TryGetValue(tile, out var previous) || offset.LengthSquared() < previous.LengthSquared())
                _cursorLightTiles[tile] = offset;
        }
    }

    private float CursorLitBrightness(GridPosition tile, float brightness) =>
        brightness < ThreeDGeometry.CursorLightBrightness && _cursorLightTiles.TryGetValue(tile, out var offset)
            ? brightness + ThreeDGeometry.CursorLightBoost(brightness, offset.LengthSquared()) : brightness;

    private void DrawCursorGroundLight3D(Matrix view, Matrix projection, float daylight, Vector3 sunDirection)
    {
        _cursorLightVertices.Clear();
        foreach (var (tile, offset) in _cursorLightTiles)
        {
            if (_world.IsMoltenTile(tile) || _world.GetSurfaceCover(tile) is SurfaceCover.Lava) continue;
            var brightness = UsePlanetoidDaylight3D ? PlanetoidTileBrightness3D(tile, sunDirection) : daylight;
            if (brightness >= ThreeDGeometry.CursorLightBrightness) continue;
            var water = WaterElevation3D(tile);
            var height = Math.Max(TileHeight3D(tile), ThreeDGeometry.ColumnHeight(water ?? _world.GetElevation(tile)))
                + (IsIce3D(tile) ? 0.045f : 0.016f);
            Color color;
            if (_world.IsGasGiant)
            {
                var (r, g, b) = StoneColors.SampleAtmosphere(_world, tile);
                color = new Color(r, g, b);
            }
            else color = TerrainColumnColor3D(tile);
            var renderX = !HasCurvedSurface3D && _world.Body is not WorldBody.Nexus && _mapShape is not WorldMapShape.Board
                ? tile.X + MathF.Round((_focus3D.X - tile.X) / _world.Width) * _world.Width : tile.X;
            VertexPositionColor Vertex(float x, float z)
            {
                var dx = offset.X + x - 0.5f;
                var dz = offset.Y + z - 0.5f;
                var boost = ThreeDGeometry.CursorLightBoost(brightness, dx * dx + dz * dz);
                return new(WorldPoint3D(new Vector3(renderX + x, height, tile.Y + z), tile),
                    new Color(color.ToVector3() * boost));
            }
            // Subdivide the small footprint for a soft falloff without rebuilding terrain chunks.
            for (var z = 0; z < 2; z++)
            for (var x = 0; x < 2; x++)
            {
                var a = Vertex(x * 0.5f, z * 0.5f);
                var b = Vertex((x + 1) * 0.5f, z * 0.5f);
                var c = Vertex((x + 1) * 0.5f, (z + 1) * 0.5f);
                var d = Vertex(x * 0.5f, (z + 1) * 0.5f);
                _cursorLightVertices.Add(a); _cursorLightVertices.Add(b); _cursorLightVertices.Add(c);
                _cursorLightVertices.Add(a); _cursorLightVertices.Add(c); _cursorLightVertices.Add(d);
            }
        }
        if (_cursorLightVertices.Count == 0) return;
        if (_cursorLightBuffer.Length < _cursorLightVertices.Count)
            _cursorLightBuffer = new VertexPositionColor[_cursorLightVertices.Count];
        _cursorLightVertices.CopyTo(_cursorLightBuffer);
        _projectileEffect3D ??= new BasicEffect(GraphicsDevice) { VertexColorEnabled = true };
        _projectileEffect3D.World = Matrix.Identity;
        _projectileEffect3D.View = view;
        _projectileEffect3D.Projection = projection;
        _projectileEffect3D.DiffuseColor = Vector3.One;
        var blend = GraphicsDevice.BlendState;
        var depth = GraphicsDevice.DepthStencilState;
        var rasterizer = GraphicsDevice.RasterizerState;
        try
        {
            GraphicsDevice.SetVertexBuffer(null);
            GraphicsDevice.BlendState = BlendState.Additive;
            GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            GraphicsDevice.RasterizerState = RasterizerState.CullNone;
            foreach (var pass in _projectileEffect3D.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, _cursorLightBuffer, 0, _cursorLightVertices.Count / 3);
            }
        }
        finally
        {
            GraphicsDevice.BlendState = blend;
            GraphicsDevice.DepthStencilState = depth;
            GraphicsDevice.RasterizerState = rasterizer;
        }
    }
}
