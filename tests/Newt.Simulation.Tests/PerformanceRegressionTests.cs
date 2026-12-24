using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class PerformanceRegressionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Field<T>(SimulationWorld world, string name) =>
        (T)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;

    [Theory]
    [InlineData(WorldBody.Terrarium)]
    [InlineData(WorldBody.Planetoid)]
    public void NearbyBuildingLookupMatchesOriginalDistanceRuleIncludingSeams(WorldBody body)
    {
        var world = new SimulationWorld(12, 8, Terrain.Plains) { Body = body };
        world.AddCritter(CritterSpecies.Ape, new(0, 0));
        var positions = Field<GridPosition[]>(world, "_positions");
        var structures = Field<Dictionary<int, int>>(world, "_apeAuxiliaryVillages");
        var distance = typeof(SimulationWorld).GetMethod("WrappedManhattanDistance", Private)!;
        var adjacent = typeof(SimulationWorld).GetMethod("IsAtOrAdjacentToConnectedApeStructure", Private)!;
        const int home = 60;
        for (var building = 0; building < 96; building += 7)
        {
            structures.Clear();
            structures[building] = home;
            structures[(building + 3) % 96] = 11; // A neighboring foreign building must not count.
            for (var tile = 0; tile < 96; tile++)
            {
                positions[0] = new(tile % 12, tile / 12);
                int Distance(int target) => (int)distance.Invoke(world,
                    [positions[0], new GridPosition(target % 12, target / 12)])!;
                var expected = Distance(home) <= 1 || structures.Any(pair => pair.Value == home && Distance(pair.Key) <= 1);
                Assert.Equal(expected, (bool)adjacent.Invoke(world, [0, home])!);
            }
        }
    }

    [Fact]
    public void RecruitmentRosterUpdatesWhenHomesChangeWithoutAdvancingTick()
    {
        var world = new SimulationWorld(60, 20, Terrain.Plains) { ApeVillageMergingEnabled = false };
        for (var y = 0; y < 20; y++)
        for (var x = 0; x < 60; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var first = new GridPosition(10, 10);
        var second = new GridPosition(45, 10);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        var ape = world.AddCritter(CritterSpecies.Ape, new(20, 10));
        var method = typeof(SimulationWorld).GetMethod("GetVillageResidents", Private)!;
        KeyValuePair<int, int>[] Residents(GridPosition home) =>
            ((IReadOnlyList<KeyValuePair<int, int>>)method.Invoke(world, [home.Y * world.Width + home.X])!).ToArray();
        Assert.True(world.TryAssignApeToVillage(ape, first));
        var oldSnapshot = Residents(first);
        Assert.Contains(oldSnapshot, pair => pair.Key == ape.Value);
        Assert.True(world.TryAssignApeToVillage(ape, second));
        Assert.DoesNotContain(Residents(first), pair => pair.Key == ape.Value);
        Assert.Contains(Residents(second), pair => pair.Key == ape.Value);
        Assert.Contains(oldSnapshot, pair => pair.Key == ape.Value);
        Assert.True(world.RemoveCritterAt(new(20, 10)));
        Assert.DoesNotContain(Residents(second), pair => pair.Key == ape.Value);
    }

    [Fact]
    public void FailedArmySearchRetriesAndDiscardsRemovedCritters()
    {
        var world = new SimulationWorld(128, 64, Terrain.Plains);
        var id = world.AddCritter(CritterSpecies.ApeWarrior, new(64, 32));
        var warType = typeof(SimulationWorld).GetNestedType("ApeWar", BindingFlags.NonPublic)!;
        var war = Activator.CreateInstance(warType, Private | BindingFlags.Public, null,
            [0, 1, new int[128 * 64], false], null)!;
        warType.GetField("Id")!.SetValue(war, 1L);
        var search = typeof(SimulationWorld).GetMethod("TryStartWarArmyDetour", Private)!;
        Func<int, int> blocked = _ => 10;
        bool Search() => (bool)search.Invoke(world, [0, war, blocked, null])!;
        Assert.False(Search());
        var failures = Field<Dictionary<int, (long War, int Tile, int Baseline, long Revision, long Retry)>>(world, "_failedArmyDetours");
        var firstRetry = failures[id.Value].Retry;
        Assert.False(Search());
        Assert.Equal(firstRetry, failures[id.Value].Retry);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, firstRetry);
        Assert.False(Search());
        Assert.True(failures[id.Value].Retry > firstRetry);
        Assert.True(world.RemoveCritterAt(new(64, 32)));
        Assert.Empty(failures);
    }
}
