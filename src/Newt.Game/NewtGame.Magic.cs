using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool ApplyPlayerTeleportWaves()
    {
        if (!_view3D || !IsWalkingCamera || _systemViewOpen || _playerBelowWorld ||
            ThreeDGeometry.PlayerOutsideHabitat(_world,_focus3D.X,_focus3D.Y)) return false;
        var groundEye = WalkingSurfaceHeight(_focus3D) + FirstPersonEyeOffset;
        var water = FirstPersonWaterSurface(_focus3D);
        var grounded = Math.Abs(_firstPersonEyeHeight - groundEye) <= 0.001f;
        var swimming = water is { } surface && _firstPersonEyeHeight <= surface + FirstPersonEyeOffset * 0.75f + 0.001f;
        if (!grounded && !swimming) return false;
        var tile = MapTile3D((int)MathF.Floor(_focus3D.X),(int)MathF.Floor(_focus3D.Y));
        if (!_world.TryConsumePlayerTeleportWave(tile,out var wave)) return false;
        if (wave.Kind is WaveKind.Banish)
        {
            var destinations = Enumerable.Range(0,_systemWorlds.Length)
                .Where(slot => _systemWorlds[slot] is { } saved && !ReferenceEquals(saved.World,_world)).ToArray();
            if (destinations.Length == 0) return false;
            TeleportToSystemWorld(destinations[Random.Shared.Next(destinations.Length)]);
            var arrival = MapTile3D((int)MathF.Floor(_focus3D.X),(int)MathF.Floor(_focus3D.Y));
            _teleportArrivals[arrival] = (_teleportEffectSeconds,WaveKind.BanishArrival);
            return true;
        }
        var origin = _focus3D;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            _focus3D = RandomWorldArrivalPosition();
            if (_focus3D != origin) break;
        }
        PlacePlayerOnMap3D();
        ShowTeleportArrival(MapTile3D((int)MathF.Floor(_focus3D.X),(int)MathF.Floor(_focus3D.Y)));
        return false;
    }

    private static WaveKind MagicWaveForTool(WorldTool tool) => tool switch
    {
        WorldTool.RaiseUndead => WaveKind.RaiseUndead,
        WorldTool.Banish => WaveKind.Banish,
        WorldTool.Rage => WaveKind.Rage,
        WorldTool.Fear => WaveKind.Fear,
        WorldTool.Resurrect => WaveKind.Resurrect,
        WorldTool.Cure => WaveKind.Cure,
        WorldTool.VanquishUndead => WaveKind.VanquishUndead,
        WorldTool.FlashFreeze => WaveKind.FlashFreeze,
        _ => throw new ArgumentOutOfRangeException(nameof(tool)),
    };
    private static Color? MagicWaveColor(WaveKind kind) => kind switch
    {
        WaveKind.RaiseUndead => new Color(195, 215, 125, 210),
        WaveKind.Banish or WaveKind.BanishArrival => new Color(65, 235, 120, 210),
        WaveKind.Rage => new Color(245, 55, 40, 210),
        WaveKind.Fear => new Color(135, 125, 245, 210),
        WaveKind.Resurrect => new Color(255, 211, 75, 210),
        WaveKind.Cure => new Color(95, 235, 155, 210),
        WaveKind.VanquishUndead => new Color(210, 175, 255, 210),
        WaveKind.FlashFreeze => new Color(145, 220, 255, 210),
        _ => null,
    };

    private bool BanishCritterToOtherWorlds(SimulationWorld source, CritterId id)
    {
        foreach (var destination in _systemWorlds.Where(world => world is not null &&
            !ReferenceEquals(world.World, source) && (world.World.LifeEnabled || world.World.IsGasGiant && source.TryGetCritter(id,out var critter) && critter.Species is CritterSpecies.Custodian)).OrderBy(_ => Random.Shared.Next()))
            if (source.TryBanishCritterTo(destination!.World, id)) return true;
        return false;
    }

    private static readonly string[] RageSymbols = ["#", "!", "@", ">:(", ":O", "!", "D:", "!?"];
    private RenderTarget2D? _rageGlyphAtlas;
    private BasicEffect? _rageEffect;
    private readonly List<VertexPositionColorTexture> _rageVertices = [];
    private void PrepareRageGlyphs()
    {
        if (_rageGlyphAtlas is not null || _hudFont is null || _spriteBatch is null) return;
        var targets = GraphicsDevice.GetRenderTargets();
        var viewport = GraphicsDevice.Viewport;
        _rageGlyphAtlas = new RenderTarget2D(GraphicsDevice, RageSymbols.Length * 64, 64);
        GraphicsDevice.SetRenderTarget(_rageGlyphAtlas);
        GraphicsDevice.Clear(Color.Transparent);
        _spriteBatch.Begin();
        for (var i = 0; i < RageSymbols.Length; i++)
        {
            var size = _hudFont.MeasureString(RageSymbols[i]);
            _spriteBatch.DrawString(_hudFont, RageSymbols[i], new Vector2(i * 64 + 32, 32), Color.White,
                0, size / 2, 48f / Math.Max(size.X, size.Y), SpriteEffects.None, 0);
        }
        _spriteBatch.End();
        GraphicsDevice.SetRenderTargets(targets);
        GraphicsDevice.Viewport = viewport;
    }
    private (int Symbol, float X, float Y, Color Color) RageParticle(CritterId id, int particle, bool fear = false)
    {
        // Each staggered particle keeps its symbol, color and origin for its whole
        // lifetime. Only invisible particles are recycled; no simulation RNG is used.
        const double lifetime = 3;
        var fractionalTick = !_paused && !_systemViewOpen ? Math.Clamp(_accumulator / SimulationStep, 0, 1) : 0;
        var seconds = (_world.Tick + fractionalTick) / SimulationWorld.TicksPerSecond;
        var elapsed = seconds + particle * lifetime / 4 + (id.Value % 11) * 0.13;
        var generation = (long)Math.Floor(elapsed / lifetime);
        var age = (float)(elapsed / lifetime - generation);
        var seed = unchecked((uint)(id.Value * 73856093L + particle * 19349663L + generation * 83492791L));
        float Next() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 65535) / 65535f; }
        var symbol = (int)(Next() * 3.999f);
        var x = (Next() - 0.5f) * 0.7f;
        var y = 0.15f + Next() * 0.55f + age * 0.7f;
        var opacity = 0.78f * MathHelper.SmoothStep(0, 1, Math.Clamp(age / 0.12f, 0, 1)) *
            (1 - MathHelper.SmoothStep(0, 1, Math.Clamp((age - 0.3f) / 0.7f, 0, 1)));
        var color = fear ? new Color(105 + (int)(Next() * 65), 100 + (int)(Next() * 60), 220 + (int)(Next() * 35))
            : new Color(225 + (int)(Next() * 30), 25 + (int)(Next() * 140), 10);
        return (symbol + (fear ? 4 : 0), x, y, color * opacity);
    }
    private bool ShowFreezeBox(CritterSnapshot critter) => critter.IsFrozen &&
        !(IsIce3D(critter.Position) && WaterElevation3D(critter.Position) is not null &&
          !ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species)) && !IsSurfaceSailor3D(critter));

    private readonly HashSet<GridPosition> _frozenCubeTiles = [];
    private void RefreshFrozenCubeTiles()
    {
        _frozenCubeTiles.Clear();
        foreach (var remains in _world.FrozenCritterRemains)
            if (ShowFreezeBox(remains)) _frozenCubeTiles.Add(remains.Position);
    }

    private bool StandsBesideFrozenCube(CritterSnapshot critter) =>
        !critter.IsFrozen && !critter.IsHeld && _frozenCubeTiles.Contains(critter.Position) &&
        (ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species)) || IsSurfaceSailor3D(critter));

    private void DrawMagicEffects2D()
    {
        if (_view3D || _capturingSystemPreview) return;
        foreach (var critter in _world.MagicAffectedCritters)
        {
            if (critter.IsHeld) continue;
            var location = MapLocation2D(critter.Position);
            var x = MapOffsetX + WrappedScreenX(location.X) * TileSize;
            var y = MapOffsetY + (location.Y - _cameraY) * TileSize;
            if (x < -TileSize || x > GraphicsDevice.Viewport.Width || y < -TileSize || y > MapViewportHeight) continue;
            if (critter.IsFrozenRemains && GetCritterDrawSprites(critter).Sprite is { } remainsSprite)
                _spriteBatch!.Draw(RadOverlaySprite(remainsSprite), new Rectangle(x, y, TileSize, TileSize), RadSpriteTint);
            if (ShowFreezeBox(critter))
            {
                var inset = Math.Max(1, (int)(TileSize * 0.14f));
                var box = new Rectangle(x + inset, y + inset, Math.Max(1, TileSize - inset * 2), Math.Max(1, TileSize - inset * 2));
                _spriteBatch!.Draw(_pixel!, box, new Color(165, 220, 235) * 0.3f);
                _spriteBatch.Draw(_pixel!, new Rectangle(box.X, box.Y, box.Width, 1), new Color(165, 220, 235) * 0.82f);
                _spriteBatch.Draw(_pixel!, new Rectangle(box.X, box.Y, 1, box.Height), new Color(165, 220, 235) * 0.82f);
            }
            if (critter.IsRaging || critter.IsAfraid)
                for (var particle = 0; particle < 4; particle++)
                {
                    var effect = RageParticle(critter.Id, particle, critter.IsAfraid);
                    var text = RageSymbols[effect.Symbol];
                    var size = _hudFont!.MeasureString(text);
                    _spriteBatch!.DrawString(_hudFont, text,
                        new Vector2(x + TileSize * (0.5f + effect.X), y + TileSize * (1 - effect.Y)),
                        effect.Color, 0, size / 2, TileSize * 0.3f / Math.Max(size.X, size.Y), SpriteEffects.None, 0);
                }
        }
    }

    private BasicEffect? _magicEffect3D;
    private readonly List<VertexPositionColor> _magicVertices3D = [];
    private readonly Dictionary<Texture2D, List<VertexPositionColorTexture>> _frozenRemainsSprites3D = [];
    private void DrawMagicEffects3D(Matrix view, Matrix projection, float daylight)
    {
        if (_capturingSystemPreview) return;
        _magicVertices3D.Clear();
        _rageVertices.Clear();
        foreach (var batch in _frozenRemainsSprites3D.Values) batch.Clear();
        var camera = Matrix.Invert(view);
        var viewProjection = view * projection;
        foreach (var critter in _world.MagicAffectedCritters)
        {
            if (critter.IsHeld) continue;
            var tile = critter.Position;
            var x = _world.Body is WorldBody.Nexus or WorldBody.Planetoid ? tile.X :
                tile.X + MathF.Round((_focus3D.X - tile.X) / _world.Width) * _world.Width;
            var height = Math.Max(TileHeight3D(tile), ThreeDGeometry.ColumnHeight(WaterElevation3D(tile) ?? _world.GetElevation(tile))) + 0.03f;
            Vector3 Point(float dx, float dy, float dz) => WorldPoint3D(new Vector3(x + 0.5f + dx, height + dy, tile.Y + 0.5f + dz), tile);
            var clip = Vector4.Transform(new Vector4(Point(0, 0.4f, 0), 1), viewProjection);
            if (clip.W <= 0 || clip.Z < 0 || clip.Z > clip.W ||
                Math.Abs(clip.X) > clip.W * 1.2f || Math.Abs(clip.Y) > clip.W * 1.2f) continue;
            if (critter.IsFrozenRemains && GetCritterDrawSprites(critter).Sprite is { } remainsSprite)
            {
                var bottom = Point(0, 0.02f, 0);
                var top = Point(0, 0.75f, 0);
                var right = camera.Right * 0.34f;
                var brightness = CursorLitBrightness(tile, UsePlanetoidDaylight3D ? PlanetoidTileBrightness3D(tile, AlignedSystemSunDirection()) : daylight);
                var color = new Color(new Vector3(brightness));
                var a = new VertexPositionColorTexture(bottom - right, color, new Vector2(0, 1));
                var b = new VertexPositionColorTexture(bottom + right, color, new Vector2(1, 1));
                var c = new VertexPositionColorTexture(top + right, color, new Vector2(1, 0));
                var d = new VertexPositionColorTexture(top - right, color, new Vector2(0, 0));
                var texture = RadOverlaySprite(remainsSprite);
                if (!_frozenRemainsSprites3D.TryGetValue(texture, out var batch))
                    _frozenRemainsSprites3D[texture] = batch = [];
                batch.AddRange([a, b, c, a, c, d]);
            }
            if (ShowFreezeBox(critter))
            {
                var brightness = CursorLitBrightness(tile, UsePlanetoidDaylight3D ? PlanetoidTileBrightness3D(tile, AlignedSystemSunDirection()) : daylight);
                var sheet = GetTerrainColor(Terrain.Ice, _world.GetTemperatureBand(tile)).ToVector3() * brightness;
                var ice = new Color(new Vector4(sheet * 0.8f, 0.3f));
                // Hollow box assembled from thin ice-sheet panels, not a solid glowing block.
                Slab(-0.36f, 0, -0.36f, 0.36f, 0.78f, -0.33f, ice);
                Slab(-0.36f, 0, 0.33f, 0.36f, 0.78f, 0.36f, ice);
                Slab(-0.36f, 0, -0.33f, -0.33f, 0.78f, 0.33f, ice);
                Slab(0.33f, 0, -0.33f, 0.36f, 0.78f, 0.33f, ice);
                Slab(-0.36f, 0.78f, -0.36f, 0.36f, 0.81f, 0.36f, new Color(new Vector4(sheet, 210 / 255f)));
                void Slab(float x0, float y0, float z0, float x1, float y1, float z1, Color color)
                {
                    var a = Point(x0,y0,z0); var b = Point(x1,y0,z0); var c = Point(x1,y0,z1); var d = Point(x0,y0,z1);
                    var e = Point(x0,y1,z0); var f = Point(x1,y1,z0); var g = Point(x1,y1,z1); var h = Point(x0,y1,z1);
                    Quad(a,b,f,e,color); Quad(b,c,g,f,color); Quad(c,d,h,g,color); Quad(d,a,e,h,color);
                    Quad(e,f,g,h,color); Quad(a,d,c,b,color);
                }
            }
            if (critter.IsRaging || critter.IsAfraid)
                for (var particle = 0; particle < 4; particle++)
                {
                    var effect = RageParticle(critter.Id, particle, critter.IsAfraid);
                    var scale = SpriteScale3D * (IsWalkingCamera ? WalkingSpriteScale3D : 1f);
                    var center = Point(0, 0, 0) + camera.Right * (effect.X * scale) + camera.Up * (effect.Y * scale) + camera.Backward * (scale * 0.55f);
                    var right = camera.Right * (scale * 0.18f); var up = camera.Up * (scale * 0.18f);
                    var u = effect.Symbol / (float)RageSymbols.Length; var v = (effect.Symbol + 1) / (float)RageSymbols.Length;
                    var a = new VertexPositionColorTexture(center - right - up, effect.Color, new Vector2(u, 1));
                    var b = new VertexPositionColorTexture(center + right - up, effect.Color, new Vector2(v, 1));
                    var c = new VertexPositionColorTexture(center + right + up, effect.Color, new Vector2(v, 0));
                    var d = new VertexPositionColorTexture(center - right + up, effect.Color, new Vector2(u, 0));
                    _rageVertices.AddRange([a, b, c, a, c, d]);
                }
        }
        if (_magicVertices3D.Count == 0 && _rageVertices.Count == 0 && _frozenRemainsSprites3D.Count == 0) return;
        _magicEffect3D ??= new BasicEffect(GraphicsDevice) { VertexColorEnabled = true };
        _magicEffect3D.View = view; _magicEffect3D.Projection = projection;
        GraphicsDevice.BlendState = BlendState.NonPremultiplied;
        GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;
        if (_frozenRemainsSprites3D.Count > 0)
        {
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            _rageEffect ??= new BasicEffect(GraphicsDevice) { VertexColorEnabled = true, TextureEnabled = true };
            _rageEffect.View = view; _rageEffect.Projection = projection;
            GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            foreach (var remains in _frozenRemainsSprites3D)
            {
                if (remains.Value.Count == 0) continue;
                _rageEffect.Texture = remains.Key;
                var spriteVertices = remains.Value.ToArray();
                foreach (var pass in _rageEffect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, spriteVertices, 0, spriteVertices.Length / 3);
                }
            }
        }
        GraphicsDevice.BlendState = BlendState.NonPremultiplied;
        var vertices = _magicVertices3D.ToArray();
        foreach (var pass in _magicEffect3D.CurrentTechnique.Passes)
        {
            pass.Apply();
            if (vertices.Length > 0) GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, vertices.Length / 3);
        }
        if (_rageVertices.Count > 0 && _rageGlyphAtlas is not null)
        {
            _rageEffect ??= new BasicEffect(GraphicsDevice) { VertexColorEnabled = true, TextureEnabled = true };
            _rageEffect.View = view; _rageEffect.Projection = projection; _rageEffect.Texture = _rageGlyphAtlas;
            GraphicsDevice.BlendState = BlendState.AlphaBlend;
            foreach (var pass in _rageEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, _rageVertices.ToArray(), 0, _rageVertices.Count / 3);
            }
        }
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) =>
            _magicVertices3D.AddRange([new(a, color), new(b, color), new(c, color), new(a, color), new(c, color), new(d, color)]);
    }
}
