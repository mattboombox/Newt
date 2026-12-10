using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LumberjackSailingTests
{
    [Theory]
    [InlineData(Terrain.Plains, SurfaceWaterKind.River)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.River)]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None)]
    [InlineData(Terrain.DeepOcean, SurfaceWaterKind.None)]
    public void LumberjackWorkerPathCrossesWaterAndReturnsToLand(Terrain terrain, SurfaceWaterKind water)
    {
        var world = new SimulationWorld(14, 7, Terrain.Mountain, seed: 17) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var x = 1; x <= 10; x++)
        {
            var tile = new GridPosition(x, 3);
            world.SetTerrain(tile, x is >= 3 and <= 8 ? terrain : Terrain.Plains);
            world.SetBiome(tile, Biome.Grassland);
            if (x is >= 3 and <= 8) world.SetSurfaceWater(tile, water);
        }
        var id = world.AddCritter(CritterSpecies.ApeLumberjack, new(1, 3));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var move = typeof(SimulationWorld).GetMethod("TryMoveApeWorkerToward", flags)!;
        var target = new GridPosition(10, 3);
        var crossedWater = false;
        for (var tick = 1; tick <= 100; tick++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)tick);
            move.Invoke(world, [0, target.Y * world.Width + target.X, null]);
            Assert.True(world.TryGetCritter(id, out var worker));
            crossedWater |= worker.Position.X is >= 3 and <= 8;
            if (worker.Position == target) break;
        }
        Assert.True(crossedWater);
        Assert.True(world.TryGetCritter(id, out var arrived));
        Assert.Equal(target, arrived.Position);
        Assert.Equal(CritterSpecies.ApeLumberjack, arrived.Species);
    }
}
