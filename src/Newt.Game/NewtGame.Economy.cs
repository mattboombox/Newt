using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly Color EconomyFoodColor = new(110, 210, 110);
    private static readonly Color EconomyWoodColor = new(190, 135, 80);
    private static readonly Color EconomyUpkeepColor = new(240, 95, 85);
    private const double MarketNoticeLifetimeSeconds = 24;
    private sealed record MarketNotice(GridPosition Market, string First, string Second,
        bool Food, bool Buying, int Amount, int Price, double BornAt);
    private readonly List<MarketNotice> _marketNotices = [];

    private void ShowMarketTrade(MarketTrade trade)
    {
        if (_mapView is not MapView.Economy) return;
        Add(trade.BuyerMarket, trade.Buyer, trade.Seller, true);
        Add(trade.SellerMarket, trade.Seller, trade.Buyer, false);
        void Add(GridPosition market, GridPosition first, GridPosition second, bool buying)
        {
            _marketNotices.RemoveAll(notice => _teleportEffectSeconds - notice.BornAt >= MarketNoticeLifetimeSeconds);
            var tag = _world.GetMarketSettlementTag(first);
            var partner = _world.GetMarketSettlementTag(second);
            var previous = _marketNotices.FindIndex(notice => notice.Market == market &&
                notice.Second == partner && notice.Food == trade.Food && notice.Buying == buying);
            var amount = trade.Amount;
            var price = buying ? trade.TotalPrice : trade.Amount;
            if (previous >= 0)
            {
                amount += _marketNotices[previous].Amount;
                price += _marketNotices[previous].Price;
                _marketNotices.RemoveAt(previous);
            }
            if (_marketNotices.Count >= 512) _marketNotices.RemoveAt(0);
            _marketNotices.Add(new(market, tag, partner, trade.Food, buying, amount, price, _teleportEffectSeconds));
        }
    }

    private void DrawEconomyRouteHover(Rectangle bounds)
    {
        if (_mapView is not MapView.Economy || _spriteBatch is null || _hudFont is null) return;
        var mouse = Mouse.GetState();
        if (ScreenToWorld(mouse.X, mouse.Y) is not { } tile) return;
        var seaRoute = InfrastructureAt(tile).Sea != RiverConnection.None;
        if (!seaRoute && _world.GetRoadConnections(tile) == RiverConnection.None) return;
        var network = _world.GetMarketNetwork(tile);
        var line = network is { } market
            ? $"Market #{market.Id}: {market.Settlements} settlements | 1$/unit + 1$/25 route tiles delivery"
            : $"{(seaRoute ? "Sea route" : "Road")}: No connected market";
        var scale = Math.Min(1f, (bounds.Width - 24) / Math.Max(1f, _hudFont.MeasureString(line).X));
        _spriteBatch.DrawString(_hudFont, line, new Vector2(bounds.X + 12, bounds.Bottom - 24), UiAccent,
            0, Vector2.Zero, scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0);
    }
    private GridPosition? EconomyHoveredVillage => _mapView is MapView.Economy &&
        !_settlementHoverFromPopulationChart && _hoveredSettlement is { } owner &&
        _world.GetApeStructure(owner) is ApeStructureKind.Village ? owner : null;

    private void DrawEconomyLabels()
    {
        if (_mapView is not MapView.Economy || _spriteBatch is null || _pixel is null ||
            _hudFont is null || FoldingPlanetoid) return;
        var village = EconomyHoveredVillage;
        var matrices = _view3D ? Matrices3D() : default;
        var showTraderWealth = _view3D
            ? _distance3D <= ThreeDGeometry.OverheadDistance(MapViewportHeight, 16)
            : TileSize >= 16;
        var labels = new List<(GridPosition Tile, string Text, Color Tint, bool Background, float Alpha)>();
        if (village is { } hoveredVillage)
        {
            foreach (var district in _world.GetApeVillageResidentialDistricts(hoveredVillage))
                labels.Add((district, $"+{SimulationWorld.ApeResidentialDistrictTax}$", Color.Gold, true, 1));
            foreach (var building in _world.GetApeVillageProductionBuildings(hoveredVillage))
            {
                var kind = _world.GetApeStructure(building);
                var active = _world.IsApeStructureOperational(building);
                if (kind is not ApeStructureKind.LumberCamp)
                {
                    var food = active ? _world.GetApeStructureProductionPerMinute(building) ?? 0 : 0;
                    labels.Add((building, $"+{food:0.#}F", EconomyFoodColor, true, 1));
                }
                if (kind is ApeStructureKind.LumberCamp or ApeStructureKind.Orchard)
                {
                    var wood = active ? _world.GetApeStructureWoodProductionPerMinute(building) : 0;
                    labels.Add((building, $"+{wood:0.#}W", EconomyWoodColor, true, 1));
                }
            }
        }
        for (var index = 0; index < _world.CritterCount; index++)
        {
            var critter = _world.GetCritter(index);
            if (critter.IsHeld) continue;
            var highlighted = village is not null && _world.GetSettlementMemberHome(critter.Id) == village;
            if (critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)
            {
                if (showTraderWealth)
                    labels.Add((critter.Position, $"{_world.GetApeTraderCarriedWealth(critter.Id)}$", Color.Gold, highlighted, 1));
                continue;
            }
            if (!highlighted) continue;
            var upkeep = _world.GetCritterWealthUpkeep(critter.Id);
            if (upkeep == 0) continue;
            labels.Add((critter.Position, $"-{upkeep}$", EconomyUpkeepColor, true, 1));
        }
        _marketNotices.RemoveAll(notice => _teleportEffectSeconds - notice.BornAt >= MarketNoticeLifetimeSeconds);
        foreach (var group in _marketNotices.GroupBy(notice => notice.Market))
        foreach (var notice in group.TakeLast(4))
        {
            var resource = notice.Food ? "F" : "W";
            var gain = notice.Buying ? $"+{notice.Amount}{resource}" : $"+{notice.Price}$";
            var loss = notice.Buying ? $"-{notice.Price}$" : $"-{notice.Amount}{resource}";
            var alpha = Math.Clamp((float)(MarketNoticeLifetimeSeconds - (_teleportEffectSeconds - notice.BornAt)) / 2, 0, 1);
            labels.Add((notice.Market, $"{notice.First} |{gain} |{loss}| <> {notice.Second}", Color.White, true, alpha));
        }
        var labelRows = new Dictionary<GridPosition, int>();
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
            var size = _hudFont.MeasureString(text.Replace("|", ""));
            var row = labelRows.GetValueOrDefault(label.Tile);
            labelRows[label.Tile] = row + 1;
            var origin = position - new Vector2(size.X / 2, size.Y + row * (_hudFont.LineSpacing + 3));
            origin = new Vector2(MathF.Round(origin.X), MathF.Round(origin.Y));
            if (label.Background)
                _spriteBatch.Draw(_pixel, new Rectangle((int)origin.X - 3, (int)origin.Y - 1,
                    (int)MathF.Ceiling(size.X) + 6, (int)MathF.Ceiling(size.Y) + 2), MenuBackgroundColor * (0.9f * label.Alpha));
            var parts = text.Split('|');
            for (var part = 0; part < parts.Length; part++)
            {
                var tint = part switch { 1 => EconomyFoodColor, 2 => EconomyUpkeepColor, _ => label.Tint };
                _spriteBatch.DrawString(_hudFont, parts[part], origin, tint * label.Alpha);
                origin.X += _hudFont.MeasureString(parts[part]).X;
            }
        }
    }

    private void DrawEconomyHover(Rectangle bounds)
    {
        if (EconomyHoveredVillage is not { } village || _spriteBatch is null || _pixel is null || _hudFont is null) return;
        var taxes = _world.GetApeVillageTaxIncome(village);
        var marketIncome = _world.GetApeVillageMarketIncome(village);
        var wages = _world.GetApeVillageWealthUpkeep(village);
        var tribute = _world.GetApeVillageTributePerMinute(village);
        var showsTribute = _world.GetApeOverlord(village) is not null || _world.GetApeVassals(village).Count > 0;
        string Tribute(double amount) => showsTribute ? $"   Tribute {amount:+0.#;-0.#;0}/min" : "";
        string[] lines =
        [
            $"{_world.GetApeSettlementName(village)}   {_world.GetSettlementPopulation(village):N0} residents   {_world.GetApeVillageUnemployedCount(village):N0} unemployed",
            $"Food {_world.GetApeVillageFood(village)}/{_world.GetApeVillageFoodCapacity(village)}   Production +{_world.GetApeVillageFoodPerMinute(village):0.#}/min{Tribute(tribute.Food)}",
            $"Expected food consumption -{_world.GetApeVillageExpectedFoodConsumptionPerMinute(village):0.#}/min",
            $"Wood {_world.GetApeVillageWood(village)}/{_world.GetApeVillageWoodCapacity(village)}   Production +{_world.GetApeVillageWoodPerMinute(village):0.#}/min{Tribute(tribute.Wood)}",
            $"Wealth {_world.GetApeVillageWealth(village)}/{_world.GetApeVillageWealthCapacity(village)}   Net {taxes + marketIncome + tribute.Wealth - wages:+0.#;-0.#;0}/min{Tribute(tribute.Wealth)}",
            $"Taxes +{taxes}   Market +{marketIncome}   Upkeep -{wages}/min",
        ];
        _spriteBatch.Draw(_pixel, new Rectangle(bounds.X, bounds.Y, bounds.Width, 2), UiAccent);
        for (var row = 0; row < lines.Length; row++)
        {
            var position = new Vector2(bounds.X + 12, bounds.Y + 8 + row * 18);
            var scale = Math.Min(1f, (bounds.Width - 24) / Math.Max(1f, _hudFont.MeasureString(lines[row]).X));
            if (row == 5)
            {
                var taxText = $"Taxes +{taxes}   Market +{marketIncome}   ";
                _spriteBatch.DrawString(_hudFont, taxText, position, Color.Gold,
                    0, Vector2.Zero, scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0);
                _spriteBatch.DrawString(_hudFont, $"Upkeep -{wages}/min",
                    position + new Vector2(_hudFont.MeasureString(taxText).X * scale, 0), EconomyUpkeepColor,
                    0, Vector2.Zero, scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0);
                continue;
            }
            _spriteBatch.DrawString(_hudFont, lines[row], position,
                row switch { 1 => EconomyFoodColor, 2 => EconomyUpkeepColor, 3 => EconomyWoodColor, 4 => Color.Gold, _ => Color.White },
                0, Vector2.Zero, scale, Microsoft.Xna.Framework.Graphics.SpriteEffects.None, 0);
        }
    }
}
