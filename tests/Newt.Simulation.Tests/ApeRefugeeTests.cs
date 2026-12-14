using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeRefugeeTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Attacker = new(10, 10), Defender = new(50, 10);

    private static (SimulationWorld World, CritterId[] Defenders) Create(int attackers, int defenders, int food, bool warrior = false)
    {
        var world = new SimulationWorld(100, 50, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Attacker));
        Assert.True(world.TrySpawnTestApeVillage(Defender));
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        for (var x = 51; x <= 55; x++) Assert.True(world.TryPlaceApeBuilding(new(x, 10), ApeStructureKind.Farm));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        for (var i = 0; i < attackers; i++)
        {
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(1 + i % 40, 20 + i / 40));
            homes[id.Value] = Attacker.Y * world.Width + Attacker.X;
        }
        var ids = new List<CritterId>();
        for (var i = 0; i < defenders; i++)
        {
            var id = world.AddCritter(warrior && i == 0 ? CritterSpecies.ApeWarrior : CritterSpecies.ApeFarmer,
                new(45 + i % 30, 25 + i / 30));
            homes[id.Value] = Defender.Y * world.Width + Defender.X;
            ids.Add(id);
        }
        world.StoreApeVillageFood(Defender, food);
        return (world, ids.ToArray());
    }

    [Theory]
    [InlineData(3, 3, false, false)]
    [InlineData(4, 3, false, true)]
    [InlineData(6, 3, false, true)]
    [InlineData(7, 3, false, true)]
    [InlineData(6, 3, true, false)]
    public void SurrenderRequiresNoWarriorsAndStrictlyMoreAttackersThanResidents(int attackers, int defenders, bool warrior, bool surrenders)
    {
        var (world, ids) = Create(attackers, defenders, 0, warrior);
        Assert.True(WarTestSetup.StartFundedWar(world,Attacker, Defender, bloodWar: true));
        world.AdvanceApeWars();
        Assert.Equal(!surrenders, world.IsApeVillageAtWar(Attacker));
        Assert.Equal(!surrenders, world.GetApeStructure(Defender) is ApeStructureKind.Village);
        foreach (var id in ids)
        {
            Assert.True(world.TryGetCritter(id, out var ape));
            Assert.Equal(surrenders ? null : Defender, world.GetApeHomeVillage(id));
            if (surrenders) Assert.Equal(CritterSpecies.Ape, ape.Species);
        }
    }

    [Theory]
    [InlineData(3, 24, 0)]
    [InlineData(3, 25, 1)]
    [InlineData(9, 50, 1)]
    [InlineData(10, 25, 1)]
    [InlineData(20, 49, 1)]
    [InlineData(20, 50, 2)]
    public void RefugeeSettlersUseTenPercentWithAffordableMinimumOneAndDeductCostBeforeSpoils(int population, int food, int settlers)
    {
        var (world, ids) = Create(population * 2, population, food);
        Assert.True(WarTestSetup.StartFundedWar(world,Attacker, Defender, bloodWar: true));
        world.AdvanceApeWars();
        var refugees = ids.Select(id => { Assert.True(world.TryGetCritter(id, out var ape)); return ape; }).ToArray();
        Assert.Equal(settlers, refugees.Count(c => c.IsColonist));
        Assert.All(refugees.Where(c => c.IsColonist), c => Assert.Equal(29, c.Energy));
        Assert.Equal(Math.Min(food - settlers * 25, world.GetApeVillageFoodCapacity(Attacker)), world.GetApeVillageFood(Attacker));
        Assert.All(ids, id => Assert.Null(world.GetApeHomeVillage(id)));
        world.AdvanceApeWars();
        Assert.Equal(settlers, ids.Count(id => world.TryGetCritter(id, out var c) && c.IsColonist));
    }

    [Theory]
    [InlineData(24, 0)]
    [InlineData(25, 1)]
    public void DestroyedVillagesAlsoFundAtLeastOneRefugeeSettlerWhenAffordable(int food, int settlers)
    {
        var (world, ids) = Create(1, 3, food);
        Assert.True(world.RemoveApeStructureAt(Defender));
        Assert.Equal(settlers, ids.Count(id => world.TryGetCritter(id, out var c) && c.IsColonist));
        Assert.All(ids, id => Assert.Null(world.GetApeHomeVillage(id)));
    }

    [Fact]
    public void AffordableRefugeeSettlerIsReservedWhenSearchBudgetIsExhaustedAndFindsSiteAfterScattering()
    {
        var (world, ids) = Create(6, 3, 25);
        typeof(SimulationWorld).GetField("_apeSiteBudgetTick", Private)!.SetValue(world, world.Tick);
        typeof(SimulationWorld).GetField("_apeSiteBudgetUsed", Private)!.SetValue(world, SimulationWorld.ApeSettlementSiteBudgetPerTick);
        Assert.True(world.RemoveApeStructureAt(Defender));
        var settler = Assert.Single(ids.Select(id => { Assert.True(world.TryGetCritter(id, out var c)); return c; }), c => c.IsColonist);
        Assert.Null(settler.ColonistDestination);
        Assert.Equal(29, settler.Energy);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.ApeRefugeeScatterTicks);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == settler.Id);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryAdvanceApeSettler", Private)!.Invoke(world, [index])!);
        Assert.True(world.TryGetCritter(settler.Id, out var traveling));
        Assert.True(traveling.IsColonist);
        Assert.NotNull(traveling.ColonistDestination);
        Assert.Null(world.GetApeHomeVillage(settler.Id));
    }

    [Fact]
    public void RefugeesScatterBeforeFeedingReproductionOrSettlingAndThenResume()
    {
        var (world, ids) = Create(6, 3, 25);
        Assert.True(WarTestSetup.StartFundedWar(world,Attacker, Defender, bloodWar: true));
        world.AdvanceApeWars();
        var move = typeof(SimulationWorld).GetMethod("TryMoveApe", Private)!;
        var reproduce = typeof(SimulationWorld).GetMethod("TryPrepareApeReproduction", Private)!;
        foreach (var id in ids)
        {
            var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
            var before = world.GetCritter(index);
            move.Invoke(world, [index, null]);
            Assert.True(world.TryGetCritter(id, out var after));
            Assert.NotEqual(before.Position, after.Position);
            Assert.Equal(before.Energy, after.Energy);
            Assert.Null(world.GetApeHomeVillage(id));
            Assert.False((bool)reproduce.Invoke(world, [index, CritterNutritions.Get(CritterSpecies.Ape)])!);
        }
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.ApeRefugeeScatterTicks);
        var scattering = typeof(SimulationWorld).GetMethod("IsScatteringApeRefugee", Private)!;
        Assert.All(ids, id => Assert.False((bool)scattering.Invoke(world, [id.Value])!));
    }
}
