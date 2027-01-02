namespace Newt.Simulation;

/// <summary>Meteor crater excavation, ejecta, fragmentation, melt, and shockwaves.</summary>
public static class Impacts
{
    /// <summary>High-speed player landings retain their small crater and also displace open water.</summary>
    public static void CreatePlayerImpact(SimulationWorld world, GridPosition center, float speed, bool waterContact)
    {
        if(speed<12 || world.IsAtmosphericTile(center))return;
        var brokenIce=world.BreakPlayerImpactIce(center,speed>=120?2:1);
        if(speed<120)return;
        // Capture the water wave before crater excavation can change the contact terrain.
        if(waterContact || brokenIce>0)Tsunamis.Create(world,center,.1f);
        CreateToolMeteorImpact(world,center,.1f);
    }

    /// <summary>The ground footprint already reached by a shockwave, irrespective of cloud altitude.</summary>
    public static bool HasShockwaveReachedTile(SimulationWorld world, GridPosition tile, ImpactWaveSnapshot wave) =>
        world.Contains(tile) && DistortedDistance(world, wave.Center, tile) <= wave.CurrentRadius + ShockFrontThickness;

    internal const float ShockFrontThickness = 0.85f;
    private const float MinimumMagnitude = 0f;
    private const float MaximumMagnitude = 1f;

    // Combat is still using critter indices here, so depress terrain without removing entities.
    internal static void CreateBomberImpact(SimulationWorld world, GridPosition center)
    {
        world.SetElevation(center, world.GetElevation(center) - 0.04f);
        world.SetSurfaceCover(center, SurfaceCover.Stone, world.Tick + 18 * SimulationWorld.TicksPerSecond);
        TerrainClassifier.RebuildLandforms(world);
        Hydrology.RebuildFreshwater(world);
    }

