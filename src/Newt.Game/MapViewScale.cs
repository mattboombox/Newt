using Newt.Simulation;

namespace Newt.Game;

internal enum MapView { Normal, Temperature, Elevation, Moisture, Nutrient, Economy, Orbital, Radiation }

internal static class MapViewScale
{
    internal static bool IsDataView(MapView view) => view is not (MapView.Normal or MapView.Orbital);
    internal const int MaximumNaturalNutrition = 6;
    internal const int NutrientScaleMaximum = 12;
    private static readonly int ViewCount = Enum.GetValues<MapView>().Length;
    private static readonly (byte R, byte G, byte B)[] RadiationColors=[(45,95,85),(220,210,75),(230,95,45),(145,45,170)];
    private static readonly (byte R, byte G, byte B)[] MoistureColors = [(255, 255, 255), (8, 30, 105)];
    private static readonly (byte R, byte G, byte B)[] TemperatureColors =
        [(25, 65, 230), (40, 205, 230), (255, 220, 70), (245, 65, 40), (255, 0, 255), (255, 255, 255)];
    private static readonly (byte R, byte G, byte B)[] ElevationColors =
        [(28, 32, 26), (56, 122, 68), (185, 161, 52), (255, 241, 175)];
    private static readonly (byte R, byte G, byte B)[] NormalColors = [(255, 255, 255), (255, 255, 255)];
    private static readonly (byte R, byte G, byte B)[] NutrientColors = [(232, 229, 235), (151, 108, 183), (67, 30, 96)];

    internal static MapView Next(MapView view, int step = 1) =>
        (MapView)(((int)view + step % ViewCount + ViewCount) % ViewCount);

