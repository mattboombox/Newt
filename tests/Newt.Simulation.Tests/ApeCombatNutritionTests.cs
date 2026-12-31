using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeCombatNutritionTests
{
    [Fact]
    public void BothCombatOutcomesLeaveNutritionWithoutFeedingWinner()
    {
        var attackerWon = false;
        var defenderWon = false;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var world = new SimulationWorld(50, 25, Terrain.Plains, seed);
            for (var tile = 0; tile < 1250; tile++) world.SetBiome(new(tile % 50, tile / 50), Biome.Grassland);
            var first = new GridPosition(10, 10);
            var second = new GridPosition(30, 10);
            Assert.True(world.TrySpawnTestApeVillage(first));
            Assert.True(world.TrySpawnTestApeVillage(second));
            Assert.True(WarTestSetup.StartFundedWar(world,first, second, bloodWar: true));
            var fighters = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                .Where(c => c.Species is CritterSpecies.ApeWarrior).ToArray();
            var a = fighters.First(c => world.GetApeHomeVillage(c.Id) == first);
            var b = fighters.First(c => world.GetApeHomeVillage(c.Id) == second);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var energy = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
            for (var i = 0; i < world.CritterCount; i++)
                if (world.GetCritter(i).Id == a.Id || world.GetCritter(i).Id == b.Id) energy[i] = 1;
            var beforeA = world.GetTileNutrition(a.Position);
            var beforeB = world.GetTileNutrition(b.Position);
            world.CommitEncounter(a.Position, b.Position);
            var survivesA = world.TryGetCritter(a.Id, out var afterA);
            var survivesB = world.TryGetCritter(b.Id, out var afterB);
            Assert.NotEqual(survivesA, survivesB);
            Assert.Equal(1, survivesA ? afterA.Energy : afterB.Energy);
            Assert.Equal(beforeA + (survivesA ? 0 : CritterNutritions.GetCarcassFoodEnergy(a.Species)), world.GetTileNutrition(a.Position));
            Assert.Equal(beforeB + (survivesB ? 0 : CritterNutritions.GetCarcassFoodEnergy(b.Species)), world.GetTileNutrition(b.Position));
            attackerWon |= survivesA;
            defenderWon |= survivesB;
        }
        Assert.True(attackerWon);
        Assert.True(defenderWon);
    }
}
