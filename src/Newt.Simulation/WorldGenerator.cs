namespace Newt.Simulation;

/// <summary>Creates deterministic, horizontally wrapping terrarium worlds.</summary>
public static partial class WorldGenerator
{
    private const int EarthSourceWidth = 1280;
    private const int EarthSourceHeight = 642;
    private static readonly GridPosition[] ChainDirections =
    [
        new(1, 0), new(1, 1), new(0, 1), new(-1, 1),
        new(-1, 0), new(-1, -1), new(0, -1), new(1, -1),
    ];

    public static SimulationWorld Generate(WorldGenerationOptions options)
        =>Generate(options,null);

    public static SimulationWorld Generate(WorldGenerationOptions options,Action<WorldGenerationProgress>? progress)
    {
        progress?.Invoke(new(0,"Preparing world"));
        if(options.ArtificialStarHeat is <1 or >4)throw new ArgumentOutOfRangeException(nameof(options));
        if (!Enum.IsDefined(options.Shielding) || !Enum.IsDefined(options.ExternalShielding) || options.StellarExposure < 0) throw new ArgumentOutOfRangeException(nameof(options));
        if (!Enum.IsDefined(options.Atmosphere)) throw new ArgumentOutOfRangeException(nameof(options));
        if(!Enum.IsDefined(options.LifeLevel))throw new ArgumentOutOfRangeException(nameof(options));
        var lifeMoisture=options.GasGiantPlatforms && options.PlatformSettings is {Count:>0} platformSettings
            ?platformSettings.Any(choice=>choice.Moisture is not WorldMoisture.None)?WorldMoisture.Normal:WorldMoisture.None:options.Moisture;
        options=options with{LifeLevel=AtmosphereSettings.HasLiquidWater(options.Atmosphere)?AtmosphereSettings.AllowedLife(options.Atmosphere,options.LifeLevel,lifeMoisture):LifeLevel.Sterile};
        if(options.StoneColor is {} stone && !Enum.IsDefined(stone))throw new ArgumentOutOfRangeException(nameof(options));
        if(!Enum.IsDefined(options.Moisture))throw new ArgumentOutOfRangeException(nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegative(options.OrbitalColdLevels);
        if(options.Shape is WorldMapShape.ShellWorld)options=options with{OrbitalColdLevels=0};
        if(!Enum.IsDefined(options.Temperature))throw new ArgumentOutOfRangeException(nameof(options));
        if(options.Shape is WorldMapShape.ShellWorld && IsGiantType(options.MapType))
            throw new ArgumentException("Shell worlds require a solid inner surface.",nameof(options));
        if(IsGiantType(options.MapType))
        {
            progress?.Invoke(new(.03f,"Generating gas giant"));
            var giant=options.GasGiantPlatforms?GenerateGasGiantPlatforms(options,progress):GenerateGasGiant(options);
            progress?.Invoke(new(1,"World generated"));return giant;
        }
        progress?.Invoke(new(.05f,"Generating terrain"));
        var shell=options.Shape is WorldMapShape.ShellWorld;
        var world = GenerateTerrain(shell?options with{Shape=WorldMapShape.Planetoid}:options);
        progress?.Invoke(new(.65f,"Building atmosphere and climate"));
        world.IsShellWorld=shell;
        world.HasArtificialStar=options.ArtificialStar && options.Shape is WorldMapShape.Planetoid or WorldMapShape.Board;
        world.ArtificialStarHeat=options.ArtificialStarHeat;
        if(shell)
        {
            TerrainClassifier.ApplyMegaWalls(world);
            for(var i=world.CritterCount-1;i>=0;i--)
                if(ShellWorldLayout.IsOpening(world,world.GetCritter(i).Position))world.RemoveCritterAt(world.GetCritter(i).Position);
        }
        world.SetAtmosphereColor(options.AtmosphereColor??GasGiantPalette(options.Seed,AtmosphereSettings.WarmedTemperature(options.Temperature,options.Atmosphere,options.OrbitalColdLevels)));
        world.OrbitalColdLevels=options.OrbitalColdLevels;
        world.SetMoistureLevel(SimulationWorld.AllowedMoisture(options.Moisture,AtmosphereSettings.WarmedTemperature(options.Temperature,options.Atmosphere,options.OrbitalColdLevels,world.HasArtificialStar?world.ArtificialStarHeat:0)));
        world.SetMixedStoneSeed(options.MixedStoneSeed??0);
        world.StoneColor=options.StoneColor??StonePalettes.FromSeed(options.Seed);
        if (!AtmosphereSettings.HasLiquidWater(world.Atmosphere))
        {
            world.NaturalSpringsEnabled = false;
            world.ClearFreshwater();
            world.HasOceans = false;
        }
        var seasons = options.SeasonsEnabled && !world.IsRingHabitat && !world.IsShellWorld && world.Body is not WorldBody.Nexus;
        if (options.UniformClimate && (world.IsRingHabitat || world.IsShellWorld || world.Body is WorldBody.Nexus))
            world.UniformClimateTemperature = WorldTemperatureSettings.Uniform(options.Temperature);
        var temperatureOffset = WorldTemperatureSettings.Offset(options.Temperature);
        if (world.UniformClimateTemperature is not null) temperatureOffset = 0;
        if (world.SeasonsEnabled != seasons || temperatureOffset != 0 || world.UniformClimateTemperature is not null || world.Atmosphere is not AtmosphereKind.Normal || world.HasArtificialStar)
        {
            world.SeasonsEnabled = seasons;
            world.GlobalTemperatureOffset = temperatureOffset;
            TerrainClassifier.RebuildAll(world);
        }
        if(world.HasMoltenSurface)ReconcileNaturalSprings(world);
        progress?.Invoke(new(.85f,"Settling ice and ecology"));
        Glaciers.Seed(world);
        if(options.LifeLevel is not LifeLevel.Complex)
        {
            // Naturally generated simple ecosystems begin with plankton alone.
            while(world.CritterCount>0)world.RemoveCritterAt(world.GetCritter(world.CritterCount-1).Position);
            LifeSystem.SetLevel(world,options.LifeLevel);
        }
        world.InitializeFullTileNutrition();
        progress?.Invoke(new(1,"World generated"));
        return world;
    }

    private static SimulationWorld GenerateTerrain(WorldGenerationOptions options)
    {
        if (options.LandFraction is < 0.15 or > 0.75)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "Land fraction must be between 0.15 and 0.75.");
        }
        if (options.Shape == WorldMapShape.Planetoid &&
            (options.Preset.Width % 3 != 0 || options.Preset.Height != PlanetoidLayout.FaceSize(options.Preset.Width) * 2))
            throw new ArgumentException("A planetoid needs six square faces in a three-by-two grid.", nameof(options));
        var isCylinderPreset = options.Preset == WorldPreset.ONeillCylinder ||
            options.Preset == WorldPreset.ONeillCylinderLarge || options.Preset == WorldPreset.ONeillCylinderMega;
        var isCylinder = options.Shape == WorldMapShape.ONeillCylinder || options.Shape is null &&
            (isCylinderPreset || options.MapType is WorldMapType.ONeillCylinder);
        if (options.Shape is null && isCylinder && !isCylinderPreset)
            options = options with { Preset = WorldPreset.ONeillCylinder };