    internal static (byte R, byte G, byte B)? WarHoverColor(SettlementFaction faction, bool attacking) =>
        faction is SettlementFaction.None or SettlementFaction.Village
            ? attacking ? ((byte)195, (byte)65, (byte)65) : ((byte)65, (byte)110, (byte)200)
            : null;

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
        MapView.Radiation => world.GetRadiation(tile),
        _ => 0,
    };

    internal static float Normalize(MapView view, float value) => Math.Clamp(view is MapView.Elevation
        ? (value - SimulationWorld.MinimumGroundElevation) /
            (SimulationWorld.MaximumGroundElevation - SimulationWorld.MinimumGroundElevation)
        : view is MapView.Temperature ? value / ClimateSystem.LavaTemperature :
            view is MapView.Nutrient ? value / NutrientScaleMaximum : view is MapView.Radiation ? value / RadiationSystem.Maximum : value, 0, 1);

    internal static (byte R, byte G, byte B) TileColor(MapView view, SimulationWorld world, GridPosition tile)
    {
        if (view is MapView.Economy)
        {
            var faction = world.GetSettlementTerritoryFaction(tile);
            if (faction is not SettlementFaction.None)
            {
                var id = world.GetSettlementTerritoryOwner(tile) is { } owner
                    ? world.GetVampireLairId(owner) ?? world.GetApeVillageId(owner) ?? 0 : 0;
                return SettlementColor(faction, id);
            }
            if (world.GetSurfaceWater(tile) is SurfaceWaterKind.FreshwaterLake ||
                world.HasOceans && world.GetTerrain(tile) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice)
                return (19, 43, 62);
            if (world.GetTerrain(tile) is Terrain.Mountain or Terrain.MegaWall)
                return (90, 90, 90);
            var shade = (byte)(100 + 35 * Normalize(MapView.Elevation, world.GetElevation(tile)));
            return (shade, (byte)(shade + 8), shade);
        }
        var value = Value(view, world, tile);
        return Color(view, Normalize(view, value));
    }

    internal static (byte R, byte G, byte B) SettlementColor(SettlementFaction faction, int settlementId = 0) => faction switch
    {
        SettlementFaction.Monarchy => (130, 90, 200),
        SettlementFaction.Luddite => (65, 145, 75),
        SettlementFaction.Barbarian => BarbarianCampColor(settlementId),
        SettlementFaction.Vampire => VampireLairColor(settlementId),
        SettlementFaction.Necropolis => (195, 215, 125),
        SettlementFaction.Village => VillageColor(settlementId),
        SettlementFaction.Wolf => (155, 155, 155),
        SettlementFaction.Predator => (165, 125, 150),
        _ => (48, 52, 48),
    };

    private static (byte R, byte G, byte B) VillageColor(int settlementId)
    {
        var shade = settlementId == 0 ? (byte)145 :
            (byte)(105 + unchecked((uint)settlementId * 11u) % 16 * 6);
        return (shade, shade, shade);
    }

    private static (byte R, byte G, byte B) BarbarianCampColor(int settlementId)
    {
        if (settlementId == 0) return (195, 65, 65);
        // Stable village identities keep colors unchanged as camps grow or disappear.
        var shade = unchecked((uint)settlementId * 11u) % 16;
        return ((byte)(177 + (shade % 4) * 12), (byte)(48 + (shade / 4) * 12),
            (byte)(52 + ((shade / 2 + shade % 4) % 4) * 8));
    }

    private static (byte R, byte G, byte B) VampireLairColor(int settlementId)
    {
        var shade = unchecked((uint)settlementId * 11u) % 16;
        return ((byte)(211 + shade % 4 * 10), (byte)(110 + shade / 4 * 10),
            (byte)(157 + (shade / 2 + shade % 4) % 4 * 10));
    }

    // Keep the measured field on the bed visible through water and ice sheets.
    internal static (byte R, byte G, byte B, byte A) SurfaceOverlay(MapView view, bool ice, bool lake,
        (byte R, byte G, byte B)? fieldColor = null)
    {
        if (view is MapView.Orbital) view = MapView.Normal;
        if (view is not MapView.Normal && fieldColor is { } field)
            return (field.R, field.G, field.B, ice ? (byte)80 : lake ? (byte)48 : view is MapView.Economy ? (byte)32 : (byte)0);
        if (ice) return (190, 220, 235, view is MapView.Normal ? (byte)210 : (byte)80);
        if (lake) return view is MapView.Temperature
            ? ((byte)205, (byte)225, (byte)235, (byte)40)
            : ((byte)44, (byte)150, (byte)176, view is MapView.Normal ? (byte)64 : (byte)48);
        return (38, 106, 160, view is MapView.Normal ? (byte)64 : view is MapView.Economy ? (byte)32 : (byte)0);
    }

    internal static RiverConnection LakeOutline(SimulationWorld world, GridPosition tile) => WaterRegionOutline(world, tile, ice: false);
    internal static RiverConnection IceOutline(SimulationWorld world, GridPosition tile) => WaterRegionOutline(world, tile, ice: true);

    private static RiverConnection WaterRegionOutline(SimulationWorld world, GridPosition tile, bool ice)
    {
        bool Inside(GridPosition position) => ice
            ? world.GetTerrain(position) is Terrain.Ice || world.GetSurfaceWater(position) is SurfaceWaterKind.FreshwaterLake &&
                world.GetBiome(position) is Biome.Arctic or Biome.FrozenLake
            : world.GetSurfaceWater(position) is SurfaceWaterKind.FreshwaterLake;
        if (!Inside(tile)) return RiverConnection.None;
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
            if (!world.Contains(neighbor) || !Inside(neighbor))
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
            MapView.Radiation => RadiationColors,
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
        if(view is MapView.Radiation)
        {
            var value=amount*RadiationSystem.Maximum;
            scaled=value<=RadiationSystem.WastelandThreshold?value/RadiationSystem.WastelandThreshold:
                value<=RadiationSystem.BarrenThreshold?1+(value-RadiationSystem.WastelandThreshold)/(RadiationSystem.BarrenThreshold-RadiationSystem.WastelandThreshold):
                2+(value-RadiationSystem.BarrenThreshold)/(RadiationSystem.Maximum-RadiationSystem.BarrenThreshold);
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
