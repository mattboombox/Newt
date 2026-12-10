using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class BarbarianRaidTests
{
    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.ApeSailor)]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeLumberjack)]
    [InlineData(CritterSpecies.ApeScholar)]
    [InlineData(CritterSpecies.Dog)]
    public void OutnumberedCampDefendersRemainFightersRegardlessOfCivilianRole(CritterSpecies role)
    {
        var (world, attacker, defender) = Setup(campTarget: true);
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => world.GetApeHomeVillage(critter.Id) == defender).ToArray())
            world.RemoveCritterAt(resident.Position);
        if (role is CritterSpecies.ApeSailor) world.SetTerrain(new(36, 12), Terrain.Ocean);
        var guard = world.AddCritter(role, new(36, 12));
        typeof(SimulationWorld).GetMethod("SetApeVillageHome", Private)!.Invoke(world,
            [guard.Value, defender.Y * world.Width + defender.X]);
        Assert.True(world.TryStartApeWar(attacker, defender));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(1, war.Armies.Defending.Fighters);
        Assert.Contains(world.GetApeWarParticipants(war.Id, false), critter => critter.Id == guard);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(defender));
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(defender));
        Assert.Equal(defender, world.GetApeHomeVillage(guard));
        Assert.True(world.TryGetCritter(guard, out var survivor));
        Assert.Equal(role, survivor.Species);
        world.RemoveCritterAt(survivor.Position);
        world.AdvanceApeWars();
        Assert.Empty(world.GetActiveApeWars());
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, 25)]
    [InlineData(true, 0)]
    [InlineData(true, 25)]
    public void OverflowBirthAttemptsConflictWhetherOrNotSettlerCanBeFunded(bool campTarget, int food)
    {
        var (world, camp, target) = Setup(campTarget);
        world.StoreApeVillageFood(camp, food);
        var newborn = world.AddCritter(CritterSpecies.Ape, new(5, 5));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        typeof(SimulationWorld).GetMethod("HandleBarbarianCampOverflow", Private)!.Invoke(world,
            [indices[newborn.Value], camp.Y * world.Width + camp.X, true]);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(camp, war.AttackerPosition);
        Assert.Equal(target, war.DefenderPosition);
        Assert.Equal(campTarget ? "Clan War" : "Raid", war.WarType);
        Assert.Null(world.GetApeHomeVillage(newborn));
        Assert.True(world.TryGetCritter(newborn, out var ape));
        Assert.Equal(food >= 25, ape.IsColonist);
        Assert.Equal(0, world.GetApeVillageFood(camp));
    }

    [Theory]
    [InlineData(29)]
    [InlineData(30)]
    [InlineData(60)]
    public void DefeatingRaidDoesNotAutomaticallyStartCounterattack(int recruits)
    {
        var (world, camp, village) = Setup();
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
                     .Where(c => world.GetApeHomeVillage(c.Id) == village).ToArray())
            world.RemoveCritterAt(resident.Position);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        for (var i = 0; i < recruits; i++)
        {
            var id = world.AddCritter(CritterSpecies.Ape, new(1 + i, 20));
            homes[id.Value] = village.Y * world.Width + village.X;
        }
        // Force this deliberately outnumbered raid; automatic camps now avoid it.
        Assert.True(world.TryStartApeWar(camp, village, bloodWar: true));
        var war = Assert.Single(world.GetActiveApeWars());
        foreach (var raider in world.GetApeWarParticipants(war.Id, true).Skip(1))
            world.RemoveCritterAt(raider.Position);
        world.AdvanceApeWars();
        Assert.Empty(world.GetActiveApeWars());
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(camp));
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(village));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrganizedRaidsCanTargetVillagesOrCampsWithEntirePopulation(bool campTarget)
    {
        var (world, camp, target) = Setup(campTarget);
        Assert.True(world.TryStartBarbarianRaid(camp.Y * world.Width + camp.X));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(camp, war.AttackerPosition);
        Assert.Equal(target, war.DefenderPosition);
        Assert.Equal(campTarget ? "Clan War" : "Raid", war.WarType);
        Assert.Equal(15, war.Armies.Attacking.Fighters);
        Assert.False(world.TryStartBarbarianRaid(camp.Y * world.Width + camp.X));
        Assert.True(world.TryStopApeWar(camp));
        Assert.False(world.TryStartBarbarianRaid(camp.Y * world.Width + camp.X));
    }

    [Fact]
    public void SettlerChecksDoNotLaunchRaids()
    {
        var (world, camp, _) = Setup();
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!
            .SetValue(world, (long)(60 * SimulationWorld.TicksPerSecond));
        var send = typeof(SimulationWorld).GetMethod("TrySendApeSettler", Private)!;
        for (var attempt = 0; attempt < 5000 && !world.IsApeVillageAtWar(camp); attempt++)
            send.Invoke(world, [camp.Y * world.Width + camp.X, world.GetApeVillageResidentCount(camp)]);
        Assert.False(world.IsApeVillageAtWar(camp));
        Assert.Equal(0, world.GetApeVillageFood(camp));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActualAttacksCanDeclareRetaliationWars(bool wolfAttack)
    {
        var (world, camp, village) = Setup();
        world.RemoveCritterAt(new(24, 15));
        GridPosition source = new(5, 5), target = new(6, 5), den = new(village.X + 5, village.Y + 3);
        var attacker = world.AddCritter(wolfAttack ? CritterSpecies.Wolf : CritterSpecies.ApeWarrior, source);
        var victim = world.AddCritter(CritterSpecies.ApeFarmer, target);
        Assert.True(world.TryAssignApeToVillage(victim, village));
        if (wolfAttack)
        {
            Assert.True(world.TryPlaceWolfDen(den));
            var wolfHomes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_wolfDenHomes", Private)!.GetValue(world)!;
            wolfHomes[attacker.Value] = den.Y * world.Width + den.X;
        }
        else Assert.True(world.TryAssignApeToVillage(attacker, camp));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", Private)!.GetValue(world)!;
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        for (var attempt = 0; attempt < 2000 && !world.IsApeVillageAtWar(village); attempt++)
        {
            energy[indices[attacker.Value]] = 6;
            energy[indices[victim.Value]] = 100;
            world.CommitEncounter(source, target);
        }
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(village, war.AttackerPosition);
        Assert.Equal(wolfAttack ? den : camp, war.DefenderPosition);
    }

    [Fact]
    public void BarbarianAttackCanTriggerVillageRetaliationAndRespectsCooldown()
    {
        var (world, camp, village) = Setup();
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        var attacker = residents.First(c => c.Species == CritterSpecies.ApeWarrior && world.GetApeHomeVillage(c.Id) == camp);
        var victim = residents.First(c => c.Species == CritterSpecies.Ape && world.GetApeHomeVillage(c.Id) == village);
        int Index(CritterId id) => Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        var started = false;
        for (var i = 0; i < 2000 && !started; i++)
            started = world.TryDeclareVillageRetaliationWar(Index(attacker.Id), Index(victim.Id));
        Assert.True(started);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(village, war.AttackerPosition);
        Assert.Equal(camp, war.DefenderPosition);
        Assert.NotEmpty(world.GetApeWarParticipants(war.Id, true));
        Assert.NotEmpty(world.GetApeWarParticipants(war.Id, false));
        Assert.All(world.GetApeWarParticipants(war.Id, true), c => Assert.True(world.TryGetApeWarSide(c.Id, out var side) && side));
        Assert.All(world.GetApeWarParticipants(war.Id, false), c => Assert.True(world.TryGetApeWarSide(c.Id, out var side) && !side));
        Assert.True(world.TryStopApeWar(village));
        for (var i = 0; i < 200; i++)
            Assert.False(world.TryDeclareVillageRetaliationWar(Index(attacker.Id), Index(victim.Id)));
        Assert.Empty(world.GetApeWarParticipants(war.Id, true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RandomWarEventsCanStartFromCampsOrTargetThem(bool campAttacks)
    {
        var (world, camp, village) = Setup();
        NaturalEvents.SetEnabled(world, true);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        for (var i = 0; i < 50; i++)
        {
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(1 + i % 50, 20 + i / 50));
            homes[id.Value] = village.Y * world.Width + village.X;
        }
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!
            .SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        var origin = campAttacks ? camp : village;
        for (var i = 0; i < 5000 && !world.IsApeVillageAtWar(origin); i++)
            world.TryStartVillageWar(origin.Y * world.Width + origin.X);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(origin, war.AttackerPosition);
        Assert.Equal(campAttacks ? village : camp, war.DefenderPosition);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void CampRaidsAndRandomWarEventsRequireFiveApes(int population, bool eligible)
    {
        var (world, camp, _) = Setup();
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => world.GetApeHomeVillage(critter.Id) == camp).Skip(population).ToArray())
            world.RemoveCritterAt(resident.Position);
        NaturalEvents.SetEnabled(world, true);
        for (var attempt = 0; attempt < 100; attempt++)
            Assert.False(world.TryStartVillageWar(camp.Y * world.Width + camp.X));
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!
            .SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        for (var attempt = 0; attempt < 5000 && !world.IsApeVillageAtWar(camp); attempt++)
            world.TryStartVillageWar(camp.Y * world.Width + camp.X);
        Assert.Equal(eligible, world.IsApeVillageAtWar(camp));
        if (eligible) return;
        Assert.False(world.TryStartBarbarianRaid(camp.Y * world.Width + camp.X));
    }

    [Fact]
    public void WolfAttackCanTriggerRetaliationAgainstItsDenButUnaffiliatedWolvesCannot()
    {
        var (world, _, village) = Setup();
        GridPosition den = new(village.X + 5, village.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        var wolf = world.AddCritter(CritterSpecies.Wolf, new(45, 18));
        var victim = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .First(c => c.Species == CritterSpecies.Ape && world.GetApeHomeVillage(c.Id) == village);
        int Index(CritterId id) => Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        for (var i = 0; i < 200; i++) Assert.False(world.TryDeclareVillageRetaliationWar(Index(wolf), Index(victim.Id)));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_wolfDenHomes", Private)!.GetValue(world)!;
        homes[wolf.Value] = den.Y * world.Width + den.X;
        var started = false;
        for (var i = 0; i < 2000 && !started; i++)
            started = world.TryDeclareVillageRetaliationWar(Index(wolf), Index(victim.Id));
        Assert.True(started);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(village, war.AttackerPosition);
        Assert.Equal(den, war.DefenderPosition);
        Assert.True(war.Armies.Defending.Wolves);
    }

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
        for (var attempt = 0; attempt < 100 && world.TryGetCritter(victim, out var current) && current.Energy == before.Energy; attempt++)
            world.CommitEncounter(new(5, 5), new(6, 5));
        Assert.True(!world.TryGetCritter(attacker, out var attackerAfter) ||
            attackerAfter.Energy < CritterNutritions.Get(fighter).InitialEnergy ||
            !world.TryGetCritter(victim, out var after) || after.Energy < before.Energy);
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
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", Private)!.GetValue(world)!)[village.Y * world.Width + village.X] = 100;
        ((Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWealth", Private)!.GetValue(world)!)[village.Y * world.Width + village.X] = 100;
        for (var i = 0; i < 5; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(20 + i, 15)), camp));
        return (world, camp, village);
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
        foreach (var position in Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is ApeStructureKind.Shanty).ToArray())
            world.RemoveApeStructureAt(position);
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
