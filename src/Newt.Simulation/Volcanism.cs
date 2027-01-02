namespace Newt.Simulation;

/// <summary>Animated volcanic eruptions, lava cooling, and volcano lifecycles.</summary>
public static class Volcanism
{
    private const int FlowStepIntervalTicks = 5;
    private const int TerrainRefreshIntervalTicks = 10 * SimulationWorld.TicksPerSecond;
    private const int LandLavaLifetimeTicks = 9 * SimulationWorld.TicksPerSecond;
    private const int SubmergedLavaLifetimeTicks = 3 * SimulationWorld.TicksPerSecond;
    internal const int BaseStoneLifetimeTicks = 45 * SimulationWorld.TicksPerSecond;

    // Most new rock belongs on the flanks, rather than repeatedly piling up at the vent.
    private static float VentElevationGain(SimulationWorld world) => 0.003f + world.NextUnitFloat() * 0.007f;
    private static float FlowElevationGain(SimulationWorld world) => 0.024f + world.NextUnitFloat() * 0.07f;

    private static readonly GridPosition[] Directions =
    [
        new(1, 0),
        new(1, 1),
        new(0, 1),
        new(-1, 1),
        new(-1, 0),
        new(-1, -1),
        new(0, -1),
        new(1, -1),
    ];

    /// <summary>Places a temporary stone cover on one tile without changing elevation.</summary>
    public static bool PlaceStone(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        if (!world.Contains(position) || world.IsAtmosphericTile(position) || world.IsOccupied(position) ||
            world.GetTerrain(position) is Terrain.MegaWall)
        {
            return false;
        }

        world.SetSurfaceCover(position, SurfaceCover.Stone, world.Tick + BaseStoneLifetimeTicks);
        return true;
    }

    /// <summary>Places one small lava deposit and raises only the clicked tile.</summary>
    public static bool PlaceLava(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        if (!world.Contains(position) || world.IsAtmosphericTile(position) || world.GetTerrain(position) is Terrain.MegaWall ||
            !DepositLava(world, position, 0.03f))
        {
            return false;
        }

        RebuildAfterDeposits(world);
        return true;
    }

    /// <summary>Damages the struck tile, leaving cooling lava only on dry land without uplifting it.</summary>
    public static bool CreateLightningStrike(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        if (!world.Contains(position) || world.IsAtmosphericTile(position) || world.GetTerrain(position) is Terrain.MegaWall) return false;
        // Both natural and tool strikes melt occupied ground. Remove its
        // occupant immediately, rather than leaving it alive to walk out.
        world.KillSandwormAt(position);
        world.RemoveCritterAt(position);
        if (world.GetTerrain(position) is Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows or Terrain.Ice ||
            world.GetSurfaceWater(position) is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake)
        {
            // Water and ice absorb the heat, but the strike still destroys
            // structures on the tile, including buildings spanning rivers.
            world.RemoveWolfDenAt(position);
            world.RemoveMegaSpiderWebAt(position);
            world.RemoveTeleporterAt(position);
            world.RemoveApeStructureAt(position);
            return true;
        }
        // Lightning melts the existing surface; it deposits no material and
        // performs no elevation, landform, or drainage rebuild.
        world.SetSurfaceCover(position, SurfaceCover.Lava, world.Tick + LandLavaLifetimeTicks);
        return true;
    }

