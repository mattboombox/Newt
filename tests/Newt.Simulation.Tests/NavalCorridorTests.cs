using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class NavalCorridorTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParallelRoutesShareCorridorAndKeepSeparateHarborBranches(bool reverse)
    {
        var world = new SimulationWorld(50, 30, Terrain.Ocean);
        int Tile(int x, int y) => y * world.Width + x;
        var existing = Enumerable.Range(10, 21).Select(x => Tile(x, 10)).ToArray();
        var route = new[] { Tile(8, 9), Tile(9, 9) }.Concat(
            Enumerable.Range(10, 21).Select(x => Tile(x, 9))).Concat([Tile(31, 9), Tile(32, 9)]).ToArray();
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
        var owners = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(world)!;
        var eligible = (HashSet<int>)typeof(SimulationWorld).GetField("_navalTradeVillages", Private)!.GetValue(world)!;
        foreach (var endpoint in new[] { existing[0], existing[^1], route[0], route[^1] })
        {
            structures[endpoint] = ApeStructureKind.NavalDistrict;
            owners[endpoint] = endpoint;
            eligible.Add(endpoint);
        }
        typeof(SimulationWorld).GetField("_traderSeaTravelEnabled", Private)!.SetValue(world, true);
        if (reverse) Array.Reverse(existing);
        var merge = typeof(SimulationWorld).GetMethod("MergeParallelNavalCorridors", Private)!;
        var merged = (int[])merge.Invoke(world, [route, new[] { existing }])!;
        Assert.Equal(route[0], merged[0]);
        Assert.Equal(route[^1], merged[^1]);
        Assert.True(merged.Intersect(existing).Count() >= 15);
        Assert.Equal(merged.Length, merged.Distinct().Count());
        var usable = typeof(SimulationWorld).GetMethod("IsNavalTradeLegUsable", Private)!;
        Assert.True((bool)usable.Invoke(world, [merged, 0, merged.Length])!);
        var distant = route.Select(tile => tile - 4 * world.Width).ToArray();
        structures[distant[0]] = structures[distant[^1]] = ApeStructureKind.NavalDistrict;
        owners[distant[0]] = owners[distant[^1]] = route[0];
        Assert.Equal(distant, (int[])merge.Invoke(world, [distant, new[] { existing }])!);
    }
}
