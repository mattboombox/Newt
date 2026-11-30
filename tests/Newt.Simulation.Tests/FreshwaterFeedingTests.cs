using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class FreshwaterFeedingTests
{
    [Theory]
    [InlineData(CritterSpecies.Fish, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Newt, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Fish, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(CritterSpecies.Newt, SurfaceWaterKind.FreshwaterLake)]
    public void FreshwaterFeedersConsumeWaterNutritionOnBeachTiles(CritterSpecies species, SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, Terrain.Beach);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, 0.5f);
        world.SetSurfaceWater(tile, water);
        world.AddCritter(species, tile);
        var food = world.GetTileNutrition(tile);
        var energy = world.GetCritter(0).Energy;
        var feed = typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.True((bool)feed.Invoke(world, [0])!);
        Assert.Equal(food - 1, world.GetTileNutrition(tile));
        Assert.Equal(energy + 1, world.GetCritter(0).Energy);
    }

    [Fact]
    public void NewtCanForageAdjacentBeachRiverButSnailCannot()
    {
        foreach (var species in new[] { CritterSpecies.Newt, CritterSpecies.Snail })
        {
            var world = new SimulationWorld(2, 1, Terrain.Plains);
            var river = new GridPosition(1, 0);
            world.SetTerrain(river, Terrain.Beach);
            world.SetTemperature(river, 0.5f);
            world.SetSurfaceWater(river, SurfaceWaterKind.River);
            var consume = typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var food = world.GetTileNutrition(river);
            var allowed = species is CritterSpecies.Newt;
            Assert.Equal(allowed, (bool)consume.Invoke(world, [species, 0])!);
            Assert.Equal(food - (allowed ? 1 : 0), world.GetTileNutrition(river));
        }
    }

    [Theory]
    [InlineData(CritterSpecies.Fish, true)]
    [InlineData(CritterSpecies.Newt, true)]
    [InlineData(CritterSpecies.Snail, false)]
    [InlineData(CritterSpecies.Monkey, false)]
    [InlineData(CritterSpecies.Ape, false)]
    [InlineData(CritterSpecies.Deer, false)]
    public void RichRiverNutritionPreservesFreshwaterFeedingRestrictions(CritterSpecies species, bool canFeed)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, 0.8f);
        world.SetMoisture(tile, 0.8f);
        world.SetSurfaceWater(tile, SurfaceWaterKind.River);
        Assert.Equal(6, world.GetTileNutritionCapacity(tile));
        var consume = typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Equal(canFeed, (bool)consume.Invoke(world, [species, 0])!);
        Assert.Equal(canFeed ? 5 : 6, world.GetTileNutrition(tile));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 2, true)]
    [InlineData(7, 2, true)]
    [InlineData(2, 1, false)]
    public void WolvesOnlyHuntAdjacentFishIncludingAcrossWorldSeam(int fishX, int fishY, bool adjacent)
    {
        var world = new SimulationWorld(8, 3, Terrain.Plains);
        var wolfTile = new GridPosition(0, 1);
        var fishTile = new GridPosition(fishX, fishY);
        world.SetTerrain(fishTile, Terrain.Ocean);
        world.AddCritter(CritterSpecies.Wolf, wolfTile);
        var fish = world.AddCritter(CritterSpecies.Fish, fishTile);
        Assert.Equal(adjacent, world.FindHunterPrey(0, CritterSpecies.Wolf, 6, null) is not null);
        world.CommitEncounter(wolfTile, fishTile);
        Assert.Equal(!adjacent, world.TryGetCritter(fish, out _));
        Assert.Equal(wolfTile, world.GetCritter(0).Position);
    }

    [Theory]
    [InlineData(CritterSpecies.Snail, SurfaceWaterKind.River, false)]
    [InlineData(CritterSpecies.Snail, SurfaceWaterKind.FreshwaterLake, false)]
    [InlineData(CritterSpecies.Fish, SurfaceWaterKind.River, true)]
    [InlineData(CritterSpecies.Newt, SurfaceWaterKind.FreshwaterLake, true)]
    public void FreshwaterFoodIsReservedForFishAndNewts(CritterSpecies species, SurfaceWaterKind water, bool canFeed)
    {
        var world = new SimulationWorld(1, 1, Terrain.Shallows);
        world.SetTemperature(new(0, 0), 0.5f);
        world.SetSurfaceWater(new(0, 0), water);
        Assert.True(world.TrySpawnCritter(species, new(0, 0)));
        var food = world.GetTileNutrition(new(0, 0));
        var fed = (bool)typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(world, [0])!;
        Assert.Equal(canFeed, fed);
        Assert.Equal(food - (canFeed ? 1 : 0), world.GetTileNutrition(new(0, 0)));
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void SnailCannotEatFreshwaterFoodFromAdjacentLand(SurfaceWaterKind water)
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains);
        world.SetBiome(new(0, 0), Biome.Desert);
        world.SetSurfaceWater(new(1, 0), water);
        world.AddCritter(CritterSpecies.Snail, new(0, 0));
        var fed = (bool)typeof(SimulationWorld).GetMethod("TryFeedFromTerrain",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(world, [0])!;
        Assert.False(fed);
        Assert.Equal(3, world.GetTileNutrition(new(1, 0)));
    }

    [Theory]
    [InlineData(CritterSpecies.Therapsid, Biome.Jungle, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Monkey, Biome.Jungle, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Ape, Biome.Jungle, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Deer, Biome.Grassland, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Elk, Biome.Grassland, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Gazelle, Biome.Grassland, SurfaceWaterKind.River)]
    [InlineData(CritterSpecies.Therapsid, Biome.Jungle, SurfaceWaterKind.FreshwaterLake)]
    [InlineData(CritterSpecies.Deer, Biome.Grassland, SurfaceWaterKind.FreshwaterLake)]
    public void TerrestrialFoliageFeedersDoNotConsumeFreshwaterNutrition(
        CritterSpecies species,
        Biome biome,
        SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains, seed: 5201);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, biome);
        world.SetSurfaceWater(position, water);
        Assert.True(world.TrySpawnCritter(species, position));
        var initialEnergy = world.GetCritter(0).Energy;

        for (var tick = 0;
            tick <= SimulationWorld.GetMovementIntervalTicks(species);
            tick++)
        {
            world.AdvanceOneTick();
        }

        Assert.Equal(initialEnergy, world.GetCritter(0).Energy);
        Assert.Equal(3, world.GetTileNutrition(position));
    }
}
