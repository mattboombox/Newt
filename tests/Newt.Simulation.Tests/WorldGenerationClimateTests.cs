using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class WorldGenerationClimateTests
{
    [Theory]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void UniformClimateUsesSelectedTemperatureEverywhereAndSurvivesRefresh(WorldMapShape shape)
    {
        foreach (var temperature in Enum.GetValues<TemperatureBand>())
        {
            var world = WorldGenerator.Generate(new(new WorldPreset("Test", 48, 32), 42,
                Shape: shape, Temperature: temperature, UniformClimate: true));
            Assert.NotNull(world.UniformClimateTemperature);
            Assert.False(world.SeasonsEnabled);
            ClimateSystem.RebuildTemperature(world);
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
            {
                var tile = new GridPosition(x, y);
                if (world.GetSurfaceCover(tile) is SurfaceCover.Lava)
                {
                    Assert.Equal(ClimateSystem.LavaTemperature, world.GetTemperature(tile));
                    continue;
                }
                Assert.Equal(world.UniformClimateTemperature.Value, world.GetTemperature(tile));
                Assert.Equal(temperature is TemperatureBand.Subzero ? TemperatureBand.Freezing : temperature is TemperatureBand.Scorching or TemperatureBand.Infernal ? TemperatureBand.Hot : temperature, world.GetTemperatureBand(tile));
            }
        }
    }

    [Theory]
    [InlineData(WorldBody.Terrarium)]
    [InlineData(WorldBody.Planetoid)]
    [InlineData(WorldBody.RingWorld)]
    [InlineData(WorldBody.ONeillCylinder)]
    [InlineData(WorldBody.Nexus)]
    public void SubzeroWorldsRemainEntirelyFreezingThroughoutTheYear(WorldBody body)
    {
        var world = new SimulationWorld(96,64,Terrain.Plains,42)
            {Body=body,HasOceans=false,GlobalTemperatureOffset=WorldTemperatureSettings.Offset(TemperatureBand.Subzero),
                SeasonsEnabled=body is WorldBody.Terrarium or WorldBody.Planetoid};
        for(var season=0;season<4;season++)
        {
            world.SeasonTick=SeasonSystem.TicksPerYear*season/4;
            ClimateSystem.RebuildTemperature(world);
            for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
                Assert.Equal(TemperatureBand.Freezing,world.GetTemperatureBand(new(x,y)));
        }
    }

    [Fact]
    public void UniformClimateIsOnlyAvailableToEngineeredWorlds()
    {
        var world = WorldGenerator.Generate(new(new WorldPreset("Test", 48, 32), 42,
            Shape: WorldMapShape.Board, UniformClimate: true));
        Assert.Null(world.UniformClimateTemperature);
    }

    [Theory]
    [InlineData(TemperatureBand.Subzero, -1f)]
    [InlineData(TemperatureBand.Scorching, 0.75f)]
    [InlineData(TemperatureBand.Freezing, -0.5f)]
    [InlineData(TemperatureBand.Cold, -0.25f)]
    [InlineData(TemperatureBand.Temperate, 0f)]
    [InlineData(TemperatureBand.Hot, 0.25f)]
    public void GenerationAppliesSelectedTemperature(TemperatureBand temperature, float offset)
    {
        var world = WorldGenerator.Generate(new(new WorldPreset("Test", 48, 32), 42,
            Shape: WorldMapShape.Board, SeasonsEnabled: false, Temperature: temperature));
        Assert.Equal(offset, world.GlobalTemperatureOffset);
        Assert.False(world.SeasonsEnabled);
        var tile = new GridPosition(24, 16);
        var before = world.GetTemperature(tile);
        ClimateSystem.RebuildTemperature(world);
        Assert.Equal(before, world.GetTemperature(tile));
    }

    [Theory]
    [InlineData(WorldMapShape.Board, true)]
    [InlineData(WorldMapShape.Planetoid, true)]
    [InlineData(WorldMapShape.RingWorld, false)]
    [InlineData(WorldMapShape.ONeillCylinder, false)]
    [InlineData(WorldMapShape.Nexus, false)]
    public void EngineeredWorldsKeepSeasonsDisabled(WorldMapShape shape, bool expected)
    {
        var world = WorldGenerator.Generate(new(new WorldPreset("Test", 48, 32), 42, Shape: shape));
        Assert.Equal(expected, world.SeasonsEnabled);
    }

    [Fact]
    public void TerrainTransitionRetainsSelectedClimate()
    {
        var preset = new WorldPreset("Test", 48, 32);
        var world = WorldGenerator.Generate(new(preset, 42, Shape: WorldMapShape.Board));
        world.BeginMapTypeTransition(new(preset, 43, Shape: WorldMapShape.Board,
            SeasonsEnabled: false, Temperature: TemperatureBand.Cold));
        while (world.IsMapTypeTransitioning) world.AdvanceMapTypeTransition();
        Assert.False(world.SeasonsEnabled);
        Assert.Equal(-0.25f, world.GlobalTemperatureOffset);
    }
}
