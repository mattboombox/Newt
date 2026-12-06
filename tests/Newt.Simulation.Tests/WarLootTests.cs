using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WarLootTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CampsAndNecropolisesLootOnlyWhatFitsAndCanBeLootedInTurn(bool necropolis)
    {
        var world = new SimulationWorld(40, 40, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.Equal(0, world.GetApeVillageFoodCapacity(new(0, 0)));
        Assert.Equal(0, world.GetApeVillageWoodCapacity(new(0, 0)));
        Assert.Equal(0, world.GetApeVillageWealthCapacity(new(0, 0)));
        var home = new GridPosition(10, 10);
        var enemy = new GridPosition(25, 25);
        Assert.True(world.TrySpawnTestApeVillage(enemy));
        if (necropolis) Assert.True(world.TryPlaceNecropolis(home));
        else Assert.True(world.TrySpawnBarbarianApeVillage(home));
        var winner = home.Y * world.Width + home.X;
        var defender = enemy.Y * world.Width + enemy.X;
        Assert.Equal(50, world.GetApeVillageFoodCapacity(home));
        Assert.Equal(50, world.GetApeVillageWoodCapacity(home));
        Assert.Equal(50, world.GetApeVillageWealthCapacity(home));
        foreach (var field in new[] { "_apeVillageFood", "_apeVillageWood", "_apeVillageWealth" })
        {
            var stores = (Dictionary<int, int>)typeof(SimulationWorld).GetField(field, Private)!.GetValue(world)!;
            stores[winner] = 47;
            stores[defender] = 10;
        }
        var loot = typeof(SimulationWorld).GetMethod("LootWarResources", Private)!;
        loot.Invoke(world, [winner, defender]);
        loot.Invoke(world, [winner, defender]);
        Assert.Equal(50, world.GetApeVillageFood(home));
        Assert.Equal(50, world.GetApeVillageWood(home));
        Assert.Equal(50, world.GetApeVillageWealth(home));
        Assert.Equal(7, world.GetApeVillageFood(enemy));
        Assert.Equal(7, world.GetApeVillageWood(enemy));
        Assert.Equal(7, world.GetApeVillageWealth(enemy));
        loot.Invoke(world, [defender, winner]);
        Assert.True(world.GetApeVillageWealth(home) < 50);
        Assert.True(world.GetApeVillageWealth(enemy) > 7);
    }
}
