using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class GoatTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Fact]
    public void GoatsBranchFromDeerAndShareTheirPredators()
    {
        Assert.True(CritterEvolution.TryGetEvolvedSpecies(CritterSpecies.Deer, 2, out var offspring));
        Assert.Equal(CritterSpecies.Goat, offspring);
        Assert.True(CritterEvolution.TryGetDevolvedSpecies(CritterSpecies.Goat, out var ancestor));
        Assert.Equal(CritterSpecies.Deer, ancestor);
        foreach (var predator in Enum.GetValues<CritterSpecies>())
            Assert.Equal(SimulationWorld.CanEat(predator, CritterSpecies.Deer),
                SimulationWorld.CanEat(predator, CritterSpecies.Goat));
    }

    [Theory]
    [InlineData(Terrain.Plains, Biome.Grassland, 0.5f, true, 3)]
    [InlineData(Terrain.Plains, Biome.Forest, 0.5f, false, 4)]
    [InlineData(Terrain.Plains, Biome.Jungle, 0.8f, false, 6)]
    [InlineData(Terrain.Mountain, Biome.None, 0.5f, true, 1)]
    [InlineData(Terrain.Mountain, Biome.Arctic, 0.0f, false, 0)]
    public void GoatsFeedOnlyOnGrasslandAndBareMountains(
        Terrain terrain, Biome biome, float temperature, bool feeds, int capacity)
    {
        var world = new SimulationWorld(1, 1, terrain) { SeasonsEnabled = false };
        GridPosition position = new(0, 0);
        world.SetTemperature(position, temperature);
        world.SetBiome(position, biome);
        world.AddCritter(CritterSpecies.Goat, position);
        var energy = world.GetCritter(0).Energy;
        Assert.Equal(capacity, world.GetTileNutritionCapacity(position));
        var feed = typeof(SimulationWorld).GetMethod("TryFeedFromTerrain", PrivateInstance)!;
        Assert.Equal(feeds, (bool)feed.Invoke(world, [0])!);
        Assert.Equal(energy + (feeds ? 1 : 0), world.GetCritter(0).Energy);
    }

    [Fact]
    public void OnlyGoatsConsumeBareMountainNutrition()
    {
        var consume = typeof(SimulationWorld).GetMethod("TryConsumeEnvironmentalNutrition", PrivateInstance)!;
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            var world = new SimulationWorld(1, 1, Terrain.Mountain) { SeasonsEnabled = false };
            world.SetTemperature(new(0, 0), 0.5f);
            Assert.Equal(species is CritterSpecies.Goat, (bool)consume.Invoke(world, [species, 0])!);
        }
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(0.5f)]
    public void GoatsMoveAcrossSnowyAndBareMountains(float temperature)
    {
        var world = new SimulationWorld(2, 1, Terrain.Mountain) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var x = 0; x < 2; x++) world.SetTemperature(new(x, 0), temperature);
        var id = world.AddCritter(CritterSpecies.Goat, new(0, 0));
        // Full goats roam instead of stopping to graze on the starting mountain.
        var energy = (int[])typeof(SimulationWorld).GetField("_energy", PrivateInstance)!.GetValue(world)!;
        energy[0] = CritterNutritions.Get(CritterSpecies.Goat).MaximumEnergy;
        // Run the movement action without an intervening birth occupying the destination.
        typeof(SimulationWorld).GetMethod("TryMoveGrazer", PrivateInstance)!.Invoke(world, [0]);
        Assert.True(world.TryGetCritter(id, out var goat));
        Assert.Equal(new GridPosition(1, 0), goat.Position);
    }
}
