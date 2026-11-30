using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class BarbarianRaidTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static (SimulationWorld World, GridPosition Camp, GridPosition Village) Setup()
    {
        var world = new SimulationWorld(64, 24, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition camp = new(10, 10), village = new(35, 10);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        Assert.True(world.TrySpawnTestApeVillage(village));
        for (var i = 0; i < 10; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(20 + i, 15)), camp));
        return (world, camp, village);
    }

    [Fact]
    public void RaidIncludesChiefAndLeavesFourResidentsOutOfWar()
    {
        var (world, camp, village) = Setup();
        Assert.Equal(20, world.GetApeVillagePopulationCapacity(camp));
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryStartBarbarianRaid", Private)!
            .Invoke(world, [camp.Y * world.Width + camp.X])!);
        Assert.True(world.IsApeVillageAtWar(village));
        Assert.Equal("Blood War", Assert.Single(world.GetActiveApeWars()).WarType);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        var participants = 0;
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                     .Where(c => world.GetApeHomeVillage(c.Id) == camp))
        {
            object?[] args = [indices[resident.Id.Value], null];
            var participating = (bool)typeof(SimulationWorld).GetMethod("TryGetApeWar", Private)!.Invoke(world, args)!;
            if (participating) participants++;
            if (resident.Species is CritterSpecies.ApeChieftain) Assert.True(participating);
        }
        Assert.Equal(16, participants);
    }

    [Fact]
    public void AttackedCampWarriorsStillHunt()
    {
        var (world, camp, village) = Setup();
        world.RemoveCritterAt(new(29, 15));
        var hunter = world.AddCritter(CritterSpecies.ApeWarrior, new(5, 5));
        Assert.True(world.TryAssignApeToVillage(hunter, camp));
        world.AddCritter(CritterSpecies.Monkey, new(6, 5));
        for (var y = 4; y <= 6; y++)
        for (var x = 4; x <= 6; x++) world.GetTileNutrition(new(x, y));
        Array.Clear((byte[])typeof(SimulationWorld).GetField("_tileNutrition", Private)!.GetValue(world)!);
        Assert.True(world.TryStartApeWar(village, camp));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        ((int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!)[indices[hunter.Value]] = 2;
        var prey = (GridPosition?)typeof(SimulationWorld).GetMethod("TryMoveWarApe", Private)!
            .Invoke(world, [indices[hunter.Value], null]);
        Assert.Equal(new GridPosition(6, 5), prey);
    }
}
