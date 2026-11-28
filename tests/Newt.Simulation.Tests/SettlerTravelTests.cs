using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class SettlerTravelTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EnteringForeignVillageBuildingEndsJourney(bool auxiliary, bool originBuilding)
    {
        var world = new SimulationWorld(80, 10, Terrain.Plains, seed: 17);
        var id = world.AddCritter(CritterSpecies.Ape, new(39, 5));
        var village = new GridPosition(40, 5);
        var villageTile = 5 * world.Width + 40;
        var destination = auxiliary ? new GridPosition(40, 6) : village;
        var tile = destination.Y * world.Width + destination.X;
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld).GetField("_apeStructures", Private)!.GetValue(world)!;
        structures[villageTile] = ApeStructureKind.Village;
        if (auxiliary)
        {
            structures[tile] = ApeStructureKind.Farm;
            ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeAuxiliaryVillages", Private)!.GetValue(world)!)[tile] = villageTile;
        }
        var stores = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", Private)!.GetValue(world)!;
        stores[villageTile] = 50;
        ((int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!)[0] = 29;
        var targets = (Dictionary<int, (int, int)>)typeof(SimulationWorld).GetField("_apeSettlerTargets", Private)!.GetValue(world)!;
        targets[id.Value] = (originBuilding ? villageTile : 0, 5 * world.Width + 70);
        typeof(SimulationWorld).GetMethod("MoveCritter", Private)!.Invoke(world, [0, tile, destination, true]);
        Assert.Equal(originBuilding, world.GetCritter(0).IsColonist);
        Assert.Equal(originBuilding ? 29 : 12, world.GetCritter(0).Energy);
        Assert.Equal(originBuilding ? 50 : 67, stores[villageTile]);
        if (!originBuilding) Assert.Equal(village, world.GetApeHomeVillage(id));
    }

    [Theory]
    [InlineData(29, 17, 12)]
    [InlineData(12, 0, 12)]
    [InlineData(5, 0, 5)]
    public void FounderDepositsOnlyExcessEnergyOnce(int energy, int food, int retained)
    {
        var world = new SimulationWorld(80, 10, Terrain.Plains, seed: 17);
        var position = new GridPosition(40, 5);
        var tile = position.Y * world.Width + position.X;
        var id = world.AddCritter(CritterSpecies.Ape, position);
        ((int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!)[0] = energy;
        var targets = (Dictionary<int, (int, int)>)typeof(SimulationWorld)
            .GetField("_apeSettlerTargets", Private)!.GetValue(world)!;
        targets[id.Value] = (0, tile);
        var found = typeof(SimulationWorld).GetMethod("TryAdvanceApeSettler", Private)!;
        Assert.True((bool)found.Invoke(world, [0])!);
        var stores = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", Private)!.GetValue(world)!;
        Assert.Equal(food, stores[tile]);
        Assert.Equal(retained, world.GetCritter(0).Energy);
        Assert.False((bool)found.Invoke(world, [0])!);
        Assert.Equal(food, stores[tile]);
        if (food > world.GetApeVillageFoodCapacity(position))
        {
            typeof(SimulationWorld).GetMethod("AddApeVillageFood", Private)!.Invoke(world, [tile, 1]);
            Assert.Equal(food, stores[tile]);
        }
    }

    [Fact]
    public void SettlerPassesMilitaryCrowdWithoutPacing()
    {
        var world = new SimulationWorld(80, 3, Terrain.Plains, seed: 17);
        var settler = world.AddCritter(CritterSpecies.Ape, new(10, 1));
        var targets = (Dictionary<int, (int, int)>)typeof(SimulationWorld)
            .GetField("_apeSettlerTargets", Private)!.GetValue(world)!;
        targets[settler.Value] = (90, 110);
        for (var x = 11; x < 30; x++)
        for (var y = 0; y < 3; y++)
            world.AddCritter(CritterSpecies.ApeWarrior, new(x, y));
        var move = typeof(SimulationWorld).GetMethod("MoveApeSettlerToward", Private)!;
        for (var turn = 0; turn < 25; turn++)
        {
            var before = world.GetCritter(0).Position;
            if (before.X >= 29) break;
            move.Invoke(world, [0, 110]);
            Assert.True(world.GetCritter(0).Position.X > before.X);
        }
        Assert.Equal(29, world.GetCritter(0).Position.X);
    }

    [Fact]
    public void LandWithoutFoodDistrictCanBeSettled()
    {
        var world = new SimulationWorld(80, 10, Terrain.Plains, seed: 17);
        var tile = 5 * world.Width + 40;
        var suitable = typeof(SimulationWorld).GetMethod("HasApeColonistFoundingSite", Private)!;
        Assert.True((bool)suitable.Invoke(world, [-1, tile, true])!);
    }
}
