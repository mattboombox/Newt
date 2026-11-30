using Newt.Simulation;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class FreshwaterBiomeTests
{
    [Theory]
    [InlineData(SurfaceWaterKind.River, Biome.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake, Biome.Lake)]
    public void FreshwaterReplacesLandBiomeImmediatelyAndAfterClimateRebuild(SurfaceWaterKind water, Biome expected)
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        var tile = new GridPosition(4, 4);
        world.SetTemperature(tile, 0.5f);
        world.SetMoisture(tile, 0.5f);
        world.SetBiome(tile, Biome.Forest);
        world.SetSurfaceWater(tile, water);
        Assert.Equal(expected, world.GetBiome(tile));
        Assert.Equal(water is SurfaceWaterKind.River ? 4 : 3, world.GetTileNutritionCapacity(tile));
        world.SetBiome(tile, Biome.Jungle);
        Assert.Equal(expected, world.GetBiome(tile));
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.Equal(expected, world.GetBiome(tile));
        world.SetSurfaceWater(tile, SurfaceWaterKind.None);
        Assert.DoesNotContain(world.GetBiome(tile), new[] { Biome.Lake, Biome.FrozenLake, Biome.River });
    }

    [Fact]
    public void LakeChangesBetweenLakeAndFrozenLakeAsTemperatureCrossesFreezing()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        var tile = new GridPosition(4, 4);
        world.SetTemperature(tile, 0.5f);
        world.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
        Assert.Equal(Biome.Lake, world.GetBiome(tile));
        world.SetTemperature(tile, ClimateSystem.FreezingThreshold - 0.01f);
        Assert.Equal(Biome.FrozenLake, world.GetBiome(tile));
        Assert.True(ThreeDGeometry.IsIce(world.GetTerrain(tile), world.GetSurfaceWater(tile), world.GetBiome(tile)));
        Assert.Equal(3, world.GetTileNutritionCapacity(tile));
        world.SetTemperature(tile, ClimateSystem.FreezingThreshold);
        Assert.Equal(Biome.Lake, world.GetBiome(tile));
        Assert.False(ThreeDGeometry.IsIce(world.GetTerrain(tile), world.GetSurfaceWater(tile), world.GetBiome(tile)));
    }

    [Fact]
    public void FrozenLakeBiomeSurvivesClimateRebuildAndRiversRemainRiverInColdClimate()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        var tile = new GridPosition(4, 4);
        world.SetTemperature(tile, 0.1f);
        world.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
        ClimateSystem.RebuildBiomesFromCurrentMoisture(world);
        Assert.Equal(Biome.FrozenLake, world.GetBiome(tile));
        world.SetSurfaceWater(tile, SurfaceWaterKind.River);
        Assert.Equal(Biome.River, world.GetBiome(tile));
        Assert.False(ThreeDGeometry.IsIce(world.GetTerrain(tile), world.GetSurfaceWater(tile), world.GetBiome(tile)));
    }
}
