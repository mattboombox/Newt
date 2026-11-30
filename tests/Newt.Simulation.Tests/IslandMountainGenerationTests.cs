using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class IslandMountainGenerationTests
{
    [Fact]
    public void PangaeaSecondaryContinentsReceiveMoreDistributedMountainCoverage()
    {
        var baseline = Create();
        var pangaea = Create();
        WorldGenerator.AddSecondaryLandmassRanges(baseline);
        WorldGenerator.AddSecondaryLandmassRanges(pangaea, pangaea: true);
        Assert.True(Mountains(pangaea) > Mountains(baseline) + 10);
        Assert.Equal(0.15f, pangaea.GetElevation(new(62, 20)));
        Assert.Equal(0.15f, pangaea.GetElevation(new(20, 20)));

        static SimulationWorld Create()
        {
            var world = new SimulationWorld(112, 56, Terrain.DeepOcean, seed: 42);
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                world.SetElevation(new(x, y), x is >= 4 and <= 40 && y is >= 4 and <= 48 ||
                    x is >= 62 and <= 100 && y is >= 10 and <= 40 ? 0.15f : -0.4f);
            return world;
        }
        static int Mountains(SimulationWorld world) => Enumerable.Range(10, 31)
            .Sum(y => Enumerable.Range(62, 39).Count(x => world.GetElevation(new(x, y)) > TerrainClassifier.MountainElevationThreshold));
    }

    [Fact]
    public void FlatSecondaryLandmassGetsMountainsAndFoothillsButKeepsItsCoast()
    {
        var world = new SimulationWorld(64, 32, Terrain.DeepOcean);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetElevation(new(x, y), -0.4f);
        Fill(3, 3, 24, 25);
        Fill(38, 7, 51, 22);
        Fill(58, 3, 60, 5);
        WorldGenerator.AddSecondaryLandmassRanges(world);
        var mountains = 0;
        var hills = 0;
        var heights = new HashSet<float>();
        for (var y = 7; y <= 22; y++)
        for (var x = 38; x <= 51; x++)
        {
            var height = world.GetElevation(new(x, y));
            heights.Add(height);
            if (height > TerrainClassifier.MountainElevationThreshold) mountains++;
            else if (height > 0.34f) hills++;
            if (x is 38 or 51 || y is 7 or 22) Assert.Equal(0.15f, height);
        }
        Assert.True(mountains > 2);
        Assert.True(hills > 2);
        Assert.True(heights.Count > 20, "Island relief should have varied slopes, rather than a uniform height strip.");
        Assert.True(mountains < 14 * 16 / 2);
        Assert.Equal(0.15f, world.GetElevation(new(10, 10)));
        Assert.Equal(0.15f, world.GetElevation(new(59, 4)));
        Assert.Equal(-0.4f, world.GetElevation(new(37, 12)));

        void Fill(int left, int top, int right, int bottom)
        {
            for (var y = top; y <= bottom; y++)
            for (var x = left; x <= right; x++) world.SetElevation(new(x, y), 0.15f);
        }
    }
}
