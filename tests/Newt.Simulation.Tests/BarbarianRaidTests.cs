using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class BarbarianRaidTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(CritterSpecies.ApeSailor, CritterSpecies.ApeFarmer, false)]
    [InlineData(CritterSpecies.ApeSailor, CritterSpecies.ApeLumberjack, true)]
    [InlineData(CritterSpecies.Ape, CritterSpecies.ApeScholar, false)]
    [InlineData(CritterSpecies.ApeWarrior, CritterSpecies.ApeFarmer, false)]
    [InlineData(CritterSpecies.ApeWarrior, CritterSpecies.ApeFarmer, true)]
    public void BarbarianWarFightersAttackEnemyCivilians(CritterSpecies fighter, CritterSpecies civilian, bool defending)
    {
        var (world, camp, village) = Setup();
        world.RemoveCritterAt(new(24, 15));
        world.SetTerrain(new(5, 5), Terrain.Beach);
        world.SetTerrain(new(6, 5), Terrain.Beach);
        var attacker = world.AddCritter(fighter, new(5, 5));
        var victim = world.AddCritter(civilian, new(6, 5));
        Assert.True(world.TryAssignApeToVillage(attacker, camp));
        Assert.True(world.TryAssignApeToVillage(victim, village));
        Assert.True(defending ? world.TryStartApeWar(village, camp) : world.TryStartApeWar(camp, village));
        Assert.True(world.TryGetCritter(victim, out var before));
        Assert.Equal(civilian, before.Species);
        world.CommitEncounter(new(5, 5), new(6, 5));
        Assert.True(!world.TryGetCritter(victim, out var after) || after.Energy < before.Energy);
    }

    private static (SimulationWorld World, GridPosition Camp, GridPosition Village) Setup(bool campTarget = false)
    {
        var world = new SimulationWorld(64, 24, Terrain.Plains, seed: 17)
            { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition camp = new(10, 10), village = new(35, 10);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        Assert.True(campTarget ? world.TrySpawnBarbarianApeVillage(village) : world.TrySpawnTestApeVillage(village));
        for (var i = 0; i < 5; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(20 + i, 15)), camp));
        return (world, camp, village);
    }

    [Fact]
    public void FullCampCanRaidAnotherCamp()
    {
        var (world, camp, target) = Setup(campTarget: true);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryStartBarbarianRaid", Private)!
            .Invoke(world, [camp.Y * world.Width + camp.X])!);
        Assert.True(world.IsApeVillageAtWar(target));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal("Blood War", war.WarType);
        Assert.Equal(11, war.Armies.Attacking.Fighters);
    }

    [Fact]
    public void FullCampSendsColonistDuringWarCooldownAndCanRaidAgainWithoutPopulationDip()
    {
        var (world, camp, _) = Setup(campTarget: true);
        var campTile = camp.Y * world.Width + camp.X;
        var raid = typeof(SimulationWorld).GetMethod("TryStartBarbarianRaid", Private)!;
        Assert.True((bool)raid.Invoke(world, [campTile])!);
        Assert.True(world.TryStopApeWar(camp));
        Assert.Equal(15, world.GetApeVillageResidentCount(camp));
        Assert.False((bool)raid.Invoke(world, [campTile])!);
        world.StoreApeVillageFood(camp, 50);
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
            .SetValue(world, (long)(60 * SimulationWorld.TicksPerSecond));
        var send = typeof(SimulationWorld).GetMethod("TrySendApeSettler", Private)!;
        bool HasColonist() => Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).Any(c => c.IsColonist);
        for (var roll = 0; roll < 5000 && !HasColonist(); roll++) send.Invoke(world, [campTile, 15]);
        Assert.True(HasColonist());
        Assert.False(world.IsApeVillageAtWar(camp));
        Assert.Equal(15, world.GetApeVillageResidentCount(camp));
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
            .SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        Assert.True((bool)raid.Invoke(world, [campTile])!);
    }

    [Fact]
    public void ChiefAndWarriorReturnHomeAfterWarInsteadOfSwappingBackAndForth()
    {
        var (world, camp, target) = Setup();
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(c => world.GetApeHomeVillage(c.Id) == camp).ToArray();
        var chief = residents.Single(c => c.Species == CritterSpecies.ApeChieftain).Id;
        var warrior = residents.First(c => c.Species == CritterSpecies.ApeWarrior).Id;
        foreach (var other in residents.Where(c => c.Id != chief && c.Id != warrior)) world.RemoveCritterAt(other.Position);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        var move = typeof(SimulationWorld).GetMethod("MoveCritter", Private)!;
        move.Invoke(world, [indices[chief.Value], 10 * world.Width + 26, new GridPosition(26, 10), false]);
        move.Invoke(world, [indices[warrior.Value], 10 * world.Width + 25, new GridPosition(25, 10), false]);
        Assert.True(world.TryStartApeWar(camp, target));
        Assert.True(world.TryStopApeWar(camp));
        var returning = typeof(SimulationWorld).GetMethod("TryReturnApeAfterWar", Private)!;
        for (var step = 0; step < 80; step++)
        {
            returning.Invoke(world, [indices[chief.Value], null]);
            if (!(bool)returning.Invoke(world, [indices[warrior.Value], null])!)
                world.TryFollowVillageChieftain(indices[warrior.Value], null, out _);
        }
        foreach (var id in new[] { chief, warrior })
        {
            Assert.True(world.TryGetCritter(id, out var arrived));
            Assert.InRange(Math.Abs(arrived.Position.X - camp.X) + Math.Abs(arrived.Position.Y - camp.Y), 0, 1);
        }
    }

    [Fact]
    public void RaidIncludesChiefAndLeavesFourResidentsOutOfWar()
    {
        var (world, camp, village) = Setup();
        Assert.Equal(15, world.GetApeVillagePopulationCapacity(camp));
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
        Assert.Equal(11, participants);
    }

    [Fact]
    public void AttackedCampWarriorsStillHunt()
    {
        var (world, camp, village) = Setup();
        world.RemoveCritterAt(new(24, 15));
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
