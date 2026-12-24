namespace Newt.Simulation;

// All road construction tuning lives here. Costs are in grassland-tile units.
internal static class RoadConstructionRules
{
    internal const double RoadCost = 3, SlopeCost = 8, Diagonal = 1.414;
    internal const double BridgeStart = 80, River = 40, Lake = 50, FreezingLake = 55, Shallows = 60;
    internal const double TunnelEntry = 120, TunnelTile = 25;
    internal const int MaxBridgeLength = 2, MaxTunnelLength = 7;

    internal static int Level(Terrain terrain) => terrain switch
    {
        Terrain.Trench or Terrain.DeepOcean => 0,
        Terrain.Canyon or Terrain.Ocean => 1,
        Terrain.Lowlands or Terrain.Shallows => 2,
        Terrain.Hills => 4,
        Terrain.Highlands => 5,
        Terrain.Mountain => 6,
        _ => 3,
    };

    internal static double TileCost(Terrain terrain, Biome biome, TemperatureBand temperature)
    {
        if (terrain is Terrain.Beach)
            return temperature switch { TemperatureBand.Freezing => 20, TemperatureBand.Cold => 16, _ => 13 };
        if (temperature is TemperatureBand.Freezing) biome = Biome.Arctic;
        var biomeCost = biome switch
        {
            Biome.Savannah => 12,
            Biome.Forest or Biome.Tundra => 14,
            Biome.Arid or Biome.Desert or Biome.Taiga => 16,
            Biome.Bog => 28,
            Biome.Swamp => 30,
            Biome.Jungle => 32,
            Biome.Arctic => 22,
            _ => 10,
        };
        return biomeCost * (terrain switch
        {
            Terrain.Lowlands => 1.15,
            Terrain.Hills => 1.3,
            Terrain.Highlands => 1.7,
            Terrain.Canyon => 1.8,
            Terrain.Trench => 2.5,
            _ => 1.0,
        });
    }
}
