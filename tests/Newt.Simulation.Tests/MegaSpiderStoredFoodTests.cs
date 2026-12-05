using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MegaSpiderStoredFoodTests
{
    [Theory]
    [InlineData(21)]
    [InlineData(22)]
    [InlineData(int.MaxValue)]
    public void WebCatchCannotExceedFoodCapacity(int stored)
    {
        var world = new SimulationWorld(2, 1, Terrain.Plains);
        var web = new GridPosition(1, 0);
        world.SetBiome(web, Biome.Forest);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, new(0, 0));
        Assert.True(world.TryCreateMegaSpiderWeb(spider, web));
        world.AddCritter(CritterSpecies.Deer, web);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        energy[1] = 0; // Combat-capable catches must be defeated before being stored.
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_megaSpiderWebFood", flags)!.GetValue(world)!;
        food[1] = stored;
        Assert.Equal(true, typeof(SimulationWorld).GetMethod("TryStoreCaughtPrey", flags)!.Invoke(world, [0, 1]));
        Assert.Equal(SimulationWorld.MegaSpiderWebFoodCapacity, world.GetMegaSpiderWebFood(web));
    }

    [Fact]
    public void ExistingExcessWebFoodIsCappedOnUpdate()
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var web = new GridPosition(0, 0);
        world.SetBiome(web, Biome.Forest);
        var spider = world.AddCritter(CritterSpecies.MegaSpider, web);
        Assert.True(world.TryCreateMegaSpiderWeb(spider, web));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_megaSpiderWebFood", flags)!.GetValue(world)!;
        food[0] = int.MaxValue;
        typeof(SimulationWorld).GetMethod("AdvanceMegaSpiderWebs", flags)!.Invoke(world, null);
        Assert.Equal(SimulationWorld.MegaSpiderWebFoodCapacity, world.GetMegaSpiderWebFood(web));
    }

    [Fact]
    public void StoredFoodLetsSatiatedSpiderReachBreedingEnergy()
    {
        var world = new SimulationWorld(5, 3, Terrain.Plains) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        world.AdjustEvolutionChance(-CritterEvolution.MaximumChanceSteps);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetBiome(new(x, y), Biome.Forest);
        var position = new GridPosition(2, 1);
        var id = world.AddCritter(CritterSpecies.MegaSpider, position);
        Assert.True(world.TryCreateMegaSpiderWeb(id, position));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_megaSpiderWebFood", flags)!.GetValue(world)!;
        energy[0] = 8;
        Assert.False(CritterNutritions.Get(CritterSpecies.MegaSpider).IsHungryAt(8));
        food[position.Y * world.Width + position.X] = 10;

        for (var tick = 0; tick < 4 * SimulationWorld.GetMovementIntervalTicks(CritterSpecies.MegaSpider); tick++)
            world.AdvanceOneTick();

        Assert.Equal(2, world.GetCritterCount(CritterSpecies.MegaSpider));
        Assert.True(world.GetMegaSpiderWebFood(position) < 10);
    }

    [Fact]
    public void FullSpiderDoesNotWasteStoredFood()
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var position = new GridPosition(0, 0);
        world.SetBiome(position, Biome.Forest);
        var id = world.AddCritter(CritterSpecies.MegaSpider, position);
        Assert.True(world.TryCreateMegaSpiderWeb(id, position));
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", flags)!.GetValue(world)!;
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_megaSpiderWebFood", flags)!.GetValue(world)!;
        var nutrition = CritterNutritions.Get(CritterSpecies.MegaSpider);
        energy[0] = nutrition.MaximumEnergy;
        food[0] = 5;
        var feed = typeof(SimulationWorld).GetMethod("TryFeedMegaSpiderFromWeb", flags)!;
        Assert.Equal(false, feed.Invoke(world, [0, nutrition]));
        Assert.Equal(5, world.GetMegaSpiderWebFood(position));
    }
}
