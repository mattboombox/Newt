using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private readonly Dictionary<string, Texture2D> _buildingSprites = [];
    private readonly Dictionary<string, Rectangle[]> _buildingGlowRegions = [];
    private Rectangle _bridgeArtworkBounds;

    private void LoadBuildingSprites()
    {
        string[] names = ["aquaculture", "arid-farm", "barbarian-camp", "bridge", "custodian-fabricator",
            "den-empty", "den-full", "grassland-farm", "orchard", "residental-district", "residential-district",
            "rice-paddy", "ruins", "shanty", "teleporter", "tunnel-entrance", "village-center", "web-full", "web",
            "lumber-camp", "harbor", "construction-site", "market", "military-district",
            "blighted-farm", "castle", "luddite-temple", "library", "necropolis", "vampire-den",
            "geothermal-generator", "atmosphere-generator"];
        foreach (var name in names)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "Buildings", name + ".png");
            if (!File.Exists(path)) continue;
            using var stream = File.OpenRead(path);
            _buildingSprites[name] = Texture2D.FromStream(GraphicsDevice, stream);
            if (name is "tunnel-entrance") PrepareOpenTunnelSprite3D(_buildingSprites[name]);
            if (name is "teleporter" or "custodian-fabricator" or "necropolis" or "vampire-den" or "den-full")
            {
                var sprite = _buildingSprites[name];
                var pixels = new Color[sprite.Width * sprite.Height];
                sprite.GetData(pixels);
                var regions = new List<Rectangle>();
                for (var y = 0; y < sprite.Height; y++)
                {
                    var start = -1;
                    for (var x = 0; x <= sprite.Width; x++)
                    {
                        var pixel = x < sprite.Width ? pixels[y * sprite.Width + x] : Color.Transparent;
                        var glowing = BuildingGlow.IsEmissive(name, pixel.R, pixel.G, pixel.B, pixel.A);
                        if (glowing && start < 0) start = x;
                        if (!glowing && start >= 0)
                        {
                            regions.Add(new(start, y, x - start, 1));
                            start = -1;
                        }
                    }
                }
                _buildingGlowRegions[name] = regions.ToArray();
            }
        }
        if (_buildingSprites.TryGetValue("bridge", out var bridge))
        {
            var pixels = new Color[bridge.Width * bridge.Height];
            bridge.GetData(pixels);
            var left = bridge.Width;
            var right = -1;
            for (var y = 0; y < bridge.Height; y++)
            for (var x = 0; x < bridge.Width; x++)
                if (pixels[y * bridge.Width + x].A > 0) { left = Math.Min(left, x); right = Math.Max(right, x); }
            _bridgeArtworkBounds = right >= left ? new(left, 0, right - left + 1, bridge.Height) : bridge.Bounds;
        }
    }

    private bool TryDrawBuildingSprite(string name, Rectangle bounds, float opacity = 1f)
    {
        if (!_buildingSprites.TryGetValue(name, out var sprite)) return false;
        _spriteBatch!.Draw(RadOverlaySprite(sprite), bounds, RadSpriteTint * opacity);
        return true;
    }

    private void DrawVampireDenSprite(Rectangle bounds)
    {
        if (TryDrawBuildingSprite("vampire-den", bounds)) return;
        _spriteBatch!.Draw(_pixel!, new Rectangle(bounds.X, bounds.Y + bounds.Height / 3,
            bounds.Width, Math.Max(1, bounds.Height * 2 / 3)), new Color(150, 150, 150));
        _spriteBatch.Draw(_pixel!, new Rectangle(bounds.X + bounds.Width / 4, bounds.Y,
            Math.Max(1, bounds.Width / 2), Math.Max(1, bounds.Height / 2)), new Color(85, 85, 85));
    }

    private bool TryDrawApeBuildingSprite(ApeStructureKind structure, Rectangle bounds, bool barbarian, bool arid,
        GridPosition? tile = null)
    {
        if (!_buildingSprites.TryGetValue(ApeBuildingSpriteName(structure, barbarian, arid), out var sprite))
            return false;
        var varied = tile is { } position &&
            structure is ApeStructureKind.Farm or ApeStructureKind.BlightedFarm or ApeStructureKind.RicePaddy or
                ApeStructureKind.Aquaculture or ApeStructureKind.Orchard &&
            (RemainsOrientation.QuarterTurns(_world.Seed, position, false) & 1) != 0;
        // Fields lie flat in 3D; orchards remain upright. Bake the same orientation
        // into the atlas so wrapped copies and both map renderers agree.
        var flat = structure is ApeStructureKind.Farm or ApeStructureKind.BlightedFarm or
            ApeStructureKind.RicePaddy or ApeStructureKind.Aquaculture;
        _spriteBatch!.Draw(RadOverlaySprite(sprite), new Vector2(bounds.Center.X, bounds.Center.Y), null, RadSpriteTint,
            varied && flat ? MathHelper.PiOver2 : 0,
            new Vector2(sprite.Width, sprite.Height) / 2,
            new Vector2((float)bounds.Width / sprite.Width, (float)bounds.Height / sprite.Height),
            varied && !flat ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0);
        return true;
    }

    private string ApeBuildingSpriteName(ApeStructureKind structure, bool barbarian, bool arid)
    {
        var name = structure switch
        {
            ApeStructureKind.Village => barbarian ? "barbarian-camp" : "village-center",
            ApeStructureKind.Farm => arid ? "arid-farm" : "grassland-farm",
            ApeStructureKind.BlightedFarm => "blighted-farm",
            ApeStructureKind.Castle => "castle",
            ApeStructureKind.LudditeTemple => "luddite-temple",
            ApeStructureKind.RicePaddy => "rice-paddy",
            ApeStructureKind.Orchard => "orchard",
            ApeStructureKind.Aquaculture => "aquaculture",
            ApeStructureKind.ResidentialDistrict => _buildingSprites.ContainsKey("residential-district")
                ? "residential-district" : "residental-district",
            ApeStructureKind.Shanty => "shanty",
            ApeStructureKind.Ruin => "ruins",
            ApeStructureKind.LumberCamp => "lumber-camp",
            ApeStructureKind.NavalDistrict => "harbor",
            ApeStructureKind.Market => "market",
            ApeStructureKind.MilitaryDistrict => "military-district",
            ApeStructureKind.Library => "library",
            _ => "",
        };
        return name;
    }

    private bool HasBottomAlignedBuildingSprite(GridPosition tile)
    {
        if (_world.GetApeConstructionSite(tile) is not null) return _buildingSprites.ContainsKey("construction-site");
        if (_world.GetApeStructure(tile) is { } structure &&
            _buildingSprites.ContainsKey(ApeBuildingSpriteName(structure, _world.IsBarbarianVillage(tile),
                _world.GetBiome(tile) is Biome.Savannah))) return true;
        return _world.HasNecropolis(tile) && _buildingSprites.ContainsKey("necropolis") ||
            _world.HasVampireLair(tile) && _buildingSprites.ContainsKey("vampire-den") ||
            _world.HasTeleporter(tile) && _buildingSprites.ContainsKey("teleporter") ||
            _world.IsCustodianFabricator(tile) && _buildingSprites.ContainsKey("custodian-fabricator") ||
            _world.GetWolfDenCharges(tile) is { } charges && _buildingSprites.ContainsKey(charges > 0 ? "den-full" : "den-empty") ||
            _world.GetMegaSpiderWebFood(tile) is { } food && _buildingSprites.ContainsKey(food > 0 ? "web-full" : "web");
    }

    private bool TryDrawBridgeSprite(int screenX, int screenY, RiverConnection connections)
        => TryDrawBridgeSprite(new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize,
            TileSize, TileSize), connections);

    private bool TryDrawBridgeSprite(Rectangle bounds, RiverConnection connections)
    {
        if (!_buildingSprites.TryGetValue("bridge", out var sprite)) return false;
        var origin = new Vector2(bounds.X, bounds.Y);
        foreach (var rect in MapViewScale.RiverChannelRectangles(connections))
        {
            var width = (rect.Right - rect.Left) * bounds.Width;
            var height = (rect.Bottom - rect.Top) * bounds.Height;
            var horizontal = width > height;
            var scale = horizontal ? new Vector2(height / _bridgeArtworkBounds.Width, width / _bridgeArtworkBounds.Height)
                : new Vector2(width / _bridgeArtworkBounds.Width, height / _bridgeArtworkBounds.Height);
            _spriteBatch!.Draw(sprite, origin + new Vector2((rect.Left + rect.Right) * bounds.Width / 2,
                (rect.Top + rect.Bottom) * bounds.Height / 2), _bridgeArtworkBounds, Color.White,
                horizontal ? MathHelper.PiOver2 : 0, new Vector2(_bridgeArtworkBounds.Width, _bridgeArtworkBounds.Height) / 2,
                scale, SpriteEffects.None, 0);
        }
        return true;
    }
}
