using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private sealed record LightningBolt3D(Vector3[] Points, double BornAt);
    private readonly List<LightningBolt3D> _lightningBolts3D = [];
    private sealed record LightningBolt2D(Vector3[] Points, float GroundHeight, double BornAt);
    private readonly List<LightningBolt2D> _lightningBolts2D = [];
    private double _nextLightningAt;
    private uint _lightningSequence;
    private readonly List<VertexPositionColor> _lightningGlowVertices = [];

    private void ResetLightning()
    {
        _lightningBolts3D.Clear();
        _lightningBolts2D.Clear();
        _lightningSequence = (uint)_seed ^ (uint)(_seed >> 32) ^ 0xB017A;
        _nextLightningAt = _environmentAnimationSeconds + LightningVisuals.NextDelay(_lightningSequence);
    }

    private void UpdateLightning()
    {
        var seconds = _environmentAnimationSeconds;
        _lightningBolts3D.RemoveAll(bolt => seconds - bolt.BornAt >= LightningVisuals.Lifetime);
        _lightningBolts2D.RemoveAll(bolt => seconds - bolt.BornAt >= LightningVisuals.Lifetime);
        if (!_view3D || _paused || !IsActive || !AtmosphereSettings.HasLiquidWater(_world.Atmosphere) || seconds < _nextLightningAt) return;
        var seed = WeatherVisuals.Hash(++_lightningSequence);
        // Retry promptly if no eligible cloud has a visible ground target yet.
        _nextLightningAt = seconds + 1;
        if (_precipitationEmitters3D.Count == 0) return;
        var (view, projection) = Matrices3D();
        var viewProjection = view * projection;
        var start = (int)(seed % (uint)_precipitationEmitters3D.Count);
        for (var i = 0; i < _precipitationEmitters3D.Count; i++)
        {
            var (source, cloudSeed) = _precipitationEmitters3D[(start + i) % _precipitationEmitters3D.Count];
            if (!LightningVisuals.CanStrike(CloudKind.Moist, cloudSeed)) continue;
            var local = LocalPoint3D(source);
            if (!ContainsTile3D((int)MathF.Floor(local.X), (int)MathF.Floor(local.Z))) continue;
            var tile = MapTile3D((int)MathF.Floor(local.X), (int)MathF.Floor(local.Z));
            if (_world.Body is WorldBody.Nexus && !_nexusCloudFootprint3D[tile.Y * _world.Width + tile.X]) continue;
            // Lightning is independent of rain eligibility: deserts remain valid targets.
            var height = Math.Max(TileHeight3D(tile), ThreeDGeometry.ColumnHeight(WaterElevation3D(tile) ?? _world.GetElevation(tile))) + 0.035f;
            var ground = WorldPoint3D(new(local.X, height, local.Z), tile);
            var clip = Vector4.Transform(new Vector4(ground, 1), viewProjection);
            if (clip.W <= 0 || clip.Z < 0 || clip.Z > clip.W ||
                Math.Abs(clip.X) > clip.W * 0.95f || Math.Abs(clip.Y) > clip.W * 0.95f) continue;
            if (Vector3.Dot(source - ground, SurfaceUp3D(local.X, local.Z)) <= 0 ||
                !Volcanism.CreateLightningStrike(_world, tile)) continue;
            var points = LightningVisuals.Bolt(Numerics(source), Numerics(ground), seed).Select(Framework).ToArray();
            _lightningBolts3D.Add(new(points, seconds));
            _nextLightningAt = seconds + LightningVisuals.NextDelay(seed);
            break;
        }
    }

    private void StrikeLightningAt(GridPosition tile)
    {
        if (!_world.Contains(tile)) return;
        var height = Math.Max(TileHeight3D(tile), ThreeDGeometry.ColumnHeight(WaterElevation3D(tile) ?? _world.GetElevation(tile))) + 0.035f;
        var seed = WeatherVisuals.Hash(++_lightningSequence);
        Volcanism.CreateLightningStrike(_world, tile);
        if (_view3D)
        {
            var x = tile.X + 0.5f;
            var y = tile.Y + 0.5f;
            if (!HasCurvedSurface3D) x += MathF.Round((_focus3D.X - x) / _world.Width) * _world.Width;
            var source = WorldPoint3D(new(x, LightningVisuals.ToolSourceHeight, y), tile);
            var target = WorldPoint3D(new(x, height, y), tile);
            var points = LightningVisuals.Bolt(Numerics(source), Numerics(target), seed).Select(Framework).ToArray();
            if (_lightningBolts3D.Count >= 32) _lightningBolts3D.RemoveAt(0);
            _lightningBolts3D.Add(new(points, _environmentAnimationSeconds));
        }
        else
        {
            var map = MapLocation2D(tile);
            var points = LightningVisuals.Bolt(new(map.X + 0.5f, map.Y + 0.5f, LightningVisuals.ToolSourceHeight),
                new(map.X + 0.5f, map.Y + 0.5f, height), seed).Select(Framework).ToArray();
            if (_lightningBolts2D.Count >= 32) _lightningBolts2D.RemoveAt(0);
            _lightningBolts2D.Add(new(points, height, _environmentAnimationSeconds));
        }
    }

    private void DrawLightning2D()
    {
        if (_spriteBatch is null || _pixel is null) return;
        foreach (var bolt in _lightningBolts2D)
        {
            var strength = LightningVisuals.Intensity(_environmentAnimationSeconds - bolt.BornAt);
            var shift = WrapsMapX ? MathF.Round((_cameraX + GraphicsDevice.Viewport.Width / (2f * TileSize) -
                bolt.Points[^1].X) / MapWidth2D) * MapWidth2D : 0;
            for (var i = 1; i < bolt.Points.Length; i++)
            {
                var a = Screen(bolt.Points[i - 1]);
                var b = Screen(bolt.Points[i]);
                var delta = b - a;
                var angle = MathF.Atan2(delta.Y, delta.X);
                Line(5, new Color(150, 185, 255) * (strength * 0.12f));
                Line(3, new Color(195, 215, 255) * (strength * 0.3f));
                Line(1, Color.White * strength);

                void Line(float width, Color color) => _spriteBatch.Draw(_pixel, a, null, color, angle,
                    new Vector2(0, 0.5f), new Vector2(delta.Length(), width), SpriteEffects.None, 0);
            }

            Vector2 Screen(Vector3 point) => new(MapOffsetX + (point.X + shift - _cameraX) * TileSize,
                MapOffsetY + (point.Y - _cameraY - (point.Z - bolt.GroundHeight)) * TileSize);
        }
    }

    private DepthStencilState? _lightningTerrainMask3D;
    private DepthStencilState? _lightningCloudOverlay3D;
    private BlendState? _lightningDepthOnlyBlend3D;

    private void DrawLightning3D(Matrix view, Matrix projection, bool depthMaskOnly = false)
    {
        if (_lightningBolts3D.Count == 0) return;
        _projectileEffect3D ??= new BasicEffect(GraphicsDevice) { VertexColorEnabled = true };
        _projectileEffect3D.World = Matrix.Identity;
        _projectileEffect3D.View = view;
        _projectileEffect3D.Projection = projection;
        _projectileEffect3D.DiffuseColor = Vector3.One;
        var camera = Matrix.Invert(view);
        _lightningGlowVertices.Clear();
        foreach (var bolt in _lightningBolts3D)
        {
            var strength = LightningVisuals.Intensity(_environmentAnimationSeconds - bolt.BornAt);
            for (var i = 1; i < bolt.Points.Length; i++)
            {
                var a = bolt.Points[i - 1];
                var b = bolt.Points[i];
                var mid = (a + b) * 0.5f;
                var side = Vector3.Cross(b - a, camera.Translation - mid);
                if (side.LengthSquared() < 0.000001f) side = camera.Right;
                side.Normalize();
                var clip = Vector4.Transform(new Vector4(mid, 1), view * projection);
                var pixel = Math.Max(0.002f, 2 * Math.Abs(clip.W) / (GraphicsDevice.Viewport.Height * Math.Abs(projection.M22)));
                AddRibbon(a, b, side * pixel * 4, new Color(150, 185, 255) * (strength * 0.10f));
                AddRibbon(a, b, side * pixel * 2, new Color(195, 215, 255) * (strength * 0.22f));
                AddRibbon(a, b, side * pixel * 0.5f, Color.White * strength);
            }
        }
        // Record only pixels visible against terrain before clouds replace depth.
        // The overlay then ignores cloud depth while retaining terrain occlusion.
        // Bit 4 is separate from clouds (1) and rifle tracers (2).
        _lightningTerrainMask3D ??= new DepthStencilState
        {
            DepthBufferEnable = true, DepthBufferWriteEnable = false,
            StencilEnable = true, StencilMask = 4, StencilWriteMask = 4,
            ReferenceStencil = 4, StencilFunction = CompareFunction.Always,
            StencilPass = StencilOperation.Replace
        };
        _lightningCloudOverlay3D ??= new DepthStencilState
        {
            DepthBufferEnable = false, DepthBufferWriteEnable = false,
            StencilEnable = true, StencilMask = 4, StencilWriteMask = 0,
            ReferenceStencil = 4, StencilFunction = CompareFunction.Equal,
            StencilPass = StencilOperation.Keep
        };
        _lightningDepthOnlyBlend3D ??= new BlendState { ColorWriteChannels = ColorWriteChannels.None };
        GraphicsDevice.BlendState = depthMaskOnly ? _lightningDepthOnlyBlend3D : BlendState.Additive;
        GraphicsDevice.DepthStencilState = depthMaskOnly ? _lightningTerrainMask3D : _lightningCloudOverlay3D;
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;
        DrawUnbufferedSurface3D(_lightningGlowVertices, _projectileEffect3D);
        GraphicsDevice.BlendState = BlendState.Opaque;
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;

        void AddRibbon(Vector3 a, Vector3 b, Vector3 side, Color color)
        {
            _lightningGlowVertices.Add(new(a - side, color));
            _lightningGlowVertices.Add(new(a + side, color));
            _lightningGlowVertices.Add(new(b + side, color));
            _lightningGlowVertices.Add(new(a - side, color));
            _lightningGlowVertices.Add(new(b + side, color));
            _lightningGlowVertices.Add(new(b - side, color));
        }
    }
}
