namespace Newt.Simulation.Tests;

public sealed class NonlivingDesertTests
{
    [Fact]
    public void RemovingTheLastAtmosphereClearsExistingDesertsImmediately()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains) { NaturalEventsEnabled = false };
        GridPosition tile = new(2, 2);
        LifeSystem.SetLevel(world, LifeLevel.Sterile, seedPlankton: false);
        world.SetTemperature(tile, 0.85f);
        world.SetMoisture(tile, 0.05f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(Biome.Desert, world.GetBiome(tile));
        world.SetAtmosphere(AtmosphereKind.Trace);
        world.SetAtmosphere(AtmosphereKind.None);
        Assert.Equal(Biome.None, world.GetBiome(tile));
        Assert.Equal(LifeLevel.Sterile, world.LifeLevel);
    }

    [Theory]
    [InlineData(LifeLevel.Sterile, AtmosphereKind.None, Biome.None)]
    [InlineData(LifeLevel.Simple, AtmosphereKind.None, Biome.None)]
    [InlineData(LifeLevel.Sterile, AtmosphereKind.Trace, Biome.Desert)]
    [InlineData(LifeLevel.Simple, AtmosphereKind.Trace, Biome.Desert)]
    [InlineData(LifeLevel.Sterile, AtmosphereKind.Thin, Biome.Desert)]
    [InlineData(LifeLevel.Simple, AtmosphereKind.Thin, Biome.Desert)]
    [InlineData(LifeLevel.Sterile, AtmosphereKind.Normal, Biome.Desert)]
    [InlineData(LifeLevel.Simple, AtmosphereKind.Normal, Biome.Desert)]
    [InlineData(LifeLevel.Sterile, AtmosphereKind.Thick, Biome.Desert)]
    [InlineData(LifeLevel.Simple, AtmosphereKind.Thick, Biome.Desert)]
    public void HotParchedDesertsNeedAtmosphereButNotComplexLife(LifeLevel life, AtmosphereKind atmosphere, Biome expected)
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains) { NaturalEventsEnabled = false };
        world.SetAtmosphere(atmosphere);
        LifeSystem.SetLevel(world, life, seedPlankton: false);
        GridPosition tile = new(2, 2);
        world.SetTerrain(tile, Terrain.Plains);
        world.SetSurfaceCover(tile, SurfaceCover.None, 0);
        world.SetTemperature(tile, 0.85f);
        world.SetMoisture(tile, 0.05f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(expected, world.GetBiome(tile));
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
        world.SetMoisture(tile, 0.4f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(Biome.None, world.GetBiome(tile));
        world.SetMoisture(tile, 0.05f);
        world.SetTemperature(tile, 0.5f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(Biome.None, world.GetBiome(tile));
    }

    [Theory]
    [InlineData(AtmosphereKind.None)]
    [InlineData(AtmosphereKind.Trace)]
    [InlineData(AtmosphereKind.Thin)]
    [InlineData(AtmosphereKind.Normal)]
    [InlineData(AtmosphereKind.Thick)]
    public void SterileWorldGenerationRetainsOnlyPhysicalDeserts(AtmosphereKind atmosphere)
    {
        var world = WorldGenerator.Generate(new(new WorldPreset("Test", 48, 32), 42, Shape: WorldMapShape.Board,
            Atmosphere: atmosphere, Moisture: WorldMoisture.None, Temperature: TemperatureBand.Hot,
            LifeLevel: LifeLevel.Sterile, SeasonsEnabled: false));
        var biomes = Enumerable.Range(0, world.Height).SelectMany(y => Enumerable.Range(0, world.Width).Select(x => world.GetBiome(new(x,y)))).ToArray();
        Assert.All(biomes, b => Assert.True(b is Biome.None or Biome.Desert));
        if (atmosphere is AtmosphereKind.None) Assert.DoesNotContain(Biome.Desert, biomes);
        else Assert.Contains(Biome.Desert, biomes);
        Assert.Equal(LifeLevel.Sterile, world.LifeLevel);
    }
}
