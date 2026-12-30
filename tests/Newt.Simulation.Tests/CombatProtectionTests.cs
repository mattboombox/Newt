using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CombatProtectionTests
{
    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Gazelle)]
    public void HerbivoresCanRetaliateAgainstEveryEligiblePredator(CritterSpecies species)
    {
        var sawRetaliation = false;
        var sawPredatorHit = false;
        foreach (var predator in Enum.GetValues<CritterSpecies>().Where(p => SimulationWorld.CanEat(p, species)))
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Shallows, seed);
            var attackerPosition = new GridPosition(0, 0);
            var defenderPosition = new GridPosition(1, 0);
            var attacker = world.AddCritter(predator, attackerPosition);
            var defender = world.AddCritter(species, defenderPosition);
            FillDefenderEnergy(world, species);
            var beforeAttacker = world.GetCritter(0).Energy;
            var beforeDefender = world.GetCritter(1).Energy;
            var retaliationDamage = species is CritterSpecies.Elk ? 2 : 1;
            Assert.Equal(retaliationDamage, world.GetCritterCombatDamage(defender));

            world.CommitEncounter(attackerPosition, defenderPosition);

            Assert.True(world.TryGetCritter(attacker, out var afterAttacker));
            Assert.True(world.TryGetCritter(defender, out var afterDefender), $"{predator} instantly killed {species}");
            if (afterDefender.Energy < beforeDefender)
            {
                sawPredatorHit = true;
                Assert.Equal(beforeAttacker, afterAttacker.Energy);
                Assert.Equal(beforeDefender - world.GetCritterCombatDamage(attacker), afterDefender.Energy);
            }
            else
            {
                sawRetaliation = true;
                Assert.Equal(beforeDefender, afterDefender.Energy);
                Assert.Equal(beforeAttacker - retaliationDamage, afterAttacker.Energy);
            }
        }
        Assert.True(sawRetaliation);
        Assert.True(sawPredatorHit);
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Gazelle)]
    public void SpiderCannotStoreLivingHerbivoreWithoutFighting(CritterSpecies species)
    {
        var sawRetaliation = false;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Plains, seed);
            var attackerPosition = new GridPosition(0, 0);
            var web = new GridPosition(1, 0);
            var spider = world.AddCritter(CritterSpecies.MegaSpider, attackerPosition);
            world.SetBiome(web, Biome.Forest);
            Assert.True(world.TryCreateMegaSpiderWeb(spider, web));
            var prey = world.AddCritter(species, web);
            FillDefenderEnergy(world, species);
            Assert.True(world.IsCritterCaughtInMegaSpiderWeb(prey));
            Assert.Equal(1, world.GetCritterCombatDamage(prey));
            var spiderEnergy = world.GetCritter(0).Energy;
            var preyEnergy = world.GetCritter(1).Energy;

            world.CommitEncounter(attackerPosition, web);

            Assert.True(world.TryGetCritter(prey, out var survivor));
            Assert.True(world.TryGetCritter(spider, out var spiderAfter));
            if (spiderAfter.Energy < spiderEnergy)
            {
                sawRetaliation = true;
                Assert.Equal(spiderEnergy - 1, spiderAfter.Energy);
                Assert.Equal(preyEnergy, survivor.Energy);
            }
            else
            {
                Assert.Equal(spiderEnergy, spiderAfter.Energy);
                Assert.Equal(preyEnergy - world.GetCritterCombatDamage(spider), survivor.Energy);
            }
            Assert.Equal(0, world.GetMegaSpiderWebFood(web));
            Assert.True(world.RemoveMegaSpiderWebAt(web));
            Assert.Equal(species is CritterSpecies.Elk ? 2 : 1, world.GetCritterCombatDamage(prey));
        }
        Assert.True(sawRetaliation);
    }

    [Fact]
    public void ChieftainsMustExchangeCombatHitsWithTherapsids()
    {
        var sawRetaliation = false;
        var sawChiefHit = false;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Plains, seed);
            var attackerPosition = new GridPosition(0, 0);
            var defenderPosition = new GridPosition(1, 0);
            var chief = world.AddCritter(CritterSpecies.ApeChieftain, attackerPosition);
            var therapsid = world.AddCritter(CritterSpecies.Therapsid, defenderPosition);
            FillDefenderEnergy(world, CritterSpecies.Therapsid);
            var chiefEnergy = world.GetCritter(0).Energy;
            var therapsidEnergy = world.GetCritter(1).Energy;

            world.CommitEncounter(attackerPosition, defenderPosition);

            Assert.True(world.TryGetCritter(chief, out var afterChief));
            Assert.True(world.TryGetCritter(therapsid, out var afterTherapsid));
            Assert.Equal(attackerPosition, afterChief.Position);
            Assert.Equal(defenderPosition, afterTherapsid.Position);
            if (afterChief.Energy < chiefEnergy)
            {
                sawRetaliation = true;
                Assert.Equal(chiefEnergy - world.GetCritterCombatDamage(therapsid), afterChief.Energy);
                Assert.Equal(therapsidEnergy, afterTherapsid.Energy);
            }
            else
            {
                sawChiefHit = true;
                Assert.Equal(therapsidEnergy - world.GetCritterCombatDamage(chief), afterTherapsid.Energy);
            }
        }
        Assert.True(sawRetaliation);
        Assert.True(sawChiefHit);
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void EverySpeciesEitherIgnoresTraderOrResolvesCombat(CritterSpecies traderSpecies)
    {
        foreach (var attackerSpecies in Enum.GetValues<CritterSpecies>())
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(6, 3, Terrain.Shallows, seed);
            var attackPosition = new GridPosition(0, 0);
            var traderPosition = new GridPosition(1, 0);
            // Leave room for the lich's escort so it does not replace the trader.
            var trader = world.AddCritter(traderSpecies, traderPosition);
            var attacker = AddCombatant(world, attackerSpecies, attackPosition);
            Assert.True(world.TryGetCritter(attacker, out var beforeAttacker));
            Assert.True(world.TryGetCritter(trader, out var beforeTrader));
            world.CommitEncounter(attackPosition, traderPosition);
            if (!world.TryGetCritter(trader, out var afterTrader))
            {
                Assert.True(world.GetCritterCombatDamage(attacker) >= beforeTrader.Energy);
                continue;
            }
            Assert.True(world.TryGetCritter(attacker, out var afterAttacker));
            if (SimulationWorld.CanEat(attackerSpecies, traderSpecies))
                AssertTraderCombatEnergy(beforeAttacker, beforeTrader, afterAttacker, afterTrader);
            else
            {
                Assert.Equal(beforeAttacker.Energy, afterAttacker.Energy);
                Assert.Equal(beforeTrader.Energy, afterTrader.Energy);
            }
        }
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void BarbarianDietOverrideStillRequiresCombatWithTraders(CritterSpecies traderSpecies)
    {
        foreach (var attackerSpecies in new[] { CritterSpecies.Ape, CritterSpecies.ApeFarmer,
            CritterSpecies.ApeLumberjack, CritterSpecies.ApeSailor, CritterSpecies.ApeWarrior,
            CritterSpecies.ApeScholar, CritterSpecies.ApeChieftain })
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(20, 10, Terrain.Plains, seed);
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                world.SetBiome(new(x, y), Biome.Grassland);
            var camp = new GridPosition(5, 5);
            Assert.True(world.TrySpawnBarbarianApeVillage(camp));
            while (world.CritterCount > 0)
                world.RemoveCritterAt(world.GetCritter(0).Position);
            var attackPosition = new GridPosition(5, 4);
            var traderPosition = new GridPosition(6, 4);
            world.SetTerrain(attackPosition, Terrain.Shallows);
            world.SetTerrain(traderPosition, Terrain.Shallows);
            var attacker = world.AddCritter(attackerSpecies, attackPosition);
            Assert.True(world.TryAssignApeToVillage(attacker, camp));
            var trader = world.AddCritter(traderSpecies, traderPosition);
            var beforeAttacker = world.GetCritter(0);
            var beforeTrader = world.GetCritter(1);
            world.CommitEncounter(attackPosition, traderPosition);
            if (!world.TryGetCritter(trader, out var afterTrader))
            {
                Assert.True(world.GetCritterCombatDamage(attacker) >= beforeTrader.Energy);
                continue;
            }
            Assert.True(world.TryGetCritter(attacker, out var afterAttacker));
            AssertTraderCombatEnergy(beforeAttacker, beforeTrader, afterAttacker, afterTrader);
        }
    }

    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void SpiderCannotStoreLivingTraderFromWebWithoutCombat(CritterSpecies traderSpecies)
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Plains, seed);
            var attackPosition = new GridPosition(0, 0);
            var web = new GridPosition(1, 0);
            var spider = world.AddCritter(CritterSpecies.MegaSpider, attackPosition);
            world.SetBiome(web, Biome.Forest);
            Assert.True(world.TryCreateMegaSpiderWeb(spider, web));
            // Include a stranded sailor so even an unusual web placement cannot bypass combat.
            Assert.True(world.TrySpawnCritter(traderSpecies, web));
            Assert.True(world.TryGetCritterAt(web, out var trader));
            Assert.True(world.IsCritterCaughtInMegaSpiderWeb(trader.Id));
            var beforeSpider = world.GetCritter(0);
            world.CommitEncounter(attackPosition, web);
            Assert.True(world.TryGetCritter(trader.Id, out var afterTrader));
            Assert.True(world.TryGetCritter(spider, out var afterSpider));
            AssertTraderCombatEnergy(beforeSpider, trader, afterSpider, afterTrader);
            Assert.Equal(0, world.GetMegaSpiderWebFood(web));
        }
    }
    private static void AssertTraderCombatEnergy(CritterSnapshot beforeAttacker, CritterSnapshot beforeTrader,
        CritterSnapshot afterAttacker, CritterSnapshot afterTrader)
    {
        var damage = beforeTrader.Energy - afterTrader.Energy;
        if (damage > 0)
        {
            var stolen = Math.Min(damage, Math.Max(0, beforeTrader.Energy -
                CritterNutritions.Get(beforeTrader.Species).MaximumEnergy));
            Assert.Equal(Math.Min(CritterNutritions.Get(beforeAttacker.Species).MaximumEnergy,
                beforeAttacker.Energy + stolen), afterAttacker.Energy);
        }
        else
        {
            Assert.Equal(beforeTrader.Energy, afterTrader.Energy);
            if (beforeAttacker.Species is CritterSpecies.Lich)
                Assert.InRange(afterAttacker.Energy, beforeAttacker.Energy - 1, beforeAttacker.Energy);
            else
                Assert.Equal(beforeAttacker.Energy - 1, afterAttacker.Energy);
        }
    }
    [Theory]
    [InlineData(CritterSpecies.ApeTrader)]
    [InlineData(CritterSpecies.ApeTraderSailor)]
    public void TradersDealOneDamageAndMustBeDefeatedInCombat(CritterSpecies species)
    {
        var sawRetaliation = false;
        var sawPredatorHit = false;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var world = new SimulationWorld(2, 1, Terrain.Shallows, seed);
            var attackerPosition = new GridPosition(0, 0);
            var traderPosition = new GridPosition(1, 0);
            var attacker = world.AddCritter(CritterSpecies.MegaSpider, attackerPosition);
            var trader = world.AddCritter(species, traderPosition);
            Assert.True(world.TryGetCritter(attacker, out var beforeAttacker));
            Assert.True(world.TryGetCritter(trader, out var beforeTrader));
            Assert.Equal(1, world.GetCritterCombatDamage(trader));
            var attackerDamage = world.GetCritterCombatDamage(attacker);

            world.CommitEncounter(attackerPosition, traderPosition);

            Assert.True(world.TryGetCritter(attacker, out var afterAttacker));
            Assert.True(world.TryGetCritter(trader, out var afterTrader));
            if (afterAttacker.Energy < beforeAttacker.Energy)
            {
                sawRetaliation = true;
                if (beforeAttacker.Species is CritterSpecies.Lich)
                Assert.InRange(afterAttacker.Energy, beforeAttacker.Energy - 1, beforeAttacker.Energy);
            else
                Assert.Equal(beforeAttacker.Energy - 1, afterAttacker.Energy);
                Assert.Equal(beforeTrader.Energy, afterTrader.Energy);
            }
            else
            {
                sawPredatorHit = true;
                Assert.Equal(beforeTrader.Energy - attackerDamage, afterTrader.Energy);
            }
        }
        Assert.True(sawRetaliation);
        Assert.True(sawPredatorHit);
    }
    [Fact]
    public void CombatCapablePreyTakesCombatDamageFromEveryEligibleSpecies()
    {
        foreach (var attacker in Enum.GetValues<CritterSpecies>())
        foreach (var defender in Enum.GetValues<CritterSpecies>())
        {
            // Bombers bypass fresh-fighter protection and reflect damage; covered in ApeCultureTests.
            if (attacker is CritterSpecies.ApeBomber || defender is CritterSpecies.ApeBomber)
                continue;
            if (!SimulationWorld.CanEat(attacker, defender))
                continue;
            // Jellyfish have a combat damage stat for their sting against specific predators.
            if (defender is CritterSpecies.Jellyfish && !SimulationWorld.CanFightBackAgainst(defender, attacker))
                continue;
            // Cannibal spiders only attack while hungry; newly spawned ones are full.
            if (attacker == CritterSpecies.MegaSpider && defender == attacker)
                continue;
            var world = new SimulationWorld(6, 3, Terrain.Shallows, seed: 52);
            var attackPosition = new GridPosition(0, 0);
            var defensePosition = new GridPosition(1, 0);
            // Place the other combatant before a lich can fill its tile.
            CritterId attackId, defenseId;
            if (attacker is CritterSpecies.Lich)
            {
                defenseId = AddCombatant(world, defender, defensePosition);
                attackId = AddCombatant(world, attacker, attackPosition);
            }
            else
            {
                attackId = AddCombatant(world, attacker, attackPosition);
                defenseId = AddCombatant(world, defender, defensePosition);
            }
            Assert.True(world.TryGetCritter(attackId, out var beforeAttacker));
            Assert.True(world.TryGetCritter(defenseId, out var beforeDefender));
            var attackDamage = world.GetCritterCombatDamage(attackId);
            var defenseDamage = world.GetCritterCombatDamage(defenseId);
            if (defenseDamage == 0 || beforeAttacker.Energy <= defenseDamage ||
                beforeDefender.Energy <= attackDamage)
                continue;
            var initial = beforeAttacker.Energy + beforeDefender.Energy;

            world.CommitEncounter(attackPosition, defensePosition);

            Assert.True(world.TryGetCritter(attackId, out var survivingAttacker), $"{attacker} vs {defender}");
            Assert.True(world.TryGetCritter(defenseId, out var survivingDefender), $"{attacker} vs {defender}");
            if ((attacker is CritterSpecies.Vampire && survivingAttacker.Energy > CritterNutritions.Get(attacker).InitialEnergy) ||
                (defender is CritterSpecies.Vampire && survivingDefender.Energy > CritterNutritions.Get(defender).InitialEnergy))
            {
                Assert.Equal(initial, survivingAttacker.Energy + survivingDefender.Energy);
                continue;
            }
            Assert.True(new[] { attackDamage, defenseDamage }.Contains(
                initial - survivingAttacker.Energy - survivingDefender.Energy), $"{attacker} vs {defender}");
        }
    }

    [Theory]
    [InlineData(CritterSpecies.ApeWarrior)]
    [InlineData(CritterSpecies.ApeChieftain)]
    public void BarbarianFightersMustFightTherapsids(CritterSpecies species)
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var world = new SimulationWorld(20, 10, Terrain.Plains, seed);
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                world.SetBiome(new GridPosition(x, y), Biome.Grassland);
            var camp = new GridPosition(5, 5);
            Assert.True(world.TrySpawnBarbarianApeVillage(camp));
            while (world.CritterCount > 0)
                world.RemoveCritterAt(world.GetCritter(0).Position);
            var attacker = new GridPosition(5, 4);
            var defender = new GridPosition(6, 4);
            var warrior = world.AddCritter(species, attacker);
            Assert.True(world.TryAssignApeToVillage(warrior, camp));
            var therapsid = world.AddCritter(CritterSpecies.Therapsid, defender);
            FillDefenderEnergy(world, CritterSpecies.Therapsid);
            var initial = world.GetCritter(0).Energy + world.GetCritter(1).Energy;

            world.CommitEncounter(attacker, defender);

            Assert.True(world.TryGetCritter(warrior, out var survivingWarrior));
            Assert.True(world.TryGetCritter(therapsid, out var survivingTherapsid));
            Assert.Contains(initial - survivingWarrior.Energy - survivingTherapsid.Energy,
                new[] { 1, species is CritterSpecies.ApeChieftain ? 4 : 3 });
        }
    }

    private static void FillDefenderEnergy(SimulationWorld world, CritterSpecies defender)
    {
        var energy = (int[])typeof(SimulationWorld).GetField("_energy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        energy[1] = CritterNutritions.Get(defender).MaximumEnergy;
    }

    private static CritterId AddCombatant(SimulationWorld world, CritterSpecies species, GridPosition position)
    {
        if(species is CritterSpecies.EarthWorm)world.SetTerrain(position,Terrain.Plains);
        if (species is CritterSpecies.Sandworm)
        {
            var tail = new GridPosition(position.X, 1);
            Assert.False(world.IsOccupied(tail));
            foreach (var tile in new[] { position, tail })
            {
                world.SetTerrain(tile, Terrain.Plains);
                world.SetBiome(tile, Biome.Desert);
            }
        }
        return world.AddCritter(species, position);
    }
}
