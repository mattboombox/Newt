using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class RoadConstructionRuleTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int Tile(SimulationWorld world, GridPosition position) => position.Y * world.Width + position.X;
    private static (int Tile, int[] Span, double Cost)[] Steps(SimulationWorld world, GridPosition position) =>
        ((IEnumerable<(int Tile, int[] Span, double Cost)>)typeof(SimulationWorld)
            .GetMethod("RoadPathSteps", Private)!.Invoke(world, [Tile(world, position), true])!).ToArray();

    private static SimulationWorld World(Terrain fill = Terrain.Plains)
    {
        var world = new SimulationWorld(32, 9, fill, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            world.SetTemperature(new(x, y), 0.5f);
            world.SetMoisture(new(x, y), 0.1f);
            world.SetBiome(new(x, y), Biome.Grassland);
        }
        return world;
    }

    [Theory]
    [InlineData(TemperatureBand.Freezing, 20)]
    [InlineData(TemperatureBand.Cold, 16)]
    [InlineData(TemperatureBand.Temperate, 13)]
    [InlineData(TemperatureBand.Hot, 13)]
    public void BeachesRetainTheirClimateCostInsteadOfArcticOverride(TemperatureBand temperature, double expected) =>
        Assert.Equal(expected, SimulationWorld.GetRoadConstructionCost(Terrain.Beach, Biome.Arctic, temperature));

    [Fact]
    public void FreezingLandOverridesBiomeAndStoneUsesItsUnderlyingClimate()
    {
        Assert.Equal(28.6, SimulationWorld.GetRoadConstructionCost(Terrain.Hills, Biome.Jungle,
            TemperatureBand.Freezing), 8);
        var world = World();
        var target = new GridPosition(11, 4);
        world.SetMoisture(target, 0.9f);
        world.SetSurfaceCover(target, SurfaceCover.Stone, long.MaxValue);
        Assert.Equal(Biome.None, world.GetBiome(target));
        Assert.Equal(30, Assert.Single(Steps(world, new(10, 4)), s => s.Tile == Tile(world, target)).Cost);
        world.SetTerrain(new(10, 4), Terrain.Hills);
        world.SetTerrain(target, Terrain.Highlands);
        // Under highland stone, the wet temperate climate is Forest, not Swamp.
        Assert.Equal(31.8, Assert.Single(Steps(world, new(10, 4)), s => s.Tile == Tile(world, target)).Cost, 8);
    }

    [Theory]
    [InlineData(Terrain.Lowlands, true, 19.5)]
    [InlineData(Terrain.Hills, true, 21)]
    [InlineData(Terrain.Highlands, false, 0)]
    [InlineData(Terrain.Canyon, false, 0)]
    [InlineData(Terrain.Trench, false, 0)]
    public void WalkingAppliesMultipliersAndSlopeAndRejectsElevationJumps(Terrain terrain, bool allowed, double cost)
    {
        var world = World();
        GridPosition from = new(10, 4), to = new(11, 4);
        world.SetTerrain(to, terrain);
        var steps = Steps(world, from).Where(s => s.Tile == Tile(world, to)).ToArray();
        Assert.Equal(allowed ? 1 : 0, steps.Length);
        if (allowed) Assert.Equal(cost, steps[0].Cost, 8);
    }

    [Theory]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.None)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None)]
    [InlineData(Terrain.DeepOcean, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ice, SurfaceWaterKind.None)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.River)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake)]
    public void DiagonalsCannotCutMountainOrWaterCorners(Terrain terrain, SurfaceWaterKind water)
    {
        var world = World();
        GridPosition from = new(10, 4), to = new(11, 5), corner = new(11, 4);
        world.SetTerrain(corner, terrain);
        world.SetSurfaceWater(corner, water);
        Assert.DoesNotContain(Steps(world, from), s => s.Tile == Tile(world, to));
    }

    [Fact]
    public void ClearDiagonalUsesItsOwnMultiplier()
    {
        var world = World();
        Assert.Equal(14.14, Assert.Single(Steps(world, new(10, 4)), s => s.Tile == Tile(world, new(11, 5))).Cost, 8);
    }

    [Theory]
    [InlineData(Terrain.Ice, SurfaceCover.None)]
    [InlineData(Terrain.Plains, SurfaceCover.Lava)]
    [InlineData(Terrain.Mountain, SurfaceCover.Lava)]
    [InlineData(Terrain.Ocean, SurfaceCover.None)]
    [InlineData(Terrain.DeepOcean, SurfaceCover.None)]
    public void IceLavaAndOpenSeaCannotBeCrossed(Terrain terrain, SurfaceCover cover)
    {
        var world = World(Terrain.Ocean);
        GridPosition from = new(10, 4), blocked = new(11, 4), to = new(12, 4);
        world.SetTerrain(from, Terrain.Plains);
        world.SetTerrain(to, Terrain.Plains);
        world.SetTerrain(blocked, terrain);
        world.SetSurfaceCover(blocked, cover, long.MaxValue);
        Assert.Empty(Steps(world, from));
    }

    [Theory]
    [InlineData(false, false, 130)]
    [InlineData(true, false, 140)]
    [InlineData(true, true, 145)]
    public void BridgeCostsIncludeEntryWaterAndLanding(bool lake, bool frozen, double expected)
    {
        var world = World(Terrain.Ocean);
        GridPosition from = new(10, 4), water = new(11, 4), to = new(12, 4);
        world.SetTerrain(from, Terrain.Plains);
        world.SetTerrain(to, Terrain.Plains);
        world.SetTerrain(water, Terrain.Plains);
        world.SetSurfaceWater(water, lake ? SurfaceWaterKind.FreshwaterLake : SurfaceWaterKind.River);
        if (frozen) world.SetTemperature(water, 0.1f);
        var step = Assert.Single(Steps(world, from));
        Assert.Equal(expected, step.Cost);
        Assert.Equal(new[] { Tile(world, water) }, step.Span);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BridgeAndTunnelLandingsMustRespectElevationAndReuseExactSpans(bool tunnel)
    {
        var world = World(Terrain.Ocean);
        GridPosition first = new(3, 4), last = new(20, 4), bank = new(10, 4), exit = new(13, 4);
        for (var x = first.X - 1; x <= last.X + 1; x++) world.SetTerrain(new(x, 4), Terrain.Plains);
        for (var x = 11; x <= 12; x++)
        {
            world.SetTerrain(new(x, 4), tunnel ? Terrain.Mountain : Terrain.Plains);
            if (!tunnel) world.SetSurfaceWater(new(x, 4), SurfaceWaterKind.River);
        }
        world.SetTerrain(exit, Terrain.Trench);
        Assert.DoesNotContain(Steps(world, bank), s => s.Tile == Tile(world, exit));
        world.SetTerrain(exit, Terrain.Plains);
        Assert.Equal(tunnel ? 155 : 170,
            Assert.Single(Steps(world, bank), s => s.Tile == Tile(world, exit)).Cost);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(last));
        Assert.True(world.TryConnectVillageRoad(first, last, out _));
        Assert.Equal(9, Assert.Single(Steps(world, bank), s => s.Tile == Tile(world, exit)).Cost);
        if (tunnel) Assert.Equal(1, world.RoadTunnelCount);
        else Assert.True(world.HasRoadBridge(new(11, 4)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    public void NewTunnelPaysExpensiveEntryAndOneTileRegardlessOfBuriedLength(int length)
    {
        var world = World(Terrain.Ocean);
        var entrance = new GridPosition(10, 4);
        var exit = new GridPosition(11 + length, 4);
        world.SetTerrain(entrance, Terrain.Plains);
        world.SetTerrain(exit, Terrain.Plains);
        for (var x = entrance.X + 1; x < exit.X; x++) world.SetTerrain(new(x, 4), Terrain.Mountain);
        var tunnel = Assert.Single(Steps(world, entrance));
        Assert.Equal(length, tunnel.Span.Length);
        Assert.Equal(155, tunnel.Cost); // 120 entry + 25 once + 10 exit, still expensive.
    }

    [Fact]
    public void TerrainChangesRepairRoadsWithoutRetainingIllegalCliffEdges()
    {
        var world = World();
        GridPosition first = new(3, 4), second = new(18, 4), cliff = new(11, 4);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        TransportTestSetup.PlaceMarket(world, first, new(4, 4));
        TransportTestSetup.PlaceMarket(world, second, new(17, 4));
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(cliff));
        world.SetTerrain(cliff, Terrain.Trench);
        typeof(SimulationWorld).GetMethod("ValidateVillageRoads", Private)!.Invoke(world, null);
        Assert.Equal(RiverConnection.None, world.GetRoadConnections(cliff));
        Assert.Equal(1, world.VillageRoadCount);
    }

    [Fact]
    public void AStarMatchesDijkstraAcrossMixedTerrainAndWrappedRoutes()
    {
        var world = World();
        var random = new Random(42);
        var terrains = new[] { Terrain.Plains, Terrain.Lowlands, Terrain.Hills, Terrain.Highlands,
            Terrain.Canyon, Terrain.Trench, Terrain.Mountain, Terrain.Shallows, Terrain.Ocean };
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetTerrain(new(x, y), terrains[random.Next(terrains.Length)]);
        var find = typeof(SimulationWorld).GetMethod("FindRoadPath", Private, null,
            [typeof(IEnumerable<int>), typeof(HashSet<int>), typeof(bool)], null)!;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            GridPosition origin = new(random.Next(world.Width), random.Next(world.Height));
            GridPosition destination = new(random.Next(world.Width), random.Next(world.Height));
            world.SetTerrain(origin, Terrain.Plains);
            world.SetTerrain(destination, Terrain.Plains);
            var start = Tile(world, origin);
            var target = Tile(world, destination);
            var costs = new Dictionary<int, double> { [start] = 0 };
            var pending = new PriorityQueue<int, double>();
            pending.Enqueue(start, 0);
            while (pending.TryDequeue(out var current, out var cost))
            {
                if (cost != costs[current]) continue;
                if (current == target) break;
                foreach (var step in Steps(world, new(current % world.Width, current / world.Width)))
                {
                    var nextCost = cost + step.Cost;
                    if (costs.TryGetValue(step.Tile, out var known) && known <= nextCost) continue;
                    costs[step.Tile] = nextCost;
                    pending.Enqueue(step.Tile, nextCost);
                }
            }
            var path = (List<int>?)find.Invoke(world, [new[] { start }, new HashSet<int> { target }, true]);
            if (!costs.TryGetValue(target, out var expected))
            {
                Assert.Null(path);
                continue;
            }
            Assert.NotNull(path);
            double actual = 0;
            for (var i = 0; i < path.Count - 1;)
            {
                var options = Steps(world, new(path[i] % world.Width, path[i] / world.Width));
                var step = Assert.Single(options, option => i + option.Span.Length + 1 < path.Count &&
                    option.Tile == path[i + option.Span.Length + 1] &&
                    option.Span.SequenceEqual(path.Skip(i + 1).Take(option.Span.Length)));
                actual += step.Cost;
                i += step.Span.Length + 1;
            }
            Assert.Equal(expected, actual, 8);
        }
    }
}
