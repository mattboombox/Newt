using Newt.Simulation;

namespace Newt.Game;

internal enum MapView { Normal, Temperature, Elevation, Moisture, Nutrient, Infrastructure }

internal static class MapViewScale
{
    internal const int MaximumNaturalNutrition = 6;
    internal const int NutrientScaleMaximum = 12;
    private static readonly int ViewCount = Enum.GetValues<MapView>().Length;
    private static readonly (byte R, byte G, byte B)[] MoistureColors = [(255, 255, 255), (8, 30, 105)];
    private static readonly (byte R, byte G, byte B)[] TemperatureColors =
        [(25, 65, 230), (40, 205, 230), (255, 220, 70), (245, 65, 40), (255, 0, 255), (255, 255, 255)];
    private static readonly (byte R, byte G, byte B)[] ElevationColors =
        [(28, 32, 26), (56, 122, 68), (185, 161, 52), (255, 241, 175)];
    private static readonly (byte R, byte G, byte B)[] NormalColors = [(255, 255, 255), (255, 255, 255)];
    private static readonly (byte R, byte G, byte B)[] NutrientColors = [(232, 229, 235), (151, 108, 183), (67, 30, 96)];

    internal static MapView Next(MapView view, int step = 1) =>
        (MapView)(((int)view + step % ViewCount + ViewCount) % ViewCount);

    internal static (int Left, int Width, int Center) NutrientBand(int width, int nutrition)
    {
        nutrition = Math.Clamp(nutrition, 0, NutrientScaleMaximum);
        var count = NutrientScaleMaximum + 1;
        var left = nutrition * width / count;
        var right = (nutrition + 1) * width / count;
        return (left, right - left, left + Math.Max(0, right - left - 1) / 2);
    }

    internal static float Value(MapView view, SimulationWorld world, GridPosition tile) => view switch
    {
        MapView.Temperature => world.GetTemperature(tile),
        MapView.Elevation => world.GetElevation(tile),
        MapView.Moisture => world.GetMoisture(tile),
        MapView.Nutrient => world.GetTileNutrition(tile),
        _ => 0,
    };

    internal static float Normalize(MapView view, float value) => Math.Clamp(view is MapView.Elevation
        ? (value - SimulationWorld.MinimumGroundElevation) /
            (SimulationWorld.MaximumGroundElevation - SimulationWorld.MinimumGroundElevation)
        : view is MapView.Temperature ? value / ClimateSystem.LavaTemperature :
            view is MapView.Nutrient ? value / NutrientScaleMaximum : value, 0, 1);

    internal static (byte R, byte G, byte B) TileColor(MapView view, SimulationWorld world, GridPosition tile)
    {
        if (view is MapView.Infrastructure)
        {
            if (world.GetSurfaceWater(tile) is SurfaceWaterKind.FreshwaterLake ||
                world.HasOceans && world.GetTerrain(tile) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice)
                return (19, 43, 62);
            var shade = (byte)(100 + 35 * Normalize(MapView.Elevation, world.GetElevation(tile)));
            return (shade, (byte)(shade + 8), shade);
        }
        var value = Value(view, world, tile);
        return Color(view, Normalize(view, value));
    }

    internal static RiverConnection LakeOutline(SimulationWorld world, GridPosition tile)
    {
        if (world.GetSurfaceWater(tile) is not SurfaceWaterKind.FreshwaterLake) return RiverConnection.None;
        var outline = RiverConnection.None;
        Check(0, -1, RiverConnection.North);
        Check(1, 0, RiverConnection.East);
        Check(0, 1, RiverConnection.South);
        Check(-1, 0, RiverConnection.West);
        return outline;

        void Check(int dx, int dy, RiverConnection edge)
        {
            var neighbor = world.Body == WorldBody.Planetoid
                ? PlanetoidLayout.Offset(tile, dx, dy, PlanetoidLayout.FaceSize(world.Width))
                : new GridPosition(world.Body == WorldBody.Nexus ? tile.X + dx :
                    (tile.X + dx + world.Width) % world.Width, tile.Y + dy);
            if (!world.Contains(neighbor) || world.GetSurfaceWater(neighbor) is not SurfaceWaterKind.FreshwaterLake)
                outline |= edge;
        }
    }