        var isNexus = options.Shape == WorldMapShape.Nexus || options.Shape is null &&
            (options.MapType is WorldMapType.Nexus || options.Preset == WorldPreset.Nexus || options.Preset == WorldPreset.NexusMega);
        if (isNexus && options.Shape is null)
            return GenerateNexus(options);

        if (options.MapType is WorldMapType.Earth ||
            (options.Preset == WorldPreset.Earth && options.MapType is not WorldMapType.DryWorld))
        {
            return GenerateEarth(options);
        }

        if (options.MapType is WorldMapType.Moon or WorldMapType.Mars)
            return GeneratePlanetaryRelief(options);

        if (isNexus && options.MapType is not (WorldMapType.AllOcean or WorldMapType.Marble))
            return GenerateNexus(options);

        var preset = options.Preset;
        var world = new SimulationWorld(preset.Width, preset.Height, Terrain.DeepOcean, options.Seed)
        {
            Atmosphere = options.Atmosphere,
            Shielding = options.Shielding,
            ExternalMagneticShielding = options.ExternalShielding,
            StellarRadiation = options.StellarSpectrum ?? RadiationSpectrum.Solar(options.StellarExposure),
            Body = options.Shape is { } shape ? ShapeBody(shape, WorldBody.Terrarium) :
                isCylinder ? WorldBody.ONeillCylinder :
                options.MapType == WorldMapType.RingWorld || preset == WorldPreset.Ring ||
                    preset == WorldPreset.RingLarge || preset == WorldPreset.RingMega ? WorldBody.RingWorld : WorldBody.Terrarium,
        };
        world.SeasonsEnabled = !world.IsRingHabitat && !isNexus;
        // Generate the ring as a crop of a full-height landscape. Its narrow
        // playable band must not compress continents, ranges, or noise vertically.
        var generationHeight = world.IsRingHabitat ? Math.Max(preset.Height, WorldPreset.Standard.Height) : preset.Height;
        if (options.MapType is WorldMapType.AllOcean or WorldMapType.Marble)
        {
            var marble=options.MapType is WorldMapType.Marble;
            world.NaturalSpringUpliftEnabled=!marble;
            var oceanElevation = world.Body == WorldBody.Planetoid
                ? null : new double[checked(preset.Width * preset.Height)];
            if (oceanElevation is not null)
                AddElevationNoise(oceanElevation, preset.Width, preset.Height, options.Seed, gentle:marble);
            var faceSize = PlanetoidLayout.FaceSize(world.Width);
            var marbleHeights=marble?new double[preset.Width*preset.Height]:null;
            if(marbleHeights is not null)
            {
                for(var my=0;my<preset.Height;my++)for(var mx=0;mx<preset.Width;mx++)
                {
                    var direction=TileDirection(mx,my,faceSize);
                    marbleHeights[my*preset.Width+mx]=oceanElevation is not null?oceanElevation[my*preset.Width+mx]:
                        0.26*GlobeNoise(direction*Math.Max(2f,faceSize/40f),world.Seed)+
                        0.06*GlobeNoise(direction*Math.Max(3f,faceSize/20f),world.Seed^0xC2B2AE3D27D4EB4FUL);
                }
                var minimum=marbleHeights.Min();var range=Math.Max(0.000001,marbleHeights.Max()-minimum);
                for(var i=0;i<marbleHeights.Length;i++)marbleHeights[i]=-0.16+0.32*(marbleHeights[i]-minimum)/range;
            }
            for (var y = 0; y < preset.Height; y++)
            {
                for (var x = 0; x < preset.Width; x++)
                {
                    var position = new GridPosition(x, y);
                    var elevationNoise = oceanElevation is null
                        ? SphericalElevationNoise(TileDirection(x, y, faceSize), faceSize, world.Seed)
                        : oceanElevation[y * preset.Width + x];
                    // Marble has broad shallow basins and low rises around normal sea level.
                    // The legacy ocean layout keeps its fully submerged relief.
                    world.SetElevation(position, (float)Math.Clamp(
                        marble ? marbleHeights![y*preset.Width+x] : elevationNoise - 0.42,
                        marble ? -0.16 : -0.85,
                        marble ? 0.16 : -0.04));
                }
            }

            FinishGeneratedTerrain(world, includeLargeSecondaryBasins: false, seedVolcanoes: false);
            if(marble)StartNaturalSprings(world,world.Seed);
            return world;
        }

