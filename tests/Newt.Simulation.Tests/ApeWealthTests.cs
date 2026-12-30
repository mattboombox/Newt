using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeWealthTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Home = new(15, 15);
    private static T Field<T>(SimulationWorld world, string name) =>
        (T)typeof(SimulationWorld).GetField(name, Private)!.GetValue(world)!;

    private static SimulationWorld World()
    {
        var world = new SimulationWorld(40, 40, Terrain.Plains, seed: 17);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        return world;
    }

    [Fact]
    public void OnlyResidentialDistrictsPayTaxesAndWealthIsCapped()
    {
        var world = World();
        var home = Home.Y * world.Width + Home.X;
        var before = world.GetApeVillageTaxIncome(Home);
        foreach (var (tile, kind) in new[] { (100, ApeStructureKind.ResidentialDistrict), (101, ApeStructureKind.Shanty) })
        {
            typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!.Invoke(world, [tile, kind]);
            Field<Dictionary<int, int>>(world, "_apeAuxiliaryVillages")[tile] = home;
        }
        Assert.Equal(before + 1, world.GetApeVillageTaxIncome(Home));
        var districts = world.GetApeVillageResidentialDistricts(Home);
        Assert.Equal(before + 1, districts.Count);
        Assert.Contains(new GridPosition(100 % world.Width, 100 / world.Width), districts);
        Assert.DoesNotContain(new GridPosition(101 % world.Width, 101 / world.Width), districts);
        world.AdvanceApeWealth();
        Assert.Equal(before + 1, world.GetApeVillageWealth(Home));
        world.AddApeVillageWealth(home, int.MaxValue);
        Assert.Equal(100, world.GetApeVillageWealth(Home));
    }

    [Fact]
    public void LumberjackRecruitmentAndRepeatedReplacementsAreFreeButStillOweUpkeep()
    {
        var world = World();
        var home = Home.Y * world.Width + Home.X;
        Assert.True(world.TryBuildApeStructure(home, ApeStructureKind.LumberCamp));
        var camp = Enumerable.Range(0, world.Width * world.Height).Single(tile =>
            world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.LumberCamp);
        var homes = Field<Dictionary<int, int>>(world, "_apeVillageHomes");
        for (var i = 0; i < 3; i++) homes[world.AddCritter(CritterSpecies.Ape, new(2 + i, 2)).Value] = home;
        void Recruit()
        {
            Field<Dictionary<int, long>>(world, "_apeLumberjackRecruitmentTicks")[camp] = 0;
            typeof(SimulationWorld).GetMethod("AdvanceApeLumberjackRecruitment", Private)!.Invoke(world, [home, camp]);
        }
        Assert.Equal(0d, world.GetApeVillageWoodPerMinute(Home));
        Recruit();
        var worker = Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => critter.Species is CritterSpecies.ApeLumberjack);
        Assert.Equal(0, world.GetApeVillageWealth(Home));
        Assert.Equal(1, world.GetApeVillageWages(Home));
        Assert.Equal(world.GetApeStructureProductionPerMinute(new(camp % world.Width, camp / world.Width)),
            world.GetApeVillageWoodPerMinute(Home));
        Assert.True(world.GetApeVillageWoodPerMinute(Home) > 0);
        world.RemoveCritterAt(worker.Position);
        Assert.Equal(0d, world.GetApeVillageWoodPerMinute(Home));
        Recruit();
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeLumberjack));
        Assert.Equal(0, world.GetApeVillageWealth(Home));
        Assert.Equal(1, world.GetApeVillageWages(Home));
        var replacement = Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => critter.Species is CritterSpecies.ApeLumberjack);
        world.RemoveCritterAt(replacement.Position);
        world.AddApeVillageWealth(home, 2);
        Recruit();
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeLumberjack));
        Assert.Equal(2, world.GetApeVillageWealth(Home));
        Assert.Equal(1, world.GetApeVillageWages(Home));
        Recruit();
        Assert.Equal(2, world.GetApeVillageWealth(Home));
    }

    [Fact]
    public void BarracksRecruitmentRegistersWageAndVillageDestructionClearsWealth()
    {
        var world = World();
        var home = Home.Y * world.Width + Home.X;
        const int district = 100;
        typeof(SimulationWorld).GetMethod("SetApeStructure", Private)!
            .Invoke(world, [district, ApeStructureKind.MilitaryDistrict]);
        Field<Dictionary<int, int>>(world, "_apeAuxiliaryVillages")[district] = home;
        var homes = Field<Dictionary<int, int>>(world, "_apeVillageHomes");
        for (var i = 0; i < 3; i++)
            homes[world.AddCritter(CritterSpecies.Ape, new(2 + i, 2)).Value] = home;
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryRecruitApeWarrior", Private)!
            .Invoke(world, [home, district])!);
        world.AddApeVillageWealth(home, 2);
        Field<Dictionary<int,int>>(world, "_apeVillageWood")[home]=2;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryRecruitApeWarrior", Private)!
            .Invoke(world, [home, district])!);
        Assert.Equal(0, world.GetApeVillageWealth(Home));
        Assert.Equal(1, world.GetApeVillageWages(Home));
        world.AddApeVillageWealth(home, 50);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 1L);
        world.AdvanceApeWealth();
        Assert.Equal(50, world.GetApeVillageWealth(Home));
        world.RemoveApeStructureAt(Home);
        Assert.Equal(0, world.GetApeVillageWealth(Home));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void RoyalGuardUpkeepIncludesRankAndVeteranPremium(bool veteran, int expected)
    {
        var world = World();
        var id = world.AddCritter(CritterSpecies.ApeRoyalGuard, new(2, 2));
        Field<Dictionary<int, int>>(world, "_apeVillageHomes")[id.Value] = Home.Y * world.Width + Home.X;
        Field<HashSet<int>>(world, "_barracksWarriors").Add(id.Value);
        if (veteran) Field<Dictionary<int, int>>(world, "_warriorCombatKills")[id.Value] = 5;
        Assert.Equal(expected, world.GetCritterWealthUpkeep(id));
        Assert.Equal(expected, world.GetApeVillageWages(Home));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeSailor)]
    public void WagesChargeBarracksAndLumberjacksButNotScholarsAndNeverRemoveUnpaidUnits(CritterSpecies veteranForm)
    {
        var world = World();
        var home = Home.Y * world.Width + Home.X;
        var homes = Field<Dictionary<int, int>>(world, "_apeVillageHomes");
        var paid = Field<HashSet<int>>(world, "_barracksWarriors");
        var kills = Field<Dictionary<int, int>>(world, "_warriorCombatKills");
        var units = new[] { CritterSpecies.ApeWarrior, veteranForm, CritterSpecies.ApeWarrior,
            CritterSpecies.ApeScholar, CritterSpecies.ApeChieftain, CritterSpecies.ApeLumberjack };
        for (var i = 0; i < units.Length; i++)
        {
            if (units[i] is CritterSpecies.ApeSailor) world.SetTerrain(new(2 + i, 2), Terrain.Ocean);
            var id = world.AddCritter(units[i], new(2 + i, 2));
            homes[id.Value] = home;
            if (i < 2) paid.Add(id.Value);
            if (i is 1 or 2) kills[id.Value] = 5;
        }
        Assert.Equal(4, world.GetApeVillageWages(Home));
        Assert.Equal(world.GetApeVillageWages(Home), homes.Where(pair => pair.Value == home)
            .Sum(pair => world.GetCritterWealthUpkeep(new CritterId(pair.Key))));
        var count = world.CritterCount;
        world.AddApeVillageWealth(home, 3);
        world.AdvanceApeWealth();
        Assert.Equal(0, world.GetApeVillageWealth(Home));
        Assert.Equal(count, world.CritterCount);
        Assert.Equal(4, world.GetApeVillageWages(Home));
    }
}
