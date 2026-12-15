using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MountainRangeGenerationTests
{
    [Fact]
    public void BroadMountainMassRetainsSeveralMountainTilesWithFoothillsWithoutMovingLowlands()
    {
        var world = new SimulationWorld(32, 24, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetElevation(new(x, y), 1.2f - Math.Abs(x - 16) * 0.04f);
        world.SetElevation(new(0, 0), -0.2f);
        world.SetElevation(new(1, 0), 0.2f);
        WorldGenerator.SharpenMountainRanges(world);
        Assert.Equal(-0.2f, world.GetElevation(new(0, 0)));
        Assert.Equal(0.2f, world.GetElevation(new(1, 0)));
        Assert.InRange(world.GetElevation(new(16, 12)), 0.9f, 1.2f);
        Assert.True(world.GetElevation(new(15, 12)) > TerrainClassifier.MountainElevationThreshold);
        Assert.True(world.GetElevation(new(14, 12)) > TerrainClassifier.MountainElevationThreshold);
        Assert.InRange(world.GetElevation(new(12, 12)), 0.34f, TerrainClassifier.MountainElevationThreshold);
        Assert.True(world.GetElevation(new(16, 12)) > world.GetElevation(new(15, 12)));
        Assert.True(world.GetElevation(new(15, 12)) > world.GetElevation(new(14, 12)));
        Assert.True(world.GetElevation(new(14, 12)) > world.GetElevation(new(13, 12)));
        for (var x = 10; x < 22; x++)
            Assert.True(Math.Abs(world.GetElevation(new(x + 1, 12)) - world.GetElevation(new(x, 12))) < 0.25f);
    }

    [Fact]
    public void ExistingSmallMountainRangeKeepsItsOriginalSlopes()
    {
        var world = new SimulationWorld(20, 12, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetElevation(new(x, y), Math.Max(0.1f, 0.95f - Math.Abs(x - 10) * 0.18f));
        var before = Enumerable.Range(0, world.Width).Select(x => world.GetElevation(new(x, 6))).ToArray();
        WorldGenerator.SharpenMountainRanges(world);
        Assert.Equal(before, Enumerable.Range(0, world.Width).Select(x => world.GetElevation(new(x, 6))));
    }

    public static IEnumerable<object[]> AllMaps()
    {
        foreach (var shape in Enum.GetValues<WorldMapShape>())
        foreach (var type in Enum.GetValues<WorldMapType>())
            if(shape is not WorldMapShape.ShellWorld || !WorldGenerator.IsGiantType(type))yield return [shape, type];
    }

    [Theory]
    [MemberData(nameof(AllMaps))]
    public void GeneratedMountainsHaveNarrowCrestsAcrossEveryShapeAndMapType(WorldMapShape shape, WorldMapType type)
    {
        var preset = shape switch
        {
            WorldMapShape.Planetoid or WorldMapShape.ShellWorld => WorldPreset.PlanetoidMicro,
            WorldMapShape.Nexus => new WorldPreset("Test nexus", 96, 96),
            WorldMapShape.RingWorld => new WorldPreset("Test ring", 160, 44),
            _ => WorldPreset.Micro,
        };
        var world = WorldGenerator.Generate(new(preset, 42, MapType: type, Shape: shape));
        var mountains = 0;
        var interior = 0;
        GridPosition[] directions = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
        for (var y = 2; y < world.Height - 2; y++)
        for (var x = 2; x < world.Width - 2; x++)
        {
            GridPosition tile = new(x, y);
            if (world.GetTerrain(tile) is not Terrain.Mountain) continue;
            mountains++;
            if (directions.All(direction => world.GetTerrain(world.OffsetTile(tile, direction)) is Terrain.Mountain)) interior++;
        }
        Assert.True(mountains == 0 || interior < mountains * 0.85,
            $"{shape}/{type}: {interior} broad interior tiles among {mountains} mountain tiles.");
    }
}