    /// <summary>A single-tile rifle strike without fragments, lava, or a shockwave.</summary>
    public static MeteorImpactResult CreateRifleImpact(SimulationWorld world, GridPosition center)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(center)) throw new ArgumentOutOfRangeException(nameof(center));
        if(world.IsAtmosphericTile(center)){world.RemoveCritterAt(center);world.RemoveTeleporterAt(center);world.RemoveTerraformBuilding(center);return new(center,0,0,0,0);}
        world.SetElevation(center, world.GetElevation(center) - 0.04f);
        ClearImpactEntities(world, center);
        world.SetSurfaceCover(center, SurfaceCover.Stone, world.Tick + 18 * SimulationWorld.TicksPerSecond);
        TerrainClassifier.RebuildLandforms(world);
        Hydrology.RebuildFreshwater(world);
        return new MeteorImpactResult(center, 0, 0, 0, 0);
    }

    /// <summary>A missile blast confined to the target's immediate surface neighborhood.</summary>
    public static MeteorImpactResult CreateMissileImpact(SimulationWorld world, GridPosition center) =>
        CreateMeteorImpact(world, center, 0, 2f, rifleSized: true);

    public static MeteorImpactResult CreateNuclearImpact(SimulationWorld world,GridPosition center,int megatons)
    {
        ArgumentNullException.ThrowIfNull(world);
        if(!world.Contains(center))throw new ArgumentOutOfRangeException(nameof(center));
        if(megatons is <1 or >10)throw new ArgumentOutOfRangeException(nameof(megatons));
        var radius=8*MathF.Cbrt(megatons);
        if(world.IsAtmosphericTile(center)){world.ImpactWaves.Add(new ImpactWaveActivity(center,radius,0.65f,1,WaveKind.Nuke));return new(center,megatons,0,(int)MathF.Ceiling(radius),0);}
        var wave=new ImpactWaveActivity(center,radius,0.65f,1,WaveKind.Nuke);
        // Spherical shock fronts omit their center; nuclear fallout and crater
        // clearing must include it exactly once on every world shape.
        var tiles=WaveAnnulus(world,wave,-1,radius)
            .Append((Position:center,Distance:0f)).DistinctBy(entry=>entry.Position).ToArray();
        // Rewind the cached spherical front for the expanding blast.
        wave.NextPlanetoidTile=0;
        foreach(var (tile,distance) in tiles)
        {
            var normalized=distance/radius;
            if(normalized<0.6f)
                wave.TerrainChanges.Add(new(distance,tile,-0.08f*(1-normalized/0.6f),true,30));
            var falloutRadius=radius*0.8f;
            if(distance<falloutRadius)
            {
                var radiation=(int)MathF.Round(28*MathF.Pow(1-distance/falloutRadius,3));
                if(radiation>0)world.AddNuclearContamination(tile,radiation);
            }
        }
        wave.TerrainChanges.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        ApplyTerrainChanges(world,wave,0);
        world.ImpactWaves.Add(wave);
        return new(center,megatons,(int)MathF.Ceiling(radius*0.6f),(int)MathF.Ceiling(radius),0);
    }

    public static MeteorImpactResult CreateMeteorImpact(
        SimulationWorld world,
        GridPosition center,
        float magnitude) => CreateMeteorImpact(world, center, magnitude, MaximumMagnitude);

    /// <summary>Player tool impacts can reach twice the normal maximum crater radius.</summary>
    public static MeteorImpactResult CreateToolMeteorImpact(
        SimulationWorld world,
        GridPosition center,
        float magnitude) => CreateMeteorImpact(world, center, magnitude, 2f);

    public static MeteorImpactResult CreateCometImpact(SimulationWorld world, GridPosition center, float magnitude) =>
        CreateMeteorImpact(world, center, magnitude, 1f, comet: true);

    public static MeteorImpactResult CreateFragmentImpact(SimulationWorld world, GridPosition center,
        int radius, float magnitude) => CreateMeteorImpact(world, center, magnitude, 1f, fragmentRadius: Math.Max(1, radius));

    private static MeteorImpactResult CreateMeteorImpact(
        SimulationWorld world,
        GridPosition center,
        float magnitude,
        float maximumMagnitude,
        bool rifleSized = false,
        int? fragmentRadius = null,
        bool comet = false)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!world.Contains(center))
        {
            throw new ArgumentOutOfRangeException(nameof(center));
        }
        if (!float.IsFinite(magnitude) || magnitude < MinimumMagnitude || magnitude > maximumMagnitude)
        {
            throw new ArgumentOutOfRangeException(nameof(magnitude));
        }

        if(world.IsAtmosphericTile(center))
        {
            var radius=rifleSized?1:fragmentRadius??(2+6*magnitude);
            world.ImpactWaves.Add(new ImpactWaveActivity(center,radius,0.8f,magnitude) { IsComet = comet });
            return new MeteorImpactResult(center,magnitude,0,(int)radius,0);
        }
        if(comet)world.SetMoistureLevel(WorldMoistureSettings.Step(world.MoistureLevel,1));
        var requestedMagnitude = magnitude;
        var sizeMultiplier = Math.Max(1f, magnitude);
        magnitude = Math.Min(magnitude, MaximumMagnitude);
        var minimumDimension = Math.Min(world.Width, world.Height);
        var craterRadius = 2 + (int)MathF.Round(minimumDimension * 0.18f * MathF.Pow(magnitude, 1.7f));
        craterRadius = (int)MathF.Round(craterRadius * sizeMultiplier);
        if (rifleSized) craterRadius = 1;
        if (fragmentRadius is { } secondaryRadius) craterRadius = secondaryRadius;
        var shockRadius = rifleSized ? 1 : craterRadius * 3;
        var wave = new ImpactWaveActivity(center, shockRadius,
            (0.65f + magnitude * 1.35f) * (rifleSized ? 0.16f : 1), magnitude);
        wave.IsComet = comet;
        ApplyCrater(world, center, craterRadius, magnitude, rifleSized, rifleSized ? null : wave);
        wave.TerrainChanges.Sort((first, second) => first.Distance.CompareTo(second.Distance));
        ApplyTerrainChanges(world, wave, 0);

        var fragmentCount = !comet && fragmentRadius is null ? (int)MathF.Round(magnitude * 10f) : 0;
        if (!comet && fragmentRadius is null && magnitude >= 0.2f)
        {
            fragmentCount += world.NextInt(3);
        }
        AddFragments(world, center, craterRadius, shockRadius, magnitude, fragmentCount);

        if (!comet && fragmentRadius is null && magnitude >= 0.12f)
        {
            var meltFlows = Math.Clamp(1 + (int)MathF.Floor(magnitude * 4), 1, 5);
            // Extended tool impacts spread melt across a larger basin as well as farther outward.
            meltFlows = (int)MathF.Round(meltFlows * sizeMultiplier);
            Volcanism.StartImpactMelt(
                world,
                center,
                meltFlows,
                Math.Max(3, (int)MathF.Round(craterRadius * (0.45f + magnitude * 0.35f))));
        }

        if (rifleSized)
        {
            TerrainClassifier.RebuildLandforms(world);
            Hydrology.RebuildFreshwater(world);
        }
        if (rifleSized)
        {
            wave.LimitedTiles = [];
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var tile = world.OffsetTile(center, new(dx, dy));
                if (world.Contains(tile)) wave.LimitedTiles.Add(tile);
            }
        }
        world.ImpactWaves.Add(wave);
        return new MeteorImpactResult(center, requestedMagnitude, craterRadius, shockRadius, fragmentCount);
    }

    internal static void Advance(SimulationWorld world)
    {
        if(world.IsGasGiant)
        {
            for(var index=world.ImpactWaves.Count-1;index>=0;index--)
            {
                var wave=world.ImpactWaves[index];wave.CurrentRadius=Math.Min(wave.MaximumRadius,wave.CurrentRadius+wave.Speed);
                if(SimulationWorld.IsMagicWave(wave.Kind))world.AdvanceMagicWave(wave);
                else if(wave.Kind is WaveKind.MassTeleport)world.AdvanceMassTeleportWave(wave);
                else world.ApplyAtmosphericBlast(wave);
                if(wave.CurrentRadius>=wave.MaximumRadius)world.ImpactWaves.RemoveAt(index);
            }
            return;
        }
        for (var index = world.ImpactFragments.Count - 1; index >= 0; index--)
        {
            var fragment = world.ImpactFragments[index];
            if (--fragment.RemainingTicks > 0) continue;
            world.ImpactFragments.RemoveAt(index);
            CreateFragmentImpact(world, fragment.Target, fragment.Radius, fragment.Magnitude);
        }
        var terrainFinished = false;
        var cometFinished = false;
        for (var index = world.ImpactWaves.Count - 1; index >= 0; index--)
        {
            var wave = world.ImpactWaves[index];
            var previousRadius = wave.CurrentRadius;
            wave.CurrentRadius = Math.Min(wave.MaximumRadius, wave.CurrentRadius + wave.Speed);
            if (SimulationWorld.IsMagicWave(wave.Kind))
            {
                world.AdvanceMagicWave(wave);
            }
            else if (wave.Kind is WaveKind.MassTeleport)
            {
                world.AdvanceMassTeleportWave(wave);
            }
            else if(world.IsAtmosphericTile(wave.Center))world.ApplyAtmosphericBlast(wave);
            else if (wave.Kind is WaveKind.Tsunami)
            {
                ApplyTsunamiAnnulus(world, wave, previousRadius, wave.CurrentRadius);
            }
            else
            {
                ApplyTerrainChanges(world, wave, wave.CurrentRadius);
                ApplyShockAnnulus(world, wave, previousRadius, wave.CurrentRadius);
            }
            if (wave.CurrentRadius >= wave.MaximumRadius)
            {
                terrainFinished |= wave.TerrainChanges.Count > 0;
                cometFinished |= wave.IsComet;
                world.ImpactWaves.RemoveAt(index);
            }
        }
        if (terrainFinished)
        {
            // Reconcile global drainage/coast connectivity once a wave finishes,
            // rather than rebuilding the entire world for every advancing ring.
            TerrainClassifier.RebuildLandforms(world);
            Hydrology.RebuildFreshwater(world);
            if(cometFinished)world.RecalculateClimateGlaciers();
        }
    }

    private static void ApplyTerrainChanges(SimulationWorld world, ImpactWaveActivity wave, float radius)
    {
        while (wave.NextTerrainChange < wave.TerrainChanges.Count &&
            wave.TerrainChanges[wave.NextTerrainChange].Distance <= radius)
        {
            var change = wave.TerrainChanges[wave.NextTerrainChange++];
            world.SetElevation(change.Position, world.GetElevation(change.Position) + change.ElevationChange);
            if (change.ClearEntities) ClearImpactEntities(world, change.Position);
            if (change.StoneSeconds > 0) world.SetSurfaceCover(change.Position, SurfaceCover.Stone,
                world.Tick + change.StoneSeconds * SimulationWorld.TicksPerSecond);
            TerrainClassifier.RefreshImpactLandform(world, change.Position);
            if(wave.IsComet && world.GetTerrain(change.Position) is not Terrain.MegaWall)
            {
                world.SetSurfaceCover(change.Position, SurfaceCover.None, 0);
                world.SetClimateTerrain(change.Position, Terrain.Glacier);
                world.SetBiome(change.Position, Biome.Arctic);
            }
        }
    }

    public static bool IsOnShockFront(
        SimulationWorld world,
        GridPosition position,
        ImpactWaveSnapshot wave,
        float thickness = ShockFrontThickness)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (wave.Kind is WaveKind.TeleportArrival or WaveKind.NecromancyArrival or WaveKind.BanishArrival) return position == wave.Center;
        if (wave.Kind is WaveKind.Impact && wave.MaximumRadius <= 1)
        {
            var nearby = false;
            for (var dy = -1; dy <= 1 && !nearby; dy++)
            for (var dx = -1; dx <= 1; dx++)
                if (world.OffsetTile(wave.Center, new(dx, dy)) == position) { nearby = true; break; }
            if (!nearby) return false;
        }
        var distance = DistortedDistance(world, wave.Center, position);
        return Math.Abs(distance - wave.CurrentRadius) <= thickness;
    }

    private static void ApplyCrater(
        SimulationWorld world,
        GridPosition center,
        int radius,
        float magnitude,
        bool rifleSized = false,
        ImpactWaveActivity? wave = null)
    {
        var reach = rifleSized ? 1 : Math.Max(radius + 1, (int)MathF.Ceiling(radius * 2.3f));
        var depth = 0.10f + magnitude * 0.55f;
        var rimHeight = 0.04f + magnitude * 0.20f;
        var complex = magnitude >= 0.5f;
        var planetary = world.Body is WorldBody.Planetoid && !rifleSized;
        var originDirection = planetary ? world.GetPlanetoidTileDirection(center) : default;
        var unitsPerRadian = planetary ? PlanetoidWaveUnitsPerRadian(world) : 0;
        var visited = new HashSet<GridPosition>();
        // Atlas neighbors need not be physical neighbors. Visit each spherical
        // tile once and measure the crater along the surface across face seams.
        for (var offsetY = planetary ? -center.Y : -reach;
            offsetY <= (planetary ? world.Height - 1 - center.Y : reach); offsetY++)
        {
            var y = center.Y + offsetY;
            if (!rifleSized && (y < 0 || y >= world.Height))
            {
                continue;
            }

            for (var offsetX = planetary ? -center.X : -reach;
                offsetX <= (planetary ? world.Width - 1 - center.X : reach); offsetX++)
            {
                var x = Mod(center.X + offsetX, world.Width);
                var position = rifleSized ? world.OffsetTile(center, new(offsetX, offsetY)) : new GridPosition(x, y);
                if (!world.Contains(position) || !visited.Add(position)) continue;
                var distance = planetary
                    ? position == center ? 0 : MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(
                        originDirection, world.GetPlanetoidTileDirection(position)), -1f, 1f)) * unitsPerRadian
                    : rifleSized ? MathF.Sqrt(offsetX * offsetX + offsetY * offsetY)
                    : MathF.Sqrt(MathF.Pow(Math.Min(Math.Abs(position.X - center.X),
                        world.Width - Math.Abs(position.X - center.X)), 2) + MathF.Pow(position.Y - center.Y, 2));
                var irregularity = 0.92f + HashUnit(world.Seed ^ 0xD6E8FEB86659FD93UL, position.X, position.Y) * 0.16f;
                var normalized = distance / (radius * irregularity);
                if (normalized > 2.3f)
                {
                    continue;
                }

                var elevationChange = 0f;
                if (normalized <= 0.90f)
                {
                    var bowl = complex
                        ? 1f - SmoothStep(0.28f, 0.92f, normalized)
                        : 1f - normalized * normalized;
                    elevationChange -= depth * Math.Max(0, bowl);
                    if (complex)
                    {
                        elevationChange += MathF.Sin(normalized * MathF.PI * 10f) * 0.012f * magnitude;
                    }

                    if (magnitude >= 0.5f)
                    {
                        var peakRadius = 0.13f + magnitude * 0.11f;
                        if (normalized < peakRadius)
                        {
                            elevationChange += depth * 0.82f * (1 - normalized / peakRadius);
                        }
                    }

                    if (magnitude >= 0.85f)
                    {
                        var ring = 1 - Math.Abs(normalized - 0.48f) / 0.10f;
                        elevationChange += Math.Max(0, ring) * rimHeight * 0.55f;
                    }
                }
                else if (normalized <= 1.22f)
                {
                    var rim = 1 - Math.Abs(normalized - 1.05f) / 0.17f;
                    elevationChange += Math.Max(0, rim) * rimHeight;
                }
                else
                {
                    var ejectaVariation = 0.7f + HashUnit(world.Seed ^ 0xA0761D6478BD642FUL, x, y) * 0.6f;
                    elevationChange += rimHeight * 0.24f * ejectaVariation /
                        MathF.Pow(Math.Max(1, normalized), 3);
                }

                var stone = normalized <= 1.50f ||
                    HashUnit(world.Seed ^ 0xE7037ED1A0B428DBUL, x, y) < 0.62f / MathF.Max(1, normalized);
                if (wave is not null)
                {
                    wave.TerrainChanges.Add(new(DistortedDistance(world, center, position), position,
                        elevationChange, normalized <= 1.12f,
                        stone ? 18 + (int)MathF.Round(magnitude * 42 + normalized * 5) : 0));
                    continue;
                }
                world.SetElevation(position, world.GetElevation(position) + elevationChange);
                if (normalized <= 1.12f)
                {
                    ClearImpactEntities(world, position);
                }

                var ejectaChance = 0.62f / MathF.Max(1, normalized);
                if (normalized <= 1.50f ||
                    HashUnit(world.Seed ^ 0xE7037ED1A0B428DBUL, x, y) < ejectaChance)
                {
                    var recoverySeconds = 18 + (int)MathF.Round(magnitude * 42 + normalized * 5);
                    world.SetSurfaceCover(
                        position,
                        SurfaceCover.Stone,
                        world.Tick + recoverySeconds * SimulationWorld.TicksPerSecond);
                }
            }
        }
    }

    private static void AddFragments(
        SimulationWorld world,
        GridPosition center,
        int craterRadius,
        int shockRadius,
        float magnitude,
        int fragmentCount)
    {
        if (fragmentCount <= 0)
        {
            return;
        }

        var directionIndex = world.NextInt(8);
        ReadOnlySpan<GridPosition> directions =
        [
            new(1, 0), new(1, 1), new(0, 1), new(-1, 1),
            new(-1, 0), new(-1, -1), new(0, -1), new(1, -1),
        ];
        var direction = directions[directionIndex];
        var perpendicular = new GridPosition(-direction.Y, direction.X);
        for (var index = 0; index < fragmentCount; index++)
        {
            var distance = craterRadius * 2 + world.NextInt(Math.Max(1, shockRadius - craterRadius * 2 + 1));
            var lateral = world.NextInt(craterRadius * 2 + 1) - craterRadius;
            var y = center.Y + direction.Y * distance + perpendicular.Y * lateral;
            if (world.Body is not WorldBody.Planetoid && (y < 0 || y >= world.Height))
            {
                continue;
            }

            var x = Mod(center.X + direction.X * distance + perpendicular.X * lateral, world.Width);
            var fragmentCenter = world.Body is WorldBody.Planetoid
                ? OffsetOnPlanetoid(world, center, direction.X * distance + perpendicular.X * lateral,
                    direction.Y * distance + perpendicular.Y * lateral)
                : new GridPosition(x, y);
            var fragmentRadius = Math.Max(1, (int)MathF.Round(
                craterRadius * (0.10f + world.NextUnitFloat() * 0.13f)));
            var fragmentMagnitude = Math.Clamp(
                0.04f + magnitude * (0.08f + world.NextUnitFloat() * 0.12f),
                0.04f,
                0.28f);
            if (world.ImpactFragmentLauncher is { } launch)
                launch(center, fragmentCenter, fragmentRadius, fragmentMagnitude);
            else
                world.ImpactFragments.Add(new(fragmentCenter, fragmentRadius, fragmentMagnitude));
        }
    }

    private static GridPosition OffsetOnPlanetoid(SimulationWorld world, GridPosition center, int dx, int dy)
    {
        var size = PlanetoidLayout.FaceSize(world.Width);
        var origin = world.GetPlanetoidTileDirection(center);
        var faceEast = PlanetoidLayout.East(PlanetoidLayout.FaceAt(center.X, center.Y, size));
        var east = System.Numerics.Vector3.Normalize(faceEast - origin * System.Numerics.Vector3.Dot(faceEast, origin));
        var south = System.Numerics.Vector3.Cross(east, origin);
        var tangent = east * dx + south * dy;
        var length = tangent.Length();
        if (length == 0) return center;
        var angle = length / PlanetoidWaveUnitsPerRadian(world);
        var direction = origin * MathF.Cos(angle) + tangent / length * MathF.Sin(angle);
        var atlas = PlanetoidLayout.AtlasPosition(direction, size);
        return new((int)atlas.X, (int)atlas.Y);
    }

    private static void ApplyShockAnnulus(
        SimulationWorld world,
        ImpactWaveActivity wave,
        float previousRadius,
        float currentRadius)
    {
        foreach (var (position, distance) in WaveAnnulus(world, wave, previousRadius, currentRadius))
        {
            var power = 0.25f + wave.Magnitude * 0.75f;
            var normalized = distance / wave.MaximumRadius;
            var strength = power * Math.Max(0, 1 - normalized * normalized);
            if (strength >= 0.16f)
                RemoveCrittersHitByImpact(world, position);
        }
    }

    private static void ApplyTsunamiAnnulus(
        SimulationWorld world,
        ImpactWaveActivity wave,
        float previousRadius,
        float currentRadius)
    {
        var changed = false;
        foreach (var (position, distance) in WaveAnnulus(world, wave, previousRadius, currentRadius))
        {
            if (world.GetTerrain(position) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice)
                continue;

            var remainingStrength = Math.Max(0, 1 - distance / wave.MaximumRadius);
            var erosion = (0.012f + wave.Magnitude * 0.055f) * remainingStrength;
            if (erosion <= 0)
                continue;

            world.SetElevation(position, world.GetElevation(position) - erosion);
            RemoveCrittersHitByImpact(world, position);
            world.RemoveWolfDenAt(position);
            world.RemoveNecropolisAt(position);
            world.RemoveMegaSpiderWebAt(position);
            world.RemoveTeleporterAt(position);
            changed = true;
        }

        if (changed)
        {
            TerrainClassifier.RebuildLandforms(world);
            Hydrology.RebuildFreshwater(world);
        }
    }

    private static IEnumerable<(GridPosition Position, float Distance)> WaveAnnulus(
        SimulationWorld world, ImpactWaveActivity wave, float previousRadius, float currentRadius)
    {
        if (wave.LimitedTiles is { } tiles)
        {
            foreach (var tile in tiles)
            {
                var distance = DistortedDistance(world, wave.Center, tile);
                if (distance > previousRadius && distance <= currentRadius) yield return (tile, distance);
            }
            yield break;
        }
        if (world.Body is WorldBody.Planetoid)
        {
            var front = wave.PlanetoidFront ??= BuildPlanetoidFront(world, wave);
            while (wave.NextPlanetoidTile < front.Count && front[wave.NextPlanetoidTile].Distance <= currentRadius)
                yield return front[wave.NextPlanetoidTile++];
            yield break;
        }

        var reach = (int)MathF.Ceiling(currentRadius * 1.12f + 1);
        for (var offsetY = -reach; offsetY <= reach; offsetY++)
        {
            var y = wave.Center.Y + offsetY;
            if (y < 0 || y >= world.Height)
            {
                continue;
            }
            for (var offsetX = -reach; offsetX <= reach; offsetX++)
            {
                var position = new GridPosition(Mod(wave.Center.X + offsetX, world.Width), y);
                var distance = DistortedDistance(world, wave.Center, position);
                if (distance > previousRadius && distance <= currentRadius)
                    yield return (position, distance);
            }
        }
    }

    private static List<(GridPosition Position, float Distance)> BuildPlanetoidFront(
        SimulationWorld world, ImpactWaveActivity wave)
    {
        // Prepare the front once, then process only newly reached tiles on each tick.
        var front = new List<(GridPosition Position, float Distance)>();
        var origin = world.GetPlanetoidTileDirection(wave.Center);
        var tileUnitsPerRadian = PlanetoidWaveUnitsPerRadian(world);
        var minimumDot = MathF.Cos(Math.Min(MathF.PI, wave.MaximumRadius / tileUnitsPerRadian));
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var position = new GridPosition(x, y);
            if (position == wave.Center)
                continue;
            var dot = System.Numerics.Vector3.Dot(origin, world.GetPlanetoidTileDirection(position));
            if (dot >= minimumDot)
                front.Add((position, MathF.Acos(Math.Clamp(dot, -1f, 1f)) * tileUnitsPerRadian));
        }
        front.Sort(static (first, second) => first.Distance.CompareTo(second.Distance));
        return front;
    }

    private static void ClearImpactEntities(SimulationWorld world, GridPosition position)
    {
        world.RemoveTerraformBuilding(position);
        RemoveCrittersHitByImpact(world, position);
        world.RemoveWolfDenAt(position);
        world.RemoveNecropolisAt(position);
        world.RemoveMegaSpiderWebAt(position);
        world.RemoveTeleporterAt(position);
        Volcanism.RemoveVolcanoAt(world, position);
    }

    private static void RemoveCrittersHitByImpact(SimulationWorld world, GridPosition position)
    {
        world.KillSandwormAt(position);
        world.RemoveCritterAt(position);
    }

    internal static float DistortedDistance(
        SimulationWorld world,
        GridPosition center,
        GridPosition position)
    {
        if (world.Body is WorldBody.Planetoid)
        {
            if (position == center)
                return 0f;
            var dot = System.Numerics.Vector3.Dot(
                world.GetPlanetoidTileDirection(center), world.GetPlanetoidTileDirection(position));
            return MathF.Acos(Math.Clamp(dot, -1f, 1f)) * PlanetoidWaveUnitsPerRadian(world);
        }

        var deltaX = Math.Abs(position.X - center.X);
        deltaX = Math.Min(deltaX, world.Width - deltaX);
        var deltaY = position.Y - center.Y;
        var distance = MathF.Sqrt(deltaX * deltaX + deltaY * deltaY);
        var distortion = 0.92f + HashUnit(
            world.Seed ^ 0x8EBC6AF09C88C6E3UL,
            position.X - center.X,
            position.Y - center.Y) * 0.16f;
        return distance / distortion;
    }

    private static float PlanetoidWaveUnitsPerRadian(SimulationWorld world) =>
        PlanetoidLayout.FaceSize(world.Width) / (MathF.PI / 2);

    private static float HashUnit(ulong seed, int x, int y)
    {
        var value = seed;
        value ^= (ulong)(uint)x * 0x9E3779B185EBCA87UL;
        value ^= (ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL;
        value ^= value >> 30;
        value *= 0xBF58476D1CE4E5B9UL;
        value ^= value >> 27;
        value *= 0x94D049BB133111EBUL;
        value ^= value >> 31;
        return (value >> 40) * (1f / (1 << 24));
    }

    private static float SmoothStep(float minimum, float maximum, float value)
    {
        var amount = Math.Clamp((value - minimum) / (maximum - minimum), 0, 1);
        return amount * amount * (3 - 2 * amount);
    }

    private static int Mod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}
