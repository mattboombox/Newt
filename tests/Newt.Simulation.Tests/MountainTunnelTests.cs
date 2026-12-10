using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MountainTunnelTests
{
    [Theory]
    [InlineData(0.1f)]
    [InlineData(1f)]
    [InlineData(2f)]
    public void TunnelOpeningStaysOneTileHighRegardlessOfMountainHeight(float elevation)
    {
        var (world, first, second) = Corridor(3);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var mountain = new GridPosition(5, 3);
        world.SetElevation(mountain, elevation);
        var mouth = world.GetRoadTunnelEntrances(mountain)[0];
        var floor = Newt.Game.ThreeDGeometry.TunnelFloor(world, mouth, 0.5f / (mouth.Length + 1));
        var height = Newt.Game.ThreeDGeometry.TunnelOpeningHeight(world, mountain, floor);
        Assert.Equal(1f, height);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(7, false)]
    [InlineData(7, true)]
    public void AnimatedTunnelRouteIncludesEveryMountainAndBothRoads(int length, bool reverse)
    {
        var (world, first, second) = Corridor(length);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var mouth = world.GetRoadTunnelPathEntrances(new(5, 3))[reverse ? 1 : 0];
        var route = Newt.Game.ThreeDGeometry.TunnelRoute(world, mouth);
        Assert.Equal(length + 2, route.Length);
        Assert.Equal(mouth.Road, route[0]);
        Assert.Equal(mouth.Exit, route[^1]);
        Assert.Equal(length, route.Skip(1).SkipLast(1).Count(tile => world.GetTerrain(tile) is Terrain.Mountain));
        for (var i = 1; i < route.Length; i++)
        {
            var direction = Newt.Game.ThreeDGeometry.DirectionToNeighbor(world, route[i - 1], route[i]);
            Assert.Equal(route[i], Newt.Game.ThreeDGeometry.Neighbor(world, route[i - 1], direction));
        }
        world.RemoveVillageRoadAt(mouth.Road);
        Assert.Empty(Newt.Game.ThreeDGeometry.TunnelRoute(world, mouth));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WalkingPlayerUsesTunnelFromEitherOpeningAndFacesOutward(bool reverse)
    {
        var (world, first, second) = Corridor(3);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var mouth = world.GetRoadTunnelPathEntrances(new(5, 3))[reverse ? 1 : 0];
        var direction = Newt.Game.ThreeDGeometry.TunnelOpeningDirection(world, mouth);
        var yaw = MathF.Atan2(direction.X, direction.Y);
        var travel = Newt.Game.ThreeDGeometry.PlayerTunnelTravel(world, mouth.Road, mouth.Mountain, 2, 2, false, yaw);
        Assert.NotNull(travel);
        Assert.Equal(mouth.Exit, travel.Value.Exit);
        Assert.InRange(Math.Abs(travel.Value.Yaw - yaw), 0, 0.00001f);
        Assert.Null(Newt.Game.ThreeDGeometry.PlayerTunnelTravel(world, mouth.Road, mouth.Mountain, 5, 2, false, yaw));
        Assert.Null(Newt.Game.ThreeDGeometry.PlayerTunnelTravel(world, mouth.Road, mouth.Mountain, 2, 2, true, yaw));
        Assert.Null(Newt.Game.ThreeDGeometry.PlayerTunnelTravel(world, new(mouth.Mountain.X, mouth.Mountain.Y - 1),
            mouth.Mountain, 2, 2, false, yaw));
        world.RemoveVillageRoadAt(mouth.Road);
        Assert.Null(Newt.Game.ThreeDGeometry.PlayerTunnelTravel(world, mouth.Road, mouth.Mountain, 2, 2, false, yaw));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TunnelPathNeverFallsBelowEitherEntranceAndKeepsHigherTerrain(bool higherExit)
    {
        var (world, first, second) = Corridor(5);
        world.SetElevation(new(4, 3), higherExit ? 0.1f : 0.2f);
        world.SetElevation(new(10, 3), higherExit ? 0.2f : 0.1f);
        for (var x = 5; x < 10; x++) world.SetElevation(new(x, 3), 0.05f);
        var changed = new HashSet<GridPosition>();
        world.TerrainGeometryChanged += tile => { if (tile is { } position) changed.Add(position); };
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var expected = Newt.Game.ThreeDGeometry.ColumnHeight(0.2f) + Newt.Game.ThreeDGeometry.TunnelHeight + 0.03f;
        for (var x = 5; x < 10; x++)
        {
            GridPosition tile = new(x, 3);
            Assert.Equal(expected, Newt.Game.ThreeDGeometry.TunnelPathHeight(world, tile));
            Assert.Contains(tile, changed);
        }
        world.SetElevation(new(7, 3), 0.9f);
        Assert.Equal(Newt.Game.ThreeDGeometry.ColumnHeight(0.9f),
            Newt.Game.ThreeDGeometry.TunnelPathHeight(world, new(7, 3)));
        changed.Clear();
        Assert.True(world.RemoveVillageRoadAt(new(5, 3)));
        for (var x = 5; x < 10; x++)
        {
            GridPosition tile = new(x, 3);
            Assert.Empty(world.GetRoadTunnelPathEntrances(tile));
            Assert.Contains(tile, changed);
            Assert.Equal(Newt.Game.ThreeDGeometry.ColumnHeight(world.GetElevation(tile)),
                Newt.Game.ThreeDGeometry.TunnelPathHeight(world, tile));
        }
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(10, 1)]
    public void TunnelShortcutBeatsLargeLandDetourButNotSmallOne(int mountainHalfHeight, int expectedTunnels)
    {
        var world = new SimulationWorld(80, 30, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            world.SetTemperature(new(x, y), 0.5f);
            world.SetMoisture(new(x, y), 0.1f);
            world.SetBiome(new(x, y), Biome.Grassland);
        }
        GridPosition first = new(10, 14), second = new(30, 14);
        for (var x = 18; x <= 22; x++)
        for (var y = 14 - mountainHalfHeight; y <= 14 + mountainHalfHeight; y++)
            world.SetTerrain(new(x, y), Terrain.Mountain);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(expectedTunnels, world.RoadTunnelCount);
    }

    public static IEnumerable<object[]> FreshwaterTravelers()
    {
        foreach (var species in new[] { CritterSpecies.Fish, CritterSpecies.ApeSailor,
                     CritterSpecies.ApeTraderSailor, CritterSpecies.Newt, CritterSpecies.Snail, CritterSpecies.MegaToad })
        foreach (var reverse in new[] { false, true })
            yield return [species, reverse];
    }

    [Theory]
    [MemberData(nameof(FreshwaterTravelers))]
    public void FreshwaterTravelersMoveDiagonallyBetweenMountainRiverAndLake(CritterSpecies species, bool reverse)
    {
        var world = new SimulationWorld(5, 5, Terrain.Mountain) { SeasonsEnabled = false };
        GridPosition source = new(1, 1), destination = new(2, 2);
        world.SetSurfaceWater(source, reverse ? SurfaceWaterKind.FreshwaterLake : SurfaceWaterKind.River);
        world.SetSurfaceWater(destination, reverse ? SurfaceWaterKind.River : SurfaceWaterKind.FreshwaterLake);
        var id = world.AddCritter(species, source);
        typeof(SimulationWorld).GetMethod("TryMove", Private)!.Invoke(world, [0, null, false]);
        Assert.True(world.TryGetCritter(id, out var moved));
        Assert.Equal(destination, moved.Position);
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static (SimulationWorld World, GridPosition First, GridPosition Second) Corridor(int length, bool river = false)
    {
        var world = new SimulationWorld(48, 7, Terrain.Ocean, seed: 42)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        var first = new GridPosition(2, 3);
        var second = new GridPosition(20, 3);
        for (var x = 1; x <= second.X + 1; x++)
        {
            var tile = new GridPosition(x, 3);
            world.SetTerrain(tile, Terrain.Plains);
            world.SetElevation(tile, 0.1f);
            world.SetTemperature(tile, 0.5f);
            world.SetBiome(tile, Biome.Grassland);
        }
        for (var x = 5; x < 5 + length; x++)
            if (river) world.SetSurfaceWater(new(x, 3), SurfaceWaterKind.River);
            else world.SetTerrain(new(x, 3), Terrain.Mountain);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        return (world, first, second);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void RoadsTunnelThroughAtMostSevenMountainsWithoutRoadsOnTheirTops(int length)
    {
        var (world, first, second) = Corridor(length);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(1, world.RoadTunnelCount);
        var mouth = Assert.Single(world.GetRoadTunnelEntrances(new(5, 3)), entrance => entrance.Road == new GridPosition(4, 3));
        Assert.Equal(length, mouth.Length);
        Assert.Equal(new GridPosition(5 + length, 3), mouth.Exit);
        Assert.Equal(mouth.Exit, world.GetRoadTunnelExit(mouth.Road, mouth.Mountain));
        for (var x = 5; x < 5 + length; x++) Assert.Equal(RiverConnection.None, world.GetRoadConnections(new(x, 3)));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(mouth.Road));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(mouth.Exit));
        var infrastructure = world.GetInfrastructureConnections();
        for (var x = 4; x <= 5 + length; x++)
        {
            var directions = infrastructure[new(x, 3)].Tunnel;
            if (x > 4) Assert.True(directions.HasFlag(RiverConnection.West));
            if (x < 5 + length) Assert.True(directions.HasFlag(RiverConnection.East));
        }
    }

    [Fact]
    public void EightMountainsCannotBeTunneled()
    {
        var (world, first, second) = Corridor(8);
        Assert.False(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(0, world.RoadTunnelCount);
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Wolf)]
    [InlineData(CritterSpecies.Monkey)]
    [InlineData(CritterSpecies.MegaSpider)]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.Custodian)]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeTrader)]
    public void TunnelMovesDirectlyToOtherRoadAndDoesNotOverwriteBlockedExit(CritterSpecies species)
    {
        var (world, first, second) = Corridor(5);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var start = new GridPosition(4, 3);
        var exit = new GridPosition(10, 3);
        world.RemoveCritterAt(start);
        world.RemoveCritterAt(exit);
        var id = world.AddCritter(species, start);
        var blocker = world.AddCritter(CritterSpecies.Deer, exit);
        var move = typeof(SimulationWorld).GetMethod("MoveCritter", Private)!;
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        move.Invoke(world, [index, 3 * world.Width + 5, new GridPosition(5, 3), true]);
        Assert.True(world.TryGetCritter(id, out var before));
        Assert.Equal(start, before.Position);
        Assert.True(world.TryGetCritter(blocker, out _));
        world.RemoveCritterAt(exit);
        index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        move.Invoke(world, [index, 3 * world.Width + 5, new GridPosition(5, 3), true]);
        Assert.True(world.TryGetCritter(id, out var after));
        Assert.Equal(exit, after.Position);
        Assert.Equal(Terrain.Plains, world.GetTerrain(after.Position));
    }

    [Fact]
    public void RoamingCritterUsesTunnelEvenWhenMountainAboveEntranceIsOccupied()
    {
        var (world, first, second) = Corridor(5);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        GridPosition start = new(4, 3), exit = new(10, 3);
        world.RemoveCritterAt(start);
        world.RemoveCritterAt(exit);
        world.RemoveCritterAt(new(3, 3));
        world.AddCritter(CritterSpecies.Custodian, new(3, 3));
        world.AddCritter(CritterSpecies.Custodian, new(5, 3));
        var traveler = world.AddCritter(CritterSpecies.ApeTrader, start);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == traveler);
        var move = typeof(SimulationWorld).GetMethod("TryMove", Private)!;
        move.Invoke(world, [index, new HashSet<GridPosition> { exit, new(3, 3) }, false]);
        Assert.True(world.TryGetCritter(traveler, out var reserved));
        Assert.Equal(start, reserved.Position);
        move.Invoke(world, [index, new HashSet<GridPosition> { new(3, 3) }, false]);
        Assert.True(world.TryGetCritter(traveler, out var moved));
        Assert.Equal(exit, moved.Position);
    }

    [Fact]
    public void TunnelContinuesStraightAcrossRotatedPlanetoidEdge()
    {
        const int size = 16;
        var world = new SimulationWorld(size * 3, size * 2, Terrain.Plains)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var first = new GridPosition(21, 0);
        var current = first;
        var direction = new GridPosition(0, -1);
        var directions = new GridPosition[] { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };
        var mountains = new List<GridPosition>();
        for (var step = 0; step < 4; step++)
        {
            var next = PlanetoidLayout.Offset(current, direction.X, direction.Y, size);
            var back = Assert.Single(directions, back => PlanetoidLayout.Offset(next, back.X, back.Y, size) == current);
            direction = new(-back.X, -back.Y);
            if (step < 3) mountains.Add(next);
            current = next;
        }
        var second = current;
        GridPosition firstCenter = new(first.X, first.Y + 1), secondCenter = new(second.X, second.Y + 1);
        TransportTestSetup.SpawnMarketVillage(world, first, firstCenter);
        TransportTestSetup.SpawnMarketVillage(world, second, secondCenter);
        world.Body = WorldBody.Planetoid;
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var tile = new GridPosition(x, y);
            if (tile != first && tile != second && tile != firstCenter && tile != secondCenter)
                world.SetTerrain(tile, mountains.Contains(tile) ? Terrain.Mountain : Terrain.Ocean);
        }
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(1, world.RoadTunnelCount);
        Assert.Equal(second, world.GetRoadTunnelExit(first, mountains[0]));
        Assert.Equal(first, world.GetRoadTunnelExit(second, mountains[^1]));
        var mouth = Assert.Single(world.GetRoadTunnelEntrances(mountains[0]), entry => entry.Road == first);
        Assert.Equal(new[] { first }.Concat(mountains).Append(second), Newt.Game.ThreeDGeometry.TunnelRoute(world, mouth));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(first));
        Assert.NotEqual(RiverConnection.None, world.GetRoadConnections(second));
    }

    [Fact]
    public void WorkersAndTradersSeeTunnelAsOneDirectRoadStep()
    {
        var (world, first, second) = Corridor(5);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        var start = new GridPosition(4, 3);
        var exit = new GridPosition(10, 3);
        world.RemoveCritterAt(start);
        world.RemoveCritterAt(exit);
        var id = world.AddCritter(CritterSpecies.Ape, start);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        var startTile = start.Y * world.Width + start.X;
        var exitTile = exit.Y * world.Width + exit.X;
        var path = (Queue<int>?)typeof(SimulationWorld).GetMethod("FindApeSettlerPath", Private)!
            .Invoke(world, [index, startTile, exitTile, null, null, CritterSpecies.Ape, false]);
        Assert.NotNull(path);
        Assert.Equal(new[] { exitTile }, path);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("CanTraverseTraderEdge", Private)!
            .Invoke(world, [startTile, exitTile])!);
    }

    [Fact]
    public void AlteredMountainInvalidatesTunnelAndRepairsRemainingShorterPassage()
    {
        var (world, first, second) = Corridor(3);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        world.SetTerrain(new(6, 3), Terrain.Plains);
        world.SetBiome(new(6, 3), Biome.Grassland);
        Assert.Null(world.GetRoadTunnelExit(new(4, 3), new(5, 3)));
        typeof(SimulationWorld).GetMethod("ValidateVillageRoads", Private)!.Invoke(world, []);
        Assert.Equal(2, world.RoadTunnelCount);
        Assert.Equal(new GridPosition(6, 3), world.GetRoadTunnelExit(new(4, 3), new(5, 3)));
        Assert.Equal(new GridPosition(8, 3), world.GetRoadTunnelExit(new(6, 3), new(7, 3)));
    }

    [Fact]
    public void TunnelCostPrefersAvailableShortLandDetour()
    {
        var (world, first, second) = Corridor(1);
        foreach (var tile in new[] { new GridPosition(4, 2), new(5, 2), new(6, 2) })
        {
            world.SetTerrain(tile, Terrain.Plains);
            world.SetBiome(tile, Biome.Grassland);
        }
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(0, world.RoadTunnelCount);
    }

    [Fact]
    public void RiverStillFlowsDiagonallyBetweenMountainTiles()
    {
        var world = new SimulationWorld(5, 5, Terrain.Mountain);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetElevation(new(x, y), 0.9f);
        var source = new GridPosition(1, 1);
        var diagonal = new GridPosition(2, 2);
        world.SetElevation(source, 0.8f);
        world.SetElevation(diagonal, 0.2f);
        Assert.Equal(SpringTermination.Flowing, Hydrology.StartSnowmeltSpring(world, source).Termination);
        Hydrology.AdvanceSprings(world);
        Assert.Equal(SurfaceWaterKind.River, world.GetSurfaceWater(diagonal));
        Assert.NotEqual(RiverConnection.None, world.GetRiverConnections(source) & RiverConnection.SouthEast);
    }

    [Fact]
    public void RemovingTunnelMouthRemovesTheInstantConnection()
    {
        var (world, first, second) = Corridor(3);
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.True(world.RemoveVillageRoadAt(new(5, 3)));
        Assert.Equal(0, world.RoadTunnelCount);
        Assert.Null(world.GetRoadTunnelExit(new(4, 3), new(5, 3)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void RiverBridgeSpanIsAtMostTwoTiles(int length, bool connects)
    {
        var (world, first, second) = Corridor(length, river: true);
        Assert.Equal(connects, world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(connects, world.HasRoadBridge(new(5, 3)));
        if (connects) Assert.Equal(RiverConnection.East | RiverConnection.West, world.GetRoadConnections(new(5, 3)));
    }

    [Fact]
    public void RoadsCannotUseMountainCornerGapsButRiverNeighborRulesStillCan()
    {
        var world = new SimulationWorld(5, 5, Terrain.Plains);
        var start = new GridPosition(1, 1);
        world.SetTerrain(new(2, 1), Terrain.Mountain);
        var steps = (IEnumerable<(int Tile, GridPosition Direction)>)typeof(SimulationWorld)
            .GetMethod("RoadNeighborSteps", Private)!.Invoke(world, [6])!;
        Assert.DoesNotContain(steps, step => step.Tile == 12);
        object[] args = [start, new GridPosition(1, 1), -1];
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryGetPathNeighbor", Private)!.Invoke(world, args)!);
        world.SetSurfaceWater(start, SurfaceWaterKind.River);
        world.SetSurfaceWater(new(2, 2), SurfaceWaterKind.River);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryGetPathNeighbor", Private)!.Invoke(world, args)!);
        Assert.Equal(12, args[2]);
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River, SurfaceWaterKind.FreshwaterLake, true)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, SurfaceWaterKind.River, true)]
    [InlineData(SurfaceWaterKind.River, SurfaceWaterKind.River, true)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, SurfaceWaterKind.FreshwaterLake, false)]
    [InlineData(SurfaceWaterKind.None, SurfaceWaterKind.FreshwaterLake, false)]
    public void FreshwaterDiagonalMovementRespectsMountainCornerExceptions(
        SurfaceWaterKind source, SurfaceWaterKind destination, bool allowed)
    {
        var world = new SimulationWorld(5, 5, Terrain.Mountain);
        world.SetSurfaceWater(new(1, 1), source);
        world.SetSurfaceWater(new(2, 2), destination);
        object[] args = [new GridPosition(1, 1), new GridPosition(1, 1), -1];
        Assert.Equal(allowed, (bool)typeof(SimulationWorld).GetMethod("TryGetPathNeighbor", Private)!.Invoke(world, args)!);
        if (allowed) Assert.Equal(12, args[2]);
    }
}
