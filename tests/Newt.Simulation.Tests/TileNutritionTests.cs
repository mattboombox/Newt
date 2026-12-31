using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class TileNutritionTests
{
    [Theory]
    [InlineData(Biome.Forest, Biome.Jungle)]
    [InlineData(Biome.Taiga, Biome.Bog)]
    [InlineData(Biome.Grassland, Biome.Swamp)]
    public void RecoveredFullTileStaysFullWhenSeasonChangesBiomeWithoutPriorInspection(Biome before, Biome after)
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        var consume = typeof(SimulationWorld).GetMethod("TryConsumeNaturalTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var x in new[] { 0, 1 })
        {
            world.SetBiome(new(x, 0), before);
            Assert.True(world.GetTileNutrition(new(x, 0)) > 0);
            Assert.True((bool)consume.Invoke(world, [x])!);
        }
        for (var tick = 0; tick < SimulationWorld.TileNutritionRegenerationSeconds * SimulationWorld.TicksPerSecond; tick++)
            world.AdvanceOneTick();
        // Only one tile is inspected before the biome change; both must match.
        Assert.Equal(world.GetTileNutritionCapacity(new(0,0)), world.GetTileNutrition(new(0,0)));
        foreach (var x in new[] { 0, 1 })
        {
            world.SetBiome(new(x, 0), after);
            Assert.Equal(world.GetTileNutritionCapacity(new(x,0)), world.GetTileNutrition(new(x,0)));
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Gazelle)]
    public void GrazersCannotFeedInJungleSwampOrBog(CritterSpecies species)
    {
        var feed = typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        foreach (var biome in new[] { Biome.Jungle, Biome.Swamp, Biome.Bog })
        {
            var world = new SimulationWorld(1, 1, Terrain.Plains) { SeasonsEnabled = false };
            GridPosition tile = new(0, 0);
            world.SetBiome(tile, biome);
            world.AddCritter(species, tile);
            var energy = world.GetCritter(0).Energy;
            var nutrition = world.GetTileNutrition(tile);
            Assert.True(nutrition > 0);
            Assert.False((bool)feed.Invoke(world, [0])!);
            Assert.Equal(energy, world.GetCritter(0).Energy);
            Assert.Equal(nutrition, world.GetTileNutrition(tile));
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Deer, Biome.Forest, 4)]
    [InlineData(CritterSpecies.Deer, Biome.Grassland, 3)]
    [InlineData(CritterSpecies.Monkey, Biome.Taiga, 3)]
    public void DeerAndMonkeysCanConsumeTheirFullSupportedTileNutrition(CritterSpecies species, Biome biome, int capacity)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetBiome(tile, biome);
        var consume = typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Equal(capacity, world.GetTileNutrition(tile));
        for (var i = 0; i < capacity; i++) Assert.True((bool)consume.Invoke(world, [species, 0])!);
        Assert.Equal(0, world.GetTileNutrition(tile));
        Assert.False((bool)consume.Invoke(world, [species, 0])!);
    }

    [Fact]
    public void GrowingLakeIsFullRegardlessOfWhichTilesWereInspectedEarlier()
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains);
        var inspected = new GridPosition(0, 0);
        var untouched = new GridPosition(1, 0);
        world.SetTemperature(inspected, 0.8f);
        world.SetTemperature(untouched, 0.8f);
        world.SetBiome(inspected, Biome.Desert);
        world.SetBiome(untouched, Biome.Desert);
        Assert.Equal(0, world.GetTileNutrition(inspected));
        world.SetSurfaceWater(inspected, SurfaceWaterKind.FreshwaterLake);
        world.SetSurfaceWater(untouched, SurfaceWaterKind.FreshwaterLake);
        Assert.Equal(3, world.GetTileNutrition(inspected));
        Assert.Equal(3, world.GetTileNutrition(untouched));
    }

    [Fact]
    public void CapacityIncreaseDoesNotRefillPreviouslyConsumedNutrition()
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetBiome(tile, Biome.Grassland);
        Assert.Equal(3, world.GetTileNutrition(tile));
        typeof(SimulationWorld).GetMethod("TryConsumeNaturalTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(world, [0]);
        world.SetBiome(tile, Biome.Jungle);
        Assert.Equal(6, world.GetTileNutritionCapacity(tile));
        Assert.Equal(2, world.GetTileNutrition(tile));
    }

    [Theory]
    [InlineData(Terrain.Plains, SurfaceWaterKind.River)]
    [InlineData(Terrain.Mountain, SurfaceWaterKind.River)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.DeepOcean, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ice, SurfaceWaterKind.None)]
    public void StonePreservesWaterTileNutrition(Terrain terrain, SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, terrain);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, terrain is Terrain.Ice ? 0.1f : 0.8f);
        world.SetMoisture(tile, 0.8f);
        if (terrain is Terrain.Ice) world.SetElevation(tile, -0.1f);
        world.SetSurfaceWater(tile, water);
        var capacity = world.GetTileNutritionCapacity(tile);
        var nutrition = world.GetTileNutrition(tile);
        var stoneCapacity = water is SurfaceWaterKind.River ? 3 : capacity;
        Assert.True(Volcanism.PlaceStone(world, tile));
        Assert.Equal(stoneCapacity, world.GetTileNutritionCapacity(tile));
        Assert.Equal(Math.Min(nutrition, stoneCapacity), world.GetTileNutrition(tile));
        ClimateSystem.RebuildBiomesFromCurrentMoisture(world);
        Assert.Equal(stoneCapacity, world.GetTileNutritionCapacity(tile));
        Assert.Equal(Math.Min(nutrition, stoneCapacity), world.GetTileNutrition(tile));
        world.SetSurfaceCover(tile, SurfaceCover.Lava, long.MaxValue);
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
    }

    [Theory]
    [InlineData(Terrain.Beach)]
    [InlineData(Terrain.Plains)]
    public void StoneStillRemovesNutritionOnLand(Terrain terrain)
    {
        var world = new SimulationWorld(1, 1, terrain);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, 0.5f);
        world.SetBiome(tile, Biome.Forest);
        Assert.True(world.GetTileNutritionCapacity(tile) > 0);
        Assert.True(Volcanism.PlaceStone(world, tile));
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
        Assert.Equal(0, world.GetTileNutrition(tile));
    }

    [Theory]
    [InlineData(0.5f, 0.5f)]
    [InlineData(0.5f, 0.8f)]
    [InlineData(0.8f, 0.8f)]
    public void MountainRiversKeepBaseNutritionDespiteRichClimate(float temperature, float moisture)
    {
        var world = new SimulationWorld(1, 1, Terrain.Mountain);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, temperature);
        world.SetMoisture(tile, moisture);
        world.SetSurfaceWater(tile, SurfaceWaterKind.River);
        Assert.Equal(Biome.River, world.GetBiome(tile));
        Assert.Equal(3, world.GetTileNutritionCapacity(tile));
        Assert.Equal(3, world.GetTileNutrition(tile));
    }

    [Theory]
    [InlineData(0.8f, 0.8f, 6)]
    [InlineData(0.5f, 0.8f, 5)]
    [InlineData(0.5f, 0.5f, 4)]
    [InlineData(0.5f, 0.1f, 3)]
    [InlineData(0.8f, 0.1f, 3)]
    [InlineData(0.1f, 0.8f, 3)]
    public void RiverNutritionUsesRicherClimateBiomeAndNeverFallsBelowThree(float temperature, float moisture, int expected)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, temperature);
        world.SetMoisture(tile, moisture);
        world.SetSurfaceWater(tile, SurfaceWaterKind.River);
        Assert.Equal(Biome.River, world.GetBiome(tile));
        Assert.Equal(expected, world.GetTileNutritionCapacity(tile));
        Assert.Equal(expected, world.GetTileNutrition(tile));
        world.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
        Assert.Equal(3, world.GetTileNutritionCapacity(tile));
    }

    [Theory]
    [InlineData(Terrain.Ocean, Biome.None, SurfaceWaterKind.None, 2)]
    [InlineData(Terrain.Shallows, Biome.None, SurfaceWaterKind.None, 4)]
    [InlineData(Terrain.Beach, Biome.None, SurfaceWaterKind.None, 2)]
    [InlineData(Terrain.Plains, Biome.Tundra, SurfaceWaterKind.None, 1)]
    [InlineData(Terrain.Plains, Biome.Grassland, SurfaceWaterKind.None, 3)]
    [InlineData(Terrain.Plains, Biome.Taiga, SurfaceWaterKind.None, 3)]
    [InlineData(Terrain.Plains, Biome.Forest, SurfaceWaterKind.None, 4)]
    [InlineData(Terrain.Plains, Biome.Swamp, SurfaceWaterKind.None, 5)]
    [InlineData(Terrain.Plains, Biome.Jungle, SurfaceWaterKind.None, 6)]
    [InlineData(Terrain.Plains, Biome.Desert, SurfaceWaterKind.None, 0)]
    [InlineData(Terrain.Mountain, Biome.Forest, SurfaceWaterKind.None, 1)]
    [InlineData(Terrain.DeepOcean, Biome.None, SurfaceWaterKind.None, 0)]
    [InlineData(Terrain.Plains, Biome.Desert, SurfaceWaterKind.River, 3)]
    [InlineData(Terrain.Mountain, Biome.None, SurfaceWaterKind.FreshwaterLake, 3)]
    public void CapacityFollowsProductiveTerrainRules(
        Terrain terrain,
        Biome biome,
        SurfaceWaterKind water,
        int expectedCapacity)
    {
        var world = new SimulationWorld(1, 1, terrain);
        var position = new GridPosition(0, 0);
        world.SetTemperature(position, 0.5f);
        world.SetBiome(position, biome);
        world.SetSurfaceWater(position, water);

        Assert.Equal(expectedCapacity, world.GetTileNutritionCapacity(position));
        Assert.Equal(expectedCapacity, world.GetTileNutrition(position));
    }

    [Fact]
    public void TemperatureAndMoistureDoNotChangeBiomeNutrition()
    {
        var world = new SimulationWorld(3, 1, Terrain.Plains);
        var temperate = new GridPosition(0, 0);
        var warm = new GridPosition(1, 0);
        var warmWet = new GridPosition(2, 0);
        foreach (var position in new[] { temperate, warm, warmWet })
        {
            world.SetBiome(position, Biome.Grassland);
        }
        world.SetTemperature(warm, 0.8f);
        world.SetTemperature(warmWet, 0.8f);
        world.SetMoisture(warmWet, 0.8f);

        Assert.Equal(3, world.GetTileNutritionCapacity(temperate));
        Assert.Equal(3, world.GetTileNutritionCapacity(warm));
        Assert.Equal(3, world.GetTileNutritionCapacity(warmWet));
    }

    [Theory]
    [InlineData(Terrain.Beach, 0.10f, 1)]
    [InlineData(Terrain.Beach, 0.25f, 2)]
    [InlineData(Terrain.Beach, 0.50f, 2)]
    [InlineData(Terrain.Beach, 0.80f, 2)]
    [InlineData(Terrain.Shallows, 0.10f, 6)]
    [InlineData(Terrain.Shallows, 0.25f, 5)]
    [InlineData(Terrain.Shallows, 0.50f, 4)]
    [InlineData(Terrain.Shallows, 0.80f, 3)]
    public void CoastalNutritionFollowsTemperatureBand(
        Terrain terrain,
        float temperature,
        int expectedCapacity)
    {
        var world = new SimulationWorld(1, 1, terrain);
        var position = new GridPosition(0, 0);
        world.SetTemperature(position, temperature);

        Assert.Equal(expectedCapacity, world.GetTileNutritionCapacity(position));
    }

    [Theory]
    [InlineData(Biome.Jungle, 6)]
    [InlineData(Biome.Swamp, 5)]
    [InlineData(Biome.Forest, 4)]
    [InlineData(Biome.Grassland, 3)]
    [InlineData(Biome.Taiga, 3)]
    [InlineData(Biome.Bog, 3)]
    [InlineData(Biome.Savannah, 1)]
    [InlineData(Biome.Arid, 1)]
    [InlineData(Biome.Tundra, 1)]
    [InlineData(Biome.Desert, 0)]
    [InlineData(Biome.Arctic, 0)]
    public void LandNutritionFollowsBiomeHierarchy(Biome biome, int expectedCapacity)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, biome);

        Assert.Equal(expectedCapacity, world.GetTileNutritionCapacity(position));
    }

    [Theory]
    [InlineData(Terrain.DeepOcean, 0.10f, 0)]
    [InlineData(Terrain.DeepOcean, 0.25f, 0)]
    [InlineData(Terrain.DeepOcean, 0.50f, 0)]
    [InlineData(Terrain.DeepOcean, 0.80f, 0)]
    [InlineData(Terrain.Ocean, 0.10f, 2)]
    [InlineData(Terrain.Ocean, 0.25f, 3)]
    [InlineData(Terrain.Ocean, 0.50f, 2)]
    [InlineData(Terrain.Ocean, 0.80f, 2)]
    public void OpenOceanNutritionFollowsDepthAndTemperature(
        Terrain terrain,
        float temperature,
        int expectedCapacity)
    {
        var world = new SimulationWorld(1, 1, terrain);
        var position = new GridPosition(0, 0);
        world.SetTemperature(position, temperature);

        Assert.Equal(expectedCapacity, world.GetTileNutritionCapacity(position));
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River, 0.10f, 3)]
    [InlineData(SurfaceWaterKind.River, 0.25f, 3)]
    [InlineData(SurfaceWaterKind.River, 0.50f, 3)]
    [InlineData(SurfaceWaterKind.River, 0.80f, 3)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, 0.10f, 3)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, 0.25f, 3)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, 0.50f, 3)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, 0.80f, 3)]
    public void FreshwaterReplacesBiomeAndTemperatureNutrition(
        SurfaceWaterKind water,
        float temperature,
        int expectedCapacity)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, Biome.Grassland);
        world.SetTemperature(position, temperature);
        world.SetSurfaceWater(position, water);

        Assert.Equal(expectedCapacity, world.GetTileNutritionCapacity(position));
    }

    [Fact]
    public void IceSheetsHaveNoNutritionEvenWithAnUnderlyingBiome()
    {
        var world = new SimulationWorld(1, 1, Terrain.Ice);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, Biome.Jungle);

        Assert.Equal(0, world.GetTileNutritionCapacity(position));
    }

    [Fact]
    public void IceSheetOverShelfOceanHasOneNutrition()
    {
        var world = new SimulationWorld(1, 1, Terrain.Ice);
        var position = new GridPosition(0, 0);
        world.SetElevation(position, -0.1f);

        Assert.Equal(1, world.GetTileNutritionCapacity(position));
        Assert.Equal(1, world.GetTileNutrition(position));
    }

    [Theory]
    [InlineData(CritterSpecies.Worm)]
    [InlineData(CritterSpecies.Trilobite)]
    [InlineData(CritterSpecies.Nautilus)]
    [InlineData(CritterSpecies.Fish)]
    public void ShallowsFeedersConsumeNutritionUnderShelfIce(CritterSpecies species)
    {
        var world = new SimulationWorld(1, 1, Terrain.Ice);
        var position = new GridPosition(0, 0);
        world.SetElevation(position, -0.1f);
        world.AddCritter(species, position);
        var energy = (int[])typeof(SimulationWorld).GetField("_energy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        energy[0] = 1;
        var feed = typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        Assert.True((bool)feed.Invoke(world, [0])!);
        Assert.Equal(2, world.GetCritter(0).Energy);
        Assert.Equal(0, world.GetTileNutrition(position));
        Assert.False((bool)feed.Invoke(world, [0])!);
        Assert.Equal(2, world.GetCritter(0).Energy);

        // Land ice and deep-ocean ice do not acquire natural food from this rule.
        world.SetElevation(position, 0.1f);
        Assert.Equal(0, world.GetTileNutritionCapacity(position));
        Assert.False((bool)feed.Invoke(world, [0])!);
        world.SetElevation(position, -0.8f);
        Assert.Equal(0, world.GetTileNutritionCapacity(position));
        Assert.False((bool)feed.Invoke(world, [0])!);
    }

    [Fact]
    public void FeedingDepletesAndLazilyRegeneratesTileNutrition()
    {
        var world = new SimulationWorld(1, 1, Terrain.Shallows, seed: 2001);
        world.SeasonsEnabled = false;
        var position = new GridPosition(0, 0);
        world.SetTemperature(position, 0.5f); // Four food units for four feeding actions.
        world.AddCritter(CritterSpecies.Worm, position);

        for (var tick = 0; tick < 4 * SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Worm); tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.GetTileNutrition(position));
        Assert.True(world.RemoveCritterAt(position));
        var regenerationSeconds = SimulationWorld.TileNutritionRegenerationSeconds /
            world.GetTileNutritionCapacity(position);
        for (var tick = 0;
            tick < (regenerationSeconds + 1) * SimulationWorld.TicksPerSecond;
            tick++)
        {
            world.AdvanceOneTick();
        }

        // The natural unit regenerates alongside the removed worm's full remains.
        Assert.Equal(1+CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Worm), world.GetTileNutrition(position));
    }

    [Fact]
    public void StarvationDepositsNutritionEvenWhenNaturalCapacityIsZero()
    {
        var world = new SimulationWorld(1, 1, Terrain.DeepOcean, seed: 2002);
        world.SeasonsEnabled = false;
        var position = new GridPosition(0, 0);
        world.AddCritter(CritterSpecies.Fish, position);

        var fishNutrition = CritterNutritions.Get(CritterSpecies.Fish);
        var starvationTick = fishNutrition.InitialEnergy * fishNutrition.MetabolismIntervalTicks;
        for (var tick = 0; tick < starvationTick; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(0, world.CritterCount);
        Assert.Equal(0, world.GetTileNutritionCapacity(position));
        Assert.Equal(CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Fish), world.GetTileNutrition(position));
    }

    [Theory]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.River)]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.None)]
    [InlineData(Terrain.Ice, SurfaceWaterKind.None)]
    public void CrabCannotConsumeDepositedNutritionOnUnsuitableTiles(
        Terrain terrain,
        SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, Terrain.Ocean, seed: 2003);
        world.SeasonsEnabled = false;
        var position = new GridPosition(0, 0);
        world.SetTemperature(position, 0.5f);
        world.SetTerrain(position, terrain);
        world.SetSurfaceWater(position, water);
        typeof(SimulationWorld).GetMethod("DepositTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(world, [0]);
        var nutritionBeforeFeeding = world.GetTileNutrition(position);
        world.AddCritter(CritterSpecies.Crab, position);
        for (var tick = 0; tick < 4 * SimulationWorld.TicksPerSecond; tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(CritterNutritions.Get(CritterSpecies.Crab).InitialEnergy, world.GetCritter(0).Energy);
        Assert.Equal(
            nutritionBeforeFeeding,
            world.GetTileNutrition(position));
    }

    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Elk)]
    [InlineData(CritterSpecies.Gazelle)]
    public void GrazersCannotConsumeDepositedNutritionOutsideSupportedBiomes(
        CritterSpecies species)
    {
        foreach (var biome in Enum.GetValues<Biome>())
        {
            if (IsSupportedGrazerBiome(species, biome))
            {
                continue;
            }

            var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 2004);
            world.SeasonsEnabled = false;
            var position = new GridPosition(0, 0);
            world.SetBiome(position, biome);
            world.AddCritter(CritterSpecies.Wolf, position);
            for (var tick = 0; tick < 5 * 60 * SimulationWorld.TicksPerSecond; tick++)
            {
                world.AdvanceOneTick();
            }

            var nutritionBeforeFeeding = world.GetTileNutrition(position);
            world.AddCritter(species, position);
            for (var tick = 0; tick < 7 * SimulationWorld.TicksPerSecond; tick++)
            {
                world.AdvanceOneTick();
            }

            Assert.Equal(CritterNutritions.Get(species).InitialEnergy, world.GetCritter(0).Energy);
            Assert.Equal(nutritionBeforeFeeding, world.GetTileNutrition(position));
        }
    }

    private static bool IsSupportedGrazerBiome(CritterSpecies species, Biome biome) =>
        species switch
        {
            CritterSpecies.Deer => biome is Biome.Grassland or Biome.Forest or Biome.Savannah,
            CritterSpecies.Elk => biome is Biome.Grassland or Biome.Tundra or Biome.Taiga,
            CritterSpecies.Gazelle => biome is Biome.Grassland or Biome.Savannah or Biome.Arid or Biome.Desert,
            _ => false,
        };
}
