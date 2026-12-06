using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LandTeleporterRouteTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition First = new(8, 15), Second = new(48, 15);
    private static readonly GridPosition Entry = new(14, 15), Exit = new(42, 15);
    private static int Tile(SimulationWorld world, GridPosition p) => p.Y * world.Width + p.X;
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(64, 30, Terrain.Ocean, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 3; y < 27; y++)
        foreach (var x in Enumerable.Range(2, 14).Concat(Enumerable.Range(40, 16)))
        {
            world.SetTerrain(new(x, y), Terrain.Plains);
            world.SetBiome(new(x, y), Biome.Grassland);
        }
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        Assert.True(world.TryPlaceTeleporter(Entry));
        Assert.True(world.TryPlaceTeleporter(Exit));
        return world;
    }

    [Fact]
    public void PortalsDoNotJoinRoadOrMarketNetworks()
    {
        var world = World();
        Assert.False(world.TryConnectVillageRoad(First, Second, out _));
        foreach (var village in new[] { First, Second })
        {
            var market = Enumerable.Range(0, world.Width * world.Height)
                .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
                .Single(tile => world.GetApeStructure(tile) is ApeStructureKind.Market &&
                    world.GetApeStructureVillage(tile) == village);
            Assert.Equal(1, world.GetMarketNetwork(market)!.Value.Settlements);
            world.StoreApeVillageFood(village, 10);
            Assert.False(world.TryRecruitApeMarketTrader(Tile(world, market)));
        }
    }

    [Fact]
    public void WarAndTraderNeighborsExcludeRemotePortals()
    {
        var world = World();
        foreach (var method in new[] { "WarTravelNeighbors", "TraderNeighbors", "ConnectedRoadNeighbors", "LandTeleporterDestinations" })
        {
            var neighbors = (IEnumerable<int>)typeof(SimulationWorld).GetMethod(method, Private)!
                .Invoke(world, [Tile(world, Entry)])!;
            Assert.DoesNotContain(Tile(world, Exit), neighbors);
        }
        Assert.False((bool)typeof(SimulationWorld).GetMethod("IsLandTeleportHop", Private)!
            .Invoke(world, [Tile(world, Entry), Tile(world, Exit)])!);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeWarrior)]
    public void ExplicitRoutedTeleportIsDisabled(CritterSpecies species)
    {
        var world = World();
        var id = world.AddCritter(species, Entry);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryRoutedTeleport", Private)!
            .Invoke(world, [index, Tile(world, Exit), null])!);
        Assert.True(world.TryGetCritter(id, out var traveler));
        Assert.Equal(Entry, traveler.Position);
    }
}
