namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int MapTypeTransitionSteps = 5;
    private SimulationWorld? _mapTypeTransitionTarget;
    private int _mapTypeTransitionStep;
    private bool _mapTypeTransitionAtmosphereChanged;
    private bool _mapTypeTransitionPreserveGlaciers;

    public bool IsMapTypeTransitioning => _mapTypeTransitionTarget is not null;
    public int MapTypeTransitionStep => _mapTypeTransitionStep;

    /// <summary>Prepares new geography without replacing the population or settlements.</summary>
    public void BeginMapTypeTransition(WorldGenerationOptions options,SimulationWorld? preparedTarget=null)
    {
        if(IsGasGiant || WorldGenerator.IsGiantType(options.MapType))
            throw new ArgumentException("Surface-free worlds require a new world instance.",nameof(options));
        var shape = IsShellWorld?WorldMapShape.ShellWorld:Body switch
        {
            WorldBody.RingWorld => WorldMapShape.RingWorld,
            WorldBody.ONeillCylinder => WorldMapShape.ONeillCylinder,
            WorldBody.Nexus => WorldMapShape.Nexus,
            WorldBody.Planetoid => WorldMapShape.Planetoid,
            _ => WorldMapShape.Board,
        };
        if (options.Preset.Width != Width || options.Preset.Height != Height ||
            options.Shape != shape)
            throw new ArgumentException("A map type transition must keep the shape and dimensions.", nameof(options));

        var target = preparedTarget??WorldGenerator.Generate(options);
        if(target.Seed!=options.Seed)throw new ArgumentException("Prepared terrain must use the requested seed.",nameof(preparedTarget));
        if (target.Width != Width || target.Height != Height)
            throw new ArgumentException("The generated map must keep the current dimensions.", nameof(options));
        EnableGradualClimateBiomes();ClearClimateBiomeChanges();
        _mapTypeTransitionTarget = target;
        _mapTypeTransitionAtmosphereChanged=target.Atmosphere!=Atmosphere;
        _mapTypeTransitionPreserveGlaciers=_mapTypeTransitionAtmosphereChanged || target.GlobalTemperatureOffset!=GlobalTemperatureOffset ||
            target.UniformClimateTemperature!=UniformClimateTemperature || target.HasArtificialStar!=HasArtificialStar || target.ArtificialStarHeat!=ArtificialStarHeat;
        _glacierMeltTicks.Clear();_glacierMeltQueue.Clear();
        _brokenImpactIce.Clear();_brokenImpactIceQueue.Clear();
        _mapTypeTransitionStep = 0;
        // Old geological activities must not continue carving the replacement map.
        _activeSprings.Clear();
        _springSources.Clear();
        _lavaFlows.Clear();
        _volcanoes.Clear();
        _impactWaves.Clear();
        ImpactFragments.Clear();
        VolcanicShots.Clear();
        VolcanicTerrainRefreshPending = false;
        VolcanicFreshwaterRefreshPending = false;
        ClearLifeRecovery();
    }

    /// <summary>Changes one scattered fifth of the tiles. Simulation time stays still.</summary>
    public void AdvanceMapTypeTransition()
    {
        if (_mapTypeTransitionTarget is not { } target) return;
        var step = _mapTypeTransitionStep++;
        for (var tile = 0; tile < _terrain.Length; tile++)
        {
            // Mix coordinates so the change spreads across the map instead of
            // replacing a single horizontal strip at a time.
            var phase = unchecked((uint)(tile % Width * 73_856_093 ^ tile / Width * 19_349_663)) % MapTypeTransitionSteps;
            if (phase != step) continue;
            var position = GetPosition(tile);
            // Copy terrain directly: terrain painting can kill occupants on walls.
            // A type transition deliberately leaves every critter in place.
            var retainGlacier=_mapTypeTransitionPreserveGlaciers && _terrain[tile] is Terrain.Glacier && target._terrain[tile] is not Terrain.Glacier;
            _terrain[tile] = retainGlacier?Terrain.Glacier:target._terrain[tile];
            SetGlacierOceanCoverage(position,_terrain[tile] is Terrain.Glacier &&
                target.GetSurfaceTerrain(position) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice);
            _elevation[tile] = target._elevation[tile];
            _temperature[tile] = target._temperature[tile];
            _moisture[tile] = target._moisture[tile];
            if (!LifeEnabled && _biomes[tile] is not (Biome.Desert or Biome.Arctic))
                _biomes[tile] = Biome.None;
            _surfaceWater[tile] = target._surfaceWater[tile];
            _waterSurfaceElevations[tile] = target._waterSurfaceElevations[tile];
            _riverConnections[tile] = target._riverConnections[tile];
            _riverOutflows[tile] = target._riverOutflows[tile];
            _surfaceCovers[tile] = target._surfaceCovers[tile];
            SetClimateBiome(position,retainGlacier?Biome.Arctic:target._biomes[tile]);
            _surfaceCoverUntilTicks[tile] = target._surfaceCoverUntilTicks[tile] > 0
                ? Tick + target._surfaceCoverUntilTicks[tile] : 0;
            if (_surfaceCovers[tile] is SurfaceCover.None) _activeSurfaceCovers.Remove(position);
            else _activeSurfaceCovers.Add(position);
            _tileNutrition[tile] = target._tileNutrition[tile];
            _tileNutritionCapacities[tile] = target._tileNutritionCapacities[tile];
            _tileNutritionLastTicks[tile] = Tick;
            _depositedTileNutrition[tile] = 0;
            _ordinaryCarcassNutrition[tile] = 0;
            _whaleFallNutrition[tile] = 0;
        }

        if (_mapTypeTransitionStep == MapTypeTransitionSteps)
        {
            Body = target.Body;
            StoneColor=target.StoneColor;
            AtmosphereColor=target.AtmosphereColor;
            SetMixedStoneSeed(target.MixedStoneSeed);

            Atmosphere = target.Atmosphere;
            OrbitalColdLevels=target.OrbitalColdLevels;
            HasArtificialStar=target.HasArtificialStar;
            ArtificialStarHeat=target.ArtificialStarHeat;
            MoistureLevel = target.MoistureLevel;
            NaturalSpringUpliftEnabled = target.NaturalSpringUpliftEnabled;
            Shielding = target.Shielding;
            StellarRadiation = target.StellarRadiation;
            RadiationRevision++;
            if (Atmosphere is (AtmosphereKind.None or AtmosphereKind.Trace)) DisablePlanktonRecovery();
            Seed = target.Seed;
            HasOceans = target.HasOceans;
            SeaLevel = target.SeaLevel;
            OceanSeed = target.OceanSeed;
            _additionalOceanSeeds.Clear();
            _additionalOceanSeeds.AddRange(target._additionalOceanSeeds);
            GlobalTemperatureOffset = target.GlobalTemperatureOffset;
            UniformClimateTemperature = target.UniformClimateTemperature;
            SeasonsEnabled = target.SeasonsEnabled;
            GlobalMoistureOffset = target.GlobalMoistureOffset;
            NaturalSpringsEnabled = target.NaturalSpringsEnabled;
            _springSources.AddRange(target._springSources);
            _activeSprings.AddRange(target._activeSprings);
            foreach (var volcano in target._volcanoes)
            {
                volcano.NextEruptionTick += Tick;
                volcano.NextStateTick += Tick;
                _volcanoes.Add(volcano);
            }
            LastCompletedSpring = target.LastCompletedSpring;
            if(LifeLevel!=target.LifeLevel)LifeSystem.SetLevel(this,target.LifeLevel);
            _mapTypeTransitionTarget = null;
            var beforeTerraformAtmosphere=Atmosphere;
            RebaseTerraforming();
            if(_mapTypeTransitionAtmosphereChanged && Atmosphere==beforeTerraformAtmosphere)RecalculateAtmosphereTerrain();
            else if(_mapTypeTransitionPreserveGlaciers)RecalculateClimateGlaciers();
            _mapTypeTransitionAtmosphereChanged=false;
            _mapTypeTransitionPreserveGlaciers=false;
            if(_radiationContamination.Count>0)ClimateSystem.RebuildBiomesFromCurrentMoisture(this);
        }

        _lakeTileCounts.Clear();
        ClimateRevision++;
        InvalidateTransportNetwork();
        _surfacePaths.Clear();
        _apeWorkerPaths.Clear();
        _apeSettlerPaths.Clear();
        _apeSailorReturnPaths.Clear();
        RevalidateMapTransitionStructures();
        TerrainGeometryChanged?.Invoke(null);
    }

    private void RevalidateMapTransitionStructures()
    {
        RevalidateApeStructures();
        ValidateVillageRoads();
        foreach (var tile in _apeStructures.Keys.ToArray())
        {
            // Ruins normally survive terrain edits, but cannot remain underwater.
            if (_apeStructures[tile] is ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm &&
                !CanLiveOn(CritterSpecies.Ape, tile))
                RemoveApeStructureAt(GetPosition(tile));
        }
        foreach (var tile in _wolfDenCharges.Keys.ToArray())
            if (_terrain[tile] is Terrain.Shallows || !CanLiveOn(CritterSpecies.Wolf, tile))
                RemoveWolfDenAt(GetPosition(tile));
        foreach (var tile in _megaSpiderWebFood.Keys.ToArray())
            RemoveInvalidMegaSpiderWebAt(GetPosition(tile));
        foreach (var tile in _necropolisOwners.Keys.ToArray())
            if (!IsRoadLandTerrain(tile) || _surfaceWater[tile] is not SurfaceWaterKind.None)
                RemoveNecropolisAt(GetPosition(tile));
        foreach (var tile in _vampireLairs.ToArray())
            if (_terrain[tile] is Terrain.Shallows || !CanLiveOn(CritterSpecies.Vampire, tile))
            {
                _vampireLairs.Remove(tile);
                _vampireLairIdentities.Remove(tile);
                _vampireLairBlood.Remove(tile);
                foreach (var id in _vampireHomes.Where(pair => pair.Value == tile).Select(pair => pair.Key).ToArray())
                    _vampireHomes.Remove(id);
            }
        foreach (var tile in _teleporters.ToArray())
            if (_terrain[tile] is Terrain.MegaWall) RemoveTeleporterAt(GetPosition(tile));
    }
}