        var elevation = world.Body == WorldBody.Planetoid
            ? GeneratePlanetoidElevations(world, options.MapType)
            : GenerateProceduralElevations(preset.Width, generationHeight, options.MapType, options.Seed);

        if (generationHeight != preset.Height)
        {
            var strip = new double[checked(preset.Width * preset.Height)];
            var firstRow = (generationHeight - preset.Height) / 2;
            Array.Copy(elevation, firstRow * preset.Width, strip, 0, strip.Length);
            elevation = strip;
        }

        if (options.MapType is WorldMapType.DryWorld)
        {
            FinishDryWorld(world, elevation);
            return world;
        }

        var threshold = FindLandThreshold(elevation, LandFractionFor(options));
        // Preserve coastlines and land relief, but deepen the submerged basins so
        // roughly three quarters lie beyond the productive continental shelf.
        var depthScale = DeepOceanScale(elevation.Where(value => value < threshold).Select(value => threshold - value));
        for (var y = 0; y < preset.Height; y++)
        {
            for (var x = 0; x < preset.Width; x++)
            {
                var position = new GridPosition(x, y);
                var height = elevation[y * preset.Width + x] - threshold;
                if (height < 0) height *= depthScale;
                world.SetElevation(position, (float)height);
            }
        }

        AddSecondaryLandmassRanges(world, pangaea: options.MapType is WorldMapType.Pangaea);
        FinishGeneratedTerrain(world, includeLargeSecondaryBasins: true, seedVolcanoes: true);
        return world;
    }

    private static double LandFractionFor(WorldGenerationOptions options) => options.MapType switch
    {
        WorldMapType.Pangaea when options.LandFraction == 0.38 => 0.48,
        WorldMapType.Archipelago when options.LandFraction == 0.38 => 0.22,
        _ => options.LandFraction,
    };

    private static double DeepOceanScale(IEnumerable<double> depths)
    {
        var ordered = depths.Order().ToArray();
        return ordered.Length == 0 ? 1 : Math.Max(1,
            TerrainClassifier.DeepOceanDepthThreshold / Math.Max(0.001, ordered[ordered.Length / 4]));
    }

    private static double[] GenerateProceduralElevations(int width, int height, WorldMapType mapType, ulong seed)
    {
        var elevation = new double[checked(width * height)];
        var random = new GeneratorRandom(seed);
        var area = width * height;
        // Extra map area buys more local features instead of scaling up a small
        // fixed set of continents and ranges.
        var defaultMasses = Math.Clamp(area / 10_000 + 2, 2, 24);
        var continentalMasses = mapType switch
        {
            WorldMapType.Pangaea => 0,
            WorldMapType.Archipelago => Math.Min(72, defaultMasses * 3),
            _ => defaultMasses,
        };
        var volcanicChains = mapType switch
        {
            WorldMapType.Pangaea => Math.Clamp(area / 15_000 + 3, 3, 18),
            WorldMapType.Archipelago => Math.Min(40, Math.Max(3, continentalMasses / 2)),
            _ => Math.Clamp(area / 7_000 + 2, 2, 24),
        };
        var continentScale = mapType switch
        {
            WorldMapType.Archipelago => 0.28,
            _ => 1.0,
        };

        if (mapType is WorldMapType.Pangaea)
        {
            AddPangaea(elevation, width, height, ref random);
        }

        for (var continent = 0; continent < continentalMasses; continent++)
        {
            AddContinentalMass(elevation, width, height, ref random, continentScale);
        }

        var continentalFoundation = (double[])elevation.Clone();
        for (var chain = 0; chain < volcanicChains; chain++)
        {
            AddVolcanicChain(
                elevation,
                continentalFoundation,
                width,
                height,
                ref random);
        }

        AddElevationNoise(elevation, width, height, seed);

        return elevation;
    }

    private static SimulationWorld GenerateEarth(WorldGenerationOptions options)
    {
        var preset = options.Preset == WorldPreset.Earth ? WorldPreset.Huge : options.Preset;
        var world = new SimulationWorld(preset.Width, preset.Height, Terrain.DeepOcean, options.Seed)
        {
            Atmosphere = options.Atmosphere,
            Shielding = options.Shielding,
            ExternalMagneticShielding = options.ExternalShielding,
            StellarRadiation = options.StellarSpectrum ?? RadiationSpectrum.Solar(options.StellarExposure),
            Body = ShapeBody(options.Shape, WorldBody.Earth),
        };
        using var stream = typeof(WorldGenerator).Assembly.GetManifestResourceStream(
            "Newt.Simulation.EarthElevation") ??
            throw new InvalidOperationException("The embedded Earth elevation grid is missing.");
        using var reader = new BinaryReader(stream);
        var source = new short[EarthSourceWidth * EarthSourceHeight];
        for (var index = 0; index < source.Length; index++)
        {
            source[index] = reader.ReadInt16();
        }

        ApplyPlanetaryRelief(world, source, EarthSourceWidth, EarthSourceHeight, 5_000f, 10_000f);
        if (world.IsRingHabitat || world.Body is WorldBody.Nexus or WorldBody.Planetoid)
            FinishGeneratedTerrain(world, includeLargeSecondaryBasins: true, seedVolcanoes: true);
        else
        {
            OpenEarthSeaPassage(world, westLongitude: -6.1, eastLongitude: -4.7, latitude: 35.9);
            SharpenMountainRanges(world);
            TerrainClassifier.RebuildAll(world);
            StartNaturalSprings(world, options.Seed);
        }
        return world;
    }

    private static WorldBody ShapeBody(WorldMapShape? shape, WorldBody boardBody) => shape switch
    {
        WorldMapShape.RingWorld => WorldBody.RingWorld,
        WorldMapShape.ONeillCylinder => WorldBody.ONeillCylinder,
        WorldMapShape.Nexus => WorldBody.Nexus,
        WorldMapShape.Planetoid => WorldBody.Planetoid,
        _ => boardBody,
    };

    private static void FinishGeneratedTerrain(SimulationWorld world, bool includeLargeSecondaryBasins, bool seedVolcanoes)
    {
        SharpenMountainRanges(world);
        var nexus = world.Body == WorldBody.Nexus;
        if (world.IsRingHabitat || nexus)
            world.SeasonsEnabled = false;
        TerrainClassifier.ApplyMegaWalls(world);
        SelectOceanSeeds(world, includeLargeSecondaryBasins);
        TerrainClassifier.RebuildAll(world);
        if (nexus)
            world.SeedNexusTeleporters();
        else
            SeedRingWorldTeleporters(world);
        if (seedVolcanoes)
        {
            SeedNaturalVolcanoes(world, world.Seed);
            if (world.NaturalSpringsEnabled)
                StartNaturalSprings(world, world.Seed);
        }
        if (!AtmosphereSettings.HasLiquidWater(world.Atmosphere)) return;
        if (nexus)
            world.SeedNexusCustodians(world.Width >= WorldPreset.NexusMega.Width);
        else
            world.SeedRingWorldCustodians();
    }

    private static void FinishDryWorld(SimulationWorld world, double[] elevations)
    {
        var random = new GeneratorRandom(world.Seed ^ 0xF1357AEA2E62A9C5UL);
        var faceSize = PlanetoidLayout.FaceSize(world.Width);
        var face = random.NextInt(4);
        var center = world.Body switch
        {
            WorldBody.Nexus => NexusLayout.ArmPosition(world, arm: 7, distance: 0.42f),
            WorldBody.Planetoid => new GridPosition(face % 3 * faceSize + faceSize / 2,
                face / 3 * faceSize + faceSize / 2),
            _ => new GridPosition(random.NextInt(world.Width), world.Height / 2),
        };
        var radius = Math.Max(1, Math.Min(world.Width, world.Height) *
            (world.Body == WorldBody.Nexus ? 0.055 : 0.08));
        var radiusSquared = radius * radius;
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var tile = new GridPosition(x, y);
            var distance = WrappedDistanceSquared(world, tile, center) / radiusSquared;
            var land = Math.Max(0.025, 0.08 + elevations[y * world.Width + x] * 0.7);
            // Keep the relief above sea level except in the single basin.
            var height = distance <= 1
                ? -0.26 * (1 - distance)
                : Lerp(0.02, land, Smooth(Math.Clamp((distance - 1) / 1.25, 0, 1)));
            world.SetElevation(tile, (float)height);
        }

        world.NaturalSpringsEnabled = false;
        FinishGeneratedTerrain(world, includeLargeSecondaryBasins: false, seedVolcanoes: true);
    }

    /// <summary>
    /// Keeps a real narrow sea passage open when its width falls below one map
    /// cell and nearest-cell relief sampling would otherwise select both shores.
    /// </summary>
    private static void OpenEarthSeaPassage(
        SimulationWorld world,
        double westLongitude,
        double eastLongitude,
        double latitude)
    {
        var startX = LongitudeToWorldX(world, westLongitude);
        var endX = LongitudeToWorldX(world, eastLongitude);
        var centerY = LatitudeToWorldY(world, latitude);
        var halfWidth = world.Height >= 500 ? 1 : 0;
        for (var x = startX; x <= endX; x++)
        {
            for (var offsetY = -halfWidth; offsetY <= halfWidth; offsetY++)
            {
                var y = Math.Clamp(centerY + offsetY, 0, world.Height - 1);
                world.SetElevation(new GridPosition(x, y), -0.02f);
            }
        }
    }

    private static int LongitudeToWorldX(SimulationWorld world, double longitude) =>
        Math.Clamp((int)Math.Floor((longitude + 180) / 360 * world.Width), 0, world.Width - 1);

    private static int LatitudeToWorldY(SimulationWorld world, double latitude) =>
        Math.Clamp((int)Math.Floor((90 - latitude) / 180 * world.Height), 0, world.Height - 1);

    private static void SeedNaturalVolcanoes(SimulationWorld world, ulong seed)
    {
        if(world.NaturalRiverBudget==0)return;
        var candidates = new List<GridPosition>();
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                if (world.GetTerrain(position) is Terrain.Mountain && !world.IsOccupied(position))
                {
                    candidates.Add(position);
                }
            }
        }

        var random = new GeneratorRandom(seed ^ 0x94D049BB133111EBUL);
        Shuffle(candidates, ref random);
        foreach (var candidate in candidates)
        {
            if (Volcanism.SpawnVolcano(world, candidate))
                return;
        }
    }

    private static void SeedRingWorldTeleporters(SimulationWorld world)
    {
        if (!world.IsRingHabitat)
        {
            return;
        }

        var teleporterCount = 4 * Math.Max(1, world.Width / WorldPreset.Ring.Width);
        var alongLength = world.Body is WorldBody.ONeillCylinder;
        var span = alongLength ? world.Height : world.Width;
        for (var index = 0; index < teleporterCount; index++)
        {
            var offset = span * (index * 2 + 1) / (teleporterCount * 2);
            var position = alongLength
                ? new GridPosition(world.Width / 2, offset)
                : new GridPosition(offset, world.Height / 2);
            world.TryPlaceTeleporter(position);
        }
    }

    private static void StartNaturalSprings(SimulationWorld world, ulong seed,bool keepExisting=false)
    {
        if (!AtmosphereSettings.HasNaturalRivers(world.Atmosphere)) return;
        if(world.NaturalRiverBudget==0)return;
        var candidates = new List<GridPosition>();
        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var position = new GridPosition(x, y);
                if (IsNaturalSpringCandidate(world, position))
                {
                    candidates.Add(position);
                }
            }
        }

        var random = new GeneratorRandom(seed ^ 0xD1B54A32D192ED03UL);
        Shuffle(candidates, ref random);
        var targetCount = world.NaturalRiverBudget;
        // Use the same local density on narrow rings and broad maps. Nine tiles
        // gives roughly half the source density of the old six-tile ring spacing.
        const int minimumDistance = 9;
        var selected = keepExisting?world.SpringSources.Where(source=>source.Origin is SpringOrigin.Natural).Select(source=>source.Position).ToList():new List<GridPosition>(targetCount);

        // Give most snowy ranges a source, without increasing the river budget.
        // One source per connected range keeps large snowfields from taking over.
        var snowy = candidates.Where(position => world.GetTerrain(position) is Terrain.Mountain &&
            world.GetBiome(position) is Biome.Arctic).ToHashSet();
        var snowyRanges = new List<List<GridPosition>>();
        foreach (var candidate in candidates)
        {
            if (!snowy.Remove(candidate)) continue;
            var range = new List<GridPosition> { candidate };
            for (var index = 0; index < range.Count; index++)
            {
                foreach (var direction in ChainDirections)
                {
                    var neighbor = world.Body == WorldBody.Planetoid
                        ? PlanetoidLayout.Offset(range[index], direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width))
                        : new GridPosition((range[index].X + direction.X + world.Width) % world.Width,
                            range[index].Y + direction.Y);
                    if (snowy.Remove(neighbor)) range.Add(neighbor);
                }
            }
            snowyRanges.Add(range);
        }

        var snowyBudget = Math.Min(targetCount * 2 / 3, (snowyRanges.Count * 2 + 2) / 3);
        foreach (var range in snowyRanges)
        {
            if (selected.Count >= snowyBudget) break;
            // Ranges get one source even when neighboring peaks are closer than
            // the general spacing rule. Other sources retain normal spacing.
            foreach (var candidate in range)
                if (TryStart(candidate)) break;
        }

        // Prefer existing mountains for half the remaining slots, then keep the
        // shuffled all-land selection so hills and lowlands still receive rivers.
        var mountainBudget = selected.Count + (targetCount - selected.Count) / 2;
        foreach (var candidate in candidates.Where(position =>
            world.GetTerrain(position) is Terrain.Mountain && world.GetBiome(position) is not Biome.Arctic))
        {
            if (selected.Count >= mountainBudget) break;
            TryStartSpaced(candidate);
        }
        foreach (var candidate in candidates)
        {
            if (selected.Count >= targetCount) break;
            TryStartSpaced(candidate);
        }

        bool TryStartSpaced(GridPosition candidate)
        {
            if (selected.Any(source => WrappedDistanceSquared(world, source, candidate) <
                minimumDistance * minimumDistance)) return false;
            return TryStart(candidate);
        }

        bool TryStart(GridPosition candidate)
        {
            if (!IsNaturalSpringCandidate(world, candidate)) return false;
            if (world.NaturalSpringUpliftEnabled && world.GetTerrain(candidate) is not (Terrain.Hills or Terrain.Highlands or Terrain.Mountain))
            {
                // Islands can be completely flat. Match the River tool by
                // creating a small source hill before starting the river.
                world.SetTerrain(candidate, Terrain.Hills);
            }
            if (Hydrology.StartSnowmeltSpring(world, candidate).Termination is not SpringTermination.Flowing)
                return false;
            selected.Add(candidate);
            return true;
        }
    }
    internal static int GetNaturalSpringTargetCount(int width, int height) =>
        4 * Math.Clamp(width * height / 2_500 + 1, 3, 12);

    internal static void ReconcileNaturalSprings(SimulationWorld world)
    {
        if(world.HasMoltenSurface || world.MoistureLevel is WorldMoisture.None)
        {
            world.NaturalSpringsEnabled=false;
            world.RemoveSpringSources(world.SpringSources.Select(source=>source.Position).ToHashSet());
            world.ClearFreshwater();
            ClimateSystem.RebuildMoistureAndBiomes(world);
            return;
        }
        var budget=world.NaturalRiverBudget;
        var natural=world.SpringSources.Where(source=>source.Origin is SpringOrigin.Natural).ToArray();
        var removed=natural.Any(source=>!Hydrology.IsValidSource(world,source.Position));
        foreach(var source in natural.Where(source=>!Hydrology.IsValidSource(world,source.Position)))
            world.RemoveNaturalSpringSource(source.Position);
        natural=world.SpringSources.Where(source=>source.Origin is SpringOrigin.Natural).ToArray();
        foreach(var source in natural.Skip(budget))world.RemoveNaturalSpringSource(source.Position);
        if(!AtmosphereSettings.HasLiquidWater(world.Atmosphere))
        {
            world.RemoveSpringSources(world.SpringSources.Select(source=>source.Position).ToHashSet());
            world.ClearFreshwater();return;
        }
        // Keep existing channels when adding sources. Redraw pruned watersheds progressively.
        if(removed || natural.Length>budget)
            Hydrology.RebuildFreshwater(world,gradual:true);
        if(budget>0)StartNaturalSprings(world,world.Seed,keepExisting:true);
        ClimateSystem.RebuildMoistureAndBiomes(world);
    }

    private static bool IsNaturalSpringCandidate(SimulationWorld world, GridPosition position) =>
        (world.FloatingPlatforms is not {} platforms || platforms.Contains(position) && platforms.Settings[platforms.PlatformIndex(position)].Moisture is not WorldMoisture.None) &&
        world.GetTerrain(position) is not
            (Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice or Terrain.MegaWall) &&
        world.GetElevation(position) > 0 &&
        world.GetSurfaceWater(position) is SurfaceWaterKind.None &&
        world.GetSurfaceCover(position) is not SurfaceCover.Lava;

    private static int WrappedDistanceSquared(
        SimulationWorld world,
        GridPosition first,
        GridPosition second)
    {
        var distanceX = Math.Abs(first.X - second.X);
        distanceX = Math.Min(distanceX, world.Width - distanceX);
        var distanceY = first.Y - second.Y;
        return distanceX * distanceX + distanceY * distanceY;
    }

    private static void Shuffle<T>(IList<T> values, ref GeneratorRandom random)
    {
        for (var index = values.Count - 1; index > 0; index--)
        {
            var replacement = random.NextInt(index + 1);
            (values[index], values[replacement]) = (values[replacement], values[index]);
        }
    }

    private static void AddVolcanicChain(
        double[] elevation,
        double[] continentalFoundation,
        int width,
        int height,
        ref GeneratorRandom random)
    {
        var x = 0;
        var y = 0;
        var foundFoundation = false;
        for (var attempt = 0; attempt < 128; attempt++)
        {
            x = random.NextInt(width);
            y = random.NextInt(height);
            if (continentalFoundation[y * width + x] >= 0.12)
            {
                foundFoundation = true;
                break;
            }
        }

        if (!foundFoundation)
        {
            return;
        }

        var directionIndex = random.NextInt(ChainDirections.Length);
        var length = random.NextInt(8) + 4;
        for (var step = 0; step < length; step++)
        {
            if (continentalFoundation[y * width + x] < 0.04)
            {
                break;
            }

            // Very wide worlds need more shields, not horizontally stretched shields.
            // The height cap preserves the existing proportions of ordinary presets.
            var featureWidth = Math.Min(width, WorldPreset.Small.Width);
            var featureHeight = Math.Min(height, WorldPreset.Small.Height);
            var maximumRadiusX = Math.Min(
                Math.Max(2.5, featureWidth * 0.038),
                Math.Max(2.5, featureHeight * 0.078));
            var radiusX = random.NextDouble(
                Math.Min(Math.Max(1.75, featureWidth * 0.012), maximumRadiusX),
                maximumRadiusX);
            var radiusY = random.NextDouble(
                Math.Max(1.75, featureHeight * 0.018),
                Math.Max(2.5, featureHeight * 0.052));
            var strength = random.NextDouble(0.42, 0.86);
            AddVolcanicShield(
                elevation,
                width,
                height,
                x,
                y,
                radiusX,
                radiusY,
                strength,
                summitBoost: strength * 0.55,
                foundation: continentalFoundation);

            var roll = random.NextInt(100);
            if (roll < 18)
            {
                directionIndex = Mod(directionIndex - 1, ChainDirections.Length);
            }
            else if (roll >= 82)
            {
                directionIndex = Mod(directionIndex + 1, ChainDirections.Length);
            }

            var direction = ChainDirections[directionIndex];
            x = Mod(x + direction.X * (random.NextInt(3) + 1), width);
            y += direction.Y * (random.NextInt(2) + 1);
            if (y < 0 || y >= height)
            {
                break;
            }
        }
    }

    private static void AddContinentalMass(
        double[] elevation,
        int width,
        int height,
        ref GeneratorRandom random,
        double scale)
    {
        var centerX = random.NextInt(width);
        var centerY = random.NextInt(height);
        var featureWidth = Math.Min(width, WorldPreset.Small.Width);
        var featureHeight = Math.Min(height, WorldPreset.Small.Height);
        var maximumRadiusX = Math.Min(featureWidth * 0.30, featureHeight * 1.35) * scale;
        var baseRadiusX = random.NextDouble(
            Math.Min(featureWidth * 0.14 * scale, maximumRadiusX),
            Math.Max(Math.Min(featureWidth * 0.14 * scale, maximumRadiusX) + 0.01, maximumRadiusX));
        var baseRadiusY = random.NextDouble(featureHeight * 0.14 * scale, featureHeight * 0.28 * scale);
        var lobes = random.NextInt(4) + 4;

        AddVolcanicShield(
            elevation,
            width,
            height,
            centerX,
            centerY,
            baseRadiusX,
            baseRadiusY,
            random.NextDouble(0.38, 0.58));

        for (var lobe = 0; lobe < lobes; lobe++)
        {
            var direction = ChainDirections[random.NextInt(ChainDirections.Length)];
            var offsetX = direction.X * (int)random.NextDouble(baseRadiusX * 0.18, baseRadiusX * 0.72);
            var offsetY = direction.Y * (int)random.NextDouble(baseRadiusY * 0.18, baseRadiusY * 0.72);
            AddVolcanicShield(
                elevation,
                width,
                height,
                Mod(centerX + offsetX, width),
                Math.Clamp(centerY + offsetY, 0, height - 1),
                random.NextDouble(baseRadiusX * 0.38, baseRadiusX * 0.78),
                random.NextDouble(baseRadiusY * 0.38, baseRadiusY * 0.82),
                random.NextDouble(0.24, 0.48));
        }
    }

    private static void AddPangaea(
        double[] elevation,
        int width,
        int height,
        ref GeneratorRandom random)
    {
        var centerX = width / 2 + random.NextInt(Math.Max(1, width / 10)) - width / 20;
        var centerY = height / 2 + random.NextInt(Math.Max(1, height / 10)) - height / 20;
        var radiusX = width * 0.31;
        var radiusY = height * 0.39;
        AddVolcanicShield(elevation, width, height, centerX, centerY, radiusX, radiusY, 0.72);

        // Large overlapping shoulders keep the supercontinent connected while
        // giving it deep gulfs, peninsulas, and an irregular outline.
        for (var lobe = 0; lobe < 14; lobe++)
        {
            var direction = ChainDirections[random.NextInt(ChainDirections.Length)];
            var offsetX = direction.X * (int)random.NextDouble(radiusX * 0.18, radiusX * 0.62);
            var offsetY = direction.Y * (int)random.NextDouble(radiusY * 0.18, radiusY * 0.62);
            AddVolcanicShield(
                elevation,
                width,
                height,
                Mod(centerX + offsetX, width),
                Math.Clamp(centerY + offsetY, 0, height - 1),
                random.NextDouble(radiusX * 0.20, radiusX * 0.42),
                random.NextDouble(radiusY * 0.18, radiusY * 0.40),
                random.NextDouble(0.30, 0.55));
        }
    }

    private static void AddElevationNoise(
        double[] elevation,
        int width,
        int height,
        ulong seed, bool gentle=false)
    {
        var featureSpan = Math.Min(Math.Min(width, height), WorldPreset.Small.Height);
        var scales = gentle ? new (int CellSize, double Amplitude, ulong Salt)[]
        {
            (Math.Max(16, featureSpan/2),0.26,0x9E3779B185EBCA87UL),
            (Math.Max(10, featureSpan/3),0.06,0xC2B2AE3D27D4EB4FUL),
        } : new (int CellSize, double Amplitude, ulong Salt)[]
        {
            (Math.Max(8, featureSpan / 3), 0.18, 0x9E3779B185EBCA87UL),
            (Math.Max(5, featureSpan / 7), 0.095, 0xC2B2AE3D27D4EB4FUL),
            (Math.Max(3, featureSpan / 15), 0.060, 0xD6E8FEB86659FD93UL),
            (2, 0.035, 0xA24BAED4963EE407UL),
        };

        foreach (var (cellSize, amplitude, salt) in scales)
        {
            var cellsX = Math.Max(2, (int)Math.Ceiling(width / (double)cellSize));
            var cellsY = Math.Max(2, (int)Math.Ceiling(height / (double)cellSize));
            for (var y = 0; y < height; y++)
            {
                var sampleY = y / (double)height * cellsY;
                var y0 = Math.Min((int)Math.Floor(sampleY), cellsY - 1);
                var y1 = Math.Min(y0 + 1, cellsY - 1);
                var blendY = Smooth(sampleY - Math.Floor(sampleY));
                for (var x = 0; x < width; x++)
                {
                    var sampleX = x / (double)width * cellsX;
                    var x0 = (int)Math.Floor(sampleX) % cellsX;
                    var x1 = (x0 + 1) % cellsX;
                    var blendX = Smooth(sampleX - Math.Floor(sampleX));
                    var north = Lerp(
                        HashNoise(seed ^ salt, x0, y0),
                        HashNoise(seed ^ salt, x1, y0),
                        blendX);
                    var south = Lerp(
                        HashNoise(seed ^ salt, x0, y1),
                        HashNoise(seed ^ salt, x1, y1),
                        blendX);
                    elevation[y * width + x] += (Lerp(north, south, blendY) - 0.5) * 2 * amplitude;
                }
            }
        }
    }

    private static double HashNoise(ulong seed, int x, int y)
    {
        var value = seed;
        value ^= (ulong)(uint)x * 0x9E3779B185EBCA87UL;
        value ^= (ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL;
        value ^= value >> 30;
        value *= 0xBF58476D1CE4E5B9UL;
        value ^= value >> 27;
        value *= 0x94D049BB133111EBUL;
        value ^= value >> 31;
        return (value >> 11) * (1.0 / (1UL << 53));
    }

    private static double Smooth(double value) => value * value * (3 - 2 * value);

    private static double Lerp(double first, double second, double amount) =>
        first + (second - first) * amount;

    private static void AddVolcanicShield(
        double[] elevation,
        int width,
        int height,
        int centerX,
        int centerY,
        double radiusX,
        double radiusY,
        double strength,
        double summitBoost = 0,
        double[]? foundation = null)
    {
        var extentX = (int)Math.Ceiling(radiusX);
        var minimumY = Math.Max(0, centerY - (int)Math.Ceiling(radiusY));
        var maximumY = Math.Min(height - 1, centerY + (int)Math.Ceiling(radiusY));
        for (var y = minimumY; y <= maximumY; y++)
        {
            var normalizedY = (y - centerY) / radiusY;
            for (var offsetX = -extentX; offsetX <= extentX; offsetX++)
            {
                var x = Mod(centerX + offsetX, width);
                var normalizedX = Math.Abs(offsetX) / radiusX;
                var distanceSquared = normalizedX * normalizedX + normalizedY * normalizedY;
                if (distanceSquared >= 1)
                {
                    continue;
                }

                var index = y * width + x;
                if (foundation is not null && foundation[index] < 0.015)
                {
                    continue;
                }

                var influence = 1 - distanceSquared;
                var broadShield = influence * influence * strength;
                var summit = Math.Pow(influence, 6) * summitBoost;
                elevation[index] += broadShield + summit;
            }
        }
    }

    internal static void SelectOceanSeeds(
        SimulationWorld world,
        bool includeLargeSecondaryBasins)
    {
        var visited = new bool[checked(world.Width * world.Height)];
        var basins = new List<(int Size, GridPosition Deepest)>();
        var directions = new GridPosition[]
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        };

        for (var y = 0; y < world.Height; y++)
        {
            for (var x = 0; x < world.Width; x++)
            {
                var start = new GridPosition(x, y);
                var startIndex = y * world.Width + x;
                if (visited[startIndex] || world.GetElevation(start) > world.SeaLevel)
                {
                    continue;
                }

                var queue = new Queue<GridPosition>();
                queue.Enqueue(start);
                visited[startIndex] = true;
                var size = 0;
                var deepest = start;
                var deepestElevation = world.GetElevation(start);

                while (queue.TryDequeue(out var current))
                {
                    size++;
                    var elevation = world.GetElevation(current);
                    if (elevation < deepestElevation)
                    {
                        deepest = current;
                        deepestElevation = elevation;
                    }

                    foreach (var direction in directions)
                    {
                        var neighbor = world.Body == WorldBody.Planetoid
                            ? PlanetoidLayout.Offset(current, direction.X, direction.Y, PlanetoidLayout.FaceSize(world.Width))
                            : new GridPosition(Mod(current.X + direction.X, world.Width), current.Y + direction.Y);
                        var neighborY = neighbor.Y;
                        if (neighborY < 0 || neighborY >= world.Height)
                        {
                            continue;
                        }

                        var neighborX = neighbor.X;
                        var neighborIndex = neighborY * world.Width + neighborX;
                        if (visited[neighborIndex] ||
                            world.GetElevation(neighbor) > world.SeaLevel)
                        {
                            continue;
                        }

                        visited[neighborIndex] = true;
                        queue.Enqueue(neighbor);
                    }
                }

                basins.Add((size, deepest));
            }
        }

        var ordered = basins.OrderByDescending(basin => basin.Size).ToArray();
        if (ordered.Length == 0)
        {
            world.SetAdditionalOceanSeeds([]);
            return;
        }

        world.OceanSeed = ordered[0].Deepest;
        var minimumSecondaryBasinSize = Math.Max(64, world.Width * world.Height / 100);
        world.SetAdditionalOceanSeeds(includeLargeSecondaryBasins
            ? ordered.Skip(1)
                .Where(basin => basin.Size >= minimumSecondaryBasinSize)
                .Select(basin => basin.Deepest)
            : []);
    }

    private static double FindLandThreshold(double[] elevation, double landFraction)
    {
        var ordered = (double[])elevation.Clone();
        Array.Sort(ordered);
        var index = (int)Math.Clamp(
            Math.Floor(ordered.Length * (1 - landFraction)),
            0,
            ordered.Length - 1);
        return ordered[index];
    }

    private struct GeneratorRandom
    {
        private ulong _state;

        public GeneratorRandom(ulong seed) => _state = seed == 0 ? 1 : seed;

        public int NextInt(int exclusiveMaximum)
        {
            Advance();
            return (int)(_state % (uint)exclusiveMaximum);
        }

        public double NextDouble(double minimum, double maximum)
        {
            Advance();
            var unit = (_state >> 11) * (1.0 / (1UL << 53));
            return minimum + (maximum - minimum) * unit;
        }

        private void Advance()
        {
            _state ^= _state << 13;
            _state ^= _state >> 7;
            _state ^= _state << 17;
        }
    }

    private static int Mod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}