    /// <summary>Melts a progressively larger patch without rebuilding global terrain on every laser pulse.</summary>
    public static int MeltWithLaser(SimulationWorld world, GridPosition center, int power)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(center)) throw new ArgumentOutOfRangeException(nameof(center));
        if (power < 0 || power > 4) throw new ArgumentOutOfRangeException(nameof(power));
        if(world.IsGasGiant)
        {
            var hits=0;
            for(var dy=-power;dy<=power;dy++)for(var dx=-power;dx<=power;dx++)
            {
                if(dx*dx+dy*dy>power*power)continue;
                var tile=world.OffsetTile(center,new(dx,dy));if(!world.Contains(tile))continue;
                if(world.RemoveCritterAt(tile))hits++;world.RemoveTeleporterAt(tile);world.RemoveTerraformBuilding(tile);
            }
            return hits;
        }
        var melted = 0;
        var visited = new HashSet<GridPosition>();
        for (var dy = -power; dy <= power; dy++)
        for (var dx = -power; dx <= power; dx++)
        {
            if (dx * dx + dy * dy > power * power) continue;
            var tile = world.OffsetTile(center, new(dx, dy));
            if (!world.Contains(tile) || world.IsAtmosphericTile(tile) || !visited.Add(tile) || world.GetTerrain(tile) is Terrain.MegaWall) continue;
            world.KillSandwormAt(tile);
            world.RemoveCritterAt(tile);
            // The laser melts existing ground; its lava is a cover, not new rock.
            if (DepositLava(world, tile, -0.006f * (power + 1))) melted++;
        }
        world.VolcanicTerrainRefreshPending |= melted > 0;
        return melted;
    }

    public static bool ClearGeologicalCover(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        if (!world.Contains(position) || world.GetSurfaceCover(position) is SurfaceCover.None)
        {
            return false;
        }

        world.SetSurfaceCover(position, SurfaceCover.None, 0);
        return true;
    }

    public static bool SpawnVolcano(
        SimulationWorld world,
        GridPosition position,
        VolcanoState state = VolcanoState.Active)
    {

        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        if (!world.Contains(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }
        if (world.IsAtmosphericTile(position) || world.GetTerrain(position) is Terrain.MegaWall || world.HasTeleporter(position) ||
            world.IsOccupied(position) ||
            world.Volcanoes.Any(volcano => volcano.Position == position))
        {
            return false;
        }

        var volcano = new VolcanoActivity(
            position,
            state,
            world.NextInt(Directions.Length),
            world.Tick + RandomRange(world, 2, 5) * SimulationWorld.TicksPerSecond,
            world.Tick + RandomRange(world, 40, 71) * SimulationWorld.TicksPerSecond);
        world.Volcanoes.Add(volcano);
        // A vent starts as a lava source; its flows build the surrounding land over time.
        var changed = DepositLava(world, position, VentElevationGain(world));
        if (changed)
        {
            RebuildAfterDeposits(world);
        }
        return true;
    }

    /// <summary>Forces an eruption now; flow lobes continue animating on later ticks.</summary>
    public static bool TriggerEruption(SimulationWorld world, GridPosition position)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(world.IsGasGiant)return false;
        var volcano = world.Volcanoes.FirstOrDefault(candidate => candidate.Position == position);
        if (volcano is null || volcano.State is VolcanoState.Extinct)
        {
            return false;
        }

        var changed = BeginEruption(world, volcano);
        volcano.NextEruptionTick = world.Tick + RandomRange(world, 3, 7) * SimulationWorld.TicksPerSecond;
        if (changed)
        {
            RebuildAfterDeposits(world);
        }
        return true;
    }

    internal static void Advance(SimulationWorld world)
    {
        var terrainChanged = AdvanceVolcanoes(world);
        for (var index = world.VolcanicShots.Count - 1; index >= 0; index--)
        {
            var shot = world.VolcanicShots[index];
            if (world.Tick < shot.LandingTick) continue;
            terrainChanged |= DepositLava(world, shot.Target, shot.ElevationGain);
            world.VolcanicShots.RemoveAt(index);
        }
        terrainChanged |= AdvanceFlows(world);
        AdvanceSurfaceCovers(world);
        world.VolcanicTerrainRefreshPending |= terrainChanged;
        // Individual flows still animate on schedule, but their global terrain
        // refresh is shared by all volcanoes. Hydrology is rebuilt separately and
        // only when a deposit actually touches freshwater.
        if (world.VolcanicTerrainRefreshPending &&
            world.Tick - world.LastVolcanicTerrainRefreshTick >= TerrainRefreshIntervalTicks)
        {
            RebuildAfterDeposits(world);
        }
    }

    internal static bool StartImpactMelt(
        SimulationWorld world,
        GridPosition origin,
        int flowCount,
        int flowLength)
    {
        if(world.IsAtmosphericTile(origin))return false;
        var changed = DepositLava(world, origin, 0.008f);
        for (var index = 0; index < flowCount; index++)
        {
            world.LavaFlows.Add(new LavaFlowActivity(
                origin,
                world.NextInt(Directions.Length),
                Math.Max(2, flowLength + world.NextInt(5) - 2),
                world.Tick + FlowStepIntervalTicks));
        }
        return changed;
    }

    internal static void RemoveVolcanoAt(SimulationWorld world, GridPosition position) =>
        world.Volcanoes.RemoveAll(volcano => volcano.Position == position);

    private static bool AdvanceVolcanoes(SimulationWorld world)
    {
        var changed = false;
        var initialCount = world.Volcanoes.Count;
        for (var index = initialCount - 1; index >= 0; index--)
        {
            var volcano = world.Volcanoes[index];
            if(world.IsAtmosphericTile(volcano.Position))
            {world.Volcanoes.RemoveAt(index);continue;}
            if (volcano.State is VolcanoState.Active)
            {
                if (world.Tick >= volcano.NextEruptionTick)
                {
                    changed |= BeginEruption(world, volcano);
                    volcano.NextEruptionTick = world.Tick +
                        RandomRange(world, 3, 7) * SimulationWorld.TicksPerSecond;
                }

                if (world.Tick >= volcano.NextStateTick)
                {
                    volcano.State = VolcanoState.Dormant;
                    volcano.NextStateTick = world.Tick +
                        RandomRange(world, 12, 31) * SimulationWorld.TicksPerSecond;
                }
            }
            else if (volcano.State is VolcanoState.Dormant && world.Tick >= volcano.NextStateTick)
            {
                if (world.NextInt(100) < 58)
                {
                    volcano.State = VolcanoState.Active;
                    volcano.NextEruptionTick = world.Tick + RandomRange(world, 1, 4) * SimulationWorld.TicksPerSecond;
                    volcano.NextStateTick = world.Tick + RandomRange(world, 35, 61) * SimulationWorld.TicksPerSecond;
                }
                else
                {
                    MakeExtinct(world, volcano, spawnSuccessor: world.NextInt(100) < 72);
                }
            }
        }

        return changed;
    }

    internal static void MakeExtinct(
        SimulationWorld world,
        VolcanoActivity volcano,
        bool spawnSuccessor)
    {
        volcano.State = VolcanoState.Extinct;
        if (spawnSuccessor)
        {
            SpawnChainVolcano(world, volcano);
        }
        world.Volcanoes.Remove(volcano);
        RebuildAfterDeposits(world);
    }

    private static bool BeginEruption(SimulationWorld world, VolcanoActivity volcano)
    {
        var changed = DepositLava(world, volcano.Position, VentElevationGain(world));
        var flowCount = RandomRange(world, 1, 4);
        for (var flow = 0; flow < flowCount; flow++)
        {
            var direction = Mod(volcano.PreferredDirection + RandomRange(world, -2, 3), Directions.Length);
            world.LavaFlows.Add(new LavaFlowActivity(
                volcano.Position,
                direction,
                RandomRange(world, 10, 24),
                world.Tick + FlowStepIntervalTicks) { Vent = volcano.Position });
        }

        var chunks = RandomRange(world, 1, 4);
        for (var chunk = 0; chunk < chunks; chunk++)
        {
            var direction = Directions[world.NextInt(Directions.Length)];
            var distance = RandomRange(world, 3, 9);
            var scatter = Directions[world.NextInt(Directions.Length)];
            var target = GetPosition(
                world,
                volcano.Position, direction.X * distance + scatter.X * world.NextInt(2),
                direction.Y * distance + scatter.Y * world.NextInt(2));
            if (target is not null)
            {
                var flightTicks = SimulationWorld.TicksPerSecond + distance * 2;
                world.VolcanicShots.Add(new(target.Value, world.Tick + flightTicks, FlowElevationGain(world)));
                world.VolcanicShotLauncher?.Invoke(volcano.Position, target.Value, flightTicks);
            }
        }

        if (world.NextInt(100) < 30)
        {
            volcano.PreferredDirection = Mod(
                volcano.PreferredDirection + (world.NextInt(2) == 0 ? -1 : 1),
                Directions.Length);
        }
        return changed;
    }

    private static bool AdvanceFlows(SimulationWorld world)
    {
        var changed = false;
        for (var index = world.LavaFlows.Count - 1; index >= 0; index--)
        {
            var flow = world.LavaFlows[index];
            if (world.Tick < flow.NextStepTick)
            {
                continue;
            }

            var next = ChooseFlowStep(world, flow);
            if (next is null)
            {
                world.LavaFlows.RemoveAt(index);
                continue;
            }

            flow.Position = next.Value.Position;
            flow.Direction = next.Value.Direction;
            flow.RemainingSteps--;
            flow.NextStepTick = world.Tick + FlowStepIntervalTicks;
            changed |= DepositLava(world, flow.Position, flow.Vent is null
                ? 0.012f + world.NextUnitFloat() * 0.035f
                : flow.Vent == flow.Position ? VentElevationGain(world) : FlowElevationGain(world));
            if (flow.RemainingSteps <= 0)
            {
                world.LavaFlows.RemoveAt(index);
            }
        }

        return changed;
    }

    private static (GridPosition Position, int Direction)? ChooseFlowStep(
        SimulationWorld world,
        LavaFlowActivity flow)
    {
        (GridPosition Position, int Direction)? best = null;
        var bestScore = float.MaxValue;
        var currentElevation = world.GetElevation(flow.Position);
        for (var offset = -2; offset <= 2; offset++)
        {
            var directionIndex = Mod(flow.Direction + offset, Directions.Length);
            var direction = Directions[directionIndex];
            var candidate = GetPosition(world, flow.Position, direction.X, direction.Y);
            if (candidate is null)
            {
                continue;
            }

            var turnPenalty = Math.Abs(offset) * 0.035f;
            var randomJitter = world.NextUnitFloat() * 0.08f;
            var score = world.GetElevation(candidate.Value) + turnPenalty + randomJitter;
            if (score < bestScore)
            {
                best = (candidate.Value, FlowDirectionAfterStep(world, flow.Position, candidate.Value, directionIndex));
                bestScore = score;
            }
        }

        if (best is not null && world.GetElevation(best.Value.Position) > currentElevation + 0.18f)
        {
            return null;
        }
        return best;
    }

    internal static bool DepositLava(SimulationWorld world, GridPosition position, float elevationGain, bool allowOccupied = false)
    {
        if(world.IsAtmosphericTile(position) || world.GetTerrain(position) is Terrain.MegaWall)return false;
        if (!allowOccupied && world.IsOccupied(position) && !world.TryGetSandwormSegment(position, out _))
        {
            return false;
        }

        var submerged = IsOcean(world.GetTerrain(position));
        world.VolcanicFreshwaterRefreshPending |=
            world.GetSurfaceWater(position) is not SurfaceWaterKind.None;
        world.VolcanicChangedTiles.Add(position);
        world.SetElevation(position, world.GetElevation(position) + elevationGain);
        world.SetSurfaceCover(
            position,
            SurfaceCover.Lava,
            world.Tick + (submerged ? SubmergedLavaLifetimeTicks : LandLavaLifetimeTicks));
        return true;
    }

    private static void AdvanceSurfaceCovers(SimulationWorld world)
    {
        foreach (var position in world.ActiveSurfaceCovers.ToArray())
        {
            var cover = world.GetSurfaceCover(position);
            var untilTick = world.GetSurfaceCoverUntilTick(position);
            if (cover is SurfaceCover.Stone && HasRiverAtOrBeside(world, position))
            {
                untilTick -= 3;
                world.SetSurfaceCover(position, cover, untilTick);
            }

            if (world.Tick < untilTick)
            {
                continue;
            }

            if (cover is SurfaceCover.Lava)
            {
                var climateFactor = Math.Clamp(
                    1.4f - world.GetMoisture(position) * 0.45f - world.GetTemperature(position) * 0.20f,
                    0.65f,
                    1.4f);
                var stoneLifetime = (int)MathF.Round(BaseStoneLifetimeTicks * climateFactor);
                if (HasRiverAtOrBeside(world, position))
                {
                    stoneLifetime /= 4;
                }
                world.SetSurfaceCover(position, SurfaceCover.Stone, world.Tick + Math.Max(1, stoneLifetime));
            }
            else
            {
                world.SetSurfaceCover(position, SurfaceCover.None, 0);
            }
        }
    }

    private static void SpawnChainVolcano(SimulationWorld world, VolcanoActivity parent)
    {
        for (var attempt = 0; attempt < Directions.Length; attempt++)
        {
            var directionIndex = Mod(parent.PreferredDirection + attempt, Directions.Length);
            var direction = Directions[directionIndex];
            var candidate = GetPosition(
                world,
                parent.Position, direction.X,
                direction.Y);
            if (candidate is null || world.Volcanoes.Any(volcano => volcano.Position == candidate.Value))
            {
                continue;
            }

            SpawnVolcano(world, candidate.Value);
            return;
        }
    }

    private static bool HasRiverAtOrBeside(SimulationWorld world, GridPosition position)
    {
        if (world.GetSurfaceWater(position) is SurfaceWaterKind.River)
        {
            return true;
        }

        foreach (var direction in Directions)
        {
            var neighbor = GetPosition(world, position, direction.X, direction.Y);
            if (neighbor is not null && world.GetSurfaceWater(neighbor.Value) is SurfaceWaterKind.River)
            {
                return true;
            }
        }
        return false;
    }

    private static void RebuildAfterDeposits(SimulationWorld world)
    {
        // Coastal changes can alter ocean connectivity; freshwater needs rerouting.
        // Inland deposits only change their own temperature, landform and biome.
        var global = world.VolcanicFreshwaterRefreshPending ||
            world.VolcanicChangedTiles.Any(tile => !TerrainClassifier.CanRefreshVolcanicTileLocally(world, tile));
        if (global)
        {
            TerrainClassifier.RebuildLandforms(world);
            if (world.VolcanicFreshwaterRefreshPending) Hydrology.RebuildFreshwater(world);
            else ClimateSystem.RebuildBiomesFromCurrentMoisture(world);
        }
        else
        {
            foreach (var tile in world.VolcanicChangedTiles)
            {
                ClimateSystem.RebuildTemperatureAt(world, tile);
                TerrainClassifier.RefreshVolcanicTile(world, tile);
                world.SetClimateBiome(tile, ClimateSystem.GetClimateBiome(world, tile));
            }
            world.RevalidateApeStructures();
        }
        world.VolcanicChangedTiles.Clear();
        world.VolcanicTerrainRefreshPending = false;
        world.VolcanicFreshwaterRefreshPending = false;
        world.LastVolcanicTerrainRefreshTick = world.Tick;
    }

    private static GridPosition? GetPosition(SimulationWorld world, GridPosition origin, int dx, int dy)
    {
        var position = world.OffsetTile(origin, new(dx, dy));
        return world.Contains(position) && !world.IsAtmosphericTile(position) ? position : null;
    }

    private static int FlowDirectionAfterStep(SimulationWorld world, GridPosition from,
        GridPosition to, int direction)
    {
        if (world.Body is not WorldBody.Planetoid) return direction;
        var size = PlanetoidLayout.FaceSize(world.Width);
        if (PlanetoidLayout.FaceAt(from.X, from.Y, size) == PlanetoidLayout.FaceAt(to.X, to.Y, size))
            return direction;
        // The destination face can have a rotated coordinate frame. Continue away
        // from the incoming edge instead of reusing the source face's direction.
        for (var back = 0; back < Directions.Length; back++)
            if (world.OffsetTile(to, Directions[back]) == from)
                return Mod(back + Directions.Length / 2, Directions.Length);
        return direction;
    }
    private static int RandomRange(SimulationWorld world, int minimum, int exclusiveMaximum) =>
        minimum + world.NextInt(exclusiveMaximum - minimum);

    private static bool IsOcean(Terrain terrain) => terrain is
        Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice;

    private static int Mod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}