    internal static RiverConnection CoastlineOutline(SimulationWorld world, GridPosition tile)
    {
        if (!world.HasOceans || !IsSea(tile)) return RiverConnection.None;
        var outline = RiverConnection.None;
        Check(0, -1, RiverConnection.North);
        Check(1, 0, RiverConnection.East);
        Check(0, 1, RiverConnection.South);
        Check(-1, 0, RiverConnection.West);
        return outline;

        bool IsSea(GridPosition position) =>
            world.GetSurfaceWater(position) is not SurfaceWaterKind.FreshwaterLake &&
            world.GetTerrain(position) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice;

        void Check(int dx, int dy, RiverConnection edge)
        {
            var neighbor = world.Body == WorldBody.Planetoid
                ? PlanetoidLayout.Offset(tile, dx, dy, PlanetoidLayout.FaceSize(world.Width))
                : new GridPosition(world.Body == WorldBody.Nexus ? tile.X + dx :
                    (tile.X + dx + world.Width) % world.Width, tile.Y + dy);
            if (world.Contains(neighbor) && world.GetTerrain(neighbor) is not Terrain.MegaWall && !IsSea(neighbor))
                outline |= edge;
        }
    }

    // Match the normal river artwork: a narrow center, cardinal branches, and
    // right-angle bends reaching the corners for diagonal connections.
    internal static IEnumerable<(float Left, float Top, float Right, float Bottom)>
        RiverChannelRectangles(RiverConnection connections)
    {
        const float low = 1f / 3, high = 2f / 3;
        yield return (low, low, high, high);
        if ((connections & RiverConnection.North) != 0) yield return (low, 0, high, 0.5f);
        if ((connections & RiverConnection.East) != 0) yield return (0.5f, low, 1, high);
        if ((connections & RiverConnection.South) != 0) yield return (low, 0.5f, high, 1);
        if ((connections & RiverConnection.West) != 0) yield return (0, low, 0.5f, high);
        if ((connections & RiverConnection.NorthEast) != 0)
        {
            yield return (0.5f, low, 1, high);
            yield return (high, 0, 1, 0.5f);
        }
        if ((connections & RiverConnection.SouthEast) != 0)
        {
            yield return (0.5f, low, 1, high);
            yield return (high, 0.5f, 1, 1);
        }
        if ((connections & RiverConnection.SouthWest) != 0)
        {
            yield return (0, low, 0.5f, high);
            yield return (0, 0.5f, low, 1);
        }
        if ((connections & RiverConnection.NorthWest) != 0)
        {
            yield return (0, low, 0.5f, high);
            yield return (0, 0, low, 0.5f);
        }
    }

    internal static (byte R, byte G, byte B) Color(MapView view, float amount)
    {
        amount = Math.Clamp(amount, 0, 1);
        (byte R, byte G, byte B)[] stops = view switch
        {
            MapView.Moisture => MoistureColors,
            MapView.Temperature => TemperatureColors,
            MapView.Elevation => ElevationColors,
            MapView.Nutrient => NutrientColors,
            _ => NormalColors,
        };
        var scaled = amount * (stops.Length - 1);
        if (view is MapView.Temperature)
        {
            var temperature = amount * ClimateSystem.LavaTemperature;
            // Keep the climate's 0..1 colors, reserving magenta-to-white for 1..1.2.
            scaled = temperature <= 1 ? temperature * 4 :
                4 + (temperature - 1) / (ClimateSystem.LavaTemperature - 1);
        }
        var index = Math.Min((int)scaled, stops.Length - 2);
        var blend = scaled - index;
        var first = stops[index];
        var second = stops[index + 1];
        return (Mix(first.R, second.R), Mix(first.G, second.G), Mix(first.B, second.B));

        byte Mix(byte firstChannel, byte secondChannel) =>
            (byte)MathF.Round(firstChannel + (secondChannel - firstChannel) * blend);
    }
}
