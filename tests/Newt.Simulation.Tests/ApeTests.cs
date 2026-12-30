using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeTests
{
    [Theory]
    [InlineData(9, 2)]
    [InlineData(10, 2)]
    [InlineData(20, 2)]
    public void DogsJoinKillersVillageWithoutUsingHousingAndRespectPopulationLimit(int population, int expectedDogs)
    {
        var (world, village) = CreateVillageForPlague(population);
        var killer = Enumerable.Range(0, world.CritterCount).First(index =>
            world.GetCritter(index).Species is CritterSpecies.Ape &&
            world.GetApeHomeVillage(world.GetCritter(index).Id) == village);
        var housing = world.GetApeVillagePopulationCapacity(village);
        for (var roll = 0; roll < 5000; roll++)
            world.TryRecruitDogFromWolfKill(killer);
        Assert.Equal(expectedDogs, world.GetApeVillageDogCount(village));
        Assert.Equal(population, world.GetApeVillageResidentCount(village));
        Assert.Equal(housing, world.GetApeVillagePopulationCapacity(village));
        foreach (var dog in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Dog))
        {
            Assert.Equal(village, world.GetApeHomeVillage(dog.Id));
            Assert.Equal(dog.MaximumEnergy, dog.Energy);
        }
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.ApeSailor)]
    public void BarbarianCampsCanRecruitDogs(CritterSpecies recruiter)
    {
        var world = new SimulationWorld(20, 20, Terrain.Beach, seed: 1);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in AllPositions(world))
            world.SetBiome(position, Biome.Grassland);
        var camp = new GridPosition(10, 10);
        world.SetTerrain(new GridPosition(10, 11), Terrain.Shallows);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        var killer = Enumerable.Range(0, world.CritterCount).First(index =>
            world.GetCritter(index).Species == recruiter &&
            world.GetApeHomeVillage(world.GetCritter(index).Id) == camp);

        for (var roll = 0; roll < 5000; roll++)
            world.TryRecruitDogFromWolfKill(killer);

        var dogs = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Dog)
            .ToArray();
        Assert.Equal(8, dogs.Length);
        Assert.Equal(8, world.GetApeVillageDogCapacity(camp));
        var dog = dogs[0];
        Assert.Equal(camp, world.GetApeHomeVillage(dog.Id));
        Assert.True(world.IsBarbarianApe(dog.Id));
        Assert.Equal(8, world.GetBarbarianPopulationBySpecies()[(int)CritterSpecies.Dog]);
    }

    [Fact]
    public void InlandBarbarianCampsStartWithOneChieftainAndNineWarriors()
    {
        var world = new SimulationWorld(20, 20, Terrain.Plains, seed: 1);
        foreach (var position in AllPositions(world))
            world.SetBiome(position, Biome.Grassland);
        var camp = new GridPosition(10, 10);

        Assert.True(world.TrySpawnBarbarianApeVillage(camp));

        var population = world.GetBarbarianPopulationBySpecies();
        Assert.Equal(15, world.GetApeVillagePopulationCapacity(camp));
        Assert.Equal(10, world.GetApeVillageHousingCapacity(camp));
        Assert.Equal(1, population[(int)CritterSpecies.ApeChieftain]);
        Assert.Equal(9, population[(int)CritterSpecies.ApeWarrior]);
        Assert.Equal(0, population[(int)CritterSpecies.ApeSailor]);
    }

    [Fact]
    public void CoastalBarbarianCampsStartWithOneChieftainFourWarriorsAndFivePirates()
    {
        var world = new SimulationWorld(20, 20, Terrain.Beach, seed: 1);
        foreach (var position in AllPositions(world))
            world.SetBiome(position, Biome.Grassland);
        var camp = new GridPosition(10, 10);
        world.SetTerrain(new GridPosition(10, 11), Terrain.Shallows);

        Assert.True(world.TrySpawnBarbarianApeVillage(camp));

        var population = world.GetBarbarianPopulationBySpecies();
        Assert.Equal(1, population[(int)CritterSpecies.ApeChieftain]);
        Assert.Equal(4, population[(int)CritterSpecies.ApeWarrior]);
        Assert.Equal(5, population[(int)CritterSpecies.ApeSailor]);
    }


    [Fact]
    public void OldestTwoDogsAvoidCombatAndReplacementTakesOverAfterDeath()
    {
        var (world, village) = CreateVillageForPlague(30);
        var killer = Enumerable.Range(0, world.CritterCount).First(index =>
            world.GetApeHomeVillage(world.GetCritter(index).Id) == village);
        for (var roll = 0; roll < 5000; roll++)
            world.TryRecruitDogFromWolfKill(killer);
        var dogs = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Dog).OrderBy(dog => dog.Id.Value).ToArray();
        Assert.Equal(3, dogs.Length);
        var wolfPosition = AllPositions(world).First(position => !world.TryGetCritterAt(position, out _));
        var wolf = world.AddCritter(CritterSpecies.Wolf, wolfPosition);
        // Keep both combatants alive through one hit so the promotion can be tested afterward.
        SetEnergy(world, wolf, CritterNutritions.Get(CritterSpecies.Wolf).MaximumEnergy);
        SetEnergy(world, dogs[2].Id, CritterNutritions.Get(CritterSpecies.Dog).MaximumEnergy);
        var thirdDogEnergy = CritterAt(world, dogs[2].Position).Energy;
        foreach (var dog in dogs.Take(2))
            for (var attempt = 0; attempt < 20; attempt++)
                world.CommitEncounter(dog.Position, wolfPosition);
        Assert.True(world.TryGetCritter(wolf, out var untouched));
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Wolf).MaximumEnergy, untouched.Energy);
        Assert.All(dogs.Take(2), dog => Assert.Equal(dog.Energy, CritterAt(world, dog.Position).Energy));

        // The third dog still engages in normal combat.
        world.CommitEncounter(dogs[2].Position, wolfPosition);
        Assert.True(CritterAt(world, dogs[2].Position).Energy < thirdDogEnergy ||
            CritterAt(world, wolfPosition).Energy < untouched.Energy);

        world.RemoveCritterAt(dogs[0].Position);
        var beforeDog = CritterAt(world, dogs[2].Position).Energy;
        var beforeWolf = CritterAt(world, wolfPosition).Energy;
        for (var attempt = 0; attempt < 20; attempt++)
            world.CommitEncounter(dogs[2].Position, wolfPosition);
        Assert.Equal(beforeDog, CritterAt(world, dogs[2].Position).Energy);
        Assert.Equal(beforeWolf, CritterAt(world, wolfPosition).Energy);
    }


    [Fact]
    public void ReservedDogFleesWolfAndWandersWithoutAttacking()
    {
        var (world, village) = CreateVillageForPlague(10);
        var killer = Enumerable.Range(0, world.CritterCount).First(index =>
            world.GetApeHomeVillage(world.GetCritter(index).Id) == village);
        for (var roll = 0; roll < 5000 && world.GetApeVillageDogCount(village) == 0; roll++)
            world.TryRecruitDogFromWolfKill(killer);
        var dog = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.Dog);
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Id != dog.Id).ToArray())
            world.RemoveCritterAt(critter.Position);
        int Distance(GridPosition a, GridPosition b) =>
            Math.Min(Math.Abs(a.X - b.X), world.Width - Math.Abs(a.X - b.X)) + Math.Abs(a.Y - b.Y);
        var wolfPosition = AllPositions(world).First(position => Distance(position, dog.Position) == 1 &&
            world.GetTerrain(position) == Terrain.Plains);
        var wolf = world.AddCritter(CritterSpecies.Wolf, wolfPosition);
        var dogIndex = Enumerable.Range(0, world.CritterCount).Single(index => world.GetCritter(index).Id == dog.Id);
        Assert.Null(world.TryMoveDog(dogIndex));
        Assert.True(world.TryGetCritter(dog.Id, out var escaped));
        Assert.True(Distance(escaped.Position, wolfPosition) > 1);
        Assert.Equal(dog.Energy, escaped.Energy);
        Assert.True(world.TryGetCritter(wolf, out var untouched));
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Wolf).InitialEnergy, untouched.Energy);
        world.RemoveCritterAt(wolfPosition);
        dogIndex = Enumerable.Range(0, world.CritterCount).Single(index => world.GetCritter(index).Id == dog.Id);
        var visited = new HashSet<GridPosition>();
        for (var step = 0; step < 100; step++)
        {
            Assert.Null(world.TryMoveDog(dogIndex));
            visited.Add(world.GetCritter(dogIndex).Position);
        }
        Assert.True(visited.Count > 5);
        Assert.Contains(visited, position => Distance(position, village) > 1);
        Assert.Equal(village, world.GetApeHomeVillage(dog.Id));
    }

    [Fact]
    public void DogsHaveWolfNutritionAndMovementWithWarriorHuntingRelationships()
    {
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Wolf), CritterNutritions.Get(CritterSpecies.Dog));
        Assert.Equal(3, SimulationWorld.GetCombatDamage(CritterSpecies.Dog));
        Assert.Equal(SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Wolf), SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Dog));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.Dog));
        Assert.Equal(CritterSpecies.Dog, new SimulationWorld(1, 1, Terrain.Plains).ChooseOffspringSpecies(CritterSpecies.Dog));
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            Assert.Equal(SimulationWorld.CanEat(CritterSpecies.ApeWarrior, species), SimulationWorld.CanEat(CritterSpecies.Dog, species));
            // Ape-only hunters do not inherit the dog-to-warrior diet alias.
            var expected=species is not CritterSpecies.Vampire && SimulationWorld.CanEat(species,CritterSpecies.ApeWarrior);
            Assert.True(expected==SimulationWorld.CanEat(species,CritterSpecies.Dog),$"Predator {species}");
        }
    }

    [Fact]
    public void DamagedApeCannotForageUntilCombatFeedingCooldownExpires()
    {
        var world = new SimulationWorld(4, 1, Terrain.Plains, seed: 1);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var apeId = world.AddCritter(CritterSpecies.Ape, new GridPosition(0, 0));
        world.AddCritter(CritterSpecies.Wolf, new GridPosition(1, 0));
        SetEnergy(world, apeId, SimulationWorld.GetCombatDamage(CritterSpecies.Wolf) + 1);
        var startingEnergy = world.GetCritter(0).Energy;
        CritterSnapshot wounded = default;
        for (var tick = 0; tick < 10 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(apeId, out wounded));
            if (wounded.Energy < startingEnergy)
                break;
        }
        Assert.True(wounded.Energy < startingEnergy);
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
            if (critter.Id != apeId)
                world.RemoveCritterAt(critter.Position);
        foreach (var position in AllPositions(world))
            world.SetBiome(position, Biome.Swamp);
        var woundedEnergy = wounded.Energy;
        for (var tick = 1; tick < SimulationWorld.ApeCombatFeedingCooldownTicks; tick++)
        {
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(apeId, out var waiting));
            Assert.True(waiting.Energy <= woundedEnergy);
        }
        for (var tick = 0; tick <= SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape); tick++)
            world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(apeId, out var recovered));
        Assert.True(recovered.Energy > woundedEnergy);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeSailor)]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.ApeScholar)]
    [InlineData(CritterSpecies.ApeFarmer)]
    [InlineData(CritterSpecies.ApeLumberjack)]
    public void BarbariansTargetEveryApeRoleOutsideTheirOwnCamp(CritterSpecies species)
    {
        foreach (var affiliation in new[] { "unassigned", "normal", "barbarian", "own" })
        {
            var world = new SimulationWorld(80, 10, Terrain.Plains);
            world.SeasonsEnabled = false;
            foreach (var position in AllPositions(world))
                world.SetBiome(position, Biome.Grassland);
            NaturalEvents.SetEnabled(world, false);
            var camp = new GridPosition(5, 5);
            var other = new GridPosition(45, 5);
            Assert.True(world.TrySpawnBarbarianApeVillage(camp));
            if (affiliation == "own")
                Assert.True(world.RemoveCritterAt(world.GetCritter(world.CritterCount - 1).Position));
            var target = new GridPosition(5, 0);
            if (species is CritterSpecies.ApeSailor)
                world.SetTerrain(target, Terrain.Shallows);
            var id = world.AddCritter(species, target);
            if (affiliation == "normal")
                Assert.True(world.TrySpawnTestApeVillage(other));
            if (affiliation == "barbarian")
            {
                Assert.True(world.TrySpawnBarbarianApeVillage(other));
                Assert.True(world.RemoveCritterAt(world.GetCritter(world.CritterCount - 1).Position));
            }
            if (affiliation != "unassigned")
                Assert.True(world.TryAssignApeToVillage(id, affiliation == "own" ? camp : other));
            Assert.Equal(affiliation == "own" ? (GridPosition?)null : target,
                world.FindHunterPrey(0, CritterSpecies.Ape, 6, reservedPrey: null));
        }
    }

    [Fact]
    public void FarmRequiresOneFarmerAndWaitsToReplaceLostStaff()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        var farm = FindStructure(world, ApeStructureKind.Farm);
        Assert.True(world.IsApeStructureOperational(farm));
        Assert.Equal(1, world.GetApeVillageFarmCount(village));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeFarmer));
        for (var tick = 0; tick <= 30 * SimulationWorld.TicksPerSecond; tick++)
            world.AdvanceOneTick();
        Assert.True(world.IsApeStructureOperational(farm));
        Assert.Equal(world.GetApeStructureProductionPerMinute(farm)!.Value,
            world.GetApeVillageFoodPerMinute(village));
        var farmer = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeFarmer);
        Assert.True(world.RemoveCritterAt(farmer.Position));
        Assert.False(world.IsApeStructureOperational(farm));
        Assert.Equal(0, world.GetApeVillageFoodPerMinute(village));
        world.AdvanceOneTick();
        for (var tick = 1; tick < 30 * SimulationWorld.TicksPerSecond; tick++)
            world.AdvanceOneTick();
        Assert.False(world.IsApeStructureOperational(farm));
        world.AdvanceOneTick();
        Assert.True(world.IsApeStructureOperational(farm));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeFarmer));
    }

    [Fact]
    public void FarmerKeepsItsOwnDamageAndRegularApeEcology()
    {
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape), CritterNutritions.Get(CritterSpecies.ApeFarmer));
        Assert.Equal(2,SimulationWorld.GetCombatDamage(CritterSpecies.ApeFarmer));
        Assert.Equal(3,SimulationWorld.GetCombatDamage(CritterSpecies.Ape));
        Assert.Equal(SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape),
            SimulationWorld.GetMovementIntervalTicks(CritterSpecies.ApeFarmer));
        foreach (var prey in Enum.GetValues<CritterSpecies>())
            Assert.Equal(SimulationWorld.CanEat(CritterSpecies.Ape, prey),
                SimulationWorld.CanEat(CritterSpecies.ApeFarmer, prey));
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        Assert.Equal(CritterSpecies.Ape, world.ChooseOffspringSpecies(CritterSpecies.ApeFarmer));
    }

    [Fact]
    public void SickApeCountIncludesBothStrainsAndFarmersButNotHealthyImmuneOrUndeadApes()
    {
        var world = CreatePlagueWorld(5, 1, Terrain.Ice);
        var ape = new GridPosition(0, 0);
        var sailor = new GridPosition(1, 0);
        var healthy = new GridPosition(2, 0);
        var immune = new GridPosition(4, 0);
        world.AddCritter(CritterSpecies.Ape, ape);
        world.AddCritter(CritterSpecies.ApeFarmer, sailor);
        world.AddCritter(CritterSpecies.Ape, healthy);
        world.AddCritter(CritterSpecies.UndeadApe, new GridPosition(3, 0));
        world.AddCritter(CritterSpecies.Ape, immune);
        Assert.Equal(0, world.SickApeCount);

        Assert.True(world.TryInfectApeAt(ape, PlagueKind.Plague, 0));
        Assert.True(world.TryInfectApeAt(sailor, PlagueKind.Zombie, 1));
        Assert.False(world.TryInfectApeAt(immune, PlagueKind.Plague, 1));
        Assert.Equal(2, world.SickApeCount);
        Assert.Equal(5, world.CritterCount);

        Assert.True(world.TryInfectApeAt(ape, PlagueKind.Zombie, 0));
        Assert.False(world.TryInfectApeAt(sailor, PlagueKind.Zombie, 1));
        Assert.Equal(2, world.SickApeCount);
        Assert.True(world.RemoveCritterAt(healthy));
        Assert.Equal(2, world.SickApeCount);
        Assert.True(world.RemoveCritterAt(ape));
        Assert.Equal(1, world.SickApeCount);
        Assert.True(world.RemoveCritterAt(sailor));
        Assert.Equal(0, world.SickApeCount);
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    public void PlagueSpreadsOneRingPerSecondIncludingDiagonalsAndHorizontalWrap(PlagueKind kind)
    {
        var world = CreatePlagueWorld(5, 3);
        foreach (var position in AllPositions(world)) world.AddCritter(CritterSpecies.Ape, position);
        Assert.True(world.TryInfectApeAt(new(0, 0), kind, 0));
        AdvancePlagueTicks(world, SimulationWorld.PlagueSpreadIntervalTicks);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(1, 0)).Plague);
        Assert.Equal(kind, CritterAt(world, new(1, 1)).Plague);
        Assert.Equal(kind, CritterAt(world, new(4, 0)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(4, 1)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(2, 0)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(0, 2)).Plague);
        Assert.False(world.TryInfectApeAt(new(3, 0), kind, 0));
        AdvancePlagueTicks(world, SimulationWorld.PlagueSpreadIntervalTicks);
        Assert.Equal(kind, CritterAt(world, new(2, 0)).Plague);
        Assert.Equal(kind, CritterAt(world, new(3, 1)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(3, 0)).Plague);
    }

    [Theory]
    [InlineData(PlagueKind.Plague, CritterSpecies.Ape)]
    [InlineData(PlagueKind.Zombie, CritterSpecies.Ape)]
    [InlineData(PlagueKind.Plague, CritterSpecies.ApeFarmer)]
    [InlineData(PlagueKind.Zombie, CritterSpecies.ApeFarmer)]
    public void PlagueDrainsGraduallyAndOnlyZombieVictimsRise(PlagueKind kind, CritterSpecies species)
    {
        var world = CreatePlagueWorld(1, 1, Terrain.Ice);
        var position = new GridPosition(0, 0);
        var id = world.AddCritter(species, position);
        var startingEnergy = world.GetCritter(0).Energy;
        Assert.True(world.TryInfectApeAt(position, kind, 0));
        Assert.Equal(1, world.SickApeCount);
        AdvancePlagueTicks(world, SimulationWorld.PlagueDrainIntervalTicks - 1);
        Assert.Equal(startingEnergy, world.GetCritter(0).Energy);
        world.AdvanceOneTick();
        Assert.Equal(startingEnergy - 1, world.GetCritter(0).Energy);
        AdvancePlagueTicks(world, (startingEnergy - 1) * SimulationWorld.PlagueDrainIntervalTicks);
        Assert.Equal(0, world.SickApeCount);

        if (kind is PlagueKind.Plague)
        {
            Assert.False(world.TryGetCritter(id, out _));
            Assert.Equal(0, world.CritterCount);
        }
        else
        {
            Assert.True(world.TryGetCritter(id, out var undead));
            Assert.Equal(CritterSpecies.UndeadApe, undead.Species);
            Assert.Equal(position, undead.Position);
            Assert.Equal(CritterNutritions.Get(CritterSpecies.UndeadApe).InitialEnergy, undead.Energy);
            Assert.False(undead.CanReproduce);
            Assert.Equal(0, world.GetCritterCount(CritterSpecies.Ape));
            Assert.Equal(1, world.GetCritterCount(CritterSpecies.UndeadApe));
            AdvancePlagueTicks(world, SimulationWorld.PlagueDrainIntervalTicks);
            Assert.Equal(undead.Energy, world.GetCritter(0).Energy);
        }
    }

    [Fact]
    public void PlagueRejectsOtherSpeciesAndInvalidTargets()
    {
        var world = CreatePlagueWorld(3, 1);
        world.AddCritter(CritterSpecies.Monkey, new GridPosition(0, 0));
        world.AddCritter(CritterSpecies.UndeadApe, new GridPosition(1, 0));
        Assert.False(world.TryInfectApeAt(new GridPosition(0, 0), PlagueKind.Plague, 0));
        Assert.False(world.TryInfectApeAt(new GridPosition(1, 0), PlagueKind.Zombie, 0));
        Assert.False(world.TryInfectApeAt(new GridPosition(2, 0), PlagueKind.Plague, 0));
        Assert.False(world.TryInfectApeAt(new GridPosition(-1, 0), PlagueKind.Plague, 0));
        Assert.False(world.TryInfectApeAt(new GridPosition(0, 0), PlagueKind.None, 0));
    }

    [Fact]
    public void InfectionSurvivesCompactionAndUpgradingDoesNotDelayDrain()
    {
        var world = CreatePlagueWorld(2, 1);
        var first = new GridPosition(0, 0);
        var second = new GridPosition(1, 0);
        world.AddCritter(CritterSpecies.Ape, first);
        var id = world.AddCritter(CritterSpecies.Ape, second);
        var startingEnergy = world.GetCritter(1).Energy;
        Assert.True(world.TryInfectApeAt(second, PlagueKind.Plague, 1));
        AdvancePlagueTicks(world, SimulationWorld.PlagueDrainIntervalTicks - 1);
        Assert.True(world.RemoveCritterAt(first));
        Assert.True(world.TryInfectApeAt(second, PlagueKind.Zombie, 1));
        Assert.False(world.TryInfectApeAt(second, PlagueKind.Plague, 1));
        Assert.False(world.TryInfectApeAt(second, PlagueKind.Zombie, 1));
        world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id, out var infected));
        Assert.Equal(PlagueKind.Zombie, infected.Plague);
        Assert.Equal(startingEnergy - 1, infected.Energy);
        Assert.True(world.RemoveCritterAt(infected.Position));
        world.AddCritter(CritterSpecies.Ape, infected.Position);
        Assert.Equal(PlagueKind.None, world.GetCritter(0).Plague);
    }

    [Fact]
    public void UndeadFightLivingPreyWhenFullWithoutReproducing()
    {
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            Assert.Equal(species is CritterSpecies.Wolf or CritterSpecies.Dog or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor,
                SimulationWorld.CanEat(CritterSpecies.UndeadApe, species));
        }
        var world = CreatePlagueWorld(2, 1, Terrain.Ice);
        var undeadId = world.AddCritter(CritterSpecies.UndeadApe, new GridPosition(0, 0));
        var sailorId = world.AddCritter(CritterSpecies.ApeSailor, new GridPosition(1, 0));
        var initial = world.GetCritter(0).Energy + world.GetCritter(1).Energy;
        AdvancePlagueTicks(world, 3 * SimulationWorld.TicksPerSecond);
        Assert.True(world.TryGetCritter(sailorId, out var sailor));
        Assert.True(world.TryGetCritter(undeadId, out var undead));
        Assert.False(undead.CanReproduce);
        Assert.True(sailor.Energy + undead.Energy < initial);
    }

    [Fact]
    public void SailorsCannotReanimateWhenKilledInUndeadCombat()
    {
        var sailorsKilled = 0;
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Ice, seed);
            var attacker = new GridPosition(0, 0);
            var defender = new GridPosition(1, 0);
            world.AddCritter(CritterSpecies.UndeadApe, attacker);
            var sailor = world.AddCritter(CritterSpecies.ApeSailor, defender);
            SetEnergy(world, sailor, 1);
            for (var round = 0; round < 100 && world.CritterCount == 2; round++)
                world.CommitEncounter(attacker, defender);
            Assert.Equal(1, world.CritterCount);
            if (!world.TryGetCritter(sailor, out _))
            {
                sailorsKilled++;
                Assert.Equal(1, world.GetCritterCount(CritterSpecies.UndeadApe) + world.GetCritterCount(CritterSpecies.UndeadWarrior));
            }
            else
                Assert.Equal(0, world.GetCritterCount(CritterSpecies.UndeadApe));
        }
        Assert.True(sailorsKilled > 0);
    }

    [Fact]
    public void ReanimatedResidentsLeaveTheirVillage()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var village = FindStructure(world, ApeStructureKind.Village);
        var ape = world.GetCritter(0);
        Assert.True(world.TryInfectApeAt(ape.Position, PlagueKind.Zombie, 0));
        foreach (var position in AllPositions(world))
        {
            world.SetBiome(position, Biome.Desert);
        }
        for (var tick = 0; tick < 5 * 60 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
            if (world.TryGetCritter(ape.Id, out var current) && current.Species is CritterSpecies.UndeadApe)
            {
                Assert.Equal(0, world.GetApeVillageResidentCount(village));
                Assert.False(world.TryAssignApeToVillage(ape.Id, village));
                return;
            }
        }
        Assert.Fail("The infected village resident never reanimated.");
    }

    [Fact]
    public void ZombieOutbreakIsDeterministicAndPreservesUniqueOccupancy()
    {
        var first = CreatePlagueWorld(8, 4);
        var second = CreatePlagueWorld(8, 4);
        foreach (var world in new[] { first, second })
        {
            foreach (var position in AllPositions(world))
            {
                world.AddCritter(CritterSpecies.Ape, position);
            }
            world.TryInfectApeAt(new GridPosition(0, 0), PlagueKind.Zombie, 0);
        }
        var sawUndead = false;
        for (var tick = 0; tick < 100 * SimulationWorld.TicksPerSecond; tick++)
        {
            first.AdvanceOneTick();
            second.AdvanceOneTick();
            sawUndead |= first.GetCritterCount(CritterSpecies.UndeadApe) > 0;
            Assert.Equal(first.CritterCount, second.CritterCount);
            for (var index = 0; index < first.CritterCount; index++)
            {
                var critter = first.GetCritter(index);
                Assert.Equal(critter, second.GetCritter(index));
                Assert.Equal(critter, CritterAt(first, critter.Position));
            }
        }
        Assert.True(sawUndead);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeSailor)]
    public void SpontaneousPlagueRequiresAtLeastOneHundredAssignedResidents(CritterSpecies extraSpecies)
    {
        var (world, village) = CreateVillageForPlague(99);
        var villageTile = village.Y * world.Width + village.X;
        // A large world population must not substitute for this village's residents.
        var unassignedPosition = AllPositions(world).First(position =>
            !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        world.SetTerrain(unassignedPosition, Terrain.Beach);
        var extraApe = world.AddCritter(extraSpecies, unassignedPosition);
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            Assert.False(world.TryStartVillagePlague(villageTile));
        }
        Assert.All(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => Assert.Equal(PlagueKind.None, critter.Plague));

        Assert.True(world.TryAssignApeToVillage(extraApe, village));
        Assert.Equal(100, world.GetApeVillageResidentCount(village));
        var missedRolls = 0;
        while (missedRolls < 1000 && !world.TryStartVillagePlague(villageTile))
        {
            missedRolls++;
        }

        Assert.InRange(missedRolls, 1, 999);
        var infected = Assert.Single(Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter), critter => critter.Plague is not PlagueKind.None);
        Assert.Contains(infected.Plague, new[] { PlagueKind.Plague, PlagueKind.Zombie, PlagueKind.Vampire });
        Assert.False(infected.IsPlagueImmune);
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    public void VillageWithActiveInfectionDoesNotSeedAnotherOutbreak(PlagueKind kind)
    {
        var (world, village) = CreateVillageForPlague(201);
        var target = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .First(critter => !critter.IsPlagueImmune && critter.Id.Value % 2 != 0);
        Assert.True(world.TryInfectApeAt(target.Position, kind, 0));

        for (var attempt = 0; attempt < 1000; attempt++)
        {
            Assert.False(world.TryStartVillagePlague(village.Y * world.Width + village.X));
        }

        var infected = Assert.Single(Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter), critter => critter.Plague is not PlagueKind.None);
        Assert.Equal(kind, infected.Plague);
        Assert.Equal(target.Id, infected.Id);
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    public void DisablingNaturalEventsPreventsSpontaneousVillagePlague(int population)
    {
        var (world, village) = CreateVillageForPlague(population);
        NaturalEvents.SetEnabled(world, false);
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            Assert.False(world.TryStartVillagePlague(village.Y * world.Width + village.X));
        }
        Assert.All(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => Assert.Equal(PlagueKind.None, critter.Plague));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    public void VillagePlagueRollsOnlyAtMinuteBoundaries(int population)
    {
        var (world, village) = CreateVillageForPlague(population);
        Assert.NotEqual(0, world.Tick % SimulationWorld.VillagePlagueCheckIntervalTicks);
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            world.AdvanceVillagePlagueOutbreaks();
        }
        Assert.All(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => Assert.Equal(PlagueKind.None, critter.Plague));

        NaturalEvents.SetEnabled(world, false);
        var ticksUntilCheck = SimulationWorld.VillagePlagueCheckIntervalTicks -
            (int)(world.Tick % SimulationWorld.VillagePlagueCheckIntervalTicks);
        AdvancePlagueTicks(world, ticksUntilCheck);
        Assert.Equal(population, world.GetApeVillageResidentCount(village));
        NaturalEvents.SetEnabled(world, true);
        // Exercise the rare roll at a check boundary without simulating hundreds
        // of minutes of unrelated village growth and movement.
        for (var attempt = 0; attempt < 1000 &&
            Enumerable.Range(0, world.CritterCount).All(index =>
                world.GetCritter(index).Plague is PlagueKind.None); attempt++)
        {
            world.AdvanceVillagePlagueOutbreaks();
        }
        Assert.Single(Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => critter.Plague is not PlagueKind.None);
    }

    private static (SimulationWorld World, GridPosition Village) CreateVillageForPlague(int population)
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 50, height: 30);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        // Build housing directly so disease tests do not depend on years of economic growth.
        while (world.GetApeVillagePopulationCapacity(village) < 205)
        {
            Assert.True(world.TryBuildApeStructure(
                village.Y * world.Width + village.X, ApeStructureKind.ResidentialDistrict));
        }
        AddAssignedResidents(world, village, population - world.GetApeVillageResidentCount(village));
        Assert.Equal(population, world.GetApeVillageResidentCount(village));
        NaturalEvents.SetEnabled(world, true);
        return (world, village);
    }
    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    public void SpreadKeepsTheOutbreaksNonzeroImmuneRemainder(PlagueKind kind)
    {
        var world = CreatePlagueWorld(5, 1);
        for (var x = 0; x < 5; x++) world.AddCritter(CritterSpecies.Ape, new(x, 0));
        Assert.True(world.TryInfectApeAt(new(1, 0), kind, 1));
        AdvancePlagueTicks(world, 2 * SimulationWorld.PlagueSpreadIntervalTicks);
        Assert.Equal(kind, CritterAt(world, new(1, 0)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(4, 0)).Plague);
        Assert.Equal(PlagueKind.None, CritterAt(world, new(3, 0)).Plague);
    }

    private static SimulationWorld CreatePlagueWorld(int width, int height, Terrain terrain = Terrain.Plains)
    {
        var world = new SimulationWorld(width, height, terrain, seed: 2101);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        return world;
    }

    private static CritterSnapshot CritterAt(SimulationWorld world, GridPosition position)
    {
        Assert.True(world.TryGetCritterAt(position, out var critter));
        return critter;
    }

    private static void AdvancePlagueTicks(SimulationWorld world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.AdvanceOneTick();
        }
    }

    [Fact]
    public void MonkeyEvolvesIntoApe()
    {
        Assert.Equal(1, CritterEvolution.GetEvolvedSpeciesCount(CritterSpecies.Monkey));
        Assert.True(CritterEvolution.TryGetEvolvedSpecies(CritterSpecies.Monkey, out var evolved));
        Assert.Equal(CritterSpecies.Ape, evolved);
        Assert.True(CritterEvolution.TryGetDevolvedSpecies(CritterSpecies.Ape, out var ancestor));
        Assert.Equal(CritterSpecies.Monkey, ancestor);
    }

    [Fact]
    public void ApeDietExcludesItsOwnCivilizationAndProtectedSpecies()
    {
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            var isApePrey = species is not
                (CritterSpecies.Dog or CritterSpecies.Plankton or CritterSpecies.Worm or CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale or CritterSpecies.Custodian or
                    CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard);
            Assert.Equal(
                isApePrey,
                SimulationWorld.CanEat(CritterSpecies.Ape, species));
        }
    }

    [Theory]
    [InlineData(Biome.Swamp, true)]
    [InlineData(Biome.Jungle, true)]
    [InlineData(Biome.Forest, false)]
    public void ApeFeedsFromWetlandFoliageLikeMonkeyButNotForest(
        Biome biome,
        bool expectedToFeed)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 2101);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, biome);
        world.AddCritter(CritterSpecies.Ape, position);
        var startingEnergy = world.GetCritter(0).Energy;

        for (var tick = 0; tick < 3 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(startingEnergy + (expectedToFeed ? 1 : 0), world.GetCritter(0).Energy);
    }

    [Fact]
    public void HungryApeMovesOntoAdjacentWetlandFoliage()
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains, seed: 2102);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var wetland = new GridPosition(1, 0);
        world.SetBiome(new GridPosition(0, 0), Biome.Grassland);
        world.SetBiome(wetland, Biome.Jungle);
        world.AddCritter(CritterSpecies.Ape, new GridPosition(0, 0));

        for (var tick = 0; tick < 3 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(wetland, world.GetCritter(0).Position);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    [InlineData(CritterSpecies.ApeSailor)]
    public void BarbariansForageFromWetlandsWhenTheirTerrainAllowsIt(CritterSpecies species)
    {
        foreach (var biome in new[] { Biome.Swamp, Biome.Jungle, Biome.Forest, Biome.Grassland })
        foreach (var adjacent in new[] { false, true })
        {
            var world = new SimulationWorld(20, 20, Terrain.Plains, seed: 1);
            world.SeasonsEnabled = false;
            NaturalEvents.SetEnabled(world, false);
            foreach (var position in AllPositions(world))
                world.SetBiome(position, Biome.Grassland);
            var camp = new GridPosition(10, 10);
            Assert.True(world.TrySpawnBarbarianApeVillage(camp));
            foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
                Assert.True(world.RemoveCritterAt(resident.Position));
            var start = new GridPosition(5, 5);
            var food = adjacent ? new GridPosition(6, 5) : start;
            if (species is CritterSpecies.ApeSailor)
            {
                world.SetTerrain(start, Terrain.Beach);
                world.SetTerrain(food, Terrain.Beach);
            }
            world.SetBiome(food, biome);
            world.SetTemperature(food, 20);
            var id = world.AddCritter(species, start);
            Assert.True(world.TryAssignApeToVillage(id, camp));
            Assert.True(world.TryGetCritter(id, out var before));

            var interval = SimulationWorld.GetMovementIntervalTicks(species);
            for (var tick = 0; tick < interval * (adjacent ? 2 : 1); tick++)
                world.AdvanceOneTick();

            Assert.True(world.TryGetCritter(id, out var after));
            var canForage = species is not CritterSpecies.ApeSailor && biome is Biome.Swamp or Biome.Jungle;
            Assert.True(canForage == (after.Energy > before.Energy),
                $"{species}, {biome}, adjacent={adjacent}: {before.Energy} -> {after.Energy}, position={after.Position}");
            if (canForage)
                Assert.Equal(food, after.Position);
        }
    }

    [Fact]
    public void FirstReproductionFoundsVillageBesideGrasslandWithoutFarm()
    {
        var world = CreateFedApeWorld(hasGrassland: true);

        AdvanceUntilVillage(world);

        Assert.True(world.ApeVillageCount == 1, DescribeWorld(world));
        var village = FindStructure(world, ApeStructureKind.Village);
        Assert.True(HasAdjacentBiome(world, village, Biome.Grassland));
        Assert.Equal(0, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(0, CountStructures(world, ApeStructureKind.NavalDistrict));
        Assert.Equal(20, world.GetApeVillageWood(village));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.Ape));
    }

    [Fact]
    public void ApeVillageFoundingTreatsRiversAsNaturalBorders()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in AllPositions(world))
        {
            world.SetSurfaceWater(position, SurfaceWaterKind.River);
        }

        for (var tick = 0; tick < 15 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.ApeVillageCount);

        var drySite = AllPositions(world).First(position => !world.IsOccupied(position));
        var dryDistrict = GetCardinalNeighbors(world, drySite)
            .First(position => !world.IsOccupied(position));
        world.SetSurfaceWater(drySite, SurfaceWaterKind.None);
        world.SetSurfaceWater(dryDistrict, SurfaceWaterKind.None);
        world.SetBiome(drySite, Biome.Grassland);
        world.SetBiome(dryDistrict, Biome.Grassland);

        for (var tick = 0;
            tick < 30 * SimulationWorld.TicksPerSecond && world.ApeVillageCount == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(1, world.ApeVillageCount);
        Assert.All(
            AllPositions(world).Where(position => world.GetApeStructure(position) is not null),
            position => Assert.NotEqual(SurfaceWaterKind.River, world.GetSurfaceWater(position)));
    }

    [Fact]
    public void VillageAndOwnedDistrictExposeStableWorldLocalIdentity()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);

        Assert.Equal(1, world.GetApeVillageId(village));
        Assert.Equal(village, world.GetApeStructureVillage(village));

        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        var farm = FindStructure(world, ApeStructureKind.Farm);

        Assert.Equal(village, world.GetApeStructureVillage(farm));
        Assert.Equal(world.GetApeVillageId(village), world.GetApeVillageId(farm));

        var otherWorld = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(otherWorld);
        Assert.Equal(
            1,
            otherWorld.GetApeVillageId(FindStructure(otherWorld, ApeStructureKind.Village)));
    }

    [Fact]
    public void FirstReproductionFoundsVillageBesideShallowsWithoutHarbor()
    {
        var world = CreateFedApeWorld(hasGrassland: false);
        world.SetTerrain(new GridPosition(0, 1), Terrain.Shallows);

        AdvanceUntilVillage(world);

        Assert.True(world.ApeVillageCount == 1, DescribeWorld(world));
        Assert.Equal(0, CountStructures(world, ApeStructureKind.Farm));
        var village = FindStructure(world, ApeStructureKind.Village);
        Assert.Contains(GetSurroundingNeighbors(world, village),
            position => world.GetTerrain(position) is Terrain.Shallows);
        Assert.Equal(0, CountStructures(world, ApeStructureKind.NavalDistrict));
        Assert.Equal(1,world.GetApeVillageResidentCount(village));
    }

    [Fact]
    public void TwoResidentsWithNoFoodBuildFarmUsingOnlyWood()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        AddAssignedResidents(world, village, 1);
        Assert.Equal(0, world.GetApeVillageFood(village));
        var initialWood = world.GetApeVillageWood(village);

        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);

        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(initialWood - 5, world.GetApeVillageWood(village));
        Assert.Equal(0, world.GetApeVillageFood(village));
    }

    [Fact]
    public void EmptyStoresWaitForFarmStaffingBeforeBuildingAnotherFarm()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        AddAssignedResidents(world, village, 1);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));

        ConstructionTestSetup.EnsureLumberjack(world,village);
        world.StoreApeVillageFood(village, 5);
        var foodBeforeHousing = world.GetApeVillageFood(village);
        var villageTile = village.Y * world.Width + village.X;
        Assert.True(world.TryPurchaseApeStructure(villageTile, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(foodBeforeHousing, world.GetApeVillageFood(village));

        world.AdvanceOneTick();

        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));
    }




    [Fact]
    public void FoodDemandBuildsFarmAndHousingAddsThreeCapacity()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);

        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(5, world.GetApeVillagePopulationCapacity(village));
        AddPreyToEmptyTiles(world, 8);

        for (var tick = 0;
            tick < 4 * 60 * SimulationWorld.TicksPerSecond &&
                CountStructures(world, ApeStructureKind.ResidentialDistrict) == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(1, CountStructures(world, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(8, world.GetApeVillagePopulationCapacity(village));
    }

    [Fact]
    public void FarmPersistsButStopsProducingOutsideGrasslandSeason()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        var farm = FindStructure(world, ApeStructureKind.Farm);
        var civilian = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .First(critter => critter.Species is CritterSpecies.Ape);
        RemoveAllExcept(world, CritterSpecies.Ape);
        Assert.True(world.TryGetCritter(civilian.Id, out var civilianSnapshot));
        Assert.True(world.RemoveCritterAt(civilianSnapshot.Position));

        world.SetBiome(farm, Biome.Forest);
        var startingFood = world.GetApeVillageFood(village);
        for (var tick = 0; tick < 28 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(ApeStructureKind.Farm, world.GetApeStructure(farm));
        Assert.False(world.IsApeStructureOperational(farm));
        Assert.Equal(startingFood, world.GetApeVillageFood(village));

        world.SetBiome(farm, Biome.Grassland);
        for (var tick = 0; tick < 60 * SimulationWorld.TicksPerSecond &&
            world.GetApeVillageFood(village) == startingFood; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(ApeStructureKind.Farm, world.GetApeStructure(farm));
        Assert.True(world.IsApeStructureOperational(farm));
        Assert.Equal(startingFood + 1, world.GetApeVillageFood(village));
    }

    [Theory]
    [InlineData(Biome.Grassland, ApeStructureKind.Farm)]
    [InlineData(Biome.Savannah, ApeStructureKind.Farm)]
    [InlineData(Biome.Swamp, ApeStructureKind.RicePaddy)]
    [InlineData(Biome.Jungle, ApeStructureKind.RicePaddy)]
    [InlineData(Biome.Forest, ApeStructureKind.Orchard)]
    public void FiveResidentsCannotBuildFoodDistrictOnBiomeClassifiedBeaches(
        Biome biome,
        ApeStructureKind foodDistrict)
    {
        var world = CreateFedApeWorld(hasGrassland: false);
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                world.SetBiome(new GridPosition(x, y), biome);
            }
        }
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                world.SetTerrain(new GridPosition(x, y), Terrain.Beach);
            }
        }
        AddAssignedResidents(world, village, 4);

        world.AdvanceOneTick();

        Assert.Equal(0, CountStructures(world, foodDistrict));
    }

    [Theory]
    [InlineData(Biome.Swamp, ApeStructureKind.RicePaddy, 15)]
    [InlineData(Biome.Jungle, ApeStructureKind.RicePaddy, 15)]
    [InlineData(Biome.Forest, ApeStructureKind.Orchard, 15)]
    [InlineData(Biome.Savannah, ApeStructureKind.Farm, 20)]
    public void FiveResidentsBuildBiomeFoodDistrictAtItsProductionRate(
        Biome biome,
        ApeStructureKind expectedStructure,
        int productionSeconds)
    {
        var world = CreateFedApeWorld(hasGrassland: biome is Biome.Jungle);
        if (biome is Biome.Jungle)
            AdvanceUntilVillage(world); // Use an ordinary settlement before changing its biome.
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                world.SetBiome(new GridPosition(x, y), biome);
            }
        }
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);

        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);

        Assert.Equal(1, CountStructures(world, expectedStructure));
        var district = FindStructure(world, expectedStructure);
        Assert.Equal(60d / productionSeconds * (expectedStructure is ApeStructureKind.Orchard ? 0.75 : 1),
            world.GetApeStructureProductionPerMinute(district));
        Assert.True(world.IsApeStructureOperational(district));
        var startingFood=world.GetApeVillageFood(village);
        var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var due=(Dictionary<int,long>)typeof(SimulationWorld).GetField("_apeStructureNextActionTicks",flags)!.GetValue(world)!;
        var tile=district.Y*world.Width+district.X;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world,due[tile]);
        typeof(SimulationWorld).GetMethod("AdvanceApeFoodDistrict",flags)!.Invoke(world,[village.Y*world.Width+village.X,tile,expectedStructure]);
        Assert.Equal(startingFood+1,world.GetApeVillageFood(village));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(3, 30)]
    [InlineData(4, 30)]
    [InlineData(5, 20)]
    [InlineData(6, 15)]
    [InlineData(7, 15)]
    public void AquacultureProductionRateScalesWithNutritionCapacity(
        int nutritionCapacity,
        int expectedSeconds)
    {
        var interval = SimulationWorld.GetApeAquacultureProductionIntervalTicks(nutritionCapacity);

        Assert.Equal(expectedSeconds * SimulationWorld.TicksPerSecond, interval);
        Assert.InRange(60 * SimulationWorld.TicksPerSecond / interval, 2, 4);
    }

    [Theory]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake)]
    public void VillageCanBuildAquacultureInShallowsAndFreshwaterLakes(
        Terrain terrain,
        SurfaceWaterKind water)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var village = FindStructure(world, ApeStructureKind.Village);
        var site = GetCardinalNeighbors(world, village)
            .First(position => !world.IsOccupied(position) &&
                world.GetApeStructure(position) is null);
        world.SetTerrain(site, terrain);
        world.SetSurfaceWater(site, water);

        Assert.True(world.TryBuildApeStructure(
            village.Y * world.Width + village.X,
            ApeStructureKind.Aquaculture));
        Assert.Equal(ApeStructureKind.Aquaculture, world.GetApeStructure(site));
        Assert.False(world.IsApeStructureOperational(site));
        AddAssignedResidents(world, village, 4);
        for (var tick = 0; tick <= 30 * SimulationWorld.TicksPerSecond; tick++)
            world.AdvanceOneTick();
        Assert.True(world.IsApeStructureOperational(site));
        var expectedRate = 60d * SimulationWorld.TicksPerSecond /
            SimulationWorld.GetApeAquacultureProductionIntervalTicks(
                world.GetTileNutritionCapacity(site));
        Assert.Equal(expectedRate, world.GetApeStructureProductionPerMinute(site));

        if (water is SurfaceWaterKind.FreshwaterLake)
        {
            world.SetSurfaceWater(site, SurfaceWaterKind.None);
        }
        else
        {
            world.SetTerrain(site, Terrain.Ocean);
        }

        Assert.Null(world.GetApeStructure(site));
    }

    [Fact]
    public void VillageFoodStorageGrowsWithFoodDistrictsAndStopsAtItsLimit()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        Assert.Equal(5, world.GetApeVillageFoodCapacity(village));
        AddAssignedResidents(world, village, 4);

        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);

        Assert.Equal(15, world.GetApeVillageFoodCapacity(village));
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));
        world.StoreApeVillageFood(village, 100);
        Assert.Equal(15, world.GetApeVillageFood(village));
        Assert.Equal(15, world.GetApeVillageFoodCapacity(village));
    }

    [Theory]
    [InlineData(Biome.Forest, 24)]
    [InlineData(Biome.Swamp, 60)]
    [InlineData(Biome.Grassland, 120)]
    [InlineData(Biome.Savannah, 120)]
    public void LumberCampBootstrapsWithoutFoodAndProducesWood(
        Biome biome,
        int productionSeconds)
    {
        var world = CreateFedApeWorld(hasGrassland: false);
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                world.SetBiome(new GridPosition(x, y), biome);
            }
        }
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        Assert.Equal(20, world.GetApeVillageWood(village));
        Assert.True(world.TryBuildApeStructure(
            village.Y * world.Width + village.X,
            ApeStructureKind.ResidentialDistrict));
        AddAssignedResidents(world, village, 4);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryBuildApeFoodDistrict", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(world, [village.Y * world.Width + village.X])!);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryBuildApeFoodDistrict", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(world, [village.Y * world.Width + village.X])!);
        world.StoreApeVillageFood(village, world.GetVillageFoodReserve(village) + 3);

        for (var tick = 0;
            tick < 60 * SimulationWorld.TicksPerSecond &&
                CountStructures(world, ApeStructureKind.LumberCamp) == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(1, CountStructures(world, ApeStructureKind.LumberCamp));
        Assert.Equal(10, world.GetApeVillageWood(village)); // Two starter food districts cost five wood each.
        var camp = FindStructure(world, ApeStructureKind.LumberCamp);
        Assert.True(world.IsApeStructureOperational(camp));
        // Keep this production check independent of wetland foraging and village expansion.
        foreach (var position in AllPositions(world).Where(position => position != camp))
            world.SetBiome(position, Biome.None);
        var startingWood = world.GetApeVillageWood(village);

        for (var tick = 0; tick < productionSeconds * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(startingWood + 2, world.GetApeVillageWood(village));
        Assert.True(world.IsApeStructureOperational(camp));
        var lumberjack = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeLumberjack);
        Assert.Equal(2, SimulationWorld.GetCombatDamage(lumberjack.Species));
        Assert.True(world.RemoveCritterAt(lumberjack.Position));
        Assert.False(world.IsApeStructureOperational(camp));
        var woodAfterDeath = world.GetApeVillageWood(village);
        for (var tick = 0; tick < 2 * SimulationWorld.TicksPerSecond && !world.IsApeStructureOperational(camp); tick++)
            world.AdvanceOneTick();
        Assert.True(world.IsApeStructureOperational(camp));
        Assert.Equal(woodAfterDeath, world.GetApeVillageWood(village));
    }

    [Theory]
    [InlineData(Biome.Jungle, 30)]
    [InlineData(Biome.Forest, 24)]
    [InlineData(Biome.Taiga, 24)]
    [InlineData(Biome.Swamp, 60)]
    [InlineData(Biome.Grassland, 120)]
    [InlineData(Biome.Savannah, 120)]
    public void LumberProductionRateDependsOnBiome(Biome biome, int expectedSeconds)
    {
        Assert.Equal(
            expectedSeconds * SimulationWorld.TicksPerSecond,
            SimulationWorld.GetApeLumberProductionIntervalTicks(biome));
    }

    [Fact]
    public void AridLumberCampCanBeBuiltAndRemainOnBeach()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var village = FindStructure(world, ApeStructureKind.Village);
        foreach (var position in AllPositions(world)
            .Where(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null))
        {
            world.SetBiome(position, Biome.Tundra);
        }
        var site = GetCardinalNeighbors(world, village)
            .First(position => !world.IsOccupied(position) &&
                world.GetApeStructure(position) is null);
        world.SetTerrain(site, Terrain.Beach);
        world.SetBiome(site, Biome.Savannah);

        Assert.True(world.TryBuildApeStructure(
            village.Y * world.Width + village.X,
            ApeStructureKind.LumberCamp));
        Assert.Equal(ApeStructureKind.LumberCamp, world.GetApeStructure(site));

        world.RevalidateApeStructures();

        Assert.Equal(ApeStructureKind.LumberCamp, world.GetApeStructure(site));
    }

    [Fact]
    public void EachLumberCampAddsWoodCapacityToItsVillage()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var villageTile = village.Y * world.Width + village.X;
        var initialCapacity = world.GetApeVillageWoodCapacity(village);
        Assert.True(world.TryBuildApeStructure(villageTile, ApeStructureKind.LumberCamp));
        Assert.Equal(initialCapacity + 10, world.GetApeVillageWoodCapacity(village));
        Assert.True(world.TryBuildApeStructure(villageTile, ApeStructureKind.LumberCamp));
        Assert.Equal(initialCapacity + 20, world.GetApeVillageWoodCapacity(village));
        var camp = FindStructure(world, ApeStructureKind.LumberCamp);
        Assert.True(world.RemoveApeStructureAt(camp));
        Assert.Equal(initialCapacity + 10, world.GetApeVillageWoodCapacity(village));
        Assert.Equal(0, world.GetApeVillageWoodCapacity(camp));
    }

    [Fact]
    public void ApeBuildingResourceCostsAvoidBootstrapDeadlocks()
    {
        Assert.Equal(0, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.LumberCamp));
        Assert.Equal(2, SimulationWorld.GetApeStructureFoodCost(ApeStructureKind.LumberCamp));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.ResidentialDistrict));
        Assert.Equal(0, SimulationWorld.GetApeStructureFoodCost(ApeStructureKind.ResidentialDistrict));
        Assert.Equal(10, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.NavalDistrict));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Farm));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.RicePaddy));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Orchard));
        Assert.Equal(5, SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Aquaculture));
    }

    [Fact]
    public void ResidentApesHuntAtOrBelowPopulationFoodReserve()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        var civilian = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .First(critter => critter.Species is CritterSpecies.Ape);

        var reserve = world.GetVillageFoodReserve(village);
        world.StoreApeVillageFood(village, reserve);

        Assert.True(world.ShouldApeHunt(civilian.Id));
        world.StoreApeVillageFood(village, 1);
        Assert.Equal(
            reserve + 1,
            world.GetApeVillageFood(village));
        Assert.False(world.ShouldApeHunt(civilian.Id));

        var unassignedPosition = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .First(position => !world.IsOccupied(position) &&
                world.GetApeStructure(position) is null);
        var unassignedApe = world.AddCritter(CritterSpecies.Ape, unassignedPosition);
        Assert.True(world.ShouldApeHunt(unassignedApe));
    }

    [Fact]
    public void ResidentApeTargetsWormOnlyWhenVillageHasNoStoredFood()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var village = FindStructure(world, ApeStructureKind.Village);
        var apeIndex = Enumerable.Range(0, world.CritterCount)
            .Single(index => world.GetCritter(index).Species is CritterSpecies.Ape);
        var ape = world.GetCritter(apeIndex);
        var wormPosition = GetCardinalNeighbors(world, ape.Position)
            .First(position => !world.IsOccupied(position) &&
                world.GetApeStructure(position) is null);
        world.SetTerrain(wormPosition, Terrain.Shallows);
        world.AddCritter(CritterSpecies.Worm, wormPosition);

        Assert.Equal(0, world.GetApeVillageFood(village));
        Assert.Equal(
            wormPosition,
            world.FindHunterPrey(apeIndex, CritterSpecies.Ape, perceptionRadius: 6, reservedPrey: null));

        world.StoreApeVillageFood(village, 1);

        Assert.Null(
            world.FindHunterPrey(apeIndex, CritterSpecies.Ape, perceptionRadius: 6, reservedPrey: null));
    }

    [Fact]
    public void HousingExpansionDoesNotForceAnAdditionalFarmBeyondTwoStarterFarms()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        for (var tick = 0;
            tick < 2 * 60 * SimulationWorld.TicksPerSecond &&
                CountStructures(world, ApeStructureKind.ResidentialDistrict) == 0;
            tick++)
        {
            world.StoreApeVillageFood(village, 5);
            world.AdvanceOneTick();
        }

        Assert.Equal(2, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(1, CountStructures(world, ApeStructureKind.ResidentialDistrict));
        AddAssignedResidents(world, village, 3);

        world.AdvanceOneTick();

        Assert.Equal(2, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(1, CountStructures(world, ApeStructureKind.ResidentialDistrict));
        Assert.Equal(8, world.GetApeVillagePopulationCapacity(village));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void SmallCoastalVillagePrioritizesProductionBeforeHarbor(bool lake, bool oceans)
    {
        var (world, village) = CreateVillageWithHarborSite();
        world.HasOceans = oceans;
        if (lake)
        {
            var site = GetCardinalNeighbors(world, village).Single(position =>
                world.GetTerrain(position) is Terrain.Shallows);
            world.SetSurfaceWater(site, SurfaceWaterKind.FreshwaterLake);
        }

        for (var tick = 0;
            tick < 2 * 60 * SimulationWorld.TicksPerSecond &&
                world.GetCritterCount(CritterSpecies.ApeSailor) == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, CountStructures(world, ApeStructureKind.NavalDistrict));
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeSailor));
        Assert.Equal(5, world.GetApeVillageResidentCount(village));
    }

    [Theory]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None, true)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.DeepOcean, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.Beach, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.River, true)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.River, true)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.FreshwaterLake, true)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake, true)]
    public void HarborsAllowSaltwaterShallowsRiversAndFreshwaterLakes(Terrain terrain, SurfaceWaterKind water, bool allowed)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var site = GetCardinalNeighbors(world, village)
            .First(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        world.SetTerrain(site, terrain);
        world.SetSurfaceWater(site, water);
        Assert.Equal(allowed, world.TryBuildApeStructure(village.Y * world.Width + village.X,
            ApeStructureKind.NavalDistrict));
        Assert.Equal(allowed ? ApeStructureKind.NavalDistrict : (ApeStructureKind?)null,
            world.GetApeStructure(site));
        if (allowed)
        {
            world.SetSurfaceWater(site, SurfaceWaterKind.None);
            world.SetTerrain(site, Terrain.Ocean);
            Assert.Null(world.GetApeStructure(site));
        }
    }

    [Theory]
    [InlineData(SurfaceWaterKind.FreshwaterLake, ApeStructureKind.Aquaculture)]
    public void FiveResidentsUseLakeForAquaculture(
        SurfaceWaterKind water,
        ApeStructureKind expectedStructure)
    {
        var world = CreateFedApeWorld(hasGrassland: false);
        var harborTile = new GridPosition(0, 1);
        world.SetSurfaceWater(harborTile, water);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);

        for (var tick = 0;
            tick < 45 * SimulationWorld.TicksPerSecond &&
                CountStructures(world, expectedStructure) == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        var district = FindStructure(world, expectedStructure);
        Assert.Equal(water, world.GetSurfaceWater(district));
        Assert.Contains(
            GetCardinalNeighbors(world, district),
            neighbor => world.GetSurfaceWater(neighbor) is SurfaceWaterKind.None);
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void ApeSailorsCanEnterFreshwater(SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 5201);
        var position = new GridPosition(0, 0);
        world.SetSurfaceWater(position, water);

        Assert.True(world.TryAddCritter(CritterSpecies.ApeSailor, position));
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    public void VillageDoesNotBuildHarborOnRiverIsolatedByMountains(SurfaceWaterKind water)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var harbor = GetSurroundingNeighbors(world, village)
            .First(position => WrappedDistance(world, position, village) == 2 &&
                !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        world.SetTerrain(harbor, Terrain.Mountain);
        world.SetSurfaceWater(harbor, water);
        foreach (var neighbor in GetCardinalNeighbors(world, harbor))
        {
            world.SetTerrain(neighbor, Terrain.Mountain);
        }
        AddAssignedResidents(world, village, 4);

        for (var tick = 0; tick < 45 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Null(world.GetApeStructure(harbor));
        Assert.Equal(0, world.GetApeVillageSailorCount(village));

        world.RevalidateApeStructures();
        Assert.Null(world.GetApeStructure(harbor));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SailorFollowsDiagonalRiverChainPastMountains(bool wraps)
    {
        var world = new SimulationWorld(5, 4, Terrain.Mountain, seed: 5203);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var start = new GridPosition(wraps ? 4 : 0, 0);
        var river = new GridPosition(wraps ? 0 : 1, 1);
        var lake = new GridPosition(wraps ? 1 : 2, 2);
        world.SetTerrain(start, Terrain.Beach);
        world.SetSurfaceWater(start, SurfaceWaterKind.River);
        world.SetSurfaceWater(river, SurfaceWaterKind.River);
        world.SetSurfaceWater(lake, SurfaceWaterKind.River);
        var sailorId = world.AddCritter(CritterSpecies.ApeSailor, start);
        var fishId = world.AddCritter(CritterSpecies.Fish, lake);
        var usedRiver = false;

        for (var tick = 0; tick < 8 * SimulationWorld.TicksPerSecond &&
            world.TryGetCritter(fishId, out _); tick++)
        {
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(sailorId, out var sailor));
            Assert.Contains(sailor.Position, new[] { start, river, lake });
            usedRiver |= sailor.Position == river;
        }

        Assert.True(usedRiver);
        Assert.False(world.TryGetCritter(fishId, out _));
        Assert.True(world.TryGetCritter(sailorId, out var hunter));
        Assert.Equal(lake, hunter.Position);
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void ApeSailorsMoveAndHuntThroughFreshwater(SurfaceWaterKind water)
    {
        var world = new SimulationWorld(5, 1, Terrain.Plains, seed: 5202);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        foreach (var position in AllPositions(world))
        {
            world.SetSurfaceWater(position, water);
        }
        world.AddCritter(CritterSpecies.ApeSailor, new GridPosition(0, 0));
        Assert.True(world.TrySpawnCritter(CritterSpecies.SquidEgg, new GridPosition(2, 0)));

        for (var tick = 0;
            tick < 8 * SimulationWorld.TicksPerSecond &&
                world.GetCritterCount(CritterSpecies.SquidEgg) > 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.GetCritterCount(CritterSpecies.SquidEgg));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.ApeSailor));
    }

    [Fact]
    public void HarborSurvivesIntermediateClimateCoastlineReclassification()
    {
        var (world, village) = CreateVillageWithHarborSite(buildHarbor:true);
        world.AdvanceOneTick();
        var harbor = FindStructure(world, ApeStructureKind.NavalDistrict);

        world.SetClimateTerrain(harbor, Terrain.Plains);

        Assert.Equal(ApeStructureKind.NavalDistrict, world.GetApeStructure(harbor));
        world.SetClimateTerrain(harbor, Terrain.Shallows);
        world.RevalidateApeStructures();
        Assert.Equal(ApeStructureKind.NavalDistrict, world.GetApeStructure(harbor));
    }

    [Fact]
    public void HarborRecruitmentPreservesFiveResidents()
    {
        var (world, village) = CreateVillageWithHarborSite(buildHarbor:true);

        for (var tick = 0; tick < 3 * 60 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(5, world.GetApeVillageResidentCount(village));
        Assert.Equal(5-world.GetApeVillageSailorCount(village)-world.GetApeVillageChieftainCount(village),world.GetApeVillageCivilianCount(village));
        Assert.Equal(1, world.GetApeVillageSailorCount(village));
        Assert.Equal(1, world.GetApeVillageChieftainCount(village));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(9, 1)]
    [InlineData(10, 2)]
    [InlineData(14, 2)]
    [InlineData(15, 3)]
    [InlineData(19, 3)]
    [InlineData(20, 4)]
    [InlineData(100, 4)]
    public void SailorLimitScalesWithVillagePopulation(int population, int expectedLimit)
    {
        Assert.Equal(expectedLimit, SimulationWorld.GetApeSailorLimitForPopulation(population));
    }

    [Fact]
    public void AdditionalHarborsEachRaiseTheSailorLimitByFour()
    {
        Assert.Equal(4, SimulationWorld.GetApeSailorLimitForPopulation(150, harborCount: 1));
        Assert.Equal(8, SimulationWorld.GetApeSailorLimitForPopulation(150, harborCount: 2));
        Assert.Equal(12, SimulationWorld.GetApeSailorLimitForPopulation(150, harborCount: 3));
    }

    [Theory]
    [InlineData(149, 1)]
    [InlineData(150, 2)]
    [InlineData(299, 2)]
    [InlineData(300, 3)]
    public void HarborLimitAddsOnePerOneHundredFiftyResidents(
        int population,
        int expectedLimit)
    {
        Assert.Equal(
            expectedLimit,
            SimulationWorld.GetApeInfrastructureLimitForPopulation(population));
    }

    [Theory]
    [InlineData(19, 0)]
    [InlineData(20, 1)]
    [InlineData(49, 1)]
    [InlineData(50, 2)]
    [InlineData(99, 2)]
    [InlineData(100, 3)]
    public void MilitaryDistrictLimitStartsAtTwentyAndAddsOnePerFiftyResidents(int population, int expectedLimit)
    {
        Assert.Equal(
            expectedLimit,
            SimulationWorld.GetApeMilitaryDistrictLimitForPopulation(population));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 4)]
    [InlineData(2, 8)]
    public void EachMilitaryDistrictSupportsFourWarriors(int districts, int expectedLimit)
    {
        Assert.Equal(
            expectedLimit,
            SimulationWorld.GetApeWarriorLimitForMilitaryDistricts(districts));
    }

    [Fact]
    public void MilitaryDistrictRecruitsFourWarriorsWithoutChangingPopulation()
    {
        var (world, village) = CreateVillageForPlague(20);
        NaturalEvents.SetEnabled(world, false);
        Assert.True(world.TryBuildApeStructure(
            village.Y * world.Width + village.X,
            ApeStructureKind.MilitaryDistrict));
        foreach (var position in AllPositions(world))
        {
            world.SetBiome(position, Biome.Desert);
        }

        for (var tick = 0;
            tick < 10 * 60 * SimulationWorld.TicksPerSecond &&
                world.GetApeVillageWarriorCount(village) < 4;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(20, world.GetApeVillageResidentCount(village));
        Assert.Equal(15, world.GetApeVillageCivilianCount(village));
        Assert.Equal(4, world.GetApeVillageWarriorCount(village));
        Assert.Equal(1, world.GetApeVillageChieftainCount(village));
        Assert.Equal(4, world.GetCritterCount(CritterSpecies.ApeWarrior));
    }

    [Fact]
    public void ApeWarriorsHuntApePredatorsAndDealFourDamage()
    {
        var expectedPrey = new HashSet<CritterSpecies>
        {
            CritterSpecies.EarthWorm,
            CritterSpecies.SeaScorpion,
            CritterSpecies.MegaSpider,
            CritterSpecies.MegaToad,
            CritterSpecies.Wolf,
            CritterSpecies.UndeadApe,
            CritterSpecies.Lich,
            CritterSpecies.UndeadWarrior,
            CritterSpecies.UndeadBeast,
            CritterSpecies.UndeadDog,
            CritterSpecies.UndeadWolfDog,
            CritterSpecies.UndeadWolf,
        };
        var actual=Enum.GetValues<CritterSpecies>().Where(species=>SimulationWorld.CanEat(CritterSpecies.ApeWarrior,species)).ToHashSet();
        Assert.True(expectedPrey.SetEquals(actual),$"Missing {string.Join(',',actual.Except(expectedPrey))}; extra {string.Join(',',expectedPrey.Except(actual))}");
        Assert.Equal(4, SimulationWorld.GetCombatDamage(CritterSpecies.ApeWarrior));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeWarrior));
    }

    [Fact]
    public void VillageRecruitsExactlyOneChieftainAndReplacesItAfterCooldown()
    {
        var (world, village) = CreateVillageForPlague(5);
        foreach (var position in AllPositions(world))
            world.SetBiome(position, Biome.None);
        NaturalEvents.SetEnabled(world, false);

        world.AdvanceOneTick();

        Assert.Equal(5, world.GetApeVillageResidentCount(village));
        Assert.Equal(5, world.GetApeVillageCivilianCount(village));
        Assert.Equal(0, world.GetApeVillageChieftainCount(village));

        for (var tick = 1; tick <= 31 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(4, world.GetApeVillageCivilianCount(village));
        Assert.Equal(1, world.GetApeVillageChieftainCount(village));
        var first = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeChieftain);

        for (var tick = 0; tick < 10; tick++)
        {
            world.AdvanceOneTick();
        }
        Assert.Equal(1, world.GetApeVillageChieftainCount(village));

        Assert.True(world.TryGetCritter(first.Id, out var current));
        Assert.True(world.RemoveCritterAt(current.Position));
        world.AdvanceOneTick();

        Assert.Equal(4, world.GetApeVillageResidentCount(village));
        Assert.Equal(4, world.GetApeVillageCivilianCount(village));
        Assert.Equal(0, world.GetApeVillageChieftainCount(village));

        AddAssignedResidents(world,village,1);
        for (var tick = 1; tick <= 31 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(4, world.GetApeVillageCivilianCount(village));
        Assert.Equal(1, world.GetApeVillageChieftainCount(village));
        Assert.DoesNotContain(
            Enumerable.Range(0, world.CritterCount).Select(world.GetCritter),
            critter => critter.Id == first.Id);
    }

    [Fact]
    public void ApeChieftainCanHuntOrdinaryApePreyExceptVampiresAndDealsFiveDamage()
    {
        Assert.Equal(
            Enum.GetValues<CritterSpecies>()
                .Where(species => species is not CritterSpecies.Vampire && SimulationWorld.CanEat(CritterSpecies.Ape, species))
                .ToHashSet(),
            Enum.GetValues<CritterSpecies>()
                .Where(species => SimulationWorld.CanEat(CritterSpecies.ApeChieftain, species))
                .ToHashSet());
        Assert.Equal(5, SimulationWorld.GetCombatDamage(CritterSpecies.ApeChieftain));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeChieftain));
        Assert.Equal(
            SimulationWorld.GetMovementIntervalTicks(CritterSpecies.ApeWarrior),
            SimulationWorld.GetMovementIntervalTicks(CritterSpecies.ApeChieftain));
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    public void ApeDefendersDetectPredatorsAcrossVillageTerritory(CritterSpecies defender)
    {
        var world = new SimulationWorld(20, 1, Terrain.Plains, seed: 2203);
        world.SeasonsEnabled = false;
        world.AddCritter(defender, new GridPosition(0, 0));
        var predator = new GridPosition(12, 0);
        world.AddCritter(CritterSpecies.MegaSpider, predator);

        Assert.Null(world.FindHunterPrey(0, defender, 6, reservedPrey: null));
        Assert.Equal(
            predator,
            world.FindHunterPrey(
                0,
                defender,
                SimulationWorld.ApeDefenderPerceptionRadius,
                reservedPrey: null));
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    public void InfectionImmediatelyConvertsWarriorToRegularSickApe(PlagueKind kind)
    {
        var world = CreatePlagueWorld(1, 1);
        var position = new GridPosition(0, 0);
        var warriorId = world.AddCritter(CritterSpecies.ApeWarrior, position);

        Assert.True(world.TryInfectApeAt(position, kind, 0));
        Assert.True(world.TryGetCritter(warriorId, out var infected));
        Assert.Equal(CritterSpecies.Ape, infected.Species);
        Assert.Equal(kind, infected.Plague);
    }

    [Fact]
    public void ApeSpecialistsCanReproduceAsRegularApes()
    {
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeSailor));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeWarrior));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeChieftain));
        Assert.True(SimulationWorld.CanSpeciesReproduce(CritterSpecies.Ape));

        var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 2201);
        Assert.Equal(CritterSpecies.Ape, world.ChooseOffspringSpecies(CritterSpecies.ApeSailor));
        Assert.Equal(CritterSpecies.Ape, world.ChooseOffspringSpecies(CritterSpecies.ApeWarrior));
        Assert.Equal(CritterSpecies.Ape, world.ChooseOffspringSpecies(CritterSpecies.ApeChieftain));
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    public void AssignedSailorHasDoubleEnergyCapAndResistsBothPlagues(PlagueKind kind)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        ConstructionTestSetup.Finish(world, village);
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));

        var beach = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is not null)
            .SelectMany(position => GetCardinalNeighbors(world, position))
            .Distinct()
            .First(position => world.GetApeStructure(position) is null &&
                !world.IsOccupied(position));
        world.SetTerrain(beach, Terrain.Shallows);
        // Create the role directly: nutrition-driven growth can spend these stores
        // on births before automatic harbor recruitment takes place.
        var sailorId = world.AddCritter(CritterSpecies.ApeSailor, beach);
        Assert.True(world.TryAssignApeToVillage(sailorId, village));
        Assert.True(world.TryGetCritter(sailorId, out var sailor));
        Assert.Equal(12, sailor.MaximumEnergy);
        Assert.True(sailor.Energy <= CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy);
        Assert.Equal(
            sailor.Energy >= CritterNutritions.Get(CritterSpecies.ApeSailor).ReproductionThreshold,
            sailor.CanReproduce);

        // Keep the village staffed so the sailor retains its role during the immunity check.
        RemoveAllExcept(world, CritterSpecies.ApeSailor);
        AddAssignedResidents(world, village, 1);
        world.StoreApeVillageFood(village, world.GetApeVillageFoodCapacity(village));
        AdvancePlagueTicks(world, SimulationWorld.PlagueDrainIntervalTicks);
        Assert.True(world.TryGetCritter(sailor.Id, out var healthy));
        Assert.False(world.TryInfectApeAt(healthy.Position, kind, 0));
        Assert.True(healthy.IsPlagueImmune);
        AdvancePlagueTicks(world, SimulationWorld.PlagueDrainIntervalTicks);
        Assert.True(world.TryGetCritter(sailor.Id, out var immune));
        Assert.Equal(PlagueKind.None, immune.Plague);
        Assert.True(immune.Energy >= healthy.Energy);
    }

    [Fact]
    public void InlandVillageAddsOnlyOneHarborAfterItsDistrictsReachShallows()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Farm));
        Assert.Equal(0, CountStructures(world, ApeStructureKind.NavalDistrict));

        var reachableTiles = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is not null)
            .SelectMany(position => GetCardinalNeighbors(world, position))
            .Distinct()
            .Where(position => world.GetApeStructure(position) is null &&
                !world.IsOccupied(position))
            .Take(2)
            .ToArray();
        Assert.Equal(2, reachableTiles.Length);
        foreach (var beach in reachableTiles)
        {
            world.SetTerrain(beach, Terrain.Shallows);
        }

        ConstructionTestSetup.EnsureLumberjack(world,village);
        AddAssignedResidents(world,village,2);
        var tile=village.Y*world.Width+village.X;
        ((Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWood",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!)[tile]=10;
        Assert.True(world.TryPurchaseApeStructure(tile,ApeStructureKind.NavalDistrict));
        ConstructionTestSetup.Finish(world,village);
        Assert.False(world.TryBuildApeStructure(tile,ApeStructureKind.NavalDistrict));
        for (var tick = 0; tick < 60 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(1, CountStructures(world, ApeStructureKind.NavalDistrict));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadySailorPrioritizesReproductionRegardlessOfHousing(bool housingFull)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var sea = AllPositions(world)
            .Where(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null)
            .SelectMany(position => GetCardinalNeighbors(world, position)
                .Where(neighbor => !world.IsOccupied(neighbor) && world.GetApeStructure(neighbor) is null)
                .Select(neighbor => new[] { position, neighbor }))
            .First();
        foreach (var position in sea)
        {
            world.SetTerrain(position, Terrain.Ocean);
        }
        var sailorId = world.AddCritter(CritterSpecies.ApeSailor, sea[0]);
        Assert.True(world.TryAssignApeToVillage(sailorId, village));
        RemoveAllExcept(world, CritterSpecies.ApeSailor);

        if (housingFull)
        {
            AddAssignedResidents(world, village, 4);
        }

        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == sailorId);
        energies[index] = CritterNutritions.Get(CritterSpecies.ApeSailor).ReproductionThreshold;
        var prioritizes = (bool)typeof(SimulationWorld).GetMethod("TryPrioritizeApeReproduction", flags)!
            .Invoke(world, [index, null])!;
        Assert.True(prioritizes);

    }

    [Fact]
    public void ApeSailorHuntsSeaLifeExceptPlanktonAndWorms()
    {
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            var isSeaPrey = species is CritterSpecies.Jellyfish or CritterSpecies.Trilobite or
                CritterSpecies.SeaScorpion or CritterSpecies.Nautilus or
                CritterSpecies.Fish or CritterSpecies.Crab or CritterSpecies.Squid or
                CritterSpecies.SquidEgg or CritterSpecies.BaleenWhale or CritterSpecies.ToothedWhale or CritterSpecies.EarthWorm;
            Assert.Equal(isSeaPrey, SimulationWorld.CanEat(CritterSpecies.ApeSailor, species));
        }
        Assert.False(SimulationWorld.CanEat(CritterSpecies.ApeSailor, CritterSpecies.Plankton));
    }

    [Theory]
    [InlineData(CritterSpecies.BaleenWhale)]
    [InlineData(CritterSpecies.ToothedWhale)]
    public void SailorsHuntWhalesAndBaleenWhalesCanFightBack(CritterSpecies whaleSpecies)
    {
        Assert.True(SimulationWorld.CanFightBackAgainst(
            CritterSpecies.BaleenWhale, CritterSpecies.ApeSailor));
        Assert.False(SimulationWorld.CanEat(CritterSpecies.BaleenWhale, CritterSpecies.ApeSailor));
        Assert.True(SimulationWorld.CanEat(CritterSpecies.ApeSailor, CritterSpecies.ToothedWhale));
        Assert.True(SimulationWorld.CanEat(CritterSpecies.ApeSailor, CritterSpecies.BaleenWhale));
        Assert.Equal(1, SimulationWorld.GetCombatDamage(CritterSpecies.BaleenWhale));
        Assert.Equal(6, SimulationWorld.GetCombatDamage(CritterSpecies.ToothedWhale));
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(1, 2, Terrain.Ocean, seed);
            world.SeasonsEnabled = false;
            NaturalEvents.SetEnabled(world, false);
            world.AddCritter(CritterSpecies.ApeSailor, new GridPosition(0, 0));
            world.AddCritter(whaleSpecies, new GridPosition(0, 1));
            Assert.Equal(new GridPosition(0, 1), world.FindHunterPrey(0, CritterSpecies.ApeSailor, 6, null));
        }
    }

    [Fact]
    public void OrdinaryApeOnlyPursuesFishWhenItIsAlreadyAdjacent()
    {
        Assert.True(SimulationWorld.CanPursuePreyAtDistance(
            CritterSpecies.Ape,
            CritterSpecies.Fish,
            1));
        Assert.False(SimulationWorld.CanPursuePreyAtDistance(
            CritterSpecies.Ape,
            CritterSpecies.Fish,
            2));
        Assert.True(SimulationWorld.CanPursuePreyAtDistance(
            CritterSpecies.ApeSailor,
            CritterSpecies.Fish,
            6));
        Assert.True(SimulationWorld.CanPursuePreyAtDistance(
            CritterSpecies.Ape,
            CritterSpecies.Deer,
            6));
    }

    [Fact]
    public void EmptyVillageAndConnectedBuildingsBecomeRuinsThatEventuallyDecay()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddAssignedResidents(world, village, 4);
        world.AdvanceOneTick();

        var structureTiles = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is not null)
            .ToArray();
        Assert.True(structureTiles.Length >= 2);
        foreach (var residentPosition in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeChieftain)
            .Select(critter => critter.Position)
            .ToArray())
        {
            Assert.True(world.RemoveCritterAt(residentPosition));
        }

        world.AdvanceOneTick();

        Assert.Equal(0, world.ApeVillageCount);
        foreach (var structureTile in structureTiles)
        {
            Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(structureTile));
            Assert.Null(world.GetApeStructureVillage(structureTile));
            Assert.False(world.IsApeStructureOperational(structureTile));
        }

        var ruinDecay = (Dictionary<int, long>)typeof(SimulationWorld).GetField("_apeRuinDecayTicks",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        var deadlines = structureTiles.Select(position => ruinDecay[position.Y * world.Width + position.X]).ToArray();
        var firstDecay = deadlines.Min();
        var lastDecay = deadlines.Max();
        while (world.Tick < firstDecay - 1)
        {
            world.AdvanceOneTick();
        }
        foreach (var structureTile in structureTiles)
        {
            Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(structureTile));
        }

        while (world.Tick < lastDecay)
            world.AdvanceOneTick();
        foreach (var structureTile in structureTiles)
        {
            Assert.Null(world.GetApeStructure(structureTile));
        }
    }

    [Fact]
    public void LongUnderusedResidentialDistrictBecomesBuildableRuin()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        Assert.True(world.TryBuildApeStructure(village.Y*world.Width+village.X,ApeStructureKind.ResidentialDistrict));
        var district = FindStructure(world, ApeStructureKind.ResidentialDistrict);

        var sailors = AllPositions(world)
            .Where(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null)
            .Take(2)
            .Select(position =>
            {
                world.SetTerrain(position, Terrain.Beach);
                var sailor = world.AddCritter(CritterSpecies.ApeSailor, position);
                Assert.True(world.TryAssignApeToVillage(sailor, village));
                return sailor;
            })
            .ToHashSet();
        Assert.Equal(2, sailors.Count);
        foreach (var critterPosition in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => !sailors.Contains(critter.Id))
            .Select(critter => critter.Position)
            .ToArray())
        {
            Assert.True(world.RemoveCritterAt(critterPosition));
        }

        world.AdvanceOneTick();
        for (var tick = 0; tick < SimulationWorld.ApeResidentialUnderuseTicks - 1; tick++)
        {
            world.AdvanceOneTick();
        }
        Assert.Equal(ApeStructureKind.ResidentialDistrict, world.GetApeStructure(district));

        world.AdvanceOneTick();
        Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(district));
        Assert.Equal(5, world.GetApeVillagePopulationCapacity(village));

        world.RemoveCritterAt(district);
        Assert.True(world.TryPlaceApeBuilding(district,ApeStructureKind.ResidentialDistrict));
        Assert.Equal(ApeStructureKind.ResidentialDistrict,world.GetApeStructure(district));
        Assert.Equal(8,world.GetApeVillagePopulationCapacity(village));
    }

    [Fact]
    public void ResidentApeMealIsSplitWithoutDoubleCounting()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var ape = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.Ape);
        var startingEnergy = ape.Energy;
        var preyPosition = GetCardinalNeighbors(world, ape.Position)
            .First(position => !world.IsOccupied(position) &&
                world.GetApeStructure(position) is null);
        world.AddCritter(CritterSpecies.Monkey, preyPosition);
        world.CommitEncounter(ape.Position, preyPosition);

        Assert.Equal(0, world.GetCritterCount(CritterSpecies.Monkey));
        Assert.True(world.TryGetCritter(ape.Id, out var fedApe));
        var personalFood = fedApe.Energy - startingEnergy;
        var settlementFood = world.GetApeVillageFood(village) + world.GetApeCarriedFood(ape.Id);
        Assert.True(personalFood > 0);
        Assert.Equal(4, personalFood + settlementFood);
    }

    [Fact]
    public void StrandedResidentDepositsCarriedFoodAfterReturnStalls()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        Assert.True(world.RemoveCritterAt(world.GetCritter(0).Position));

        var remote = Enumerable.Range(0, world.Width * world.Height)
            .Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(position => world.GetApeStructure(position) is null && !world.IsOccupied(position))
            .OrderByDescending(position => WrappedDistance(world, position, village))
            .First();
        var residentId = world.AddCritter(CritterSpecies.Ape, remote);
        Assert.True(world.TryAssignApeToVillage(residentId, village));
        SetEnergy(world, residentId, CritterNutritions.Get(CritterSpecies.Ape).VillageFeedingThreshold + 1);
        var startingFood = world.GetApeVillageFood(village);
        // Seed a returning hunter's cargo to exercise the stalled delivery fallback.
        var cargo = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeCarriedFood",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        cargo[residentId.Value] = 3;
        var carriedFood = world.GetApeCarriedFood(residentId);
        Assert.True(carriedFood > 0);
        Assert.True(world.TryGetCritter(residentId, out var returningApe));
        foreach (var neighbor in GetSurroundingNeighbors(world, returningApe.Position))
        {
            if (world.GetApeStructure(neighbor) is null)
            {
                world.SetTerrain(neighbor, Terrain.Mountain);
            }
        }

        for (var tick = 0;
            tick < SimulationWorld.ApeFoodReturnStallTicks + 6 * SimulationWorld.TicksPerSecond;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.GetApeCarriedFood(residentId));
        Assert.Equal(startingFood + carriedFood, world.GetApeVillageFood(village));
        Assert.Equal(village, world.GetApeHomeVillage(residentId));
        Assert.True(world.TryGetCritter(residentId, out var unstuckApe));
        Assert.Equal(returningApe.Position, unstuckApe.Position);
    }

    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeSailor)]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    public void HungryVillageRolesRecoverBetweenMetabolismTicks(CritterSpecies species)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        RemoveAllExcept(world, CritterSpecies.Ape);
        // Disable farming so the resident can become hungry before food is supplied.
        foreach (var position in AllPositions(world))
        {
            world.SetBiome(position, Biome.None);
        }
        var spawn = AllPositions(world).First(position =>
            !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        if (species is CritterSpecies.ApeSailor)
        {
            world.SetTerrain(spawn, Terrain.Ocean);
        }
        var residentId = world.AddCritter(species, spawn);
        Assert.True(world.TryAssignApeToVillage(residentId, village));
        var hungryEnergy = CritterNutritions.Get(species).VillageFeedingThreshold - 1;
        SetEnergy(world, residentId, hungryEnergy);
        world.StoreApeVillageFood(village, 4);
        var storedFood = world.GetApeVillageFood(village);

        for (var tick = 0; tick < 2 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.True(world.TryGetCritter(residentId, out var fed));
        Assert.Equal(hungryEnergy + 2, fed.Energy);
        Assert.Equal(storedFood - 2, world.GetApeVillageFood(village));
    }

    [Fact]
    public void StrandedReadyApeCanReproduceAfterItsReturnStalls()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 25, height: 9);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        foreach (var position in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter).Select(critter => critter.Position).ToArray())
        {
            world.RemoveCritterAt(position);
        }
        foreach (var position in AllPositions(world).Where(position => position != village))
        {
            world.SetTerrain(position, Terrain.Mountain);
        }
        var remote = new GridPosition((village.X + 6) % world.Width, village.Y);
        var birthSite = new GridPosition((village.X + 7) % world.Width, village.Y);
        foreach (var position in new[] { remote, birthSite })
        {
            world.SetTerrain(position, Terrain.Plains);
            world.SetBiome(position, Biome.None);
        }
        var parent = world.AddCritter(CritterSpecies.Ape, remote);
        Assert.True(world.TryAssignApeToVillage(parent, village));
        SetEnergy(world, parent, CritterNutritions.Get(CritterSpecies.Ape).ReproductionThreshold);

        world.AdvanceOneTick();
        // Advance the clock without moving the parent and resetting its stall.
        typeof(SimulationWorld).GetProperty(nameof(SimulationWorld.Tick))!
            .SetValue(world, world.Tick + SimulationWorld.ApeReproductionStallTicks - 2);
        world.AdvanceOneTick();
        Assert.Equal(1, world.GetApeVillageResidentCount(village));

        world.AdvanceOneTick();
        Assert.Equal(2, world.GetApeVillageResidentCount(village));
        Assert.Equal(village, world.GetApeHomeVillage(parent));
    }

    [Fact]
    public void SailorReturnRoutesAroundLandEvenWhenFirstStepLeadsAwayFromVillage()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 25, height: 9);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        foreach (var position in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter).Select(critter => critter.Position).ToArray())
        {
            world.RemoveCritterAt(position);
        }
        foreach (var position in AllPositions(world).Where(position => position != village))
        {
            world.SetTerrain(position, Terrain.Mountain);
        }
        var dy = village.Y < world.Height / 2 ? 1 : -1;
        GridPosition Sea(int x, int y) => new((village.X + x) % world.Width, village.Y + dy * y);
        for (var x = 6; x <= 8; x++) world.SetTerrain(Sea(x, 0), Terrain.Ocean);
        for (var y = 1; y <= 3; y++) world.SetTerrain(Sea(8, y), Terrain.Ocean);
        for (var x = 0; x <= 8; x++) world.SetTerrain(Sea(x, 3), Terrain.Ocean);
        for (var y = 1; y <= 2; y++) world.SetTerrain(Sea(0, y), Terrain.Ocean);
        var sailor = world.AddCritter(CritterSpecies.ApeSailor, Sea(6, 0));
        Assert.True(world.TryAssignApeToVillage(sailor, village));
        var villageTile = village.Y * world.Width + village.X;

        world.MoveApeSailorTowardVillage(sailor, villageTile);
        Assert.True(world.TryGetCritter(sailor, out var firstStep));
        Assert.True(WrappedDistance(world, firstStep.Position, village) > 6);

        for (var step = 0; step < 30; step++)
        {
            world.MoveApeSailorTowardVillage(sailor, villageTile);
            Assert.True(world.TryGetCritter(sailor, out var moving));
            Assert.Equal(Terrain.Ocean, world.GetTerrain(moving.Position));
        }
        Assert.True(world.TryGetCritter(sailor, out var arrived));
        Assert.Equal(1, WrappedDistance(world, arrived.Position, village));
    }

    [Fact]
    public void SailorHuntsNearbyFreshwaterPreyInsteadOfSeekingOcean()
    {
        var world = new SimulationWorld(9, 1, Terrain.Mountain, seed: 5203);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        world.SetTerrain(new GridPosition(0, 0), Terrain.Ocean);
        for (var x = 1; x <= 4; x++)
            world.SetSurfaceWater(new GridPosition(x, 0), SurfaceWaterKind.River);
        var start = new GridPosition(3, 0);
        var preyPosition = new GridPosition(4, 0);
        world.SetSurfaceWater(preyPosition, SurfaceWaterKind.FreshwaterLake);
        var sailor = world.AddCritter(CritterSpecies.ApeSailor, start);
        var prey = world.AddCritter(CritterSpecies.Fish, preyPosition);
        for (var tick = 0; tick < 5 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(sailor, out var moving));
            if (moving.Position != start)
                break;
        }
        Assert.False(world.TryGetCritter(prey, out _));
        Assert.True(world.TryGetCritter(sailor, out var hunter));
        Assert.Equal(preyPosition, hunter.Position);
    }

    [Fact]
    public void IsolatedResidentFeedsRemotelyUntilVillageReachabilityCheck()
    {
        var world = new SimulationWorld(25, 9, Terrain.Plains) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        var village = new GridPosition(5, 4);
        foreach (var position in GetCardinalNeighbors(world, village))
            world.SetBiome(position, Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(village));
        // Keep the settlement from opening a farm and recruiting the isolated ape.
        foreach (var position in GetCardinalNeighbors(world, village))
            world.SetBiome(position, Biome.None);
        var remote = new GridPosition(14, 4);
        foreach (var neighbor in GetSurroundingNeighbors(world, remote))
            world.SetTerrain(neighbor, Terrain.Mountain);

        var residentId = world.AddCritter(CritterSpecies.Ape, remote);
        Assert.True(world.TryAssignApeToVillage(residentId, village));
        var threshold = CritterNutritions.Get(CritterSpecies.Ape).VillageFeedingThreshold;
        SetEnergy(world, residentId, threshold);
        foreach (var other in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Id != residentId))
            SetEnergy(world, other.Id, threshold + 1);
        world.StoreApeVillageFood(village, 5);

        AdvancePlagueTicks(world, SimulationWorld.TicksPerSecond);

        Assert.True(world.TryGetCritter(residentId, out var fed));
        Assert.Equal(threshold + 1, fed.Energy);
        Assert.Equal(4, world.GetApeVillageFood(village));
        Assert.Equal(village, world.GetApeHomeVillage(residentId));

        for (var tick = 0; tick <= 5 * 60 * SimulationWorld.TicksPerSecond &&
            world.GetApeHomeVillage(residentId) is not null; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Null(world.GetApeHomeVillage(residentId));
        Assert.True(world.TryGetCritter(residentId, out var detached));
        Assert.Equal(remote, detached.Position);
        SetEnergy(world, residentId, threshold);
        world.StoreApeVillageFood(village, 5);
        AdvancePlagueTicks(world, SimulationWorld.TicksPerSecond);
        Assert.True(world.TryGetCritter(residentId, out var unfed));
        Assert.True(unfed.Energy <= threshold);
    }

    [Fact]
    public void SailorReturnsSeafoodToConnectedHarbor()
    {
        var (world, village) = CreateVillageWithHarborSite(buildHarbor:true);
        for (var tick = 0;
            tick < 2 * 60 * SimulationWorld.TicksPerSecond &&
                world.GetCritterCount(CritterSpecies.ApeSailor) == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }

        var harbor = FindStructure(world, ApeStructureKind.NavalDistrict);
        var startingFood = world.GetApeVillageFood(village);
        var startingSailor = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.ApeSailor);
        foreach (var resident in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Ape)
            .Select(critter => critter.Position)
            .ToArray())
        {
            Assert.True(world.RemoveCritterAt(resident));
        }
        var ocean = GetCardinalNeighbors(world, harbor)
            .First(position => world.GetApeStructure(position) is null && !world.IsOccupied(position));
        world.SetTerrain(ocean, Terrain.Ocean);
        world.AddCritter(CritterSpecies.Fish, ocean);

        for (var tick = 0;
            tick < 30 * SimulationWorld.TicksPerSecond &&
                (world.GetCritterCount(CritterSpecies.Fish)>0 || world.GetApeCarriedFood(startingSailor.Id)>0);
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.GetCritterCount(CritterSpecies.Fish));
        var deliveredFood = world.GetApeVillageFood(village) - startingFood;
        Assert.True(world.TryGetCritter(startingSailor.Id, out var sailor));
        Assert.Equal(0, world.GetApeCarriedFood(sailor.Id));
    }

    [Fact]
    public void LaterReproductionCreatesAResidentAtTheVillage()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        AddPreyToEmptyTiles(world, 3);
        var parent = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .First(critter => world.GetApeHomeVillage(critter.Id) == village);
        SetEnergy(world, parent.Id, parent.MaximumEnergy);

        for (var tick = 0;
            tick < 4 * 60 * SimulationWorld.TicksPerSecond &&
                world.GetApeVillageResidentCount(village) < 2;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(2, world.GetApeVillageResidentCount(village));
    }

    [Theory]
    [InlineData(Terrain.DeepOcean, SurfaceCover.None, CritterSpecies.Plankton, true)]
    [InlineData(Terrain.Ocean, SurfaceCover.None, null, true)]
    [InlineData(Terrain.Shallows, SurfaceCover.None, CritterSpecies.Newt, true)]
    [InlineData(Terrain.Ice, SurfaceCover.None, null, true)]
    [InlineData(Terrain.Plains, SurfaceCover.Stone, null, true)]
    [InlineData(Terrain.Mountain, SurfaceCover.None, null, false)]
    public void ColonistCrossesAllowedTerrainAndPushesSmallBlockersButNotMountains(
        Terrain transitTerrain,
        SurfaceCover transitCover,
        CritterSpecies? blockerSpecies,
        bool canTraverse)
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 31, height: 3);
        AdvanceUntilVillage(world);
        Assert.Equal(1, world.ApeVillageCount);
        RemoveAllExcept(world, CritterSpecies.Ape);

        var origin = FindStructure(world, ApeStructureKind.Village);
        var occupied = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Select(critter => critter.Position)
            .ToHashSet();
        foreach (var position in AllPositions(world))
        {
            if (world.GetApeStructure(position) is null && !occupied.Contains(position))
            {
                world.SetTerrain(position, transitTerrain);
                world.SetSurfaceCover(
                    position,
                    transitCover,
                    transitCover is SurfaceCover.None ? 0 : long.MaxValue);
            }
        }

        var destination = new GridPosition(
            (origin.X + world.Width / 2) % world.Width,
            origin.Y);
        var destinationAuxiliary = new GridPosition(
            (destination.X + 1) % world.Width,
            destination.Y);
        // Leave several land sites available if a wandering blocker occupies the first
        // choice. Shallows remain traversable, but are no longer fallback village sites.
        foreach (var position in AllPositions(world).Where(position =>
            WrappedDistance(world, position, destination) <= 2))
        {
            world.SetTerrain(position, Terrain.Plains);
            world.SetSurfaceCover(position, SurfaceCover.None, 0);
            world.SetBiome(position, Biome.Grassland);
        }

        var spawn = AllPositions(world)
            .Where(position => world.GetApeStructure(position) is not null)
            .SelectMany(position => GetCardinalNeighbors(world, position))
            .First(position => world.GetApeStructure(position) is null &&
                !world.IsOccupied(position) && position != destination &&
                position != destinationAuxiliary);
        world.SetTerrain(spawn, Terrain.Plains);
        world.SetSurfaceCover(spawn, SurfaceCover.None, 0);
        world.SetBiome(spawn, Biome.Grassland);

        if (blockerSpecies is { } blocker)
        {
            foreach (var position in AllPositions(world))
            {
                if (!world.IsOccupied(position) && world.GetApeStructure(position) is null &&
                    position.Y == origin.Y &&
                    world.GetTerrain(position) == transitTerrain &&
                    world.GetSurfaceCover(position) == transitCover)
                {
                    world.AddCritter(blocker, position);
                }
            }
        }

        var existingApeIds = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Ape)
            .Select(critter => critter.Id)
            .ToHashSet();
        var colonistProvisions = 25;
        ColonistTestFood.Fund(world, origin);
        Assert.True(world.TrySendApeColonist(origin));
        var colonistId = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.Species is CritterSpecies.Ape &&
                !existingApeIds.Contains(critter.Id))
            .Id;
        Assert.True(world.TryGetCritter(colonistId, out var departingColonist));
        Assert.True(departingColonist.IsColonist);
        Assert.False(departingColonist.CanReproduce);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy + colonistProvisions, departingColonist.Energy);
        Assert.NotNull(departingColonist.ColonistDestination);

        var enteredTransitTerrain = false;
        for (var tick = 0;
            tick < 90 * SimulationWorld.TicksPerSecond && world.ApeVillageCount < 2;
            tick++)
        {
            world.AdvanceOneTick();
            if (world.TryGetCritter(colonistId, out var colonist) &&
                world.GetTerrain(colonist.Position) == transitTerrain &&
                world.GetSurfaceCover(colonist.Position) == transitCover)
            {
                enteredTransitTerrain = true;
            }
        }

        Assert.Equal(canTraverse, enteredTransitTerrain);
        Assert.Equal(canTraverse ? 2 : 1, world.ApeVillageCount);
        Assert.True(world.TryGetCritter(colonistId, out var founder));
        Assert.Equal(!canTraverse, founder.IsColonist);
    }

    [Fact]
    public void ClickingDestinationSendsColonistThereFromNearestVillage()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 81, height: 3);
        AdvanceUntilVillage(world);
        Assert.Equal(1, world.ApeVillageCount);
        RemoveAllExcept(world, CritterSpecies.Ape);

        var origin = FindStructure(world, ApeStructureKind.Village);
        var secondVillage = new GridPosition((origin.X + 20) % world.Width, origin.Y);
        ColonistTestFood.Fund(world, secondVillage);
        Assert.True(world.TrySendApeColonist(secondVillage));
        var firstColonist = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.IsColonist);
        Assert.Equal(secondVillage, firstColonist.ColonistDestination);

        for (var tick = 0;
            tick < 90 * SimulationWorld.TicksPerSecond && world.ApeVillageCount < 2;
            tick++)
        {
            world.AdvanceOneTick();
        }
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(secondVillage));
        Assert.Equal(1, world.GetApeVillageResidentCount(secondVillage));
        Assert.Equal(world.IsBarbarianApe(firstColonist.Id) ? 0 :
            20 - SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Farm), world.GetApeVillageWood(secondVillage));
        Assert.True(world.TryGetCritter(firstColonist.Id, out var founder));
        Assert.False(founder.IsColonist);
        Assert.InRange(founder.Energy,CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy,CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy);

        var destination = new GridPosition((origin.X + 40) % world.Width, origin.Y);
        ColonistTestFood.Fund(world, destination);
        Assert.True(world.TrySendApeColonist(destination));
        var departingColonist = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.IsColonist);

        Assert.Equal(destination, departingColonist.ColonistDestination);
        Assert.True(
            WrappedDistance(world, departingColonist.Position, secondVillage) <
            WrappedDistance(world, departingColonist.Position, origin));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ColonistInheritsOriginTechnologyOnlyWhenFoundingNormalVillage(bool barbarian)
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 81, height: 3);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var origin = FindStructure(world, ApeStructureKind.Village);
        SeedLegacyCoastalTechnology(world);
        var destination = Enumerable.Range(20, 20)
            .Select(offset => new GridPosition((origin.X + offset) % world.Width, origin.Y))
            .First(position => ((world.Seed ^ ((ulong)(uint)(position.Y * world.Width + position.X) *
                2_654_435_761UL)) % 100 < 25) == barbarian);

        ColonistTestFood.Fund(world, destination);

        Assert.True(world.TrySendApeColonist(destination));
        for (var tick = 0;
            tick < 90 * SimulationWorld.TicksPerSecond && world.GetApeStructure(destination) is null;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(destination));
        Assert.Equal(barbarian, world.IsBarbarianVillage(destination));
        if (barbarian)
            Assert.Empty(world.GetApeVillageTechnologies(destination));
        else
            Assert.Equal(world.GetApeVillageTechnologies(origin), world.GetApeVillageTechnologies(destination));
        Assert.Contains(ApeTechnology.Aquaculture, world.GetApeVillageTechnologies(origin));
    }

    [Fact]
    public void LoneApeSailorWithoutAFarmLeavesAsColonistAfterGracePeriod()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 81, height: 3);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        wood[village.Y * world.Width + village.X] = 0;
        var villageStructures = AllPositions(world)
            .Where(position => world.GetApeStructureVillage(position) == village)
            .ToArray();
        var sailorPosition = AllPositions(world).First(position =>
            !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        world.SetTerrain(sailorPosition, Terrain.Beach);
        var sailorId = world.AddCritter(CritterSpecies.ApeSailor, sailorPosition);
        Assert.True(world.TryAssignApeToVillage(sailorId, village));
        foreach (var critterPosition in Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => critter.Id != sailorId)
            .Select(critter => critter.Position)
            .ToArray())
        {
            Assert.True(world.RemoveCritterAt(critterPosition));
        }

        world.AdvanceOneTick();
        for (var tick = 0; tick < SimulationWorld.LoneApeSailorColonistDelayTicks - 1; tick++)
        {
            world.AdvanceOneTick();
        }
        Assert.True(world.TryGetCritter(sailorId, out var waitingSailor));
        Assert.Equal(CritterSpecies.ApeSailor, waitingSailor.Species);
        Assert.False(waitingSailor.IsColonist);
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(village));

        world.AdvanceOneTick();

        Assert.True(world.TryGetCritter(sailorId, out var colonist));
        Assert.Equal(CritterSpecies.Ape, colonist.Species);
        Assert.True(colonist.IsColonist);
        Assert.NotNull(colonist.ColonistDestination);
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy, colonist.Energy);
        Assert.Equal(0, world.ApeVillageCount);
        Assert.All(villageStructures, position =>
            Assert.Equal(ApeStructureKind.Ruin, world.GetApeStructure(position)));
    }

    [Fact]
    public void ColonistRoutesAroundMountainBarrier()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 81, height: 7);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var origin = FindStructure(world, ApeStructureKind.Village);
        var destination = new GridPosition((origin.X + 40) % world.Width, origin.Y);
        var barrierX = (origin.X + 20) % world.Width;
        for (var y = 1; y < world.Height; y++)
        {
            var barrier = new GridPosition(barrierX, y);
            if (world.GetApeStructure(barrier) is null)
            {
                world.SetTerrain(barrier, Terrain.Mountain);
            }
        }

        ColonistTestFood.Fund(world, destination);

        Assert.True(world.TrySendApeColonist(destination));
        for (var tick = 0;
            tick < 120 * SimulationWorld.TicksPerSecond && world.ApeVillageCount < 2;
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(destination));
    }

    [Fact]
    public void ClickingDestinationBesideShallowsSendsAquacultureSupportedColonist()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 81, height: 3);
        AdvanceUntilVillage(world);
        RemoveAllExcept(world, CritterSpecies.Ape);
        var origin = FindStructure(world, ApeStructureKind.Village);
        var destination = new GridPosition((origin.X + 40) % world.Width, origin.Y);
        world.SetBiome(destination, Biome.None);
        var neighbors = GetCardinalNeighbors(world, destination).ToArray();
        foreach (var neighbor in neighbors)
        {
            world.SetTerrain(neighbor, Terrain.Mountain);
            world.SetBiome(neighbor, Biome.None);
        }
        world.SetTerrain(neighbors[0], Terrain.Shallows);

        ColonistTestFood.Fund(world, destination);

        Assert.True(world.TrySendApeColonist(destination));
        var colonist = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Single(critter => critter.IsColonist);
        Assert.Equal(destination, colonist.ColonistDestination);
    }

    private static SimulationWorld CreateFedApeWorld(bool hasGrassland, int width = 9, int height = 3)
    {
        var world = new SimulationWorld(width, height, Terrain.Plains, seed: 1701);
        world.SeasonsEnabled = false;
        world.AdjustEvolutionChance(-CritterEvolution.MaximumChanceSteps);
        if (hasGrassland)
        {
            for (var y = 0; y < world.Height; y++)
            {
                for (var x = 0; x < world.Width; x++)
                {
                    world.SetBiome(new GridPosition(x, y), Biome.Grassland);
                }
            }
        }

        world.AddCritter(CritterSpecies.Ape, new GridPosition(4, 1));
        // Settlement tests start with a fed founder, independently of hunting outcomes.
        var energy = (int[])typeof(SimulationWorld).GetField("_energy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        energy[0] = CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy;
        return world;
    }

    private static (SimulationWorld World, GridPosition Village) CreateVillageWithHarborSite(bool buildHarbor=false)
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var coast = GetCardinalNeighbors(world, village).First(position =>
            !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        // Leave grassland available for a farm so aquaculture does not take the harbor site.
        world.SetTerrain(coast, Terrain.Shallows);
        AddAssignedResidents(world, village, 4);
        if(buildHarbor)Assert.True(world.TryPlaceApeBuilding(coast,ApeStructureKind.NavalDistrict));
        return (world, village);
    }

    private static void SeedLegacyCoastalTechnology(SimulationWorld world)
    {
        var village = FindStructure(world, ApeStructureKind.Village);
        var tile = village.Y * world.Width + village.X;
        LegacyApeResearch.Seed(world, tile);
    }

    private static void SetEnergy(SimulationWorld world, CritterId id, int amount)
    {
        const System.Reflection.BindingFlags privateFields =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", privateFields)!.GetValue(world)!;
        energy[index] = amount;
    }

    [Fact]
    public void LibraryRequiresTwoHundredResidentsAndRecruitsTwoScholars()
    {
        var world = CreateFedApeWorld(hasGrassland: true, width: 45, height: 25);
        NaturalEvents.SetEnabled(world, false);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var tile = village.Y * world.Width + village.X;
        for (var district = 0; district < 65; district++)
            Assert.True(world.TryBuildApeStructure(tile, ApeStructureKind.ResidentialDistrict));
        AddAssignedResidents(world, village, 198);
        Assert.Equal(199, world.GetApeVillageResidentCount(village));
        Assert.False(world.TryBuildApeStructure(tile, ApeStructureKind.Library));
        AddAssignedResidents(world, village, 1);
        Assert.False(world.TryPurchaseApeStructure(tile, ApeStructureKind.Library));
        world.StoreApeVillageFood(village, 5);
        ConstructionTestSetup.EnsureLumberjack(world,village);
        world.AddApeVillageWealth(tile,10);
        var initialWood = world.GetApeVillageWood(village);
        Assert.True(world.TryPurchaseApeStructure(tile, ApeStructureKind.Library));
        ConstructionTestSetup.Finish(world,village);
        Assert.Equal(initialWood - 10, world.GetApeVillageWood(village));
        Assert.Equal(5, world.GetApeVillageFood(village));
        Assert.Equal(1, CountStructures(world, ApeStructureKind.Library));
        Assert.False(world.TryBuildApeStructure(tile, ApeStructureKind.Library));
        var library = FindStructure(world, ApeStructureKind.Library);

        // Keep a small staffed settlement so the test exercises research rather than population growth.
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.Ape).Skip(8).ToArray())
            world.RemoveCritterAt(critter.Position);
        var startTick = world.Tick;
        for (var cycle = 1; cycle <= 4; cycle++)
        {
            typeof(SimulationWorld).GetProperty("Tick")!.SetValue(world,
                startTick + (long)cycle * SimulationWorld.ApeResearchIntervalTicks);
            typeof(SimulationWorld).GetMethod("AdvanceApeLibrary",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(world, [tile, library.Y * world.Width + library.X]);
            Assert.InRange(world.GetApeVillageScholarCount(village), 0, 2);
            if (world.GetApeVillageScholarCount(village) == 2)
                break;
            // A recruited scholar must leave the entrance before the next recruit.
            var atLibrary = Enumerable.Range(0, world.CritterCount)
                .FirstOrDefault(index => world.GetCritter(index).Position == library, -1);
            if (atLibrary >= 0)
            {
                var empty = AllPositions(world).First(position => !world.IsOccupied(position));
                typeof(SimulationWorld).GetMethod("MoveCritter",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(world, [atLibrary, empty.Y * world.Width + empty.X, empty, false]);
            }
        }
        Assert.Equal(2, world.GetApeVillageScholarCount(village));
        Assert.Empty(ApeTechnologies.All);
        Assert.Empty(world.GetApeVillageTechnologies(village));
        Assert.True(world.RemoveApeStructureAt(library));
        Assert.Empty(world.GetApeVillageTechnologies(village));
        Assert.False(SimulationWorld.CanSpeciesReproduce(CritterSpecies.ApeScholar));
    }

    [Fact]
    public void AquacultureNeedsNoTechnologyAndThereIsNothingToResearch()
    {
        var world = CreateFedApeWorld(hasGrassland: true);
        AdvanceUntilVillage(world);
        var village = FindStructure(world, ApeStructureKind.Village);
        var tile = village.Y * world.Width + village.X;
        var site = GetCardinalNeighbors(world, village)
            .First(position => !world.IsOccupied(position) && world.GetApeStructure(position) is null);
        world.SetTerrain(site, Terrain.Shallows);
        Assert.Empty(ApeTechnologies.All);
        Assert.Empty(world.GetApeVillageTechnologies(village));
        Assert.False(world.TryResearchApeTechnology(tile, ApeTechnology.Aquaculture));
        Assert.True(world.TryBuildApeStructure(tile, ApeStructureKind.Aquaculture));
    }
    private static void AdvanceUntilVillage(SimulationWorld world)
    {
        for (var tick = 0;
            tick < 4 * 60 * SimulationWorld.TicksPerSecond && world.ApeVillageCount == 0;
            tick++)
        {
            world.AdvanceOneTick();
        }
        // These fixtures exercise ordinary settlements, independently of the camp roll.
        var camps = (HashSet<int>)typeof(SimulationWorld).GetField("_barbarianVillageTiles",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        foreach (var camp in camps)
            wood[camp] = 20;
        camps.Clear();
    }

    private static IEnumerable<GridPosition> AllPositions(SimulationWorld world)
    {
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                yield return new GridPosition(x, y);
            }
        }
    }

    private static int CountStructures(SimulationWorld world, ApeStructureKind kind)
    {
        var count = 0;
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                if (world.GetApeStructure(new GridPosition(x, y)) is { } structure && structure == kind)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static GridPosition FindStructure(SimulationWorld world, ApeStructureKind kind)
    {
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                if (world.GetApeStructure(position) == kind)
                {
                    return position;
                }
            }
        }
        throw new InvalidOperationException($"No {kind} exists.");
    }

    private static void AddPreyToEmptyTiles(SimulationWorld world, int count)
    {
        for (var y = 0; y < world.Height && count > 0; y++)
        {
            for (var x = 0; x < world.Width && count > 0; x++)
            {
                var position = new GridPosition(x, y);
                if (!world.IsOccupied(position) && world.GetApeStructure(position) is null)
                {
                    world.AddCritter(CritterSpecies.Monkey, position);
                    count--;
                }
            }
        }
    }

    private static void RemoveAllExcept(SimulationWorld world, CritterSpecies species)
    {
        var positions = Enumerable.Range(0, world.CritterCount)
            .Select(world.GetCritter)
            .Where(critter => critter.Species != species)
            .Select(critter => critter.Position)
            .ToArray();
        foreach (var position in positions)
        {
            Assert.True(world.RemoveCritterAt(position));
        }
    }

    private static void AddAssignedResidents(
        SimulationWorld world,
        GridPosition village,
        int count)
    {
        for (var y = 0; y < world.Height && count > 0; y++)
        {
            for (var x = 0; x < world.Width && count > 0; x++)
            {
                var position = new GridPosition(x, y);
                if (world.IsOccupied(position) || world.GetApeStructure(position) is not null ||
                    !CritterHabitats.CanOccupy(
                        CritterHabitat.LandDweller,
                        world.GetTerrain(position),
                        world.GetSurfaceWater(position),
                        world.GetBiome(position),
                        world.GetSurfaceCover(position)))
                {
                    continue;
                }

                var apeId = world.AddCritter(CritterSpecies.Ape, position);
                Assert.True(world.TryAssignApeToVillage(apeId, village));
                count--;
            }
        }
        Assert.Equal(0, count);
    }

    private static bool HasAdjacentBiome(
        SimulationWorld world,
        GridPosition position,
        Biome biome) => GetCardinalNeighbors(world, position)
        .Any(neighbor => world.GetBiome(neighbor) == biome);

    private static IEnumerable<GridPosition> GetCardinalNeighbors(
        SimulationWorld world,
        GridPosition position)
    {
        foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            var neighborY = position.Y + y;
            if (neighborY >= 0 && neighborY < world.Height)
            {
                yield return new GridPosition((position.X + x + world.Width) % world.Width, neighborY);
            }
        }
    }

    private static IEnumerable<GridPosition> GetSurroundingNeighbors(
        SimulationWorld world,
        GridPosition position)
    {
        for (var y = -1; y <= 1; y++)
        {
            for (var x = -1; x <= 1; x++)
            {
                if ((x == 0 && y == 0) || position.Y + y < 0 || position.Y + y >= world.Height)
                {
                    continue;
                }
                yield return new GridPosition(
                    (position.X + x + world.Width) % world.Width,
                    position.Y + y);
            }
        }
    }

    private static int WrappedDistance(
        SimulationWorld world,
        GridPosition first,
        GridPosition second)
    {
        var horizontal = Math.Abs(first.X - second.X);
        return Math.Min(horizontal, world.Width - horizontal) + Math.Abs(first.Y - second.Y);
    }

    private static string DescribeWorld(SimulationWorld world) => string.Join(
        ", ",
        Enumerable.Range(0, world.CritterCount).Select(index =>
        {
            var critter = world.GetCritter(index);
            return $"{critter.Species}@{critter.Position}:{critter.Energy}";
        }));
}
