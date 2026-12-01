using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MountainTunnelTests
{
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
    public void RoadsTunnelThroughAtMostFiveMountainsWithoutRoadsOnTheirTops(int length)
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
    }

    [Fact]
    public void SixMountainsCannotBeTunneled()
    {
        var (world, first, second) = Corridor(6);
        Assert.False(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(0, world.RoadTunnelCount);
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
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
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        world.Body = WorldBody.Planetoid;
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var tile = new GridPosition(x, y);
            if (tile != first && tile != second) world.SetTerrain(tile, mountains.Contains(tile) ? Terrain.Mountain : Terrain.Ocean);
        }
        Assert.True(world.TryConnectVillageRoad(first, second, out _));
        Assert.Equal(1, world.RoadTunnelCount);
        Assert.Equal(second, world.GetRoadTunnelExit(first, mountains[0]));
        Assert.Equal(first, world.GetRoadTunnelExit(second, mountains[^1]));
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
