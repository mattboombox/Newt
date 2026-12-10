using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MarketDeliveryTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Buyer = new(9, 10), Seller = new(50, 10);
    private static readonly GridPosition BuyerMarket = new(10, 10), SellerMarket = new(12, 10);
    private static int Tile(SimulationWorld world, GridPosition tile) => tile.Y * world.Width + tile.X;
    private static T Field<T>(SimulationWorld world, string name) => (T)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;
    private static void Set(SimulationWorld world, string name, object value) => typeof(SimulationWorld).GetField(name, Private)!.SetValue(world, value);
    private static void Structure(SimulationWorld world, GridPosition owner, GridPosition site, ApeStructureKind kind)
    {
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [Tile(world, site), kind]);
        Field<Dictionary<int, int>>(world, "_apeAuxiliaryVillages")[Tile(world, site)] = Tile(world, owner);
    }
    private static void Road(SimulationWorld world, IEnumerable<GridPosition> path)
    {
        var links = Field<Dictionary<int, HashSet<int>>>(world, "_roadLinks");
        var tiles = path.Select(tile => Tile(world, tile)).ToArray();
        for (var i = 1; i < tiles.Length; i++)
        {
            if (!links.TryGetValue(tiles[i - 1], out var first)) links[tiles[i - 1]] = first = [];
            if (!links.TryGetValue(tiles[i], out var second)) links[tiles[i]] = second = [];
            first.Add(tiles[i]); second.Add(tiles[i - 1]);
        }
    }
    private static void Changed(SimulationWorld world)
    {
        typeof(SimulationWorld).GetMethod("InvalidateTransportNetwork", Private)!.Invoke(world, null);
        Set(world, "_traderSettlementRevision", Field<long>(world, "_transportRevision"));
    }
    private static SimulationWorld Create()
    {
        var world = new SimulationWorld(80, 70, Terrain.Plains, seed: 17) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Buyer)); Assert.True(world.TrySpawnTestApeVillage(Seller));
        Structure(world, Buyer, BuyerMarket, ApeStructureKind.Market);
        Structure(world, Seller, SellerMarket, ApeStructureKind.Market);
        Structure(world, Buyer, new(9, 11), ApeStructureKind.Farm);
        Structure(world, Seller, new(13, 11), ApeStructureKind.Farm);
        Structure(world, Seller, new(13, 12), ApeStructureKind.Farm);
        typeof(SimulationWorld).GetMethod("RebuildTraderSettlementLinks", Private)!.Invoke(world, null);
        Field<Dictionary<int, HashSet<int>>>(world, "_roadLinks").Clear();
        Road(world, Enumerable.Range(10, 31).Select(y => new GridPosition(10, y))
            .Concat(new[] { new GridPosition(11, 40), new GridPosition(12, 40) })
            .Concat(Enumerable.Range(10, 30).Reverse().Select(y => new GridPosition(12, y))));
        Changed(world);
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Tile(world, Buyer)] = 0;
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Tile(world, Seller)] = 25;
        Field<Dictionary<int, int>>(world, "_apeVillageWood")[Tile(world, Buyer)] = 0;
        Field<Dictionary<int, int>>(world, "_apeVillageWood")[Tile(world, Seller)] = 0;
        Field<Dictionary<int, int>>(world, "_apeVillageWealth")[Tile(world, Buyer)] = 8;
        Field<Dictionary<int, int>>(world, "_apeVillageWealth")[Tile(world, Seller)] = 0;
        return world;
    }

    [Theory]
    [InlineData(0, 0)] [InlineData(24, 0)] [InlineData(25, 1)]
    [InlineData(49, 1)] [InlineData(50, 2)] [InlineData(75, 3)]
    public void FeeChargesPerCompletedTwentyFiveRouteTiles(int tiles, int fee) => Assert.Equal(fee, SimulationWorld.MarketDeliveryFee(tiles));

    [Fact]
    public void QuoteCountsRoadDetourAndRecomputesAfterShortcut()
    {
        var world = Create();
        Assert.Equal(new MarketDeliveryQuote(62, 2), world.GetMarketDeliveryQuote(BuyerMarket, SellerMarket));
        Road(world, [BuyerMarket, new(11, 10), SellerMarket]); Changed(world);
        Assert.Equal(new MarketDeliveryQuote(2, 0), world.GetMarketDeliveryQuote(BuyerMarket, SellerMarket));
    }

    [Fact]
    public void BuyerPaysGoodsPlusFeeSellerReceivesOnlyGoodsAndFeeIsConsumed()
    {
        var world = Create();
        world.AdvanceMarketTrading();
        var trade = Assert.Single(world.MarketHistory).Trade;
        Assert.Equal(4, trade.Amount); Assert.Equal(2, trade.DeliveryFee); Assert.Equal(6, trade.TotalPrice);
        Assert.Equal(62, trade.RouteTiles);
        Assert.Equal(2, world.GetApeVillageWealth(Buyer));
        Assert.Equal(4, world.GetApeVillageWealth(Seller));
        Assert.Equal(6, world.GetApeVillageWealth(Buyer) + world.GetApeVillageWealth(Seller));
    }

    [Fact]
    public void BuyerCannotSpendItsProtectedWealthOrPayAFeeWithoutReceivingGoods()
    {
        var world = Create();
        Field<Dictionary<int, int>>(world, "_apeVillageWealth")[Tile(world, Buyer)] = 4;
        world.AdvanceMarketTrading();
        Assert.Empty(world.MarketHistory); Assert.Equal(4, world.GetApeVillageWealth(Buyer));
    }

    [Fact]
    public void DeliveryFeeDoesNotUseSellerTreasuryCapacity()
    {
        var world = Create();
        Field<Dictionary<int, int>>(world, "_apeVillageWealth")[Tile(world, Seller)] = 98;
        world.AdvanceMarketTrading();
        var trade = Assert.Single(world.MarketHistory).Trade;
        Assert.Equal(2, trade.Amount); Assert.Equal(2, trade.DeliveryFee);
        Assert.Equal(100, world.GetApeVillageWealth(Seller));
        Assert.Equal(4, world.GetApeVillageWealth(Buyer));
    }

    [Fact]
    public void WoodPurchasesAlsoPayDeliveryFee()
    {
        var world = Create();
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Tile(world, Buyer)] = world.GetApeVillageFoodCapacity(Buyer);
        Field<Dictionary<int, int>>(world, "_apeVillageWood")[Tile(world, Seller)] = world.GetApeVillageWoodCapacity(Seller);
        world.AdvanceMarketTrading();
        var trade = Assert.Single(world.MarketHistory).Trade;
        Assert.False(trade.Food); Assert.Equal(4, trade.Amount);
        Assert.Equal(2, trade.DeliveryFee); Assert.Equal(6, trade.TotalPrice);
        Assert.Equal(4, world.GetApeVillageWood(Buyer));
    }

    [Fact]
    public void CheaperConnectedMarketWinsEvenWhenOtherMarketIsCloserOnMap()
    {
        var world = Create();
        var cheaper = new GridPosition(30, 50); var market = new GridPosition(30, 10);
        Assert.True(world.TrySpawnTestApeVillage(cheaper));
        Structure(world, cheaper, market, ApeStructureKind.Market);
        Structure(world, cheaper, new(31, 11), ApeStructureKind.Farm);
        Structure(world, cheaper, new(31, 12), ApeStructureKind.Farm);
        Field<Dictionary<int, int>>(world, "_apeVillageFood")[Tile(world, cheaper)] = 25;
        Field<Dictionary<int, int>>(world, "_apeVillageWood")[Tile(world, cheaper)] = 0;
        Field<Dictionary<int, int>>(world, "_apeVillageWealth")[Tile(world, cheaper)] = 0;
        Road(world, new[] { BuyerMarket }.Concat(Enumerable.Range(10, 21).Select(x => new GridPosition(x, 9))).Append(market));
        Changed(world);
        world.AdvanceMarketTrading();
        Assert.NotEmpty(world.MarketHistory);
        Assert.All(world.MarketHistory, entry =>
        {
            Assert.Equal(cheaper, entry.Trade.Seller);
            Assert.Equal(0, entry.Trade.DeliveryFee);
        });
    }
}
