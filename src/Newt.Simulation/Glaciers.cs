namespace Newt.Simulation;

/// <summary>Seeds permanent ground ice once, separately from seasonal water ice.</summary>
internal static class Glaciers
{
    internal static bool CanPersist(SimulationWorld world,GridPosition tile)
    {
        if(world.GetTemperature(tile)>=ClimateSystem.FreezingThreshold)return false;
        if(world.MoistureLevel is WorldMoisture.None)return false;
        if(world.GetSurfaceCover(tile) is not SurfaceCover.None)return false;
        if(!AtmosphereSettings.HasLiquidWater(world.Atmosphere))
            return world.GetElevation(tile)<world.SeaLevel &&
                EstimatedSummerTemperature(world,tile)<ClimateSystem.FreezingThreshold;
        return !(world.HasOceans && world.GetElevation(tile)<world.SeaLevel) &&
            world.GetSurfaceWater(tile) is SurfaceWaterKind.None &&
            world.GetMoisture(tile)>=ClimateSystem.DryThreshold && EstimatedSummerTemperature(world,tile)<ClimateSystem.FreezingThreshold;
    }
    internal static float EstimatedSummerTemperature(SimulationWorld world, GridPosition tile)
    {
        var latitude = SeasonSystem.GetSignedLatitude(world,tile);
        return world.GetTemperature(tile) - SeasonSystem.GetTemperatureOffset(world,latitude) +
            SeasonSystem.GetSummerTemperatureOffset(world,latitude);
    }

    internal static void Seed(SimulationWorld world)
    {
        for (var y=0; y<world.Height; y++)
        for (var x=0; x<world.Width; x++)
        {
            var tile = new GridPosition(x,y);
            var terrain = world.GetTerrain(tile);
            if (!world.Contains(tile) || terrain is Terrain.MegaWall or Terrain.Glacier ||
                world.GetSurfaceCover(tile) is not SurfaceCover.None) continue;
            if(AtmosphereSettings.HasLiquidWater(world.Atmosphere) && terrain is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice)continue;
            if(!CanPersist(world,tile))continue;
            world.SetClimateTerrain(tile,Terrain.Glacier);
            world.SetBiome(tile,Biome.Arctic);
        }
    }
}

