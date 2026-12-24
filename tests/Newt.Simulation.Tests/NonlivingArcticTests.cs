namespace Newt.Simulation.Tests;

public sealed class NonlivingArcticTests
{
    public static IEnumerable<object[]> Environments()
    {
        foreach (var life in new[] { LifeLevel.Sterile, LifeLevel.Simple })
        foreach (var atmosphere in Enum.GetValues<AtmosphereKind>())
        foreach (var moisture in Enum.GetValues<WorldMoisture>())
            yield return [life, atmosphere, moisture];
    }

    [Theory]
    [MemberData(nameof(Environments))]
    public void ArcticRequiresAirAndWorldMoistureButNotComplexLife(LifeLevel life, AtmosphereKind atmosphere, WorldMoisture moisture)
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains) { NaturalEventsEnabled = false };
        world.SetAtmosphere(atmosphere);
        world.MoistureLevel = moisture;
        LifeSystem.SetLevel(world, life, seedPlankton: false);
        GridPosition tile = new(2, 2);
        world.SetTerrain(tile, Terrain.Plains);
        world.SetSurfaceCover(tile, SurfaceCover.None, 0);
        world.SetTemperature(tile, 0.05f);
        world.SetMoisture(tile, 0.1f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        var expected = atmosphere is not AtmosphereKind.None && moisture is not WorldMoisture.None ? Biome.Arctic : Biome.None;
        Assert.Equal(expected, world.GetBiome(tile));
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
        world.SetTerrain(tile, Terrain.Glacier);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(expected, world.GetBiome(tile));
        world.SetTerrain(tile, Terrain.Plains);
        world.SetTemperature(tile, 0.5f);
        world.SetMoisture(tile, 0.5f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(Biome.None, world.GetBiome(tile));
    }

    [Fact]
    public void RemovingWorldMoistureClearsArcticWithoutEnablingLife()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains)
            { NaturalEventsEnabled = false, UniformClimateTemperature = 0.05f };
        LifeSystem.SetLevel(world, LifeLevel.Sterile, seedPlankton: false);
        GridPosition tile = new(2, 2);
        world.SetTemperature(tile, 0.05f);
        ClimateSystem.RebuildBiomeAt(world, tile);
        Assert.Equal(Biome.Arctic, world.GetBiome(tile));
        world.SetMoistureLevel(WorldMoisture.None);
        Assert.Equal(Biome.None, world.GetBiome(tile));
        Assert.Equal(LifeLevel.Sterile, world.LifeLevel);
        Assert.Equal(0, world.CritterCount);
    }
}
