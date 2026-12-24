namespace Newt.Simulation;

/// <summary>Controls whether a world supports critters and living biomes.</summary>
public static class LifeSystem
{
    private const int MinimumRecoverySeconds = 18;
    private const int RecoveryWindowSeconds = 28;

    public static void SetEnabled(SimulationWorld world,bool enabled)=>
        SetLevel(world,enabled?LifeLevel.Complex:LifeLevel.Sterile);

    public static void SetLevel(SimulationWorld world,LifeLevel level,bool seedPlankton=true)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(!Enum.IsDefined(level))throw new ArgumentOutOfRangeException(nameof(level));
        level=AtmosphereSettings.AllowedLife(world.Atmosphere,level,world.MoistureLevel);
        if(world.IsGasGiant){world.LifeLevel=LifeLevel.Sterile;return;}
        var previous=world.LifeLevel;
        world.ResetBiomeTerraforming();
        world.ClearClimateBiomeChanges();
        if(level is LifeLevel.Complex && previous is not LifeLevel.Complex)ScheduleBarrenTerrainRecovery(world);
        else if(level is not LifeLevel.Complex)world.ClearLifeRecovery();
        world.LifeLevel=level;
        if(level is LifeLevel.Sterile)
        {
            world.DisablePlanktonRecovery();world.ClearHeldCrittersForLifeShutdown();
            while(world.CritterCount>0)world.RemoveCritterAt(world.GetCritter(world.CritterCount-1).Position);
        }
        // Suppression is immediate; restoring complex biomes uses stone recovery.
        ClimateSystem.RebuildMoistureAndBiomes(world);
        if(level is not LifeLevel.Complex)
            for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
            {
                var tile = new GridPosition(x,y);
                world.SetBiome(tile,ClimateSystem.GetClimateBiome(world,tile));
            }
        if(level is not LifeLevel.Sterile && seedPlankton)world.EnablePlanktonRecovery();
    }

    public static bool IsBarrenStoneTerrain(Terrain terrain) => terrain is
        Terrain.Plains or Terrain.Hills or Terrain.Highlands or Terrain.Lowlands or
        Terrain.Canyon or Terrain.Trench;

    internal static bool SupportsNonlivingBiome(SimulationWorld world, Biome biome) =>
        world.Atmosphere is not AtmosphereKind.None && !world.HasMoltenSurface && !world.IsGasGiant &&
        (biome is Biome.Desert || biome is Biome.Arctic && world.MoistureLevel is not WorldMoisture.None);

    /// <summary>
    /// A biome-less ordinary land tile is stone. Biome.None retains its literal
    /// meaning on water, uncovered beaches, mountains, ice sheets, and artificial
    /// walls. A beach with an explicit stone cover also displays as stone.
    /// </summary>
    public static bool IsStoneBiome(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (world.GetTerrain(position) is Terrain.Beach &&
            world.GetSurfaceCover(position) is SurfaceCover.Stone) return true;
        return world.GetBiome(position) is Biome.None &&
            IsBarrenStoneTerrain(world.GetTerrain(position));
    }

    internal static void Advance(SimulationWorld world)
    {
        var recovery = world.LifeRecoveryTiles;
        while (world.LifeRecoveryIndex < recovery.Count &&
            recovery[world.LifeRecoveryIndex].UntilTick <= world.Tick)
        {
            var tile = recovery[world.LifeRecoveryIndex++];
            if (!world.IsLifeRecoveryPending(tile.Position))
            {
                continue;
            }

            world.ClearLifeRecoveryAt(tile.Position);
            ClimateSystem.RebuildBiomeAt(world, tile.Position);
        }

        if (world.LifeRecoveryIndex >= recovery.Count && recovery.Count > 0)
        {
            recovery.Clear();
            world.LifeRecoveryIndex = 0;
        }
    }

    private static void ScheduleBarrenTerrainRecovery(SimulationWorld world)
    {
        world.ClearLifeRecovery();
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                if (world.GetBiome(position) is not Biome.None ||
                    !IsBarrenStoneTerrain(world.GetTerrain(position)))
                {
                    continue;
                }

                var seconds = RecoveryDelaySeconds(world.Seed, position);
                var untilTick = world.Tick + seconds * SimulationWorld.TicksPerSecond;
                world.SetLifeRecovery(position, untilTick);
                world.LifeRecoveryTiles.Add(new LifeRecoveryTile(position, untilTick));
            }
        }

        world.LifeRecoveryTiles.Sort(static (left, right) =>
            left.UntilTick.CompareTo(right.UntilTick));
    }

    internal static int RecoveryDelaySeconds(ulong seed,GridPosition position)=>MinimumRecoverySeconds+GetRecoveryOffset(seed,position);

    private static int GetRecoveryOffset(ulong seed, GridPosition position)
    {
        var value = seed;
        value ^= (ulong)(uint)position.X * 0x9E3779B185EBCA87UL;
        value ^= (ulong)(uint)position.Y * 0xC2B2AE3D27D4EB4FUL;
        value ^= value >> 30;
        value *= 0xBF58476D1CE4E5B9UL;
        value ^= value >> 27;
        value *= 0x94D049BB133111EBUL;
        value ^= value >> 31;
        return (int)(value % RecoveryWindowSeconds);
    }
}
