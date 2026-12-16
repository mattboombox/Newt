using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeWarTests
{
    [Fact]
    public void WarHistoryKeepsStoppedConflictAndCasualties()
    {
        var world = CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, false));
        var active = Assert.Single(world.GetActiveApeWars());
        var entry = Assert.Single(world.WarHistory);
        Assert.Equal(active.Id, entry.Id);
        Assert.Equal(active.Attacker, entry.Attacker);
        Assert.Equal(active.Defender, entry.Defender);
        Assert.Equal(world.Year, entry.StartYear);
        Assert.Null(entry.EndYear);
        Assert.Equal("In progress", entry.Result);
        var victim = world.GetApeWarParticipants(active.Id, true).First();
        Assert.True(world.RemoveCritterAt(victim.Position));
        Assert.True(world.TryStopApeWar(First));
        Assert.Empty(world.GetActiveApeWars());
        entry = Assert.Single(world.WarHistory);
        Assert.Equal(world.Year, entry.EndYear);
        Assert.Equal(1, entry.Casualties);
        Assert.Equal("Stopped", entry.Result);
    }

    [Fact]
    public void FailedWarDoesNotCreateHistory()
    {
        var world = CreateWorld();
        Assert.False(world.TryStartApeWar(First, First, false));
        Assert.Empty(world.WarHistory);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SettlersNeitherJoinWarsNorFightOrBecomeWarriorTargets(bool blood)
    {
        var world = CreateWorld();
        var settler = world.AddCritter(CritterSpecies.Ape, new(22, 15));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[settler.Value] = First.Y * world.Width + First.X;
        var targets = (Dictionary<int, (int OriginVillageTile, int TargetVillageTile)>)typeof(SimulationWorld)
            .GetField("_apeSettlerTargets", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        targets[settler.Value] = (First.Y * world.Width + First.X, 25 * world.Width + 45);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, blood));
        Assert.True(world.TryGetCritter(settler, out var colonist));
        Assert.Equal(CritterSpecies.Ape, colonist.Species);
        Assert.False(world.TryGetApeWarSide(settler, out _));
        var warrior = Residents(world, Second).First(c => c.Species is CritterSpecies.ApeWarrior);
        int Index(CritterId id) => Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        var canAttack = typeof(SimulationWorld).GetMethod("CanEatInCurrentContext", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.False((bool)canAttack.Invoke(world, [Index(settler), Index(warrior.Id)])!);
        Assert.False((bool)canAttack.Invoke(world, [Index(warrior.Id), Index(settler)])!);
        var canTarget = typeof(SimulationWorld).GetMethod("CanTargetWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.False((bool)canTarget.Invoke(world, [Index(warrior.Id), Index(settler)])!);
    }

    [Fact]
    public void NaturalWarSelectionDoesNotTargetNearbyWolfDens()
    {
        var world = CreateWorld();
        NaturalEvents.SetEnabled(world, true);
        var den = new GridPosition(First.X + 8, First.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        var home = First.Y * world.Width + First.X;
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var i = 0; i < 50; i++)
        {
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(1 + i % 40, 22 + i / 40));
            homes[id.Value] = home;
        }
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
            .SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        for (var i = 0; i < 5000; i++) Assert.False(WarTestSetup.TryStartFundedVillageWar(world,home));
        Assert.Empty(world.GetActiveApeWars());
    }

    [Fact]
    public void DenWarsKeepFightingAssociatedWolvesAfterDenIsRemoved()
    {
        var world = CreateWorld();
        var den = new GridPosition(First.X + 8, First.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        var wolf = world.AddCritter(CritterSpecies.Wolf, new(den.X + 1, den.Y));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_wolfDenHomes",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[wolf.Value] = den.Y * world.Width + den.X;
        Assert.Equal(den, world.GetWarToolParticipant(den));
        Assert.True(WarTestSetup.StartFundedWar(world,First, den));
        Assert.False(world.TryStartApeWar(Second, den));
        var soldier = Residents(world, First).First(c => c.Species == CritterSpecies.ApeWarrior);
        int Index(CritterId id) => Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        var canEat = typeof(SimulationWorld).GetMethod("CanEatInCurrentContext", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var enemies = typeof(SimulationWorld).GetMethod("AreWarEnemies", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.True((bool)enemies.Invoke(world, [Index(soldier.Id), Index(wolf)])!);
        Assert.True((bool)enemies.Invoke(world, [Index(wolf), Index(soldier.Id)])!);
        Assert.True((bool)canEat.Invoke(world, [Index(soldier.Id), Index(wolf)])!);
        Assert.True((bool)canEat.Invoke(world, [Index(wolf), Index(soldier.Id)])!);
        Assert.Equal(1, Assert.Single(world.GetActiveApeWars()).Armies.Defending.Fighters);
        Assert.True(world.RemoveWolfDenAt(den));
        world.AdvanceApeWars();
        Assert.Single(world.GetActiveApeWars());
        Assert.True((bool)enemies.Invoke(world, [Index(soldier.Id), Index(wolf)])!);
        Assert.True(world.TryGetCritter(wolf, out var survivor));
        Assert.True(world.RemoveCritterAt(survivor.Position));
        world.AdvanceApeWars();
        Assert.Empty(world.GetActiveApeWars());
        var history = Assert.Single(world.WarHistory);
        Assert.Equal("Attackers won", history.Result);
        Assert.Equal(1, history.Casualties);
        Assert.Equal(world.Year, history.EndYear);
    }

    [Fact]
    public void NearbyDenAcrossImpassableTerrainCannotBeTargeted()
    {
        var world = CreateWorld();
        var den = new GridPosition(First.X + 8, First.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            if (dx != 0 || dy != 0) world.SetTerrain(new(den.X + dx, den.Y + dy), Terrain.MegaWall);
        Assert.False(world.TryStartApeWar(First, den));
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(16, true)]
    [InlineData(17, false)]
    public void VillageCanOnlyDeclareWarOnNearbyWolfDens(int distance, bool starts)
    {
        var world = CreateWorld();
        var den = new GridPosition(First.X + distance, First.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        Assert.Equal(starts, WarTestSetup.StartFundedWar(world,First, den));
        Assert.Equal(starts, world.IsApeVillageAtWar(First));
        if (!starts) return;
        Assert.Equal("Wolf Den", Assert.Single(world.GetActiveApeWars()).Defender);
        Assert.True(world.TryStopApeWar(First));
        Assert.NotNull(world.GetWolfDenCharges(den));
        Assert.Empty(world.GetActiveApeWars());
    }

    [Fact]
    public void WolfDenExpeditionDestroysDenAndRestoresRecruits()
    {
        var world = CreateWorld();
        var den = new GridPosition(First.X + 8, First.Y + 3);
        Assert.True(world.TryPlaceWolfDen(den));
        var recruit = Residents(world, First).First(c => c.Species == CritterSpecies.Ape).Id;
        Assert.True(WarTestSetup.StartFundedWar(world,First, den));
        Assert.True(world.TryGetCritter(recruit, out var soldier));
        Assert.Equal(CritterSpecies.ApeWarrior, soldier.Species);
        world.RemoveCritterAt(den);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == recruit);
        typeof(SimulationWorld).GetMethod("MoveCritter", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [index, den.Y * world.Width + den.X, den, false]);
        typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [index, null]);
        // Entering the charged den releases a wolf, which must be defeated first.
        Assert.NotNull(world.GetWolfDenCharges(den));
        var war = Assert.Single(world.GetActiveApeWars());
        var wolves = world.GetApeWarParticipants(war.Id, false);
        Assert.NotEmpty(wolves);
        foreach (var wolf in wolves) Assert.True(world.RemoveCritterAt(wolf.Position));
        world.AdvanceApeWars();
        Assert.Null(world.GetWolfDenCharges(den));
        Assert.Empty(world.GetActiveApeWars());
        Assert.True(world.TryGetCritter(recruit, out var civilian));
        Assert.Equal(CritterSpecies.Ape, civilian.Species);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterVillageWarsChargeBothSidesAndLimitRecruitsToAffordableBudgets(bool blood)
    {
        var world = CreateWorld();
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var side = 0; side < 2; side++)
        for (var i = 0; i < 260; i++)
        {
            var id = world.AddCritter(CritterSpecies.Ape, new(1 + i % 45, 16 + side * 7 + i / 45));
            var home = side == 0 ? First : Second;
            homes[id.Value] = home.Y * world.Width + home.X;
        }
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        var wood=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWood",flags)!.GetValue(world)!;
        var wealth=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWealth",flags)!.GetValue(world)!;
        var a=First.Y*world.Width+First.X;var d=Second.Y*world.Width+Second.X;
        wood[a]=7;wealth[a]=5;wood[d]=4;wealth[d]=3;
        Assert.True(world.TryStartApeWar(First,Second,blood));
        Assert.Equal(5,Residents(world,First).Count(c=>c.Species is CritterSpecies.ApeWarrior));
        Assert.Equal(3,Residents(world,Second).Count(c=>c.Species is CritterSpecies.ApeWarrior));
        Assert.Equal(2,wood[a]);Assert.Equal(1,wood[d]);Assert.Equal(0,wealth[a]);Assert.Equal(0,wealth[d]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OngoingInterVillageWarDraftsNewUnemployedResidentsAndRestoresThemOnPeace(bool camp)
    {
        var world = camp ? CreateCampWarWorld(false) : CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var recruit = world.AddCritter(CritterSpecies.Ape, new(40, 26));
        homes[recruit.Value] = First.Y * world.Width + First.X;
        world.AdvanceApeWars();
        Assert.True(world.TryGetCritter(recruit, out var soldier));
        Assert.Equal(CritterSpecies.ApeWarrior, soldier.Species);
        Assert.True(world.TryGetApeWarSide(recruit, out var attacking));
        Assert.True(attacking);
        Assert.True(world.TryStopApeWar(First));
        Assert.True(world.TryGetCritter(recruit, out var civilian));
        Assert.Equal(CritterSpecies.Ape, civilian.Species);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarriorInterceptsEnemyAcrossPlanetoidSeam(bool defending)
    {
        const int size = 24;
        var world = new SimulationWorld(3 * size, 2 * size, Terrain.Plains, seed: 17)
        { Body = WorldBody.Planetoid, ApeVillageMergingEnabled = false };
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var first = new GridPosition(12, 10);
        var second = new GridPosition(36, 10);
        Assert.True(world.TrySpawnTestApeVillage(first));
        Assert.True(world.TrySpawnTestApeVillage(second));
        var start = new GridPosition(12, 0);
        var across = PlanetoidLayout.Offset(start, 0, -1, size);
        var enemyPosition = new GridPosition(across.X, across.Y - 2);
        var warrior = world.AddCritter(CritterSpecies.ApeWarrior, start);
        var enemy = world.AddCritter(CritterSpecies.ApeWarrior, enemyPosition);
        Assert.True(world.TryAssignApeToVillage(warrior, defending ? second : first));
        Assert.True(world.TryAssignApeToVillage(enemy, defending ? first : second));
        Assert.True(WarTestSetup.StartFundedWar(world,first, second));
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == warrior);
        typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [index, null]);
        Assert.True(world.TryGetCritter(warrior, out var moved));
        Assert.Equal(across, moved.Position);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HalfTheDefendersAdvanceWhileTheRestPatrolAndAssignmentsRemainStable(bool blood, bool camp)
    {
        var world = camp ? CreateCampWarWorld(false) : CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world, First, Second, blood));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var wars = (System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars", flags)!.GetValue(world)!;
        var war = wars[First.Y * world.Width + First.X]!;
        var defenders = (HashSet<int>)war.GetType().GetField("DefendingWarriors")!.GetValue(war)!;
        var refresh = typeof(SimulationWorld).GetMethod("RefreshDefendingArmyDeployment", flags)!;
        refresh.Invoke(world, [war]);
        var advancing = (HashSet<int>)war.GetType().GetField("AdvancingDefenders")!.GetValue(war)!;
        Assert.Equal(defenders.Count / 2, advancing.Count);
        Assert.NotEmpty(advancing);
        var originalAssignment = advancing.Order().ToArray();
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, world.Tick + SimulationWorld.TicksPerSecond);
        refresh.Invoke(world, [war]);
        Assert.Equal(originalAssignment, advancing.Order());
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", flags)!;
        var front = advancing.First();
        var home = defenders.Except(advancing).First();
        var distances = (int[])typeof(SimulationWorld).GetMethod("GetDefendingArmyAdvanceDistances", flags)!.Invoke(world, [war])!;
        Assert.True(world.TryGetCritter(new(front), out var starting));
        var distanceBefore = distances[starting.Position.Y * world.Width + starting.Position.X];
        for (var step = 0; step < 12; step++)
        {
            mover.Invoke(world, [IndexOf(front), null]);
            mover.Invoke(world, [IndexOf(home), null]);
        }
        Assert.True(world.TryGetCritter(new(front), out var advanced));
        Assert.True(distances[advanced.Position.Y * world.Width + advanced.Position.X] < distanceBefore);
        Assert.True(world.TryGetCritter(new(home), out var patrolling));
        Assert.InRange(Math.Abs(patrolling.Position.X - Second.X), 0, 8);
        Assert.InRange(Math.Abs(patrolling.Position.Y - Second.Y), 0, 8);
        var survivor = defenders.Except(advancing).First();
        Assert.True(world.TryGetCritter(new(front), out advanced));
        world.RemoveCritterAt(advanced.Position);
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, world.Tick + SimulationWorld.TicksPerSecond);
        refresh.Invoke(world, [war]);
        Assert.Equal((defenders.Count - 1) / 2, advancing.Count);
        Assert.DoesNotContain(front, advancing);
        Assert.True(world.TryGetCritter(new(survivor), out _));

        int IndexOf(int id) => Enumerable.Range(0, world.CritterCount).Single(index => world.GetCritter(index).Id.Value == id);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void DefendersPatrolRespectReservationsAndStillAttackInvaders(bool blood, bool camp)
    {
        var world = camp ? CreateCampWarWorld(false) : CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, blood));
        var defender = Residents(world, Second).First(c => c.Species == CritterSpecies.ApeWarrior).Id;
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.True(world.TryGetCritter(defender, out var starting));
        for (var step = 0; step < 5; step++)
            Assert.Null(mover.Invoke(world, [IndexOf(defender), null]));
        Assert.True(world.TryGetCritter(defender, out var advanced));
        Assert.NotEqual(starting.Position, advanced.Position);
        Assert.InRange(Math.Abs(advanced.Position.X - Second.X), 0, 8);
        Assert.InRange(Math.Abs(advanced.Position.Y - Second.Y), 0, 8);
        Assert.True(world.TryGetCritter(defender, out var before));
        var reserved = new HashSet<GridPosition>();
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++) reserved.Add(new(before.Position.X + dx, before.Position.Y + dy));
        Assert.Null(mover.Invoke(world, [IndexOf(defender), reserved]));
        Assert.True(world.TryGetCritter(defender, out var after));
        Assert.Equal(before.Position, after.Position);
        var enemyPosition = new[] { new GridPosition(after.Position.X + 1, after.Position.Y),
                new GridPosition(after.Position.X - 1, after.Position.Y), new GridPosition(after.Position.X, after.Position.Y + 1),
                new GridPosition(after.Position.X, after.Position.Y - 1) }
            .First(p => !world.IsOccupied(p));
        var enemy = world.AddCritter(CritterSpecies.ApeWarrior, enemyPosition);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[enemy.Value] = First.Y * world.Width + First.X;
        Assert.Equal(enemyPosition, (GridPosition)mover.Invoke(world, [IndexOf(defender), null])!);

        int IndexOf(CritterId id) => Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BarbarianCampsCanAttackInEitherWarWithTheirExistingFighters(bool blood, bool coastal)
    {
        var world = CreateCampWarWorld(coastal);
        var dog = world.AddCritter(CritterSpecies.Dog, new(40, 26));
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[dog.Value] = Second.Y * world.Width + Second.X;
        var roles = Residents(world, Second).ToDictionary(c => c.Id, c => c.Species);
        Assert.Equal(Second, world.GetWarToolParticipant(Second));
        Assert.True(WarTestSetup.StartFundedWar(world,Second, First, blood));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal("Raid", war.WarType);
        Assert.Equal(11, war.Armies.Attacking.Fighters);
        Assert.Equal(11, war.Armies.Attacking.StartingFighters);
        Assert.Equal(1, war.Armies.Attacking.StopAt);
        Assert.All(Residents(world, Second), c =>
        {
            Assert.Equal(roles[c.Id], c.Species);
            Assert.True(world.TryGetApeWarSide(c.Id, out var attacking));
            Assert.True(attacking);
        });
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(Second));
        // Chiefs and dogs keep fighting after the ordinary warriors and pirates are gone.
        foreach (var resident in Residents(world, Second).Where(c =>
                     c.Species is not (CritterSpecies.ApeChieftain or CritterSpecies.Dog)))
            world.RemoveCritterAt(resident.Position);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(Second));
        Assert.Equal(2, Assert.Single(world.GetActiveApeWars()).Armies.Attacking.Fighters);
        Assert.True(world.TryGetCritter(dog, out var dogSnapshot));
        world.RemoveCritterAt(dogSnapshot.Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(Second));
        Assert.All(Residents(world, Second), c => Assert.Equal(roles[c.Id], c.Species));
    }

    [Fact]
    public void BarbarianCampCanAttackAnotherCampAndStopWithoutChangingRoles()
    {
        var world = CreateCampWarWorld(true);
        var third = new GridPosition(12, 23);
        Assert.True(world.TrySpawnBarbarianApeVillage(third));
        var roles = Residents(world, Second).Concat(Residents(world, third))
            .ToDictionary(c => c.Id, c => c.Species);
        Assert.True(WarTestSetup.StartFundedWar(world,Second, third));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal("Clan War", war.WarType);
        Assert.Equal(10, war.Armies.Attacking.Fighters);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(Second));
        Assert.True(world.TryStopApeWar(third));
        Assert.All(Residents(world, Second).Concat(Residents(world, third)), c => Assert.Equal(roles[c.Id], c.Species));
    }

    [Fact]
    public void ActiveWarsListConcurrentWarsOnceAndGiveNewWarsFreshHistoryIds()
    {
        var world = CreateWorld();
        Assert.Empty(world.GetActiveApeWars());
        Assert.True(world.TryStartApeCivilWar(First));
        Assert.True(world.TryStartApeCivilWar(Second));
        var wars = world.GetActiveApeWars();
        Assert.Equal(2, wars.Count);
        Assert.NotEqual(wars[0].Id, wars[1].Id);
        Assert.Equal($"Village #{world.GetApeVillageId(First)}", wars[0].Attacker);
        Assert.Equal(wars[0].Attacker, wars[0].Defender);
        Assert.Equal(First, wars[0].AttackerPosition);
        Assert.Equal(First, wars[0].DefenderPosition);
        Assert.All(wars, war => Assert.Equal("Civil War", war.WarType));
        Assert.True(world.TryStopApeWar(First));
        Assert.Equal(wars[1].Id, Assert.Single(world.GetActiveApeWars()).Id);
        Assert.True(world.TryStartApeCivilWar(First));
        Assert.DoesNotContain(world.GetActiveApeWars(), war => war.Id == wars[0].Id);
        Assert.True(world.TryStopApeWar(First));
        Assert.True(world.TryStopApeWar(Second));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var betweenVillages = Assert.Single(world.GetActiveApeWars());
        Assert.Equal($"Village #{world.GetApeVillageId(First)}", betweenVillages.Attacker);
        Assert.Equal($"Village #{world.GetApeVillageId(Second)}", betweenVillages.Defender);
        Assert.Equal(First, betweenVillages.AttackerPosition);
        Assert.Equal(Second, betweenVillages.DefenderPosition);
        Assert.Equal("War", betweenVillages.WarType);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void WarStatusTracksBothArmiesAndTheirActualStopThresholds(bool civil, bool blood)
    {
        var world = CreateWorld();
        var inspected = Residents(world, First).First().Id;
        Assert.Null(world.GetApeWarStatus(inspected));
        Assert.True(civil ? world.TryStartApeCivilWar(First) : WarTestSetup.StartFundedWar(world,First, Second, blood));
        var status = world.GetApeWarStatus(inspected)!;
        var active = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(status, active.Armies);
        Assert.Equal(civil ? "Civil War" : blood ? "Blood War" : "War", active.WarType);
        Assert.Equal(civil ? 5 : 10, status.Attacking.Fighters);
        Assert.Equal(civil ? 5 : 10, status.Defending.Fighters);
        Assert.Equal(status.Attacking.Fighters, status.Attacking.StartingFighters);
        Assert.Equal(status.Defending.Fighters, status.Defending.StartingFighters);
        Assert.Equal(status.Attacking.StartingFighters / 10, status.Attacking.StopAt);
        Assert.Equal(blood, status.Defending.PopulationTarget);
        Assert.Equal(civil || blood ? 0 : 1, status.Defending.StopAt);
        var casualty = Residents(world, First).First(c => c.Id != inspected &&
            world.TryGetApeWarSide(c.Id, out var attacking) && attacking && c.Species == CritterSpecies.ApeWarrior);
        world.RemoveCritterAt(casualty.Position);
        var updated = world.GetApeWarStatus(inspected)!;
        Assert.Equal(status.Attacking.Fighters - 1, updated.Attacking.Fighters);
        Assert.Equal(status.Attacking.StartingFighters, updated.Attacking.StartingFighters);
        Assert.Equal(status.Defending, updated.Defending);
        Assert.True(world.TryStopApeWar(First));
        Assert.Null(world.GetApeWarStatus(inspected));
    }

    [Theory]
    [InlineData(ApeCulture.Monarchy)]
    [InlineData(ApeCulture.Luddite)]
    public void CivilWarStatusAppliesVillageCultureOnlyToDefenders(ApeCulture culture)
    {
        var world = CreateWorld();
        var cultures = (Dictionary<int, ApeCulture>)typeof(SimulationWorld)
            .GetField("_apeVillageCultures", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        cultures[First.Y * world.Width + First.X] = culture;
        Assert.True(world.TryStartApeCivilWar(First));
        var status = world.GetApeWarStatus(Residents(world, First).First().Id)!;
        Assert.Null(status.Attacking.Culture);
        Assert.Equal(culture, status.Defending.Culture);
    }

    [Fact]
    public void BarbarianExpeditionLimitsDeploymentToDoubleTheCampDefenders()
    {
        var world = CreateCampWarWorld(false);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var campDog = world.AddCritter(CritterSpecies.Dog, new(40, 26));
        homes[campDog.Value] = Second.Y * world.Width + Second.X;
        var attackingDog = world.AddCritter(CritterSpecies.Dog, new(41, 26));
        homes[attackingDog.Value] = First.Y * world.Width + First.X;
        for (var i = 0; i < 150; i++)
        {
            var id = world.AddCritter(CritterSpecies.Ape, new(1 + i % 45, 20 + i / 45));
            homes[id.Value] = First.Y * world.Width + First.X;
        }
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var expedition = Residents(world, First).Where(c => world.TryGetApeWarSide(c.Id, out var attacking) && attacking).ToArray();
        Assert.Equal(Residents(world, Second).Length * 2, expedition.Length);
        Assert.Contains(expedition, c => c.Id == attackingDog);
        Assert.All(expedition, c => Assert.Equal($"B Attacking camp #{world.GetApeVillageId(Second)}", world.GetApeWarBehavior(c.Id)));
        Assert.Contains(Residents(world, First), c => c.Species is CritterSpecies.Ape);
        Assert.Equal($"B Defending camp #{world.GetApeVillageId(Second)}", world.GetApeWarBehavior(campDog));
    }

    [Theory]
    [InlineData(false, false, "W")]
    [InlineData(false, true, "B")]
    [InlineData(true, false, "C")]
    public void WarBehaviorShowsKindRoleAndVillage(bool civil, bool blood, string kind)
    {
        var world = CreateWorld();
        Assert.True(civil ? world.TryStartApeCivilWar(First) : WarTestSetup.StartFundedWar(world,First, Second, blood));
        var targetVillage = world.GetApeVillageId(civil ? First : Second);
        var sides = new HashSet<bool>();
        for (var i = 0; i < world.CritterCount; i++)
        {
            var critter = world.GetCritter(i);
            if (!world.TryGetApeWarSide(critter.Id, out var attacking))
                continue;
            sides.Add(attacking);
            Assert.Equal($"{kind} {(attacking ? "Attacking" : "Defending")} village #{targetVillage}",
                world.GetApeWarBehavior(critter.Id));
        }
        Assert.Equal(2, sides.Count);
    }

    private static readonly GridPosition First = new(10, 10), Second = new(30, 10);

    private static SimulationWorld CreateCampWarWorld(bool coastal)
    {
        var world = new SimulationWorld(50, 30, Terrain.Plains, seed: 17);
        world.ApeVillageMergingEnabled = false;
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        if (coastal)
        {
            for (var y = 8; y <= 13; y++)
            for (var x = 28; x <= 33; x++)
                world.SetTerrain(new(x, y), Terrain.Beach);
            world.SetTerrain(new(30, 11), Terrain.Shallows);
        }
        Assert.True(world.TrySpawnBarbarianApeVillage(Second));
        return world;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void CampTargetsForceBloodWarAndKeepBarbarianRoles(bool requestedBloodWar, bool coastal)
    {
        var world = CreateCampWarWorld(coastal);
        var roles = Residents(world, Second).ToDictionary(c => c.Id, c => c.Species);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, requestedBloodWar));
        var wars = (System.Collections.IDictionary)typeof(SimulationWorld)
            .GetField("_apeWars", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var war = wars[First.Y * world.Width + First.X]!;
        Assert.True((bool)war.GetType().GetField("BloodWar")!.GetValue(war)!);
        Assert.All(Residents(world, Second), c =>
        {
            Assert.Equal(roles[c.Id], c.Species);
            Assert.True(world.IsBarbarianApe(c.Id));
        });
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First));
        var chief = Residents(world, Second).Single(c => c.Species == CritterSpecies.ApeChieftain).Id;
        foreach (var resident in Residents(world, Second).Where(c => c.Species != CritterSpecies.ApeChieftain))
            world.RemoveCritterAt(resident.Position);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First));
        Assert.True(world.TryGetCritter(chief, out var lastDefender));
        Assert.Equal(CritterSpecies.ApeChieftain, lastDefender.Species);
        Assert.Equal(Second, world.GetApeHomeVillage(chief));
        world.RemoveCritterAt(lastDefender.Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.False(world.IsApeVillageAtWar(Second));
    }

    [Fact]
    public void NaturalWarRollCanTargetCampAboveFiveApes()
    {
        var world = CreateCampWarWorld(false);
        var tile = First.Y * world.Width + First.X;
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var i = Residents(world, First).Length; i < SimulationWorld.VillageWarPopulationThreshold; i++)
        {
            var id = world.AddCritter(CritterSpecies.Ape, new(1 + i % 45, 20 + i / 45));
            homes[id.Value] = tile;
        }
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
            .SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        for (var attempt = 0; attempt < 10000 && !world.IsApeVillageAtWar(First); attempt++) WarTestSetup.TryStartFundedVillageWar(world,tile);
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(Second, war.DefenderPosition);
    }
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public void VeteransRemainWarriorsAfterWarIncludingWorkersAndSailors(bool civil, bool blood, bool sea)
    {
        var world = CreateWorld();
        var resident = Residents(world, civil ? First : Second).First();
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        if (blood)
            typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [indices[resident.Id.Value], CritterSpecies.ApeScholar, true, true]);
        Assert.True(civil ? world.TryStartApeCivilWar(First) : WarTestSetup.StartFundedWar(world,First, Second, blood));
        var record = typeof(SimulationWorld).GetMethod("RecordWarriorCombatKill", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var i = 0; i < 5; i++) record.Invoke(world, [indices[resident.Id.Value]]);
        var seaPosition = new GridPosition(20, 20);
        if (sea)
        {
            world.SetTerrain(seaPosition, Terrain.Ocean);
            typeof(SimulationWorld).GetMethod("MoveCritter", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [indices[resident.Id.Value], seaPosition.Y * world.Width + seaPosition.X, seaPosition, false]);
        }
        Assert.True(world.TryStopApeWar(First));
        if (sea)
            typeof(SimulationWorld).GetMethod("TryReturnWarSailor", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(world, [indices[resident.Id.Value], null]);
        Assert.True(world.TryGetCritter(resident.Id, out var veteran));
        Assert.Equal(CritterSpecies.ApeWarrior, veteran.Species);
        Assert.True(veteran.IsVeteranWarrior);
        Assert.Equal(5, veteran.CombatKills);
        Assert.False(world.TryGetApeWarSide(resident.Id, out _));
        if (sea) Assert.NotEqual(seaPosition, veteran.Position);
    }

    [Fact]
    public void ReturningVeteranReplacesRegularWarriorWhenDistrictIsFull()
    {
        var world = CreateWorld();
        Assert.True(world.TryBuildApeStructure(First.Y * world.Width + First.X, ApeStructureKind.MilitaryDistrict));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var change = typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var regulars = Residents(world, First).Take(4).ToArray();
        foreach (var regular in regulars)
            change.Invoke(world, [indices[regular.Id.Value], CritterSpecies.ApeWarrior, true, true]);
        var levy = Residents(world, First).First(c => c.Species == CritterSpecies.Ape);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var record = typeof(SimulationWorld).GetMethod("RecordWarriorCombatKill", BindingFlags.Instance | BindingFlags.NonPublic)!;
        for (var i = 0; i < 5; i++) record.Invoke(world, [indices[levy.Id.Value]]);
        Assert.True(world.TryStopApeWar(First));
        Assert.Equal(4, world.GetApeVillageWarriorCount(First));
        Assert.True(world.TryGetCritter(levy.Id, out var veteran));
        Assert.True(veteran.IsVeteranWarrior);
        Assert.Equal(3, regulars.Count(c => world.TryGetCritter(c.Id, out var current) && current.Species == CritterSpecies.ApeWarrior));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeLumberjack)]
    [InlineData(CritterSpecies.ApeScholar)]
    public void MarchingWarriorPushesThroughCivilianBlockade(CritterSpecies civilian)
    {
        var world = CreateWorld();
        world.RemoveCritterAt(Residents(world, First).Last().Position);
        var warrior = world.AddCritter(CritterSpecies.ApeWarrior, new(15, 10));
        Assert.True(world.TryAssignApeToVillage(warrior, First));
        for (var y = 9; y <= 11; y++) world.AddCritter(civilian, new(16, y));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(world, [indices[warrior.Value], null]);
        Assert.True(world.TryGetCritter(warrior, out var moved));
        Assert.Equal(16, moved.Position.X);
        Assert.Equal(3, world.GetCritterCount(civilian));
    }

    private static SimulationWorld CreateWorld()
    {
        var world = new SimulationWorld(50, 30, Terrain.Plains, seed: 17);
        world.ApeVillageMergingEnabled = false;
        for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(First));
        Assert.True(world.TrySpawnTestApeVillage(Second));
        for (var i = world.CritterCount - 1; i >= 0; i--)
            world.RemoveCritterAt(world.GetCritter(i).Position);
        Assert.True(world.TryPlaceApeBuilding(new(9, 10), ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryPlaceApeBuilding(new(29, 10), ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryPlaceApeBuilding(new(10, 9), ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryPlaceApeBuilding(new(30, 9), ApeStructureKind.ResidentialDistrict));
        foreach (var village in new[] { First, Second })
            for (var i = 0; i < 10; i++)
            {
                var id = world.AddCritter(CritterSpecies.Ape, new(village.X + i % 5, village.Y + i / 5));
                Assert.True(world.TryAssignApeToVillage(id, village));
            }
        return world;
    }
    private static CritterSnapshot[] Residents(SimulationWorld world, GridPosition village) =>
        Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(c => world.GetApeHomeVillage(c.Id) == village).ToArray();

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.Ape)]
    public void MilitaryCanCrossWaterOnlyDuringWarAndReturnAfterPeace(CritterSpecies species)
    {
        var world = CreateWorld();
        var position = new GridPosition(19, 15);
        world.RemoveCritterAt(Residents(world, First).First().Position);
        world.RemoveCritterAt(Residents(world, First).First().Position);
        var id = world.AddCritter(species, position);
        Assert.True(world.TryAssignApeToVillage(id, First));
        // Two ocean barriers prevent a land route, including around the wrapped world.
        for (var y = 0; y < world.Height; y++)
            foreach (var x in new[] { 0, 20, 21, 22 })
                world.SetTerrain(new(x, y), Terrain.Ocean);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var canLive = typeof(SimulationWorld).GetMethod("CanCritterLiveOn", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var water = 15 * world.Width + 20;
        Assert.Equal(species == CritterSpecies.ApeWarrior, (bool)canLive.Invoke(world, [indices[id.Value], water])!);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        Assert.True((bool)canLive.Invoke(world, [indices[id.Value], water])!);
        var move = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        move.Invoke(world, [indices[id.Value], null]);
        Assert.True(world.TryGetCritter(id, out var afloat));
        Assert.Equal(20, afloat.Position.X);
        Assert.Equal(species == CritterSpecies.Ape ? CritterSpecies.ApeWarrior : species, afloat.Species);
        foreach (var enemy in Residents(world, Second).Where(c => c.Species == CritterSpecies.ApeWarrior))
            world.RemoveCritterAt(enemy.Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.True((bool)canLive.Invoke(world, [indices[id.Value], water])!);
        var returnHome = typeof(SimulationWorld).GetMethod("TryReturnWarSailor", BindingFlags.Instance | BindingFlags.NonPublic)!;
        returnHome.Invoke(world, [indices[id.Value], null]);
        Assert.True(world.TryGetCritter(id, out var landed));
        Assert.Equal(19, landed.Position.X);
        Assert.Equal(species, landed.Species);
        Assert.Equal(species == CritterSpecies.ApeWarrior, (bool)canLive.Invoke(world, [indices[id.Value], water])!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BothSidesLevyEveryUnemployedApeAndCannotJoinAnotherWar(bool blood)
    {
        var world = CreateWorld();
        Assert.False(world.TryStartApeWar(First, First));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, blood));
        foreach (var village in new[] { First, Second })
        {
            Assert.True(world.IsApeVillageAtWar(village));
            Assert.Equal(10, Residents(world, village).Count(c => c.Species == CritterSpecies.ApeWarrior));
            Assert.DoesNotContain(Residents(world, village), c => c.Species == CritterSpecies.Ape);
        }
        Assert.False(world.TryStartApeWar(Second, First));
    }

    [Fact]
    public void CrowdedWartimeMovementKeepsEveryCritterInItsOwnTile()
    {
        var world = CreateWorld();
        world.SeasonsEnabled = false;
        for (var i = 0; i < 32; i++)
        {
            var position = new GridPosition(16 + i % 8, 5 + i / 8);
            var id = world.AddCritter(CritterSpecies.ApeWarrior, position);
            Assert.True(world.TryAssignApeToVillage(id, position.X < 20 ? First : Second));
        }
        var initial = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .ToDictionary(c => c.Id, c => c.Position);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var moved = false;
        for (var tick = 0; tick < 400; tick++)
        {
            world.AdvanceOneTick();
            var occupied = new HashSet<GridPosition>();
            for (var index = 0; index < world.CritterCount; index++)
            {
                var critter = world.GetCritter(index);
                Assert.True(occupied.Add(critter.Position), $"Two critters share {critter.Position} at tick {world.Tick}.");
                Assert.True(world.TryGetCritterAt(critter.Position, out var occupant));
                Assert.Equal(critter.Id, occupant.Id);
                moved |= initial.TryGetValue(critter.Id, out var start) && critter.Position != start;
            }
        }
        Assert.True(moved);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior, 0)]
    [InlineData(CritterSpecies.ApeChieftain, 0)]
    [InlineData(CritterSpecies.ApeWarrior, 1)]
    [InlineData(CritterSpecies.ApeWarrior, 2)]
    public void CrowdedArmySidestepsOnlyWhenAnOpenRouteLeadsForward(CritterSpecies species, int obstruction)
    {
        var world = CreateWorld();
        foreach (var resident in Residents(world, First).Take(4)) world.RemoveCritterAt(resident.Position);
        var start = new GridPosition(15, 10);
        var id = world.AddCritter(species, start);
        Assert.True(world.TryAssignApeToVillage(id, First));
        var allies = new List<CritterId>();
        for (var y = 9; y <= 11; y++)
        {
            var ally = world.AddCritter(CritterSpecies.ApeWarrior, new(16, y));
            Assert.True(world.TryAssignApeToVillage(ally, First));
            allies.Add(ally);
        }
        var reserved = new HashSet<GridPosition>();
        for (var y = 6; y <= 14; y++)
            for (var x = 11; x <= 19; x++)
            {
                if (y == 10) continue;
                if (obstruction == 1) reserved.Add(new(x, y));
                if (obstruction == 2 && x != 16) world.SetTerrain(new(x, y), Terrain.Mountain);
            }
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var visited = new HashSet<GridPosition> { start };
        for (var step = 0; step < 4; step++)
        {
            Assert.Null(mover.Invoke(world, [indices[id.Value], reserved]));
            Assert.True(world.TryGetCritter(id, out var moved));
            if (species == CritterSpecies.ApeWarrior)
            {
                Assert.True(moved.Position.X > start.X, "Warriors should swap through friendly lines.");
                Assert.DoesNotContain(moved.Position, reserved);
                Assert.True(world.TryGetCritterAt(moved.Position, out var occupant));
                Assert.Equal(id, occupant.Id);
            }
            else if (obstruction != 0)
                Assert.Equal(start, moved.Position);
            else
            {
                Assert.True(visited.Add(moved.Position), "Sidestepping must not oscillate between tiles.");
                if (step == 0) Assert.Equal(start.X, moved.Position.X);
                if (step == 3) Assert.True(moved.Position.X > start.X);
            }
        }
        for (var i = 0; i < allies.Count; i++)
        {
            Assert.True(world.TryGetCritter(allies[i], out var ally));
            Assert.True(world.TryGetCritterAt(ally.Position, out var occupant));
            Assert.Equal(allies[i], occupant.Id);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefeatTransfersEligibleStoresOnceAndDemobilizesSurvivors(bool attackerLoses)
    {
        var world = CreateWorld();
        var loser = attackerLoses ? First : Second;
        var winner = attackerLoses ? Second : First;
        world.StoreApeVillageFood(loser, 10);
        world.StoreApeVillageFood(winner, 5);
        var totalFood = world.GetApeVillageFood(loser) + world.GetApeVillageFood(winner);
        var loserFood = world.GetApeVillageFood(loser);
        var winnerFood = world.GetApeVillageFood(winner);
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        wood[loser.Y * world.Width + loser.X] = 12;
        wood[winner.Y * world.Width + winner.X] = 3;
        var army = Residents(world, loser).Where(c => c.Species == CritterSpecies.ApeWarrior).ToArray();
        foreach (var c in army.Take(8)) world.RemoveCritterAt(c.Position);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(loser));
        world.RemoveCritterAt(army[8].Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(loser));
        var lootedFood = attackerLoses ? 0 : Math.Min(loserFood, world.GetApeVillageFoodCapacity(winner) - winnerFood);
        Assert.Equal(loserFood - lootedFood, world.GetApeVillageFood(loser));
        Assert.Equal(winnerFood + lootedFood, world.GetApeVillageFood(winner));
        Assert.Equal(attackerLoses ? 3 : 15, world.GetApeVillageWood(winner));
        Assert.Equal(attackerLoses ? 12 : 0, world.GetApeVillageWood(loser));
        Assert.All(Residents(world, winner), c => Assert.Equal(CritterSpecies.Ape, c.Species));
        world.AdvanceApeWars();
        Assert.Equal(winnerFood + lootedFood, world.GetApeVillageFood(winner));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefeatedAttackersKeepFoodAndDefendersReceiveNoFood(bool bloodWar)
    {
        var world = CreateWorld();
        world.StoreApeVillageFood(First, 10);
        world.StoreApeVillageFood(Second, 5);
        var attackingFood = world.GetApeVillageFood(First);
        var defendingFood = world.GetApeVillageFood(Second);
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
        foreach (var fighter in Residents(world, First).Where(c => c.Species == CritterSpecies.ApeWarrior).ToArray())
            world.RemoveCritterAt(fighter.Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.Equal(attackingFood, world.GetApeVillageFood(First));
        Assert.Equal(defendingFood, world.GetApeVillageFood(Second));
        world.AdvanceApeWars();
        Assert.Equal(defendingFood, world.GetApeVillageFood(Second));
    }

    [Fact]
    public void ArmiesMarchAndFightWhenWarIsStartedFromBuildings()
    {
        var world = CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,new(9, 10), new(29, 10)));
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var fought = false;
        for (var step = 0; step < 300 && world.IsApeVillageAtWar(First); step++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)step * 3 * SimulationWorld.TicksPerSecond);
            var ids = Enumerable.Range(0, world.CritterCount).Select(i => world.GetCritter(i).Id).ToArray();
            foreach (var id in ids)
            {
                if (!world.TryGetCritter(id, out var critter) || critter.Species != CritterSpecies.ApeWarrior) continue;
                if (mover.Invoke(world, [indices[id.Value], null]) is GridPosition enemy)
                {
                    fought = true;
                    world.CommitEncounter(critter.Position, enemy);
                }
            }
            world.AdvanceApeWars();
        }
        Assert.True(fought);
        Assert.False(world.IsApeVillageAtWar(First));
    }

    [Fact]
    public void OpposingWarriorsCanFightDuringWar()
    {
        var world = CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second));
        var first = Residents(world, First).First(c => c.Species == CritterSpecies.ApeWarrior);
        var second = Residents(world, Second).First(c => c.Species == CritterSpecies.ApeWarrior);
        world.CommitEncounter(first.Position, second.Position);
        Assert.True(
            !world.TryGetCritter(first.Id, out var firstAfter) || firstAfter.Energy < first.Energy ||
            !world.TryGetCritter(second.Id, out var secondAfter) || secondAfter.Energy < second.Energy);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyBloodWarAttackersTargetWorkers(bool bloodWar)
    {
        var world = CreateWorld();
        var workers = new List<CritterId>();
        foreach (var village in new[] { First, Second })
        {
            var resident = Residents(world, village).First();
            world.RemoveCritterAt(resident.Position);
            var worker = world.AddCritter(CritterSpecies.ApeFarmer, resident.Position);
            Assert.True(world.TryAssignApeToVillage(worker, village));
            workers.Add(worker);
        }
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
        var attacker = Residents(world, First).First(c => c.Species == CritterSpecies.ApeWarrior);
        var defender = Residents(world, Second).First(c => c.Species == CritterSpecies.ApeWarrior);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var canAttack = typeof(SimulationWorld).GetMethod("CanEatInCurrentContext", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.Equal(bloodWar, (bool)canAttack.Invoke(world, [indices[attacker.Id.Value], indices[workers[1].Value]])!);
        Assert.False((bool)canAttack.Invoke(world, [indices[defender.Id.Value], indices[workers[0].Value]])!);
        Assert.False((bool)canAttack.Invoke(world, [indices[attacker.Id.Value], indices[workers[0].Value]])!);
    }

    [Fact]
    public void BloodWarContinuesAfterArmyDefeatWhenDefendersAreNotOutnumberedTwoToOne()
    {
        var world = CreateWorld();
        // Start with a one-warrior army so keeping one survivor does not itself
        // end the war at the attacker's ninety-percent-loss threshold.
        foreach (var resident in Residents(world, First).Skip(1))
            world.RemoveCritterAt(resident.Position);
        world.RemoveCritterAt(Residents(world, Second).First().Position);
        var worker = world.AddCritter(CritterSpecies.ApeLumberjack, new(20, 25));
        Assert.True(world.TryAssignApeToVillage(worker, Second));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar: true));
        // A worker arriving after mobilization is still a blood-war target.
        world.RemoveCritterAt(new(20, 25));
        worker = world.AddCritter(CritterSpecies.ApeLumberjack, new(20, 25));
        Assert.True(world.TryAssignApeToVillage(worker, Second));
        foreach (var resident in Residents(world, Second).Where(c => c.Id != worker))
            world.RemoveCritterAt(resident.Position);
        // One attacking warrior against one worker is below the surrender ratio.
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First));
        var attacker = Residents(world, First).First(c => c.Species == CritterSpecies.ApeWarrior);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var reached = false;
        for (var step = 0; step < 40; step++)
            if (mover.Invoke(world, [indices[attacker.Id.Value], null]) is GridPosition target)
            {
                Assert.Equal(new GridPosition(20, 25), target);
                reached = true;
                break;
            }
        Assert.True(reached);
        world.RemoveCritterAt(new(20, 25));
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
    }

    [Fact]
    public void BloodWarEndsAtNinetyPercentAttackerLosses()
    {
        var world = CreateWorld();
        // Ten initial warriors make the 90% threshold exact.
        var resident = Residents(world, First).First();
        world.RemoveCritterAt(resident.Position);
        var standing = world.AddCritter(CritterSpecies.ApeWarrior, resident.Position);
        Assert.True(world.TryAssignApeToVillage(standing, First));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar: true));
        var army = Residents(world, First).Where(c => c.Species == CritterSpecies.ApeWarrior).ToArray();
        Assert.Equal(10, army.Length);
        foreach (var unit in army.Take(8)) world.RemoveCritterAt(unit.Position);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First));
        world.RemoveCritterAt(army[8].Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.NotEmpty(Residents(world, Second));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StoppingEitherSideEndsEitherWarWithoutSpoils(bool bloodWar, bool stopDefender)
    {
        var world = CreateWorld();
        world.StoreApeVillageFood(First, 10);
        world.StoreApeVillageFood(Second, 5);
        var firstFood = world.GetApeVillageFood(First);
        var secondFood = world.GetApeVillageFood(Second);
        Assert.False(world.TryStopApeWar(First));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
        // Associated buildings must work just like clicking the village itself.
        Assert.True(world.TryStopApeWar(stopDefender ? new(29, 10) : new(9, 10)));
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.False(world.IsApeVillageAtWar(Second));
        Assert.Equal(firstFood, world.GetApeVillageFood(First));
        Assert.Equal(secondFood, world.GetApeVillageFood(Second));
        Assert.All(Residents(world, First).Concat(Residents(world, Second)),
            c => Assert.Equal(CritterSpecies.Ape, c.Species));
        Assert.False(world.TryStopApeWar(Second));
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefenderCanStopWarAfterAllAttackersDisappear(bool bloodWar)
    {
        var world = CreateWorld();
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar));
        foreach (var resident in Residents(world, First)) world.RemoveCritterAt(resident.Position);
        Assert.True(world.TryStopApeWar(Second));
        Assert.False(world.IsApeVillageAtWar(Second));
        Assert.False(world.IsApeVillageAtWar(First));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CivilWarLeavesWorkersEmployedAndRestoresLeviesWithoutTransferringStores(bool manualStop)
    {
        var world = CreateWorld();
        var workers = new[] { CritterSpecies.ApeFarmer, CritterSpecies.ApeLumberjack,
            CritterSpecies.ApeScholar, CritterSpecies.ApeSailor };
        world.SetTerrain(new(13, 12), Terrain.Beach);
        var workerIds = workers.Select((role, i) => world.AddCritter(role, new(10 + i, 12))).ToArray();
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        foreach (var id in workerIds) homes[id.Value] = First.Y * world.Width + First.X;
        var roles = Residents(world, First).ToDictionary(c => c.Id, c => c.Species);
        world.StoreApeVillageFood(First, 10);
        var food = world.GetApeVillageFood(First);
        var wood = world.GetApeVillageWood(First);
        Assert.True(world.TryStartApeCivilWar(new(9, 10)));
        Assert.False(world.TryStartApeCivilWar(First));
        Assert.False(world.TryStartApeWar(First, Second));
        var residents = Residents(world, First);
        Assert.All(residents.Where(c => !workerIds.Contains(c.Id)), c => Assert.Equal(CritterSpecies.ApeWarrior, c.Species));
        foreach (var id in workerIds)
        {
            Assert.False(world.TryGetApeWarSide(id, out _));
            Assert.True(world.TryGetCritter(id, out var worker));
            Assert.Equal(roles[id], worker.Species);
        }
        var red = residents.Where(c => world.TryGetApeWarSide(c.Id, out var attacking) && attacking).ToArray();
        var blue = residents.Where(c => world.TryGetApeWarSide(c.Id, out var attacking) && !attacking).ToArray();
        Assert.Equal(5, red.Length);
        Assert.Equal(5, blue.Length);
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var canAttack = typeof(SimulationWorld).GetMethod("CanEatInCurrentContext", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.True((bool)canAttack.Invoke(world, [indices[red[0].Id.Value], indices[blue[0].Id.Value]])!);
        Assert.True((bool)canAttack.Invoke(world, [indices[blue[0].Id.Value], indices[red[0].Id.Value]])!);
        Assert.False((bool)canAttack.Invoke(world, [indices[red[0].Id.Value], indices[red[1].Id.Value]])!);
        if (manualStop) Assert.True(world.TryStopApeWar(First));
        else
        {
            foreach (var unit in red) world.RemoveCritterAt(unit.Position);
            world.AdvanceApeWars();
        }
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.Equal(food, world.GetApeVillageFood(First));
        Assert.Equal(wood, world.GetApeVillageWood(First));
        Assert.All(Residents(world, First), c =>
        {
            Assert.Equal(roles[c.Id], c.Species);
            Assert.False(world.TryGetApeWarSide(c.Id, out _));
        });
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CivilWarEndsWhenEitherArmyReachesTenPercent(bool attacking)
    {
        var world = CreateWorld();
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        for (var i = 0; i < 10; i++)
        {
            var id = world.AddCritter(CritterSpecies.Ape,
                new(10 + i % 5, 12 + i / 5));
            homes[id.Value] = First.Y * world.Width + First.X;
        }
        var roles = Residents(world, First).ToDictionary(c => c.Id, c => c.Species);
        Assert.True(world.TryStartApeCivilWar(First));
        var red = Residents(world, First).Where(c => world.TryGetApeWarSide(c.Id, out var side) && side == attacking).ToArray();
        Assert.Equal(10, red.Length);
        var survivor = red.First(c => roles[c.Id] == CritterSpecies.Ape);
        var casualties = red.Where(c => c.Id != survivor.Id).ToArray();
        foreach (var unit in casualties.Take(8)) world.RemoveCritterAt(unit.Position);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First));
        Assert.All(Residents(world, First), c => Assert.Equal(CritterSpecies.ApeWarrior, c.Species));
        world.RemoveCritterAt(casualties[8].Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        Assert.True(world.TryGetCritter(survivor.Id, out _));
        Assert.All(Residents(world, First), c =>
        {
            Assert.Equal(roles[c.Id], c.Species);
            Assert.False(world.TryGetApeWarSide(c.Id, out _));
        });
    }

    [Fact]
    public void CivilWarTeamsActuallyFightToCompletion()
    {
        var world = CreateWorld();
        Assert.True(world.TryStartApeCivilWar(First));
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var fought = false;
        for (var step = 0; step < 300 && world.IsApeVillageAtWar(First); step++)
        {
            foreach (var resident in Residents(world, First))
                if (indices.TryGetValue(resident.Id.Value, out var index) &&
                    mover.Invoke(world, [index, null]) is GridPosition enemy)
                {
                    fought = true;
                    world.CommitEncounter(world.GetCritter(index).Position, enemy);
                }
            world.AdvanceApeWars();
        }
        Assert.True(fought);
        Assert.False(world.IsApeVillageAtWar(First));
    }

    [Fact]
    public void CivilWarExcludesTradersAndKeepsChiefAsAnActiveCombatant()
    {
        var world = CreateWorld();
        foreach (var resident in Residents(world, First)) world.RemoveCritterAt(resident.Position);
        var chief = world.AddCritter(CritterSpecies.ApeChieftain, new(10, 10));
        var ape = world.AddCritter(CritterSpecies.Ape, new(11, 10));
        Assert.True(world.TryAssignApeToVillage(chief, First));
        Assert.True(world.TryAssignApeToVillage(ape, First));
        var trader = world.AddCritter(CritterSpecies.ApeTrader, new(40, 20));
        world.SetTerrain(new(41, 20), Terrain.Ocean);
        var sailorTrader = world.AddCritter(CritterSpecies.ApeTraderSailor, new(41, 20));
        // Even if a trader has a village home entry, it must not be mobilized.
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[trader.Value] = homes[sailorTrader.Value] = First.Y * world.Width + First.X;
        Assert.True(world.TryStartApeCivilWar(First));
        Assert.True(world.TryGetApeWarSide(chief, out var chiefRed));
        Assert.True(world.TryGetApeWarSide(ape, out var apeRed));
        Assert.NotEqual(chiefRed, apeRed);
        Assert.True(world.TryGetCritter(chief, out var chiefSnapshot));
        Assert.Equal(CritterSpecies.ApeChieftain, chiefSnapshot.Species);
        foreach (var id in new[] { trader, sailorTrader }) Assert.False(world.TryGetApeWarSide(id, out _));
        Assert.True(world.TryGetCritter(trader, out var traderSnapshot));
        Assert.Equal(CritterSpecies.ApeTrader, traderSnapshot.Species);
        Assert.True(world.TryGetCritter(sailorTrader, out var sailorSnapshot));
        Assert.Equal(CritterSpecies.ApeTraderSailor, sailorSnapshot.Species);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(First)); // A chief-only team is still alive.
        var indices = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterIndicesById", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        var mover = typeof(SimulationWorld).GetMethod("TryMoveWarApe", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.Equal(new GridPosition(11, 10), (GridPosition)mover.Invoke(world, [indices[chief.Value], null])!);
        Assert.Equal(new GridPosition(10, 10), (GridPosition)mover.Invoke(world, [indices[ape.Value], null])!);
        Assert.True(world.TryStopApeWar(First));
        Assert.True(world.TryGetCritter(chief, out chiefSnapshot));
        Assert.Equal(CritterSpecies.ApeChieftain, chiefSnapshot.Species);
    }

    [Fact]
    public void BloodWarPreservesProductionWorkersAndChiefAndRestoresRecruits()
    {
        var world = CreateWorld();
        foreach (var resident in Residents(world, Second)) world.RemoveCritterAt(resident.Position);
        var roles = new[] { CritterSpecies.Ape, CritterSpecies.ApeFarmer, CritterSpecies.ApeLumberjack,
            CritterSpecies.ApeScholar, CritterSpecies.ApeSailor, CritterSpecies.ApeChieftain, CritterSpecies.ApeWarrior };
        var ids = new List<CritterId>();
        for (var i = 0; i < roles.Length; i++)
        {
            var position = new GridPosition(30 + i, 12);
            if (roles[i] == CritterSpecies.ApeSailor) world.SetTerrain(position, Terrain.Beach);
            var id = world.AddCritter(roles[i], position);
            Assert.True(world.TryAssignApeToVillage(id, Second));
            ids.Add(id);
        }
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar: true));
        for (var i = 0; i < ids.Count; i++)
        {
            Assert.True(world.TryGetCritter(ids[i], out var fighter));
            var keepsRole = roles[i] is CritterSpecies.ApeChieftain or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack;
            Assert.Equal(keepsRole ? roles[i] : CritterSpecies.ApeWarrior, fighter.Species);
            if (roles[i] is CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack)
                Assert.Equal(2, world.GetCritterCombatDamage(ids[i]));
            Assert.True(world.TryGetApeWarSide(ids[i], out var attacking));
            Assert.False(attacking);
        }
        Assert.True(world.TryStopApeWar(Second));
        for (var i = 0; i < ids.Count; i++)
        {
            Assert.True(world.TryGetCritter(ids[i], out var survivor));
            Assert.Equal(roles[i], survivor.Species);
        }
    }

    [Fact]
    public void NaturalWarTargetSelectionStronglyFavorsCloserNeighbors()
    {
        var world = new SimulationWorld(240, 20, Terrain.Plains, seed: 17);
        var origin = 10 * world.Width + 20;
        var near = 10 * world.Width + 30;
        var far = 10 * world.Width + 60;
        var nearFirst = 0;
        for (var trial = 0; trial < 1000; trial++)
        {
            var targets = world.OrderNaturalWarTargets(origin, [near, far]);
            Assert.Equal(2, targets.Distinct().Count());
            Assert.Contains(near, targets);
            Assert.Contains(far, targets);
            if (targets[0] == near) nearFirst++;
        }
        Assert.InRange(nearFirst, 900, 990);
    }

    [Fact]
    public void NaturalWarTargetDistanceRespectsWrappedMapEdges()
    {
        var world = new SimulationWorld(240, 20, Terrain.Plains, seed: 17);
        var origin = 10 * world.Width + 2;
        var acrossSeam = 10 * world.Width + 238;
        var inland = 10 * world.Width + 42;
        var seamFirst = 0;
        for (var trial = 0; trial < 1000; trial++)
            if (world.OrderNaturalWarTargets(origin, [acrossSeam, inland])[0] == acrossSeam) seamFirst++;
        Assert.InRange(seamFirst, 970, 1000);
    }

    [Fact]
    public void NaturalVillageWarRequiresAffordableAttackerPotentialAboveUnemployedDefenders()
    {
        foreach (var defenders in new[] { 0, 1, 2 })
        {
            var world = CreateWorld();
            while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
            var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
            for (var side = 0; side < 2; side++)
            for (var n = 0; n < SimulationWorld.VillageWarPopulationThreshold; n++)
            {
                var i = side * SimulationWorld.VillageWarPopulationThreshold + n;
                var unemployed = side == 0 ? 1 : defenders;
                var id = world.AddCritter(n < unemployed ? CritterSpecies.Ape : CritterSpecies.ApeWarrior,
                    new(1 + i % 45, 20 + i / 45));
                var home = side == 0 ? First : Second;
                homes[id.Value] = home.Y * world.Width + home.X;
            }
            NaturalEvents.SetEnabled(world, true);
            typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!.SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
            WarTestSetup.Fund(world);
            var a=First.Y*world.Width+First.X;
            ((Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWood",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(world)!)[a]=1;
            ((Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWealth",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(world)!)[a]=1;
            var started = false;
            for (var attempt = 0; attempt < 5000 && !started; attempt++)
                started = world.TryStartVillageWar(First.Y * world.Width + First.X);
            Assert.Equal(defenders == 0, started);
            if (!started) Assert.True(WarTestSetup.StartFundedWar(world,First, Second)); // Manual tools retain their behavior.
        }
    }

    [Fact]
    public void NaturalWarsRespectTogglePopulationGraceAndCooldownAndCanChooseEveryWarVariant()
    {
        var world = CreateWorld();
        var tile = First.Y * world.Width + First.X;
        var tickProperty = typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!;
        tickProperty.SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        for (var i = 0; i < 200; i++) Assert.False(WarTestSetup.TryStartFundedVillageWar(world,tile));
        // Populate both villages independently of housing/economic progression.
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        for (var i = 0; i < 200; i++)
        {
            // Standing armies let this test exercise wars without anarchy taking the recruits.
            var id = world.AddCritter(CritterSpecies.ApeWarrior, new(1 + i % 45, 20 + i / 45));
            homes[id.Value] = (i < 100 ? First : Second).Y * world.Width + (i < 100 ? First : Second).X;
        }
        tickProperty.SetValue(world, 0L);
        for (var i = 0; i < 200; i++) Assert.False(WarTestSetup.TryStartFundedVillageWar(world,tile));
        tickProperty.SetValue(world, (long)SimulationWorld.VillageWarCooldownTicks);
        NaturalEvents.SetEnabled(world, false);
        for (var i = 0; i < 200; i++) Assert.False(WarTestSetup.TryStartFundedVillageWar(world,tile));
        NaturalEvents.SetEnabled(world, true);
        var variants = new HashSet<string>();
        for (var outbreak = 0; outbreak < 60; outbreak++)
        {
            // Keep this attacker stronger in potential recruits after veterans stop being levies.
            foreach (var ape in Residents(world, First).Where(c => c.Species == CritterSpecies.Ape))
                world.RemoveCritterAt(ape.Position);
            var recruits = world.AddCritter(CritterSpecies.Ape, new(46 + outbreak % 3, 3 + outbreak / 3));
            homes[recruits.Value] = tile;
            var started = false;
            for (var attempt = 0; attempt < 5000 && !started; attempt++) started = WarTestSetup.TryStartFundedVillageWar(world,tile);
            Assert.True(started);
            var wars = (System.Collections.IDictionary)typeof(SimulationWorld)
                .GetField("_apeWars", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
            var war = wars[tile]!;
            var type = war.GetType();
            variants.Add((bool)type.GetField("CivilWar")!.GetValue(war)! ? "civil" :
                (bool)type.GetField("BloodWar")!.GetValue(war)! ? "blood" : "normal");
            Assert.False(WarTestSetup.TryStartFundedVillageWar(world,tile));
            Assert.True(world.TryStopApeWar(First));
            for (var attempt = 0; attempt < 20; attempt++) Assert.False(WarTestSetup.TryStartFundedVillageWar(world,tile));
            tickProperty.SetValue(world, world.Tick + SimulationWorld.VillageWarCooldownTicks);
        }
        Assert.Equal(3, variants.Count);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void TradersAreNotBloodWarRecruitsAndCannotKeepVillageOrWarAlive(CritterSpecies species)
    {
        var world = CreateWorld();
        var position = new GridPosition(40, 20);
        if (species == CritterSpecies.ApeTraderSailor) world.SetTerrain(position, Terrain.Ocean);
        var trader = world.AddCritter(species, position);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        homes[trader.Value] = Second.Y * world.Width + Second.X;
        Assert.True(WarTestSetup.StartFundedWar(world,First, Second, bloodWar: true));
        Assert.True(world.TryGetCritter(trader, out var snapshot));
        Assert.Equal(species, snapshot.Species);
        foreach (var resident in Residents(world, Second).Where(c => c.Id != trader))
            world.RemoveCritterAt(resident.Position);
        world.AdvanceApeWars();
        Assert.False(world.IsApeVillageAtWar(First));
        typeof(SimulationWorld).GetMethod("AdvanceApeVillages", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(world, null);
        Assert.NotEqual(ApeStructureKind.Village, world.GetApeStructure(Second));
        Assert.True(world.TryGetCritter(trader, out snapshot));
        Assert.Equal(CritterSpecies.Ape, snapshot.Species);
        Assert.Null(world.GetApeHomeVillage(trader));
    }
}




