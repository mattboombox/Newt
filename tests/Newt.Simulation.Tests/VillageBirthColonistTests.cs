using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VillageBirthColonistTests
{
    [Theory]
    [InlineData(4, 25, false)]
    [InlineData(5, 24, false)]
    [InlineData(5, 25, true)]
    [InlineData(6, 25, false)]
    [InlineData(8, 25, true)]
    public void BirthRequiringNewShantyUsesSameAffordableColonistRuleAsCamps(int residents, int food, bool colonist)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var world = new SimulationWorld(100, 30, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var village = new GridPosition(10, 10);
        var home = village.Y * world.Width + village.X;
        Assert.True(world.TrySpawnTestApeVillage(village));
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.Farm));
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.Farm));
        for (var i = 2; i < residents; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.Ape, new(25 + i, 3)), village));
        var originalIds = Enumerable.Range(0, world.CritterCount).Select(index => world.GetCritter(index).Id).ToHashSet();
        var shanties = Enumerable.Range(0, world.Width * world.Height).Count(tile =>
            world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.Shanty);
        world.StoreApeVillageFood(village, food);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        Array.Fill(energy, 4);
        energy[0] = 12;
        Array.Fill((long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks", flags)!.GetValue(world)!, long.MaxValue);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 1L);
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", flags)!.Invoke(world, null);
        var child = Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter), ape => !originalIds.Contains(ape.Id));
        Assert.Equal(colonist, child.IsColonist);
        Assert.Equal(colonist ? null : village, world.GetApeHomeVillage(child.Id));
        Assert.Equal(food - (colonist ? 25 : 0), world.GetApeVillageFood(village));
        Assert.Equal(residents + (colonist ? 0 : 1), world.GetApeVillageResidentCount(village));
        if (colonist)
        {
            Assert.Equal(29, child.Energy);
            Assert.Equal(shanties, Enumerable.Range(0, world.Width * world.Height).Count(tile =>
                world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.Shanty));
        }
    }
}
