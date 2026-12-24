using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly Dictionary<string, Texture2D> _itemSprites = [];
    private readonly List<ItemDrop> _itemDrops = [];
    private BasicEffect? _itemEffect;
    private sealed class ItemDrop
    {
        public required Texture2D Sprite;
        public GridPosition Tile;
        public Vector2 Offset;
        public ItemDropMotion Motion;
        public float Angle, Age;
        public Color SettlementTint;
        public bool SettlementVisible;
        public float Flight => Motion.Flight(Age);
        public float Height => Motion.Arc(Age);
        public float Opacity => Motion.Opacity(Age);
    }

    private void LoadItemSprites()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "Items");
        if (!Directory.Exists(folder)) return;
        foreach (var path in Directory.EnumerateFiles(folder, "*.png"))
        {
            if (Path.GetFileNameWithoutExtension(path) == "boat") continue;
            using var stream = File.OpenRead(path);
            _itemSprites[Path.GetFileNameWithoutExtension(path)] = Texture2D.FromStream(GraphicsDevice, stream);
        }
    }

    private void DropCritterItems(CritterSnapshot critter, bool detonated)
    {
        var settlementTint = SettlementCritterColor(critter);
        var settlementVisible = IsSettlementCritter(critter);
        var species = critter.Species;
        var old = critter.IsVeteranWarrior ? "-old" : "";
        if (critter.IsColonist) { Drop("settler-bag"); return; }
        switch (species)
        {
            case CritterSpecies.Ape when _world.IsBarbarianApe(critter.Id):
            case CritterSpecies.ApeSailor when _world.IsBarbarianApe(critter.Id):
                Drop("club" + old);
                break;
            case CritterSpecies.ApeKing:
            case CritterSpecies.ApeQueen: Drop("crown-gold"); Drop("green-gem-staff"); break;
            case CritterSpecies.Lich: DropBones(); Drop("green-gem-staff"); break;
            case CritterSpecies.UndeadWarrior: DropBones(); Drop("spear-old"); break;
            case CritterSpecies.UndeadDog:
            case CritterSpecies.UndeadWolfDog:
            case CritterSpecies.UndeadWolf:
            case CritterSpecies.UndeadBeast: DropBones(); break;
            case CritterSpecies.ApeBishop: Drop("bishop-staff"); break;
            case CritterSpecies.ApeLudditePriest: Drop("cane"); break;
            case CritterSpecies.ApeBomber: if (!detonated) Drop("bomb"); break;
            case CritterSpecies.ApeFarmer: Drop("farmer-hat"); Drop("hoe"); break;
            case CritterSpecies.ApeLumberjack: Drop("axe"); break;
            case CritterSpecies.ApeTrader:
                Drop("trader-wagon-empty");
                Drop("trader-good-1"); Drop("trader-good-2"); Drop("trader-good-3");
                break;
            case CritterSpecies.ApeTraderSailor:
                Drop("trader-good-1"); Drop("trader-good-2"); Drop("trader-good-3");
                break;
            case CritterSpecies.ApeRoyalGuard: Royal(); break;
            case CritterSpecies.ApeChieftain: Drop("crown-bone"); Weapon(); break;
            case CritterSpecies.ApeWarrior when _world.IsTraderWarrior(critter.Id):
                Drop("spear" + old);
                break;
            case CritterSpecies.ApeWarrior:
                Weapon();
                if (!_world.IsBarbarianApe(critter.Id))
                {
                    var color = _world.UsesMonarchyWarriorAppearance(critter.Id) ? "purple"
                        : _world.UsesLudditeWarriorAppearance(critter.Id) ? "green"
                        : _world.TryGetApeWarSide(critter.Id, out var attacking) ? attacking ? "red" : "blue" : null;
                    if (color is not null) Drop("headband-" + color);
                }
                break;
        }
        void Royal() { Drop("axe-royal" + old); Drop("sheild-royal" + old); }
        void DropBones()
        {
            Drop("skull");
            var boneCount = Random.Shared.Next(2, 5);
            for (var i = 0; i < boneCount; i++)
                Drop(Random.Shared.Next(2) == 0 ? "bone-1" : "bone-2");
        }
        void Weapon() => Drop((_world.IsBarbarianApe(critter.Id) ? "club" : "spear") + old);
        void Drop(string name)
        {
            if (!_itemSprites.TryGetValue(name, out var sprite)) return;
            // Cosmetic randomness never consumes the simulation's random sequence.
            var angle = Random.Shared.NextSingle() * MathHelper.TwoPi;
            var offset = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) *
                (0.35f + Random.Shared.NextSingle() * 0.45f);
            var landing = MapTile3D((int)MathF.Floor(critter.Position.X + 0.5f + offset.X),
                (int)MathF.Floor(critter.Position.Y + 0.5f + offset.Y));
            _itemDrops.Add(new ItemDrop { Sprite = sprite, Tile = critter.Position,
                SettlementTint = settlementTint, SettlementVisible = settlementVisible,
                Angle = Random.Shared.NextSingle() * MathHelper.TwoPi, Offset = offset,
                Motion = new ItemDropMotion(0.5f + Random.Shared.NextSingle() * 0.35f,
                    0.55f + Random.Shared.NextSingle() * 0.55f,
                    (Random.Shared.NextSingle() * 2 - 1) * MathHelper.TwoPi,
                    ProjectileSurfaceHeight(critter.Position), ProjectileSurfaceHeight(landing), TileHeight3D(landing)) });
            if (_itemDrops.Count > 4096) _itemDrops.RemoveAt(0);
        }
    }

    private void UpdateItemDrops(float seconds)
    {
        foreach (var item in _itemDrops) item.Age += seconds;
        _itemDrops.RemoveAll(item => item.Age >= item.Motion.Lifetime);
    }

    private void DrawItemDrops2D()
    {
        foreach (var item in _itemDrops)
        {
            if (EconomyMapView && !item.SettlementVisible) continue;
            var tile = MapLocation2D(item.Tile);
            var x = tile.X - _cameraX + 0.5f;
            if (WrapsMapX) x = (x % MapWidth2D + MapWidth2D) % MapWidth2D;
            var p = new Vector2(x, tile.Y - _cameraY + 0.5f) + item.Offset * item.Flight;
            if (p.X < -2 || p.Y < -2 || p.X * TileSize > GraphicsDevice.Viewport.Width || p.Y * TileSize > MapViewportHeight) continue;
            p = new Vector2(MapOffsetX, MapOffsetY) + (p - new Vector2(0, item.Height)) * TileSize;
            var rotation = item.Motion.Rotation(item.Age, item.Angle);
            var offset = item.Offset * item.Flight;
            var currentTile = MapTile3D((int)MathF.Floor(item.Tile.X + 0.5f + offset.X),
                (int)MathF.Floor(item.Tile.Y + 0.5f + offset.Y));
            var underwater = WaterElevation3D(currentTile) is { } water &&
                item.Motion.Height(item.Age) + 0.035f < ThreeDGeometry.ColumnHeight(water);
            var tint = EconomyMapView ? item.SettlementTint
                : underwater ? new Color(135, 170, 195) : Color.White;
            var sprite = SettlementObjectsMapView ? NutrientCritterSprite(item.Sprite) : item.Sprite;
            _spriteBatch!.Draw(sprite, p, null, (RadiationMapView?RadSpriteTint:tint) * item.Opacity, rotation,
                new Vector2(item.Sprite.Width, item.Sprite.Height) * 0.5f,
                new Vector2(TileSize * 0.8f / item.Sprite.Width, TileSize * 0.8f / item.Sprite.Height), SpriteEffects.None, 0);
        }
    }

    private void DrawItemDrops3D(Matrix view, Matrix projection, float terrainBrightness, Vector3 sunDirection, bool underwater)
    {
        if (_itemDrops.Count == 0) return;
        _itemEffect ??= new BasicEffect(GraphicsDevice) { TextureEnabled = true, VertexColorEnabled = true };
        _itemEffect.View = view;
        _itemEffect.Projection = projection;
        GraphicsDevice.BlendState = BlendState.NonPremultiplied;
        GraphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;
        GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
        foreach (var item in _itemDrops)
        {
            if (EconomyMapView && !item.SettlementVisible) continue;
            var offset = item.Offset * item.Flight;
            var x = item.Tile.X + 0.5f + offset.X;
            var z = item.Tile.Y + 0.5f + offset.Y;
            var landing = MapTile3D((int)MathF.Floor(x), (int)MathF.Floor(z));
            var height = item.Motion.Height(item.Age) + 0.035f;
            var submerged = WaterElevation3D(landing) is { } water && height < ThreeDGeometry.ColumnHeight(water);
            if (submerged != underwater) continue;
            var angle = item.Motion.Rotation(item.Age, item.Angle);
            var right = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 0.4f;
            var up = new Vector2(-right.Y, right.X);
            // A quad in the local ground plane stays flat on planar, ring, and planetoid terrain.
            var brightness = MapViewActive ? 1f : UsePlanetoidDaylight3D
                ? PlanetoidTileBrightness3D(landing, sunDirection) : terrainBrightness;
            brightness = CursorLitBrightness(landing, brightness);
            var waterTint = EconomyMapView ? item.SettlementTint
                : submerged ? new Color(135, 170, 195) : Color.White;
            var tint = RadiationMapView?Color.White*(item.Opacity*0.65f):WithSpriteBrightness(new Color(waterTint, (int)(waterTint.A * item.Opacity)), brightness);
            VertexPositionColorTexture Vertex(Vector2 delta, float u, float v) => new(
                WorldPoint3D(new Vector3(x + delta.X, height, z + delta.Y), landing), tint, new Vector2(u, v));
            var a = Vertex(-right - up, 0, 0); var b = Vertex(right - up, 1, 0);
            var c = Vertex(right + up, 1, 1); var d = Vertex(-right + up, 0, 1);
            _itemEffect.Texture = SettlementObjectsMapView ? NutrientCritterSprite(item.Sprite) : item.Sprite;
            foreach (var pass in _itemEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, new[] { a, b, c, a, c, d }, 0, 2);
            }
        }
        GraphicsDevice.BlendState = BlendState.Opaque;
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
    }
}

