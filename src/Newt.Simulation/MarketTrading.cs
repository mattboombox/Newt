namespace Newt.Simulation;

public readonly record struct MarketTrade(GridPosition Buyer, GridPosition Seller,
    GridPosition BuyerMarket, GridPosition SellerMarket, bool Food, int Amount)
{
    public int RouteTiles { get; init; }
    public int DeliveryFee { get; init; }
    public int TotalPrice => Amount + DeliveryFee;
}
public readonly record struct MarketNetworkInfo(int Id, int Settlements);
public readonly record struct MarketHistoryEntry(long Sequence, long Year, MarketTrade Trade,
    int BuyerId, int SellerId, string BuyerName, string SellerName);

public sealed partial class SimulationWorld
{
    public const int MarketSpendingPerCycle = 50;
    public const int MarketHistoryCapacity = 1000;
    private readonly List<MarketHistoryEntry> _marketHistory = [];
    private long _nextMarketHistorySequence;
    public IReadOnlyList<MarketHistoryEntry> MarketHistory => _marketHistory.AsReadOnly();
    public event Action<MarketTrade>? MarketTradeCompleted;
    private long _marketNetworkRevision = -1;
    private readonly Dictionary<int, MarketNetwork> _marketNetworks = [];
    private sealed record MarketNetwork(int Id, Dictionary<int, int> Markets);

    private void RefreshMarketNetworks()
    {
        RebuildTraderSettlementLinks();
        if (_marketNetworkRevision == _transportRevision) return;
        _marketNetworks.Clear();
        _marketDeliveryDistances.Clear();
        var markets = _apeAuxiliaryVillages.Where(pair =>
            _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market && IsRoadVillage(pair.Value))
            .OrderBy(pair => pair.Key).ToArray();
        foreach (var market in markets)
        {
            if (_marketNetworks.ContainsKey(market.Key)) continue;
            var tiles = new HashSet<int> { market.Key };
            var pending = new Queue<int>();
            pending.Enqueue(market.Key);
            while (pending.TryDequeue(out var tile))
                foreach (var next in TraderNeighbors(tile))
                    if (tiles.Add(next)) pending.Enqueue(next);
            var members = markets.Where(pair => tiles.Contains(pair.Key))
                .GroupBy(pair => pair.Value).ToDictionary(group => group.Key, group => group.First().Key);
            var network = new MarketNetwork(members.Keys.Min(tile => _apeVillageIds[tile]), members);
            foreach (var tile in tiles) _marketNetworks[tile] = network;
        }
        _marketNetworkRevision = _transportRevision;
    }

    public MarketNetworkInfo? GetMarketNetwork(GridPosition road)
    {
        if (!Contains(road)) return null;
        RefreshMarketNetworks();
        return _marketNetworks.TryGetValue(GetIndex(road), out var network)
            ? new(network.Id, network.Markets.Count) : null;
    }

    public string GetMarketSettlementTag(GridPosition village)
    {
        var tile = GetIndex(village);
        var culture = GetApeVillageCulture(village);
        var tag = _apeOverlords.ContainsKey(tile)
            ? culture is ApeCulture.Monarchy ? "B" : "V"
            : culture is ApeCulture.Monarchy ? "K" : culture is ApeCulture.Luddite ? "S" : "V";
        return $"{tag}{GetApeVillageId(village)}";
    }

    internal void AdvanceMarketTrading()
    {
        if (!LifeEnabled || Tick % ApeWealthIntervalTicks != 0) return;
        RefreshMarketNetworks();
        foreach (var network in _marketNetworks.Values.Distinct())
        {
            var villages = network.Markets.Keys.Order().ToArray();
            if (villages.Length < 2) continue;
            var targets = villages.ToDictionary(tile => tile, tile => GetVillageResourceTargets(GetPosition(tile)));
            // Rotate first buyer so a scarce surplus isn't always awarded to the oldest village.
            var offset = (int)(Tick / ApeWealthIntervalTicks % villages.Length);
            for (var i = 0; i < villages.Length; i++)
            {
                var buyer = villages[(i + offset) % villages.Length];
                var budget = Math.Min(MarketSpendingPerCycle,
                    _apeVillageWealth.GetValueOrDefault(buyer) - targets[buyer].WealthReserve);
                if (budget <= 0) continue;
                Buy(_apeVillageFood, targets[buyer].FoodReserve, true);
                Buy(_apeVillageWood, targets[buyer].WoodTarget, false);
                Buy(_apeVillageFood, targets[buyer].GrowthFoodTarget, true);

                void Buy(Dictionary<int, int> stores, int target, bool food)
                {
                    if (target <= stores.GetValueOrDefault(buyer) || budget <= 0) return;
                    var offers = villages.Where(tile => tile != buyer && stores.GetValueOrDefault(tile) > Reserve(tile) &&
                            _apeVillageWealth.GetValueOrDefault(tile) < WealthCapacity(tile))
                        .Select(seller => (Seller: seller, Quote: GetMarketDeliveryQuote(GetPosition(network.Markets[buyer]), GetPosition(network.Markets[seller]))))
                        .Where(offer => offer.Quote is not null)
                        .OrderBy(offer => offer.Quote!.Value.Fee)
                        .ThenByDescending(offer => stores.GetValueOrDefault(offer.Seller) - Reserve(offer.Seller))
                        .ThenBy(offer => offer.Quote!.Value.RouteTiles).ThenBy(offer => offer.Seller).ToArray();
                    foreach (var offer in offers)
                    {
                        var seller = offer.Seller;
                        var quote = offer.Quote!.Value;
                        var need = target - stores.GetValueOrDefault(buyer);
                        if (need <= 0 || budget <= 0) break;
                        var surplus = stores.GetValueOrDefault(seller) - Reserve(seller);
                        var amount = Math.Min(Math.Min(need, budget - quote.Fee), Math.Min(surplus,
                            WealthCapacity(seller) - _apeVillageWealth.GetValueOrDefault(seller)));
                        if (amount <= 0) continue;
                        stores[buyer] = stores.GetValueOrDefault(buyer) + amount;
                        stores[seller] -= amount;
                        var totalPrice = amount + quote.Fee;
                        _apeVillageWealth[buyer] -= totalPrice;
                        _apeVillageWealth[seller] = _apeVillageWealth.GetValueOrDefault(seller) + amount;
                        budget -= totalPrice;
                        var trade = new MarketTrade(GetPosition(buyer), GetPosition(seller),
                            GetPosition(network.Markets[buyer]), GetPosition(network.Markets[seller]), food, amount)
                            { RouteTiles = quote.RouteTiles, DeliveryFee = quote.Fee };
                        if (_marketHistory.Count == MarketHistoryCapacity) _marketHistory.RemoveAt(0);
                        _marketHistory.Add(new(++_nextMarketHistorySequence, Year, trade,
                            _apeVillageIds[buyer], _apeVillageIds[seller],
                            GetApeSettlementName(trade.Buyer, includeOverlord: false),
                            GetApeSettlementName(trade.Seller, includeOverlord: false)));
                        MarketTradeCompleted?.Invoke(trade);
                    }
                    int Reserve(int village) => food ? targets[village].FoodSaleReserve : targets[village].WoodSaleReserve;
                }
            }
        }
    }
}
