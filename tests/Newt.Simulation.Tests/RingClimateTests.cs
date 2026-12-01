using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class RingClimateTests
{
    [Fact]
    public void CylinderClimateZonesWrapAroundTheCircumferenceAndAreColdestAtBothEnds()
    {
        var world = new SimulationWorld(96, 64, Terrain.Plains, seed: 9)
        {
            Body = WorldBody.ONeillCylinder,
            SeasonsEnabled = false,
        };
        ClimateSystem.RebuildTemperature(world);
        ClimateSystem.RebuildMoistureAndBiomes(world);

        var temperatureByRing = new float[world.Height];
        for (var y = 0; y < world.Height; y++)
        {
            var ring = Enumerable.Range(0, world.Width).Select(x => new GridPosition(x, y)).ToArray();
            var temperatures = ring.Select(world.GetTemperature).ToArray();
            var moisture = ring.Select(world.GetMoisture).ToArray();
            Assert.InRange(temperatures.Max() - temperatures.Min(), 0f, 0.18f);
            Assert.InRange(moisture.Max() - moisture.Min(), 0f, 0.28f);
            temperatureByRing[y] = temperatures.Average();
        }

        Assert.True(temperatureByRing.Max() - temperatureByRing.Min() > 0.55f);
        Assert.True(temperatureByRing[0] < ClimateSystem.SeaIceThreshold);
        Assert.True(temperatureByRing[^1] < ClimateSystem.SeaIceThreshold);
        Assert.True(temperatureByRing[world.Height / 2] > ClimateSystem.HotThreshold);
        Assert.True(temperatureByRing[world.Height / 4] > temperatureByRing[0]);
        Assert.True(temperatureByRing[3 * world.Height / 4] > temperatureByRing[^1]);
    }

    [Theory]
    [InlineData(1280, 0UL)]
    [InlineData(1280, 9UL)]
    [InlineData(1280, 2500UL)]
    [InlineData(1280, 5000UL)]
    [InlineData(1280, 7500UL)]
    [InlineData(2560, 9999UL)]
    public void BothClimateCyclesFormSeaIceInColdOceanZones(int width, ulong seed)
    {
        var world = new SimulationWorld(width, 5, Terrain.DeepOcean, seed)
        {
            Body = WorldBody.RingWorld,
            SeasonsEnabled = false,
            OceanSeed = new GridPosition(0, 2),
        };
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < width; x++)
            world.SetElevation(new(x, y), -0.5f);

        TerrainClassifier.RebuildAll(world);

        for (var cycle = 0; cycle < 2; cycle++)
        {
            var positions = Enumerable.Range(cycle * width / 2, width / 2)
                .Select(x => new GridPosition(x, 2)).ToArray();
            Assert.Contains(positions, p => world.GetTerrain(p) is Terrain.Ice);
            Assert.Contains(positions, p => world.GetTerrain(p) is Terrain.DeepOcean);
            Assert.All(positions.Where(p => world.GetTerrain(p) is Terrain.Ice),
                p => Assert.True(world.GetTemperature(p) < ClimateSystem.SeaIceThreshold));
        }
    }

    [Theory]
    [InlineData(1280, 640)]
    [InlineData(2560, 1280)]
    public void EngineeredClimateKeepsTwoSetsWithScaledZoneLengths(int width, int setWidth)
    {
        var world = new SimulationWorld(width, 1, Terrain.Plains, seed: 9) { Body = WorldBody.RingWorld };
        var temperatures = Enumerable.Range(0, width)
            .Select(x => ClimateSystem.GetRingTemperatureNormal(world, x)).ToArray();
        var warmStarts = Enumerable.Range(0, width).Count(x =>
            temperatures[x] > 0.49f && temperatures[(x + width - 1) % width] <= 0.49f);
        Assert.Equal(2, warmStarts);
        for (var x = 0; x < width - setWidth; x++)
        {
            Assert.InRange(Math.Abs(temperatures[x] - temperatures[x + setWidth]), 0, 0.00001f);
        }
    }

    [Theory]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.ONeillCylinder)]
    public void HabitatMoistureUsesOrdinaryWaterElevationAndNoiseWithoutArtificialBands(WorldBody body)
    {
        var ring = new SimulationWorld(128, 24, Terrain.Plains, seed: 9) { Body = body };
        var ordinary = new SimulationWorld(128, 24, Terrain.Plains, seed: 9);
        foreach (var world in new[] { ring, ordinary })
        {
            world.GlobalMoistureOffset = 0.1f;
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
            {
                var tile = new GridPosition(x, y);
                world.SetElevation(tile, x / 128f * 0.5f);
                world.SetTemperature(tile, 0.5f);
                if (x == 0) world.SetTerrain(tile, Terrain.Ocean);
                if (x == 40) world.SetSurfaceWater(tile, SurfaceWaterKind.River);
                if (x == 80 && y > 8 && y < 16) world.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
            }
            ClimateSystem.RebuildMoistureAndBiomes(world);
        }
        for (var y = 0; y < ring.Height; y++)
        for (var x = 0; x < ring.Width; x++)
            Assert.Equal(ordinary.GetMoisture(new(x, y)), ring.GetMoisture(new(x, y)));
        Assert.True(ring.GetMoisture(new(40, 12)) > ring.GetMoisture(new(60, 12)));
    }
}
