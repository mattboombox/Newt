namespace Newt.Simulation.Tests;

public sealed class OrbitalSeasonTests
{
    private static SimulationWorld Planet() => WorldGenerator.Generate(new WorldGenerationOptions(
        new WorldPreset("Test", 48, 32), 42, Shape: WorldMapShape.Planetoid));

    [Theory]
    [InlineData(0, Season.Summer, Season.Winter)]
    [InlineData(1, Season.Fall, Season.Spring)]
    [InlineData(2, Season.Winter, Season.Summer)]
    [InlineData(3, Season.Spring, Season.Fall)]
    public void SeasonsFollowOrbitalPositionInOppositeHemispheres(int quarter, Season northSeason, Season southSeason)
    {
        var world = Planet();
        var tiles = Enumerable.Range(0, world.Height).SelectMany(y => Enumerable.Range(0, world.Width).Select(x => new GridPosition(x,y))).ToArray();
        var north = tiles.MaxBy(tile => SeasonSystem.GetSignedLatitude(world,tile));
        var south = tiles.MinBy(tile => SeasonSystem.GetSignedLatitude(world,tile));
        var terrain = world.GetTerrain(north);
        SeasonSystem.AlignWithOrbit(world, quarter * Math.PI / 2, 600);
        Assert.Equal(northSeason, SeasonSystem.GetSeason(world,north));
        Assert.Equal(southSeason, SeasonSystem.GetSeason(world,south));
        Assert.Equal(terrain, world.GetTerrain(north));
        Assert.Equal(-SeasonSystem.GetTemperatureChange(world,north), SeasonSystem.GetTemperatureChange(world,south), 5);
    }

    [Theory]
    [InlineData(0, Season.Summer)]
    [InlineData(1, Season.Fall)]
    [InlineData(2, Season.Winter)]
    [InlineData(3, Season.Spring)]
    public void BoardSeasonsFollowTheOrbit(int quarter, Season expected)
    {
        var world = new SimulationWorld(48,32,Terrain.Plains);
        SeasonSystem.AlignWithOrbit(world, quarter * Math.PI / 2, 600);
        Assert.Equal(expected, SeasonSystem.GetSeason(world,new GridPosition(24,0)));
    }

    [Fact]
    public void SeasonalClockAdvancesAtConfiguredOrbitalRate()
    {
        var world = Planet();
        SeasonSystem.AlignWithOrbit(world, 0, 600);
        for (var i=0; i<SimulationWorld.TicksPerSecond; i++) SeasonSystem.Advance(world);
        Assert.Equal(0.25 + 1d/600, world.OrbitalSeasonPhase!.Value, 8);
        SeasonSystem.SetEnabled(world,false);
        var phase = world.OrbitalSeasonPhase;
        SeasonSystem.Advance(world);
        Assert.Equal(phase, world.OrbitalSeasonPhase);
    }
}
