namespace Newt.Simulation;

/// <summary>
/// Owns deterministic world state. It has no dependency on MonoGame, wall-clock
/// time, rendering, or input, so the same seed and commands produce the same run.
/// </summary>
public sealed partial class SimulationWorld
{
    private const int FishPerceptionRadius = 6;
    private const int FishPredatorFleeRadius = 5;
    private const int TrilobitePredatorFleeRadius = 3;
    internal const int TrilobitePerceptionRadius = 5;
    private const int LandPreyFleeRadius = 5;
    internal const int NautilusPerceptionRadius = 5;
    private const int SquidPerceptionRadius = 5;
    private const int SquidEggHatchRadius = 2;
    private const int SeaScorpionPerceptionRadius = 5;
    private const int MegaToadPerceptionRadius = 3;
    private const int TherapsidPerceptionRadius = 4;
    private const int MonkeyPerceptionRadius = 4;
    internal const int ToothedWhalePerceptionRadius = 7;
    internal const int BaleenWhalePerceptionRadius = 24;
    private const int ApePerceptionRadius = 6;
    internal const int ApeDefenderPerceptionRadius = ApeVillageClaimRadius;
    private const int ApeChieftainDefenderPerceptionRadius = ApePerceptionRadius;
    internal const int CrabFeedingPerceptionRadius = 5;
    private const int ApeVillageSearchRadius = 28;
    private const int ApeVillageClaimRadius = 28;
    private const int ApeVillageMinimumDistance = 12;
    private const int ApeVillageClusterRadius = 4;
    private const int ApeVillageClusterChancePercent = 80;
    private const int ApeVillageSeparationDistance = ApeVillageClaimRadius;
    private const int ApeVillageSeparationTicks = 2 * 60 * TicksPerSecond;
    private const int ApeVillageReturnChancePercent = 1;
    private const int ApeStrandedVillageJoinRadius = 8;
    private const int ApeSettlerPopulationThreshold = 100;
    private const int ApeSettlerFoodCost = 25;
    private static int ApeSettlerInitialEnergy => CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy + ApeSettlerFoodCost;
    private const int ApeSettlerCheckIntervalTicks = 60 * TicksPerSecond;
    private const int ApeSettlerChancePercent = 1;
    private const int ApeSettlerMinimumDistance = 40;
    internal const int LoneApeSailorColonistDelayTicks = 60 * TicksPerSecond;
    internal const int ApeReproductionStallTicks = 30 * TicksPerSecond;
    private const int ApeVillageBasePopulationCapacity = 5;
    private const int ApeResidentialPopulationCapacity = 3;
    internal const int ApeResidentialUnderuseTicks = 2 * 60 * TicksPerSecond;
    internal const long ApeRuinDecayTicks = 2L * SeasonSystem.TicksPerYear;
    private const int ApeFoodDistrictPopulationThreshold = 5;
    private const int ApeVillageBaseFoodCapacity = 5;
    private const int ApeFoodDistrictStorageCapacity = 10;
    private const int BarbarianVillageFoodCapacity = 50;
    // A large chance is appropriate because ape settlements are uncommon.
    private const int NaturalBarbarianVillageChancePercent = 50;
    private const int ApeInitialWood = 20;
    private const int ApeMaximumWood = 30;
    private const int ApeLumberCampWoodCapacity = ApeFoodDistrictStorageCapacity;
    private const int ApeFoodDistrictWoodCost = 5;
    private const int ApeResidentialWoodCost = 10;
    private const int ApeHarborWoodCost = 10;
    private const int ApeMilitaryDistrictWoodCost = 10;
    private const int ApeSailorWoodCost = 2;

    private const int ApeFarmFoodIntervalTicks = 15 * TicksPerSecond;
    private const int ApeSailorRecruitmentIntervalTicks = 30 * TicksPerSecond;
    private const int ApeWarriorRecruitmentIntervalTicks = 30 * TicksPerSecond;
    private const int ApeChieftainRecruitmentIntervalTicks = 30 * TicksPerSecond;
    private const int ApeSailorsPerHarbor = 4;
    private const int ApeWarriorsPerMilitaryDistrict = 4;
    private const int FirstApeMilitaryDistrictPopulation = 20;
    private const int ApeMilitaryDistrictPopulationInterval = 50;
    private const int ApeInfrastructurePopulationInterval = 150;
    internal const int WolfPerceptionRadius = 5;
    private const int WolfDenSearchRadius = 8;
    private const int NewtFreshwaterPerceptionRadius = 8;
    private const int NewtMegaToadFleeRadius = 4;
    private const int MaximumPlanktonShoveChainLength = 4;
    private const int StrandedMovementIntervalMultiplier = 4;
    private const int StrandedRecoverySearchRadius = 16;
    public const int ReproductionTruceTicks = 30 * TicksPerSecond;
    public const int CombatDamageFlashTicks = TicksPerSecond / 2;
    public const int ApeCombatFeedingCooldownTicks = 10 * TicksPerSecond;
    public const int MaximumWolfDenCharges = 5;
    public const int WolfDenChargeDecayTicks = 2 * 60 * TicksPerSecond;
    public const int ApeFoodReturnStallTicks = 30 * TicksPerSecond;
    public const int PlanktonRecoveryIntervalTicks = 15_000;
    public const int PlanktonMovementIntervalTicks = 10 * TicksPerSecond;
    public const int PlanktonFeedingIntervalTicks = 20 * TicksPerSecond;
    public const int TicksPerSecond = 20;
    public const int TileNutritionRegenerationSeconds = 480;
    public const float MinimumGroundElevation = -1f;
    public const float MaximumGroundElevation = 2f;
    public const float MinimumSeaLevel = -1f;
    public const float MaximumSeaLevel = 1f;
    public const float MegaWallElevation = MaximumSeaLevel + 0.25f;
    public const float MinimumGlobalClimateOffset = -1f;
    public const float MaximumGlobalClimateOffset = 1f;

    private static readonly GridPosition[] CardinalDirections =
    [
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1),
    ];

    private static readonly GridPosition[] MovementDirections =
    [
        .. CardinalDirections,
        new(1, 1),
        new(1, -1),
        new(-1, 1),
        new(-1, -1),
    ];

    private readonly Terrain[] _terrain;
    private readonly float[] _elevation;
    private readonly float[] _temperature;
    private readonly float[] _moisture;
    private readonly Biome[] _biomes;
    private readonly SurfaceCover[] _surfaceCovers;
    private readonly long[] _surfaceCoverUntilTicks;
    private readonly byte[] _tileNutrition;
    private readonly byte[] _depositedTileNutrition;
    // Tracks the corpse portion of ordinary deposits, without counting food twice.
    private readonly byte[] _ordinaryCarcassNutrition;
    private readonly byte[] _whaleFallNutrition;
    private readonly byte[] _tileNutritionCapacities;
    private readonly long[] _tileNutritionLastTicks;
    private readonly HashSet<GridPosition> _activeSurfaceCovers = [];
    private readonly long[] _lifeRecoveryUntilTicks;
    private readonly List<LifeRecoveryTile> _lifeRecoveryTiles = [];
    private readonly SurfaceWaterKind[] _surfaceWater;
    private readonly Dictionary<int, int> _lakeTileCounts = [];
    private readonly List<int> _lakeInspectionTiles = [];
    private readonly float[] _waterSurfaceElevations;
    private readonly RiverConnection[] _riverConnections;
    private readonly RiverConnection[] _riverOutflows;
    private readonly List<ActiveSpring> _activeSprings = [];
    private readonly List<SpringSource> _springSources = [];
    private readonly List<VolcanoActivity> _volcanoes = [];
    private readonly List<LavaFlowActivity> _lavaFlows = [];
    private readonly List<ImpactWaveActivity> _impactWaves = [];
    private System.Numerics.Vector3[]? _planetoidTileDirections;
    private readonly List<GridPosition> _additionalOceanSeeds = [];
    private readonly int[] _occupants;
    private readonly OccupancyMap _occupancy;
    private CritterId[] _critterIds;
    private readonly Dictionary<int, int> _critterIndicesById = [];
    private readonly Dictionary<int, int> _wolfDenHomes = [];
    private readonly Dictionary<int, int> _wolfDenTargets = [];
    private readonly Dictionary<int, int> _wolfDenCharges = [];
    private readonly Dictionary<int, long> _wolfDenNextDecayTicks = [];
    private readonly HashSet<int> _teleporters = [];
    private readonly Dictionary<int, ApeStructureKind> _apeStructures = [];
    private readonly Dictionary<int, int> _apeAuxiliaryVillages = [];
    private readonly Dictionary<int, int> _apeVillageHomes = [];
    private readonly Dictionary<int, int> _apeVillageTargets = [];
    private readonly Dictionary<int, (int OriginVillageTile, int TargetVillageTile)> _apeSettlerTargets = [];
    private readonly HashSet<int> _apeFixedSettlerDestinations = [];
    private readonly Dictionary<int, (int TargetVillageTile, Queue<int> Tiles)> _apeSettlerPaths = [];
    private readonly Dictionary<int, (int VillageTile, Queue<int> Tiles)> _apeSailorReturnPaths = [];
    private readonly Dictionary<int, (int VillageTile, GridPosition Position, long SinceTick)> _apeReproductionStalls = [];
    private readonly Dictionary<int, (int VillageTile, long SinceTick)> _apeVillageSeparationSinceTicks = [];
    private readonly Dictionary<int, (int TargetTile, Queue<int> Tiles)> _apeWorkerPaths = [];
    // Scratch storage is world-local: simulation path searches run sequentially.
    // Visit generations avoid clearing every map tile for each local search.
    private int[]? _apePathParents;
    private int[]? _apePathSteps;
    private int[]? _apePathVisits;
    private int _apePathGeneration;
    private readonly PriorityQueue<(int Tile, int Steps), (int Estimate, int Order)> _apePathFrontier = new();
    private readonly Stack<int> _apePathReverse = new();
    private readonly Dictionary<int, int> _apeVillageFood = [];
    private readonly Dictionary<int, int> _apeVillageWood = [];
    private readonly Dictionary<int, int> _apeVillageIds = [];
    // Barbarian camps reuse the Village structure and placement rules, but not
    // the ordinary village lifecycle.
    private readonly HashSet<int> _barbarianVillageTiles = [];
    private readonly Dictionary<int, int> _apeCarriedFood = [];
    private readonly Dictionary<int, (int BestDistance, long LastProgressTick)>
        _apeFoodReturnProgress = [];
    private readonly Dictionary<int, long> _apeStructureNextActionTicks = [];
    private readonly Dictionary<int, long> _apeFoodDistrictInactiveSinceTicks = [];
    private readonly Dictionary<int, long> _apeResidentialUnderusedSinceTicks = [];
    private readonly Dictionary<int, long> _apeRuinDecayTicks = [];
    private readonly Dictionary<int, long> _loneApeSailorSinceTicks = [];
    private readonly Dictionary<int, (CritterSpecies ParentSpecies, long UntilTick)>
        _reproductionTruces = [];
    private readonly HashSet<int> _lethallyDisplacedCritterIds = [];
    private CritterSpecies[] _species;
    private GridPosition[] _positions;
    private long[] _nextMovementTicks;
    private int[] _energy;
    private long[] _nextMetabolismTicks;
    private int[] _preyTargets;
    private long[] _damageFlashUntilTicks;
    private bool[] _sicknessDamageFlashes;
    private readonly Dictionary<int, long> _apeFeedingBlockedUntilTicks = [];
    private readonly int[] _speciesCounts = new int[Enum.GetValues<CritterSpecies>().Length];
    private ulong _randomState;
    private long _nextPlanktonRecoveryTick = long.MaxValue;
    private long _nextApeRuinDecayTick = long.MaxValue;
    private int _nextCritterId = 1;
    private int _nextApeVillageId = 1;
    private int _count;

    public SimulationWorld(int width, int height, Terrain defaultTerrain, ulong seed = 1,bool surfaceFree=false)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Width = width;
        Height = height;
        Seed = seed == 0 ? 1 : seed;
        IsGasGiant=surfaceFree;
        _occupancy=new OccupancyMap(this);
        _terrain = new Terrain[surfaceFree?0:checked(width * height)];
        Array.Fill(_terrain, defaultTerrain);
        _elevation = new float[_terrain.Length];
        _temperature = new float[_terrain.Length];
        _moisture = new float[_terrain.Length];
        _biomes = new Biome[_terrain.Length];
        _surfaceCovers = new SurfaceCover[_terrain.Length];
        _surfaceCoverUntilTicks = new long[_terrain.Length];
        _tileNutrition = new byte[_terrain.Length];
        _depositedTileNutrition = new byte[_terrain.Length];
        _ordinaryCarcassNutrition = new byte[_terrain.Length];
        _whaleFallNutrition = new byte[_terrain.Length];
        _tileNutritionCapacities = new byte[_terrain.Length];
        _tileNutritionLastTicks = new long[_terrain.Length];
        Array.Fill(_tileNutritionLastTicks, -1);
        _lifeRecoveryUntilTicks = new long[_terrain.Length];
        _surfaceWater = new SurfaceWaterKind[_terrain.Length];
        _waterSurfaceElevations = new float[_terrain.Length];
        Array.Fill(_waterSurfaceElevations, float.NaN);
        _riverConnections = new RiverConnection[_terrain.Length];
        _riverOutflows = new RiverConnection[_terrain.Length];
        _occupants = new int[_terrain.Length];
        Array.Fill(_occupants, -1);
        _critterIds = new CritterId[_terrain.Length];
        _species = new CritterSpecies[_terrain.Length];
        _positions = new GridPosition[_terrain.Length];
        _nextMovementTicks = new long[_terrain.Length];
        _slowApeMovementScheduled = new bool[_terrain.Length];
        _energy = new int[_terrain.Length];
        _nextMetabolismTicks = new long[_terrain.Length];
        _preyTargets = new int[_terrain.Length];
        Array.Fill(_preyTargets, -1);
        _damageFlashUntilTicks = new long[_terrain.Length];
        _sicknessDamageFlashes = new bool[_terrain.Length];
        _radiationDamageFlashes = new bool[_terrain.Length];
        _radiationExposureTicks = new int[_terrain.Length];
        _atmosphereExposureTicks = new int[_terrain.Length];
        _atmosphereDamageFlashes = new bool[_terrain.Length];
        _randomState = Seed;
        OceanSeed = new GridPosition(width / 2, height / 2);
    }

    public bool IsGasGiant {get;}
    public bool HasSurface=>!IsGasGiant;
    public int StoredSurfaceTileCount=>_terrain.Length;
    public const float GasGiantNavigationHeight=8.92f;
    public const float GasGiantLayerElevation=(GasGiantNavigationHeight-0.25f)/4-1;
    public int Width { get; }

    public int Height { get; }

    public ulong Seed { get; private set; }

    public WorldBody Body { get; internal set; }
    public bool IsShellWorld { get; internal set; }
    public bool IsRingHabitat => Body is WorldBody.RingWorld or WorldBody.ONeillCylinder;
    /// <summary>Reports changes to terrain mesh inputs. A null position invalidates the whole map.</summary>
    public event Action<GridPosition?>? TerrainGeometryChanged;

    private AtmosphereKind _atmosphere=AtmosphereKind.Normal;
    public AtmosphereKind Atmosphere {get=>IsGasGiant?AtmosphereKind.Thick:_atmosphere;internal set=>_atmosphere=IsGasGiant?AtmosphereKind.Thick:value;}
    public bool HasOceans { get; internal set; } = true;

    public long Tick { get; private set; }

    public long SeasonTick { get; internal set; }
    internal double? OrbitalSeasonPhase { get; set; }
    internal double OrbitalSeasonPeriodSeconds { get; set; } = SeasonSystem.CycleSeconds;

    public long Year => Tick / SeasonSystem.TicksPerYear;

    /// <summary>The absolute elevation of the globally connected ocean surface.</summary>
    public float SeaLevel { get; internal set; }

    /// <summary>The primary, movable saltwater source; additional sources are preserved separately.</summary>
    public GridPosition OceanSeed { get; internal set; }

    public IReadOnlyList<GridPosition> AdditionalOceanSeeds => _additionalOceanSeeds;

    public float GlobalTemperatureOffset { get; internal set; }
    public float? UniformClimateTemperature { get; internal set; }

    public float GlobalMoistureOffset { get; internal set; }

    public bool SeasonsEnabled { get; internal set; } = true;

    public bool NaturalEventsEnabled { get; internal set; } = true;

    /// <summary>Optional presentation hook; the launcher applies the impact when the meteor arrives.</summary>
    public Action<GridPosition, float>? NaturalMeteorLauncher { get; set; }
    public Action<GridPosition, GridPosition, int>? VolcanicShotLauncher { get; set; }

    internal List<VolcanicShot> VolcanicShots { get; } = [];
    public Action<GridPosition, GridPosition, int, float>? ImpactFragmentLauncher { get; set; }
    internal List<ImpactFragmentActivity> ImpactFragments { get; } = [];

    internal bool NaturalSpringUpliftEnabled { get; set; } = true;
    public bool NaturalSpringsEnabled { get; internal set; } = true;

    private LifeLevel _lifeLevel=LifeLevel.Complex;
    public LifeLevel LifeLevel { get=>IsGasGiant?LifeLevel.Sterile:AtmosphereSettings.AllowedLife(Atmosphere,_lifeLevel,MoistureLevel); internal set=>_lifeLevel=IsGasGiant?LifeLevel.Sterile:AtmosphereSettings.AllowedLife(Atmosphere,value,MoistureLevel); }
    public bool LifeEnabled { get=>LifeLevel is not LifeLevel.Sterile; internal set=>LifeLevel=value?LifeLevel.Complex:LifeLevel.Sterile; }

    public int EvolutionChanceSteps { get; private set; } = CritterEvolution.DefaultChanceSteps;

    /// <summary>Allows monkeys to evolve into apes; existing and manually placed apes are unaffected.</summary>
    public bool SentienceEnabled { get; set; } = true;

    public float EvolutionChancePercent =>
        EvolutionChanceSteps / (float)CritterEvolution.ChanceStepsPerPercent;

    internal long NextNaturalEventTick { get; set; } = 6 * 60 * TicksPerSecond;

    public int CritterCount => _count;

    public int GetCritterCount(CritterSpecies species) => _speciesCounts[(int)species];

    public bool PlanktonRecoveryEnabled { get; private set; }

    public int ActiveSpringCount => _activeSprings.Count;

    public int RiverCount => _springSources.Count;

    public int VolcanoCount => _volcanoes.Count;

    public int ActiveLavaFlowCount => _lavaFlows.Count;

    public int ActiveImpactWaveCount => _impactWaves.Count;

    public int WolfDenCount => _wolfDenCharges.Count;

    public int TeleporterCount => _teleporters.Count;
    public IEnumerable<GridPosition> TeleporterPositions=>_teleporters.Select(GetPosition);

    public int ApeVillageCount => _apeStructures.Count(pair => pair.Value is ApeStructureKind.Village);

    public SpringResult? LastCompletedSpring { get; internal set; }

    public bool Contains(GridPosition position) =>
        position.X >= 0 && position.X < Width && position.Y >= 0 && position.Y < Height;

    public Terrain GetTerrain(GridPosition position) => IsGasGiant?Terrain.Atmosphere:_terrain[GetIndex(position)];

    /// <summary>Returns absolute ground elevation. Compare with <see cref="SeaLevel"/> for water depth.</summary>
    public float GetElevation(GridPosition position) => IsGasGiant?GasGiantLayerElevation:_elevation[GetIndex(position)];

    /// <summary>Returns temperature from zero (freezing) to one (hot climate), or 1.2 for lava.</summary>
    public float GetTemperature(GridPosition position)
    {
        if(IsGasGiant)return MagicTemperature(GetIndex(position),WorldTemperatureSettings.Uniform(EffectiveTemperature));
        var index = GetIndex(position);
        return MagicTemperature(index, IsMoltenTile(position) || _surfaceCovers[index] is SurfaceCover.Lava ? ClimateSystem.LavaTemperature : _temperature[index]);
    }

    /// <summary>Changes whenever a climate field value changes, including within a climate band.</summary>
    public long ClimateRevision { get; private set; }

    public TemperatureBand GetTemperatureBand(GridPosition position) =>
        ClimateSystem.ClassifyTemperature(GetTemperature(position));

    /// <summary>Returns normalized moisture, from zero (arid) to one (saturated).</summary>
    public float GetMoisture(GridPosition position) => IsGasGiant?0:_moisture[GetIndex(position)];

    public MoistureBand GetMoistureBand(GridPosition position) =>
        ClimateSystem.ClassifyMoisture(GetMoisture(position));

    public Biome GetBiome(GridPosition position) => IsGasGiant?Biome.None:
        IsIceBroken(position) && _surfaceWater[GetIndex(position)] is SurfaceWaterKind.FreshwaterLake &&
            _biomes[GetIndex(position)] is Biome.Arctic or Biome.FrozenLake?Biome.Lake:_biomes[GetIndex(position)];

    public SurfaceCover GetSurfaceCover(GridPosition position) => IsGasGiant?SurfaceCover.None:IsMoltenTile(position) ? SurfaceCover.Lava : _surfaceCovers[GetIndex(position)];

    public int? GetWolfDenCharges(GridPosition position) =>
        _wolfDenCharges.TryGetValue(GetIndex(position), out var charges) ? charges : null;

    public bool HasTeleporter(GridPosition position) =>
        Contains(position) && _teleporters.Contains(GetIndex(position));

    public ApeStructureKind? GetApeStructure(GridPosition position) =>
        _apeStructures.TryGetValue(GetIndex(position), out var structure) ? structure : null;

    /// <summary>Returns the village that owns an Ape structure, including the village itself.</summary>
    public GridPosition? GetApeStructureVillage(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_apeStructures.TryGetValue(tileIndex, out var structure))
        {
            return null;
        }

        var villageTile = structure is ApeStructureKind.Village
            ? tileIndex
            : _apeAuxiliaryVillages.TryGetValue(tileIndex, out var ownerTile)
                ? ownerTile
                : -1;
        return villageTile >= 0
            ? new GridPosition(villageTile % Width, villageTile / Width)
            : null;
    }

    /// <summary>Returns the stable, world-local identity of a village or its owned structure.</summary>
    public int? GetApeVillageId(GridPosition position)
    {
        var village = GetApeStructureVillage(position);
        return village is { } villagePosition &&
            _apeVillageIds.TryGetValue(GetIndex(villagePosition), out var villageId)
                ? villageId
                : null;
    }

    public int GetApeVillageResidentCount(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        return GetApeVillageResidentCountByTile(tileIndex);
    }

    public int GetApeVillageSailorCount(GridPosition position)
    {
        var villageTile = GetIndex(position);
        return _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            _species[residentIndex] is CritterSpecies.ApeSailor);
    }

    public int GetApeVillageWarriorCount(GridPosition position)
    {
        var villageTile = GetIndex(position);
        return _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            IsApeMilitary(_species[residentIndex]));
    }

    public int GetApeVillageChieftainCount(GridPosition position)
    {
        var villageTile = GetIndex(position);
        return _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            _species[residentIndex] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen);
    }

    public int GetApeVillageCivilianCount(GridPosition position)
    {
        var villageTile = GetIndex(position);
        return _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            (_species[residentIndex] is CritterSpecies.Ape or CritterSpecies.ApeFarmer or
                CritterSpecies.ApeScholar or CritterSpecies.ApeLumberjack ||
                IsLivingApe(_species[residentIndex]) && _plagues.ContainsKey(pair.Key)));
    }

    public int GetApeVillagePopulationCapacity(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        return _apeStructures.TryGetValue(tileIndex, out var structure) &&
            structure is ApeStructureKind.Village
                ? GetApeVillageDisplayedPopulationCapacityByTile(tileIndex)
                : 0;
    }

    /// <summary>All housing, including temporary shanties; population displays use permanent capacity or the camp limit.</summary>
    public int GetApeVillageHousingCapacity(GridPosition position) =>
        GetApeStructure(position) is ApeStructureKind.Village ? GetApeVillagePopulationCapacityByTile(GetIndex(position)) : 0;

    public int GetApeVillageFood(GridPosition position) =>
        _apeVillageFood.TryGetValue(GetIndex(position), out var food) ? food : 0;

    public int GetApeVillageFoodCapacity(GridPosition position)
    {
        var villageTile = GetIndex(position);
        return HasResourceStorage(villageTile)
                ? GetApeVillageFoodCapacityByTile(villageTile)
                : 0;
    }

    public int GetApeVillageWood(GridPosition position) =>
        _apeVillageWood.TryGetValue(GetIndex(position), out var wood) ? wood : 0;

    public bool IsBarbarianVillage(GridPosition position) =>
        _barbarianVillageTiles.Contains(GetIndex(position));

    public int[] GetBarbarianPopulationBySpecies()
    {
        var counts = new int[_speciesCounts.Length];
        foreach (var (id, village) in _apeVillageHomes)
            if (_barbarianVillageTiles.Contains(village) && _critterIndicesById.TryGetValue(id, out var index))
                counts[(int)_species[index]]++;
        return counts;
    }

    public int NonBarbarianApeCount
    {
        get
        {
            static bool CountsAsApe(CritterSpecies species) => IsLivingApe(species) ||
                species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor;
            var count = 0;
            for (var species = 0; species < _speciesCounts.Length; species++)
                if (CountsAsApe((CritterSpecies)species))
                    count += _speciesCounts[species];
            foreach (var (id, village) in _apeVillageHomes)
                if (_barbarianVillageTiles.Contains(village) && _critterIndicesById.TryGetValue(id, out var index) &&
                    CountsAsApe(_species[index]))
                    count--;
            return count;
        }
    }

    public bool IsBarbarianApe(CritterId critterId) =>
        _critterIndicesById.TryGetValue(critterId.Value, out var critterIndex) &&
        IsBarbarianApe(critterIndex);

    public int GetCritterCombatDamage(CritterId critterId) =>
        _critterIndicesById.TryGetValue(critterId.Value, out var critterIndex) &&
        (CanCritterFight(_species[critterIndex]) || _species[critterIndex] is CritterSpecies.Jellyfish)
            ? GetCombatDamage(critterIndex)
            : 0;

    public GridPosition? GetApeHomeVillage(CritterId critterId) =>
        _apeVillageHomes.TryGetValue(critterId.Value, out var villageTile)
            ? GetPosition(villageTile)
            : GetApeTraderMarket(critterId) is { } market
                ? GetApeStructureVillage(market)
                : null;

    public int GetApeVillageWoodCapacity(GridPosition position) =>
        HasResourceStorage(GetIndex(position))
                ? GetApeVillageWoodCapacityByTile(GetIndex(position))
                : 0;

    internal void StoreApeVillageFood(GridPosition position, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var villageTile = GetIndex(position);
        if (!_apeStructures.TryGetValue(villageTile, out var structure) ||
            structure is not ApeStructureKind.Village)
        {
            throw new InvalidOperationException($"Tile {position} is not an Ape Village.");
        }
        AddApeVillageFood(villageTile, amount);
    }

    public int GetApeCarriedFood(CritterId apeId) =>
        _apeCarriedFood.TryGetValue(apeId.Value, out var food) ? food : 0;

    public int GetTileNutrition(GridPosition position)
    {
        if(IsGasGiant)return 0;
        var tileIndex = GetIndex(position);
        RefreshTileNutrition(tileIndex);
        return _tileNutrition[tileIndex] + _depositedTileNutrition[tileIndex] + _whaleFallNutrition[tileIndex];
    }

    public int GetTileNutritionCapacity(GridPosition position) =>
        IsGasGiant?0:CalculateTileNutritionCapacity(GetIndex(position));

    public int GetWhaleFallNutrition(GridPosition position) =>
        IsGasGiant?0:_whaleFallNutrition[GetIndex(position)];

    public int GetCarcassNutrition(GridPosition position)
    {
        if(IsGasGiant)return 0;
        var tile=GetIndex(position);
        return Math.Min(_ordinaryCarcassNutrition[tile],_depositedTileNutrition[tile])+_whaleFallNutrition[tile];
    }

    private void DepositOrdinaryCarcass(int tile,int amount)
    {
        var before=_depositedTileNutrition[tile];AddTileNutrition(tile,amount);
        _ordinaryCarcassNutrition[tile]=(byte)Math.Min(byte.MaxValue,
            _ordinaryCarcassNutrition[tile]+_depositedTileNutrition[tile]-before);
    }

    private void DepositWhaleFall(int tile,int amount)
    {
        if(amount<=0)return;
        _shipwrecks.Remove(tile);
        _whaleFallNutrition[tile] = (byte)Math.Min(byte.MaxValue, _whaleFallNutrition[tile] + amount);
    }

    internal bool TryAssignApeToVillage(CritterId apeId, GridPosition villagePosition)
    {
        var villageTile = GetIndex(villagePosition);
        if (!_critterIndicesById.TryGetValue(apeId.Value, out var apeIndex) ||
            _species[apeIndex] is not (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) ||
            !_apeStructures.TryGetValue(villageTile, out var structure) ||
            structure is not ApeStructureKind.Village || !CanJoinApeVillage(apeId.Value, villageTile))
        {
            return false;
        }

        SetApeVillageHome(apeId.Value, villageTile);
        _apeVillageTargets.Remove(apeId.Value);
        return true;
    }

    public int GetWolfDenAssociatedWolfCount(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        bool Alive(int id) => _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.Wolf;
        return _wolfDenHomes.Count(pair => pair.Value == tileIndex && Alive(pair.Key)) +
            _wolfDenTargets.Count(pair => pair.Value == tileIndex && Alive(pair.Key) &&
                _wolfDenHomes.GetValueOrDefault(pair.Key, -1) != tileIndex);
    }

    public bool TryPlaceWolfDen(GridPosition position)
        => TryCreateWolfDen(position, initialCharges: 1);

    public bool TryPlaceTeleporter(GridPosition position)
    {
        if (!Contains(position))
        {
            return false;
        }

        var tileIndex = GetIndex(position);
        if (!CanPlaceTeleporter(position, tileIndex))
            return false;

        _destroyedTeleporterTiles.Remove(tileIndex);
        var added = _teleporters.Add(tileIndex);
        if (added) InvalidateTransportNetwork();
        return added;
    }

    private bool CanPlaceTeleporter(GridPosition position, int tileIndex) =>
        !_necropolisOwners.ContainsKey(tileIndex) &&
        !_teleporters.Contains(tileIndex) && _occupancy[tileIndex] < 0 &&
        (IsGasGiant || _terrain[tileIndex] is not Terrain.MegaWall &&
        _surfaceCovers[tileIndex] is SurfaceCover.None) &&
        !_terraformBuildings.ContainsKey(position) &&
        !_wolfDenCharges.ContainsKey(tileIndex) && !_megaSpiderWebFood.ContainsKey(tileIndex) &&
        !_apeStructures.ContainsKey(tileIndex) &&
        !_volcanoes.Any(volcano => volcano.Position == position);

    public bool RemoveTeleporterAt(GridPosition position)
    {
        if (!Contains(position) || !_teleporters.Remove(GetIndex(position)))
            return false;
        if (IsRingHabitat || Body is WorldBody.Nexus)
            _destroyedTeleporterTiles.Add(GetIndex(position));
        InvalidateTransportNetwork();
        return true;
    }

    private bool TryCreateWolfDen(GridPosition position, int initialCharges)
    {
        if (!Contains(position))
        {
            return false;
        }
        var tileIndex = GetIndex(position);
        if (!HasWolfDenSpacing(tileIndex) || _necropolisOwners.ContainsKey(tileIndex) || _wolfDenCharges.ContainsKey(tileIndex) || _megaSpiderWebFood.ContainsKey(tileIndex) ||
            _teleporters.Contains(tileIndex) ||
            _apeStructures.ContainsKey(tileIndex) ||
            _terrain[tileIndex] is Terrain.Shallows ||
            !CanLiveOn(CritterSpecies.Wolf, tileIndex))
        {
            return false;
        }

        _wolfDenCharges.Add(tileIndex, initialCharges);
        _wolfDenNextDecayTicks[tileIndex] = Tick + WolfDenChargeDecayTicks;
        return true;
    }

    public VolcanoSnapshot GetVolcano(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= _volcanoes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var volcano = _volcanoes[index];
        return new VolcanoSnapshot(volcano.Position, volcano.State);
    }

    public VolcanoState? GetVolcanoState(GridPosition position)
    {
        var volcano = _volcanoes.FirstOrDefault(candidate => candidate.Position == position);
        return volcano?.State;
    }

    public ImpactWaveSnapshot GetImpactWave(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= _impactWaves.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var wave = _impactWaves[index];
        return new ImpactWaveSnapshot(
            wave.Center,
            wave.CurrentRadius,
            wave.MaximumRadius,
            wave.Magnitude,
            wave.Kind) { IsComet = wave.IsComet };
    }

    public SurfaceWaterKind GetSurfaceWater(GridPosition position) =>
        IsGasGiant?SurfaceWaterKind.None:_surfaceWater[GetIndex(position)];

    /// <summary>
    /// Counts the cardinally connected lake under a tile, including frozen lakes
    /// and horizontal wrap. Rivers never join separate lakes for this query.
    /// </summary>
    public int GetLakeTileCount(GridPosition position)
    {
        if(IsGasGiant)return 0;
        var start = GetIndex(position);
        if (_surfaceWater[start] is not SurfaceWaterKind.FreshwaterLake)
        {
            return 0;
        }
        if (_lakeTileCounts.TryGetValue(start, out var count))
        {
            return count;
        }

        // Cache every tile in the component so moving the pointer across a large
        // lake does not flood-fill it again on every rendered frame.
        _lakeInspectionTiles.Clear();
        Visit(start);
        for (var cursor = 0; cursor < _lakeInspectionTiles.Count; cursor++)
        {
            var current = GetPosition(_lakeInspectionTiles[cursor]);
            foreach (var direction in CardinalDirections)
            {
                var y = OffsetTile(current, direction).Y;
                if (y >= 0 && y < Height)
                {
                    Visit(GetIndex(OffsetTile(current, direction)));
                }
            }
        }
        count = _lakeInspectionTiles.Count;
        foreach (var tile in _lakeInspectionTiles)
        {
            _lakeTileCounts[tile] = count;
        }
        return count;

        void Visit(int tile)
        {
            if (_surfaceWater[tile] is SurfaceWaterKind.FreshwaterLake &&
                _lakeTileCounts.TryAdd(tile, 0))
            {
                _lakeInspectionTiles.Add(tile);
            }
        }
    }

    public float? GetWaterSurfaceElevation(GridPosition position)
    {
        if(IsGasGiant)return null;
        if (GetTerrain(position) is Terrain.Glacier && GetSurfaceTerrain(position) is not Terrain.Glacier)
            return SeaLevel;
        var elevation = _waterSurfaceElevations[GetIndex(position)];
        return float.IsNaN(elevation) ? null : elevation;
    }

    public float GetWaterDepth(GridPosition position)
    {
        var surface = GetWaterSurfaceElevation(position);
        return surface is null ? 0 : Math.Max(0, surface.Value - GetElevation(position));
    }

    public RiverConnection GetRiverConnections(GridPosition position) =>
        IsGasGiant?RiverConnection.None:_riverConnections[GetIndex(position)];

    public RiverConnection GetRiverOutflows(GridPosition position) =>
        IsGasGiant?RiverConnection.None:_riverOutflows[GetIndex(position)];

    public bool IsOccupied(GridPosition position) => _occupancy[GetIndex(position)] >= 0;

    public void SetTerrain(GridPosition position, Terrain terrain)
        => SetTerrain(position, terrain, validateApeStructure: true);

    internal void SetClimateTerrain(GridPosition position, Terrain terrain)
        => SetTerrain(position, terrain, validateApeStructure: false);

    private void SetTerrain(
        GridPosition position,
        Terrain terrain,
        bool validateApeStructure)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        if (_terrain[index] != terrain)
        {
            InvalidateTransportNetwork();
            _terrain[index] = terrain;
            if (terrain is Terrain.Mountain)
                _whaleFallNutrition[index] = 0;
            if (terrain is Terrain.MegaWall)
            {
                ClearMegaWallFreshwater(position, index);
                RemoveTeleporterAt(position);
                var occupant = _occupancy[index];
                if (occupant >= 0 && !CanOccupyMegaWall(_species[occupant], index))
                    RemoveCritterAt(position);
            }
            TerrainGeometryChanged?.Invoke(position);
            if (validateApeStructure)
            {
                RemoveInvalidApeStructureAt(position);
            }
            RemoveInvalidMegaSpiderWebAt(position);
        }
    }

    internal void SetElevation(GridPosition position, float elevation)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        var height = Math.Clamp(elevation, MinimumGroundElevation, MaximumGroundElevation);
        if (_elevation[index] == height) return;
        _elevation[index] = height;
        TerrainGeometryChanged?.Invoke(position);
    }

    internal void SetStructuralTerrain(
        GridPosition position,
        Terrain terrain,
        float elevation)
    {
        var index = GetIndex(position);
        InvalidateTransportNetwork();
        var geometryChanged = _terrain[index] != terrain || _elevation[index] != elevation ||
            _surfaceCovers[index] is not SurfaceCover.None;
        _terrain[index] = terrain;
        _elevation[index] = elevation;
        _surfaceCovers[index] = SurfaceCover.None;
        if (terrain is Terrain.MegaWall)
            ClearMegaWallFreshwater(position, index);
        if (geometryChanged)
            TerrainGeometryChanged?.Invoke(position);
        _surfaceCoverUntilTicks[index] = 0;
        _activeSurfaceCovers.Remove(position);
        RemoveWolfDenAt(position);
        RemoveNecropolisAt(position);
        RemoveMegaSpiderWebAt(position);
        RemoveTeleporterAt(position);
        RemoveApeStructureAt(position);
        var occupant = _occupancy[index];
        // Wall rebuilds must preserve flying drones stationed at the fabricator.
        // Empty structural tiles must not run the defensive population scan in
        // RemoveCritterAt: Nexus has hundreds of thousands of exterior wall tiles.
        if (occupant >= 0 &&
            (terrain is not Terrain.MegaWall || _species[occupant] is not CritterSpecies.Custodian))
            RemoveCritterAt(position);
    }

    internal void SetTemperature(GridPosition position, float temperature)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        var previous = _temperature[index];
        _temperature[index] = Math.Clamp(temperature,0,FloatingPlatforms is not null || EffectiveTemperature is TemperatureBand.Infernal?ClimateSystem.LavaTemperature:1);
        if(previous!=_temperature[index] &&
            (previous>=ClimateSystem.FreezingThreshold || _temperature[index]>=ClimateSystem.FreezingThreshold))
            UpdateGlacierMeltForTemperature(position);
        if (previous != _temperature[index]) ClimateRevision++;
        if (_surfaceWater[index] is SurfaceWaterKind.FreshwaterLake &&
            (previous < ClimateSystem.FreezingThreshold) != (_temperature[index] < ClimateSystem.FreezingThreshold))
            SetBiome(position, _biomes[index]);
        if (TerrainGeometryChanged is { } changed &&
            ClimateSystem.ClassifyTemperature(previous) != ClimateSystem.ClassifyTemperature(_temperature[index]))
            changed(position);
    }

    internal void SetMoisture(GridPosition position, float moisture)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        var value = Math.Clamp(moisture, 0, 1);
        if (_moisture[index] == value) return;
        _moisture[index] = value;
        ClimateRevision++;
    }

    internal void SetBiome(GridPosition position, Biome biome)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        if(LifeLevel is not LifeLevel.Complex && !LifeSystem.SupportsNonlivingBiome(this,biome))biome=Biome.None;
        if (_surfaceCovers[index] is not SurfaceCover.Stone)
            biome = _surfaceWater[index] switch
            {
                SurfaceWaterKind.River => Biome.River,
                SurfaceWaterKind.FreshwaterLake => GetTemperatureBand(position) is TemperatureBand.Freezing
                    ? Biome.FrozenLake : Biome.Lake,
                _ => biome,
            };
        biome=RadiationSystem.FilterBiome(this,position,biome);
        var previousBiome = _biomes[index];
        if (previousBiome == biome)
        {
            return;
        }

        _biomes[index] = biome;
        TerrainGeometryChanged?.Invoke(position);
        InvalidateTransportNetwork();
        RemoveInvalidApeStructureAt(position);
        RemoveInvalidMegaSpiderWebAt(position);
    }

    internal long GetSurfaceCoverUntilTick(GridPosition position) =>
        _surfaceCoverUntilTicks[GetIndex(position)];

    internal void SetSurfaceCover(GridPosition position, SurfaceCover cover, long untilTick)
    {
        if(IsGasGiant)return;
        var index = GetIndex(position);
        var previousCover = _surfaceCovers[index];
        _surfaceCovers[index] = cover;
        if (previousCover != cover)
        {
            InvalidateTransportNetwork();
            TerrainGeometryChanged?.Invoke(position);
        }
        _surfaceCoverUntilTicks[index] = untilTick;
        if (cover is SurfaceCover.None)
        {
            _activeSurfaceCovers.Remove(position);
        }
        else
        {
            _activeSurfaceCovers.Add(position);
        }

        if (cover is SurfaceCover.Lava or SurfaceCover.Stone)
        {
            if (cover is SurfaceCover.Lava)
                KillSandwormAt(position);
            RemoveWolfDenAt(position);
            RemoveMegaSpiderWebAt(position);
            RemoveTeleporterAt(position);
            RemoveApeStructureAt(position);
        }

        if (cover is SurfaceCover.Stone)
        {
            _biomes[index] = Biome.None;
        }
        else if (cover is SurfaceCover.None && previousCover is SurfaceCover.Stone)
        {
            ClimateSystem.RebuildBiomeAt(this, position);
        }
    }

    internal void SetSurfaceWater(GridPosition position, SurfaceWaterKind water)
    {
        var index = GetIndex(position);
        if (_surfaceWater[index] != water &&
            (water is SurfaceWaterKind.None || _terrain[index] is not Terrain.MegaWall))
        {
            InvalidateTransportNetwork();
            if (_surfaceWater[index] is SurfaceWaterKind.FreshwaterLake ||
                water is SurfaceWaterKind.FreshwaterLake)
            {
                _lakeTileCounts.Clear();
            }
            _surfaceWater[index] = water;
            var previousBiome = _biomes[index];
            ClimateSystem.RebuildBiomeAt(this, position);
            // A biome change already reports this tile's geometry change.
            if (_biomes[index] == previousBiome) TerrainGeometryChanged?.Invoke(position);
            RemoveInvalidApeStructureAt(position);
            RemoveInvalidMegaSpiderWebAt(position);
        }
    }

    internal void SetWaterSurfaceElevation(GridPosition position, float? elevation)
    {
        var index = GetIndex(position);
        var surface = _terrain[index] is Terrain.MegaWall ? float.NaN : elevation ?? float.NaN;
        if (_waterSurfaceElevations[index].Equals(surface)) return;
        _waterSurfaceElevations[index] = surface;
        TerrainGeometryChanged?.Invoke(position);
    }

    internal void AddRiverConnection(GridPosition position, RiverConnection connection, bool downstream)
    {
        var index = GetIndex(position);
        var previousConnections = _riverConnections[index];
        if (downstream && (_riverConnections[index] & connection) == 0)
            _riverOutflows[index] |= connection;
        _riverConnections[index] |= connection;
        if (_riverConnections[index] != previousConnections) TerrainGeometryChanged?.Invoke(position);
    }

    private void ClearMegaWallFreshwater(GridPosition position, int index)
    {
        var connections = _riverConnections[index];
        if (connections is not RiverConnection.None)
        {
            var directions = Hydrology.FlowDirections;
            for (var direction = 0; direction < directions.Length; direction++)
            {
                if ((connections & (RiverConnection)(1 << direction)) == 0)
                    continue;

                var neighbor = OffsetTile(position, directions[direction]);
                if (!Contains(neighbor))
                    continue;

                var reverse = Hydrology.ConnectionBetween(this, neighbor, position);
                var neighborIndex = GetIndex(neighbor);
                _riverConnections[neighborIndex] &= ~reverse;
                _riverOutflows[neighborIndex] &= ~reverse;
                TerrainGeometryChanged?.Invoke(neighbor);
            }
        }
        ClearFreshwaterForTerrainRebuild(position);
    }

    internal void ClearFreshwaterForTerrainRebuild(GridPosition position, bool keepRiverInlets = false)
    {
        var index = GetIndex(position);
        var geometryChanged = _surfaceWater[index] is not SurfaceWaterKind.None ||
            !float.IsNaN(_waterSurfaceElevations[index]);
        if (_surfaceWater[index] is not SurfaceWaterKind.None)
            InvalidateTransportNetwork();
        if (_surfaceWater[index] is SurfaceWaterKind.FreshwaterLake)
        {
            _lakeTileCounts.Clear();
        }
        _surfaceWater[index] = SurfaceWaterKind.None;
        _waterSurfaceElevations[index] = float.NaN;
        _riverConnections[index] = keepRiverInlets
            ? _riverConnections[index] & ~_riverOutflows[index]
            : RiverConnection.None;
        _riverOutflows[index] = RiverConnection.None;
        if(_biomes[index] is Biome.River or Biome.Lake or Biome.FrozenLake)
        {
            // Hydrology metadata cannot wait for gradual land-biome recovery.
            _biomes[index]=ClimateSystem.GetClimateBiome(this,position);
            _climateBiomeChanges.Remove(index);geometryChanged=true;
        }
        if (geometryChanged)
            TerrainGeometryChanged?.Invoke(position);
        // The caller validates structures once final coastlines are available.
    }

    internal List<ActiveSpring> ActiveSprings => _activeSprings;

    public IReadOnlyList<SpringSource> SpringSources => _springSources;

    internal HashSet<GridPosition> ActiveSurfaceCovers => _activeSurfaceCovers;

    internal List<LifeRecoveryTile> LifeRecoveryTiles => _lifeRecoveryTiles;

    internal int LifeRecoveryIndex { get; set; }

    internal bool IsLifeRecoveryPending(GridPosition position) =>
        _lifeRecoveryUntilTicks[GetIndex(position)] > 0;

    internal void SetLifeRecovery(GridPosition position, long untilTick) =>
        _lifeRecoveryUntilTicks[GetIndex(position)] = untilTick;

    internal void ClearLifeRecoveryAt(GridPosition position) =>
        _lifeRecoveryUntilTicks[GetIndex(position)] = 0;

    internal void ClearLifeRecovery()
    {
        Array.Clear(_lifeRecoveryUntilTicks);
        _lifeRecoveryTiles.Clear();
        LifeRecoveryIndex = 0;
    }

    internal List<VolcanoActivity> Volcanoes => _volcanoes;

    internal List<LavaFlowActivity> LavaFlows => _lavaFlows;

    internal bool VolcanicTerrainRefreshPending { get; set; }

    internal HashSet<GridPosition> VolcanicChangedTiles { get; } = [];
    internal bool VolcanicFreshwaterRefreshPending { get; set; }

    internal long LastVolcanicTerrainRefreshTick { get; set; }

    internal List<ImpactWaveActivity> ImpactWaves => _impactWaves;

    internal System.Numerics.Vector3 GetPlanetoidTileDirection(GridPosition position)
    {
        if(IsGasGiant)return PlanetoidLayout.Direction(position.X+0.5f,position.Y+0.5f,PlanetoidLayout.FaceSize(Width),PlanetoidLayout.FaceAt(position.X,position.Y,PlanetoidLayout.FaceSize(Width)));
        if (_planetoidTileDirections is null)
        {
            var size = PlanetoidLayout.FaceSize(Width);
            var directions = new System.Numerics.Vector3[_terrain.Length];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                directions[y * Width + x] = PlanetoidLayout.Direction(
                    x + 0.5f, y + 0.5f, size, PlanetoidLayout.FaceAt(x, y, size));
            }
            _planetoidTileDirections = directions;
        }
        return _planetoidTileDirections[GetIndex(position)];
    }

    internal void SetAdditionalOceanSeeds(IEnumerable<GridPosition> seeds)
    {
        var distinctSeeds = seeds.Where(seed => seed != OceanSeed).Distinct().ToArray();
        _additionalOceanSeeds.Clear();
        _additionalOceanSeeds.AddRange(distinctSeeds);
    }

    internal bool TryRegisterOceanSeed(GridPosition position)
    {
        if (!Contains(position) || GetElevation(position) > SeaLevel ||
            HasOceans && (GetTerrain(position) is Terrain.DeepOcean or Terrain.Ocean or
                Terrain.Shallows or Terrain.Ice) ||
            _additionalOceanSeeds.Contains(position))
        {
            return false;
        }
        if (position == OceanSeed)
        {
            if (HasOceans)
            {
                return false;
            }
        }
        else
        {
            _additionalOceanSeeds.Add(position);
        }
        HasOceans = true;
        return true;
    }

    internal void RegisterSpringSource(GridPosition position, SpringOrigin origin)
    {
        var index = _springSources.FindIndex(source => source.Position == position);
        if (index < 0)
        {
            _springSources.Add(new SpringSource(position, origin));
        }
        else if (origin is SpringOrigin.Player)
        {
            // Player ownership is permanent and cannot be downgraded by a
            // later natural event or freshwater rebuild.
            _springSources[index] = new SpringSource(position, SpringOrigin.Player);
        }
    }

    internal void RemoveSpringSources(IReadOnlySet<GridPosition> positions) =>
        _springSources.RemoveAll(source => positions.Contains(source.Position));

    internal bool RemoveNaturalSpringSource(GridPosition position) =>
        _springSources.RemoveAll(source =>
            source.Position == position && source.Origin is SpringOrigin.Natural) > 0;

    internal void ClearFreshwater()
    {
        _lakeTileCounts.Clear();
        Array.Clear(_surfaceWater);
        Array.Fill(_waterSurfaceElevations, float.NaN);
        Array.Clear(_riverConnections);
        Array.Clear(_riverOutflows);
        _activeSprings.Clear();
        for(var index=0;index<_biomes.Length;index++)
        {
            if(_biomes[index] is not (Biome.River or Biome.Lake or Biome.FrozenLake))continue;
            _climateBiomeChanges.Remove(index);
            _biomes[index]=ClimateSystem.GetClimateBiome(this,GetPosition(index));
        }
        TerrainGeometryChanged?.Invoke(null);
    }

    internal bool AddWolfDenCharge(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_wolfDenCharges.ContainsKey(tileIndex) &&
            !TryCreateWolfDen(position, initialCharges: 0))
        {
            return false;
        }

        _wolfDenCharges.TryGetValue(tileIndex, out var charges);
        if (charges >= MaximumWolfDenCharges)
        {
            return false;
        }
        _wolfDenCharges[tileIndex] = charges + 1;
        if (charges == 0)
        {
            _wolfDenNextDecayTicks[tileIndex] = Tick + WolfDenChargeDecayTicks;
        }
        return true;
    }

    private void AdvanceWolfDens()
    {
        SplitOvercrowdedWolfDens();
        foreach (var denTile in _wolfDenCharges.Keys.ToArray())
        {
            if (!_wolfDenNextDecayTicks.TryGetValue(denTile, out var nextDecayTick))
            {
                _wolfDenNextDecayTicks[denTile] = Tick + WolfDenChargeDecayTicks;
                continue;
            }
            if (Tick < nextDecayTick)
            {
                continue;
            }

            var elapsedIntervals = 1 + (Tick - nextDecayTick) / WolfDenChargeDecayTicks;
            _wolfDenNextDecayTicks[denTile] =
                nextDecayTick + elapsedIntervals * WolfDenChargeDecayTicks;
            _wolfDenCharges[denTile] = Math.Max(
                0,
                _wolfDenCharges[denTile] - (int)elapsedIntervals);
            RemoveWolfDenIfEmptyAndUnassociated(denTile);
        }
    }

    public bool RemoveWolfDenAt(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_wolfDenCharges.Remove(tileIndex))
        {
            return false;
        }
        // Removing the structure must not erase the defending pack's identity.
        foreach (var war in _apeWars.Values.Where(war => war.WolfDen && war.Defender == tileIndex))
            TrackWolfDenWarMembers(war);
        _wolfDenNextDecayTicks.Remove(tileIndex);

        foreach (var id in _wolfDenHomes.Where(pair => pair.Value == tileIndex).Select(pair => pair.Key).ToArray())
        {
            _wolfDenHomes.Remove(id);
        }
        foreach (var id in _wolfDenTargets.Where(pair => pair.Value == tileIndex).Select(pair => pair.Key).ToArray())
        {
            _wolfDenTargets.Remove(id);
        }
        return true;
    }

    private void RemoveWolfDenIfEmptyAndUnassociated(int tileIndex)
    {
        if (!_wolfDenCharges.TryGetValue(tileIndex, out var charges) || charges != 0 ||
            _wolfDenHomes.ContainsValue(tileIndex) || _wolfDenTargets.ContainsValue(tileIndex))
        {
            return;
        }

        _wolfDenCharges.Remove(tileIndex);
        _wolfDenNextDecayTicks.Remove(tileIndex);
    }

    private void DetachWolfFromDens(int wolfId)
    {
        var affectedDens = new HashSet<int>();
        if (_wolfDenHomes.Remove(wolfId, out var homeTile))
        {
            affectedDens.Add(homeTile);
        }
        if (_wolfDenTargets.Remove(wolfId, out var targetTile))
        {
            affectedDens.Add(targetTile);
        }

        foreach (var denTile in affectedDens)
        {
            RemoveWolfDenIfEmptyAndUnassociated(denTile);
        }
    }

    public bool RemoveApeStructureAt(GridPosition position)
        => RemoveApeStructureWithRefugees(position);

    private bool RemoveApeStructureWithRefugees(GridPosition position, int spoilsVillage = -1, ApeWar? spoilsWar = null)
    {
        InvalidateApeBuildingCounts();
        var tileIndex = GetIndex(position);
        spoilsWar ??= _apeWars.GetValueOrDefault(tileIndex);
        if (spoilsVillage < 0 && _apeWars.TryGetValue(tileIndex, out var losingWar) && !losingWar.CivilWar)
        {
            if (losingWar.LichId is { } lich && losingWar.LichAttacking &&
                _lichCampaigns.TryGetValue(lich, out var campaign) && campaign.Tile >= 0 && LichWarArmy(losingWar).Any())
                spoilsVillage = campaign.Tile;
            else if (losingWar.LichId is null && losingWar.Defender == tileIndex &&
                losingWar.AttackingWarriors.Any(IsSurvivingWarrior)) spoilsVillage = losingWar.Attacker;
        }
        if (!_apeStructures.Remove(tileIndex, out var structure))
        {
            return false;
        }
        InvalidateTransportNetwork();
        _apeResidentialUnderusedSinceTicks.Remove(tileIndex);
        _apeSettlementScanOffsets.Remove(tileIndex);
        RemoveApeFarmStaff(tileIndex);
        _apeOrchardHarvests.Remove(tileIndex);
        RemoveApeLumberStaff(tileIndex);
        _apeRuinDecayTicks.Remove(tileIndex);

        if (structure is not ApeStructureKind.Village)
        {
            _farmBlight.Remove(tileIndex);
            var hasVillage = _apeAuxiliaryVillages.TryGetValue(tileIndex, out var villageTile);
            _apeAuxiliaryVillages.Remove(tileIndex);
            _apeStructureNextActionTicks.Remove(tileIndex);
            _apeFoodDistrictInactiveSinceTicks.Remove(tileIndex);
            if (hasVillage)
            {
                ScheduleApeBuildingReplacement(villageTile, structure);
                if (GetApeCultureDefinition(villageTile)?.Building == structure)
                    RemoveApeCulture(villageTile);
                ClampApeVillageFood(villageTile);
                if (_apeVillageWealth.TryGetValue(villageTile, out var wealth))
                    _apeVillageWealth[villageTile] = Math.Min(wealth, WealthCapacity(villageTile));
                if (_apeVillageWood.TryGetValue(villageTile, out var wood))
                {
                    _apeVillageWood[villageTile] = Math.Min(wood, GetApeVillageWoodCapacityByTile(villageTile));
                }
            }
            if (structure is ApeStructureKind.Shanty) AddApeRuin(tileIndex);
            return true;
        }

        _apeOverlords.Remove(tileIndex);
        ClearVassalIncomeRemainders(tileIndex);
        ReleaseApeVassals(tileIndex);
        CancelApeConstruction(tileIndex, refund: false);
        if (_apeWars.TryGetValue(tileIndex, out var destroyedVillageWar))
        {
            if (destroyedVillageWar.AttackingVassals.Contains(tileIndex) || destroyedVillageWar.DefendingVassals.Contains(tileIndex))
                WithdrawWarVassal(destroyedVillageWar, tileIndex);
            else EndApeWar(destroyedVillageWar);
        }
        RemoveApeCulture(tileIndex);
        foreach (var kind in RecoverableApeBuildings) _apeBuildingRebuilds.Remove((tileIndex, kind));
        var displacedApes = _apeVillageHomes.Where(pair => pair.Value == tileIndex).Select(pair => pair.Key)
            .Concat(_traderJourneys.Where(pair => _apeAuxiliaryVillages.GetValueOrDefault(pair.Value.Market, -1) == tileIndex)
                .Select(pair => pair.Key)).Distinct().ToArray();
        var refugeeSettlers = PrepareApeRefugeeSettlers(tileIndex, displacedApes);
        if (spoilsVillage >= 0)
        {
            if (spoilsWar is not null) SeizeWarResources(spoilsWar, spoilsVillage, tileIndex);
            else LootWarResources(spoilsVillage, tileIndex);
        }
        _apeVillageFood.Remove(tileIndex);
        _apeVillageWealth.Remove(tileIndex);
        _apeVillageCultureChoices.Remove(tileIndex);
        _apeVillageCultureChoicesCompleted.Remove(tileIndex);
        _apeVillageManagementTicks.Remove(tileIndex);
        RemoveRoadsForVillage(tileIndex);
        _apeFoodExpansionTicks.Remove(tileIndex);
        _apeLumberExpansionTicks.Remove(tileIndex);
        _apeVillagesWithMultipleResidents.Remove(tileIndex);
        _apeVillageWood.Remove(tileIndex);
        _apeVillageTechnologies.Remove(tileIndex);
        _apeVillageIds.Remove(tileIndex);
        _barbarianVillageTiles.Remove(tileIndex);
        RefreshBarbarianCampCatalog(tileIndex);
        _anarchyCampTiles.Remove(tileIndex);
        _loneApeSailorSinceTicks.Remove(tileIndex);

        foreach (var auxiliaryTile in _apeAuxiliaryVillages
            .Where(pair => pair.Value == tileIndex)
            .Select(pair => pair.Key)
            .ToArray())
        {
            _apeAuxiliaryVillages.Remove(auxiliaryTile);
            RemoveApeFarmStaff(auxiliaryTile);
            _apeOrchardHarvests.Remove(auxiliaryTile);
            RemoveApeLumberStaff(auxiliaryTile);
            var removedStructure = _apeStructures.GetValueOrDefault(auxiliaryTile);
            _apeStructures.Remove(auxiliaryTile);
            _apeStructureNextActionTicks.Remove(auxiliaryTile);
            _apeFoodDistrictInactiveSinceTicks.Remove(auxiliaryTile);
            _apeResidentialUnderusedSinceTicks.Remove(auxiliaryTile);
            _apeRuinDecayTicks.Remove(auxiliaryTile);
            if (removedStructure is ApeStructureKind.Shanty) AddApeRuin(auxiliaryTile);
        }
        foreach (var id in displacedApes)
        {
            _returningWarSailors.Remove(id);
            if (_critterIndicesById.TryGetValue(id, out var residentIndex) &&
                (IsLivingApe(_species[residentIndex]) ||
                    _species[residentIndex] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor))
            {
                _traderJourneys.Remove(id);
                ChangeCritterSpecies(residentIndex, CritterSpecies.Ape, preserveEnergy: true);
                BeginApeRefugee(residentIndex, tileIndex, refugeeSettlers);
            }
            else
                DetachApeFromVillage(id, countedAsResident: false);
        }
        _villageDefenseSquads = null;
        foreach (var id in _apeVillageTargets
            .Where(pair => pair.Value == tileIndex)
            .Select(pair => pair.Key)
            .ToArray())
        {
            _apeVillageTargets.Remove(id);
        }
        return true;
    }

    private void DetachApeFromVillage(int apeId, bool countedAsResident)
    {
        _apeVillageReachabilityTicks.Remove(apeId);
        DetachApeWorker(apeId);
        if (RemoveApeVillageHome(apeId, out var formerVillage) && countedAsResident &&
            !_apeVillagesWithMultipleResidents.Contains(formerVillage) &&
            _apeVillageFood.ContainsKey(formerVillage) && GetApeVillageResidentCountByTile(formerVillage) > 0)
        {
            _apeVillagesWithMultipleResidents.Add(formerVillage);
        }
        _apeVillageTargets.Remove(apeId);
        _apeFixedSettlerDestinations.Remove(apeId);
        _apeSettlerTargets.Remove(apeId);
        _apeSettlerPaths.Remove(apeId);
        _apeSailorReturnPaths.Remove(apeId);
        _apeReproductionStalls.Remove(apeId);
        _apeVillageSeparationSinceTicks.Remove(apeId);
        _apeWorkerPaths.Remove(apeId);
        _apeCarriedFood.Remove(apeId);
        _apeFoodReturnProgress.Remove(apeId);
    }

    private void RemoveInvalidApeStructureAt(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_apeStructures.TryGetValue(tileIndex, out var structure))
        {
            return;
        }

        var valid = structure switch
        {
            ApeStructureKind.Village =>
                CanBuildApeStructureOn(tileIndex, structure) && CanLiveOn(CritterSpecies.Ape, tileIndex),
            ApeStructureKind.Farm or ApeStructureKind.RicePaddy or ApeStructureKind.Orchard or
                ApeStructureKind.Aquaculture =>
                IsApeFoodDistrictStructurallyValid(tileIndex, structure),
            ApeStructureKind.LumberCamp => IsValidApeAuxiliaryTile(tileIndex, structure),
            ApeStructureKind.NavalDistrict => IsValidApeAuxiliaryTile(tileIndex, structure),
            ApeStructureKind.Market or ApeStructureKind.Library or ApeStructureKind.MilitaryDistrict or ApeStructureKind.LudditeTemple or ApeStructureKind.Castle => IsValidApeAuxiliaryTile(tileIndex, structure),
            ApeStructureKind.ResidentialDistrict or ApeStructureKind.Shanty =>
                IsValidApeAuxiliaryTile(tileIndex, structure),
            ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm => true,
            _ => false,
        };
        if (!valid)
        {
            RemoveApeStructureAt(position);
        }
    }

    internal void RevalidateApeStructures()
    {
        foreach (var tileIndex in _apeStructures.Keys.ToArray())
        {
            RemoveInvalidApeStructureAt(
                new GridPosition(tileIndex % Width, tileIndex / Width));
        }
        foreach (var village in _apeStructures.Keys.Where(IsRoadVillage).ToArray()) EnforceSingleVillageHarbor(village);
        RefreshSettlementTransportRoads();
    }

    public CritterId AddCritter(CritterSpecies species, GridPosition position)
    {
        if (!LifeEnabled && !(IsGasGiant && species is CritterSpecies.Custodian))
        {
            throw new InvalidOperationException("Life is disabled in this world.");
        }
        if (species is CritterSpecies.Sandworm)
        {
            if (TrySpawnSandworm(position, out var sandworm))
                return sandworm;
            throw new InvalidOperationException("A sandworm needs two adjacent empty desert tiles.");
        }
        var tileIndex = GetIndex(position);
        if (_occupancy[tileIndex] >= 0)
        {
            throw new InvalidOperationException($"Tile {position} is already occupied.");
        }

        if (!CanLiveOn(species, tileIndex))
        {
            throw new InvalidOperationException($"{species} cannot live on {_terrain[tileIndex]}.");
        }

        return AddCritterUnchecked(species, position, tileIndex);
    }

    private CritterId AddCritterUnchecked(
        CritterSpecies species,
        GridPosition position,
        int tileIndex,
        bool spawnLichArmy = true)
    {

        EnsureAtmosphericCritterCapacity();
        var index = _count++;
        var id = new CritterId(_nextCritterId++);
        RegisterAlbinoApe(id,species);
        _critterIds[index] = id;
        _critterIndicesById.Add(id.Value, index);
        _species[index] = species;
        _positions[index] = position;
        _nextMovementTicks[index] = GetFirstMovementTick(species, id);
        _slowApeMovementScheduled[index] = false;
        var nutrition = CritterNutritions.Get(species);
        _energy[index] = nutrition.InitialEnergy;
        _nextMetabolismTicks[index] = GetFirstMetabolismTick(nutrition, id);
        _preyTargets[index] = -1;
        _damageFlashUntilTicks[index] = 0;
        _sicknessDamageFlashes[index] = false;
        _radiationDamageFlashes[index] = false;
        _radiationExposureTicks[index] = 0;
        _atmosphereExposureTicks[index] = 0;
        _atmosphereDamageFlashes[index] = false;
        _occupancy[tileIndex] = index;
        _speciesCounts[(int)species]++;
        RecordCritterExistence(id, species);
        if (species is CritterSpecies.Custodian)
            _custodianCreatedTicks[id.Value] = Tick;
        if (species is CritterSpecies.Lich && spawnLichArmy)
            SpawnLichWarriors(id, position);
        return id;
    }

    public bool TryAddCritter(CritterSpecies species, GridPosition position)
    {
        if ((!LifeEnabled && !(IsGasGiant && species is CritterSpecies.Custodian)) || !Contains(position))
        {
            return false;
        }
        if (species is CritterSpecies.Sandworm)
            return TrySpawnSandworm(position, out _);

        var index = GetIndex(position);
        if (_occupancy[index] >= 0 || !CanLiveOn(species, index))
        {
            return false;
        }

        AddCritter(species, position);
        return true;
    }

    /// <summary>
    /// Spawns a player-selected critter on an empty in-bounds tile, subject to
    /// mega wall restrictions. An incompatible critter is
    /// stranded and attempts to recover normally.
    /// </summary>
    public bool TrySpawnCritter(CritterSpecies species, GridPosition position)
    {
        if(IsGasGiant)
        {
            if(species is not CritterSpecies.Custodian || !TryAddCritter(species,position))return false;
            if(NextInt(4)==0)_custodianCreatedTicks[_critterIds[_occupancy[GetIndex(position)]].Value]=Tick-CustodianAncientAgeTicks;
            return true;
        }
        if (!Contains(position) || Body is WorldBody.Nexus && !NexusLayout.Contains(this, position))
        {
            return false;
        }
        if (species is CritterSpecies.Sandworm)
        {
            var sterile=LifeLevel is LifeLevel.Sterile;
            if(sterile)LifeSystem.SetLevel(this,LifeLevel.Simple,seedPlankton:false);
            var spawned=TrySpawnSandworm(position,out _);
            if(sterile && !spawned)LifeSystem.SetLevel(this,LifeLevel.Sterile);
            else if(sterile)EnablePlanktonRecovery();
            return spawned;
        }

        var tileIndex = GetIndex(position);
        if (_occupancy[tileIndex] >= 0 || !CanOccupyMegaWall(species, tileIndex))
        {
            return false;
        }

        var wasSterile=LifeLevel is LifeLevel.Sterile;
        if(wasSterile)LifeSystem.SetLevel(this,LifeLevel.Simple,seedPlankton:false);
        var dogVillage = species is CritterSpecies.Dog ? FindNearestApeVillage(tileIndex) : -1;
        if (species is CritterSpecies.Dog && dogVillage < 0)
            species = CritterSpecies.Wolf;
        AddCritterUnchecked(species, position, tileIndex);
        if(species is CritterSpecies.Custodian && NextInt(4)==0)_custodianCreatedTicks[_critterIds[_occupancy[tileIndex]].Value]=Tick-CustodianAncientAgeTicks;
        if (dogVillage >= 0)
            SetApeVillageHome(_critterIds[_occupancy[tileIndex]].Value, dogVillage);
        if(wasSterile)EnablePlanktonRecovery();
        return true;
    }

    /// <summary>
    /// Seeds every currently empty Ocean or ice-covered ocean tile with one Plankton.
    /// Occupied tiles are preserved so jump-starting life never replaces an
    /// existing critter.
    /// </summary>
    public int JumpStartPlankton()
    {
        var initialPlanktonCount = GetCritterCount(CritterSpecies.Plankton);
        if (!LifeEnabled)
        {
            LifeSystem.SetLevel(this,LifeLevel.Simple);
        }

        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var position = new GridPosition(x, y);
                var tileIndex = GetIndex(position);
                if (IsPlanktonSeedHabitat(position) && _occupancy[tileIndex] < 0)
                {
                    TryAddCritter(CritterSpecies.Plankton, position);
                }
            }
        }

        return GetCritterCount(CritterSpecies.Plankton) - initialPlanktonCount;
    }

    public void AdjustEvolutionChance(int stepDelta)
    {
        EvolutionChanceSteps = Math.Clamp(
            EvolutionChanceSteps + stepDelta,
            0,
            CritterEvolution.MaximumChanceSteps);
    }

    public bool TryEvolveCritterAt(GridPosition position) =>
        TryChangeCritterSpecies(position, evolve: true);

    public bool TryDevolveCritterAt(GridPosition position) =>
        TryChangeCritterSpecies(position, evolve: false);

    /// <summary>Seeds one plankton immediately, then restores extinction after a long delay.</summary>
    public bool EnablePlanktonRecovery()
    {
        if (!LifeEnabled || Atmosphere is (AtmosphereKind.None or AtmosphereKind.Trace))
        {
            return false;
        }
        PlanktonRecoveryEnabled = true;
        _nextPlanktonRecoveryTick = Tick + PlanktonRecoveryIntervalTicks;
        return EnsurePlanktonPopulation();
    }

    internal void DisablePlanktonRecovery()
    {
        PlanktonRecoveryEnabled = false;
        _nextPlanktonRecoveryTick = long.MaxValue;
    }

    /// <summary>Cheap render culling data; avoids computing jobs, hunger and reproduction status.</summary>
    public (GridPosition Position, CritterSpecies Species, bool Held) GetCritterLocation(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= _count) throw new ArgumentOutOfRangeException(nameof(index));
        return (_positions[index], _species[index], IsCritterHeld(_critterIds[index]));
    }

    public CritterSnapshot GetCritter(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= _count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var nutrition = CritterNutritions.Get(_species[index]);
        var isColonist = false;
        GridPosition? colonistDestination = null;
        if (_species[index] is CritterSpecies.Ape &&
            _apeSettlerTargets.TryGetValue(_critterIds[index].Value, out var colonistRoute))
        {
            isColonist = true;
            colonistDestination = colonistRoute.TargetVillageTile >= 0 ? GetPosition(colonistRoute.TargetVillageTile) : null;
        }
        if (_species[index] is CritterSpecies.Vampire &&
            _vampireColonists.TryGetValue(_critterIds[index].Value, out var vampireColony))
        {
            isColonist = true;
            colonistDestination = vampireColony.Target >= 0 ? GetPosition(vampireColony.Target) : null;
        }
        return new CritterSnapshot(
            _critterIds[index],
            _species[index],
            _positions[index],
            _heldCritters.TryGetValue(_critterIds[index].Value, out var heldCritter) ? heldCritter.Energy : _energy[index],
            isColonist && _species[index] is CritterSpecies.Vampire ? ApeSettlerInitialEnergy : nutrition.MaximumEnergy,
            nutrition.IsHungryAt(_energy[index]),
            !IsCritterHeld(_critterIds[index]) && !IsCritterFrozen(_critterIds[index]) && !isColonist && CanSpeciesReproduce(_species[index]) && HasCritterBirthsRemaining(index) &&
                (_species[index] is not CritterSpecies.Vampire || HasVampireBirthSlot(index)) &&
                _energy[index] >= nutrition.ReproductionThreshold,
            Tick < _damageFlashUntilTicks[index],
            GetPlague(index),
            isColonist,
            colonistDestination,
            IsVeteranWarrior(index),
            _warriorCombatKills.GetValueOrDefault(_critterIds[index].Value),
            IsAncientCustodian(index),
            IsCritterHunting(index),
            Tick < _damageFlashUntilTicks[index] && _sicknessDamageFlashes[index])
        {
            IsAtmosphereDamageFlashing = Tick < _damageFlashUntilTicks[index] && _atmosphereDamageFlashes[index],
            IsRadiationDamageFlashing = Tick < _damageFlashUntilTicks[index] && _radiationDamageFlashes[index],
            IsAlbinoApe=IsAlbinoApe(_critterIds[index]),
            IsNuclearBomber = _nuclearBombers.ContainsKey(_critterIds[index].Value),
            IsHeld = IsCritterHeld(_critterIds[index]),
            IsRaging = IsCritterRaging(_critterIds[index]),
            IsFrozen = IsCritterFrozen(_critterIds[index]),
            IsAfraid = IsCritterAfraid(_critterIds[index]),
            BirthsRemaining = GetCritterBirthsRemaining(index),
            BirthLimit = !CanSpeciesReproduce(_species[index]) ? 0 : IsPredator(_species[index])
                ? GetCritterBirthLimit(_critterIds[index], _species[index]) : null,
        };
    }

    public bool TryGetCritter(CritterId id, out CritterSnapshot critter)
    {
        if (id.IsValid && _critterIndicesById.TryGetValue(id.Value, out var index))
        {
            critter = GetCritter(index);
            return true;
        }

        critter = default;
        return false;
    }

    public bool TryGetCritterAt(GridPosition position, out CritterSnapshot critter)
    {
        if (Contains(position))
        {
            var index = _occupancy[GetIndex(position)];
            if (index >= 0)
            {
                critter = GetCritter(index);
                return true;
            }
        }

        critter = default;
        return false;
    }

    /// <summary>Advances exactly one fixed simulation tick.</summary>
    public void AdvanceOneTick()
    {
        if (IsMapTypeTransitioning) return;
        Tick++;
        AdvancePlayerImpactIce();
        if(IsGasGiant){SeasonSystem.Advance(this);AdvanceMagicEffects();AdvanceAtmosphericCritters();NaturalEvents.Advance(this);Impacts.Advance(this);return;}
        SeasonSystem.Advance(this);
        NaturalEvents.Advance(this);
        Impacts.Advance(this);
        AdvanceMagicEffects();
        Volcanism.Advance(this);
        Hydrology.AdvanceSprings(this);
        AdvanceAtmosphereGlacierMelt();
        LifeSystem.Advance(this);
        AdvanceClimateBiomeChanges();
        AdvanceBiomeTerraformers();
        AdvanceWolfDens();
        AdvanceMegaSpiderWebs();
        SpreadPlagues();
        AdvanceVillageGrowthFeeding();
        AdvanceCritterLifecycles();
        AdvanceCustodianFabricator();
        AdvanceApeVillages();
        AdvanceApeWealth();
        AdvanceMarketTrading();
        AdvanceVampireColonies();
        AdvanceNecropolises();
        AdvanceLichEscortRecall();
        if (Tick % TicksPerSecond == 1)
            AdvanceApeTraders();
            AdvanceApeWars();
        AdvanceConscriptExpeditions();
        AdvanceNuclearWars();
        AdvanceApeRuins();
        AdvanceShipwrecks();
        AdvanceFarmBlight();
        AdvanceVillagePlagueOutbreaks();
        AdvanceVillageWarOutbreaks();
        if (PlanktonRecoveryEnabled && Tick >= _nextPlanktonRecoveryTick)
        {
            _nextPlanktonRecoveryTick = Tick + PlanktonRecoveryIntervalTicks;
            if (GetCritterCount(CritterSpecies.Plankton) == 0)
            {
                EnsurePlanktonPopulation();
            }
        }
        AdvanceCritterMovements();
        RestoreHeldCritterEnergy();
    }

    private void AdvanceCritterMovements()
    {
        _lethallyDisplacedCritterIds.Clear();
        _villageDefenseSquads = [];
        List<(GridPosition Predator, GridPosition Prey,bool CommandFeeding)>? predations = null;
        HashSet<GridPosition>? reservedPrey = null;
        for (var index = 0; index < _count; index++)
        {
            // Most creatures are between movement turns. Keep their existing deadlines,
            // but avoid status/occupancy work until due. Idle apes still wake for food/jobs.
            if (Tick < _nextMovementTicks[index] && !_slowApeMovementScheduled[index]) continue;
            if (IsCritterHeld(_critterIds[index]) || IsCritterFrozen(_critterIds[index]) || IsCritterRaging(_critterIds[index]) || IsCritterAfraid(_critterIds[index]) || _species[index] is CritterSpecies.Sandworm)
                continue;
            if (_lethallyDisplacedCritterIds.Contains(_critterIds[index].Value))
            {
                continue;
            }
            if (reservedPrey?.Contains(_positions[index]) is true)
            {
                continue;
            }
            // Food shortages and new work must not wait out an old wandering delay.
            if (_slowApeMovementScheduled[index] &&
                (ShouldApeHunt(index) || _apeBuildingStaffReservations.Contains(_critterIds[index].Value)))
            {
                _slowApeMovementScheduled[index] = false;
                _nextMovementTicks[index] = Math.Min(_nextMovementTicks[index], Tick + GetCritterMovementIntervalTicks(index));
            }
            if (Tick < _nextMovementTicks[index])
            {
                continue;
            }
            if (IsCaughtInMegaSpiderWeb(index))
            {
                _nextMovementTicks[index] = Tick + GetCritterMovementIntervalTicks(index);
                continue;
            }
            if (_species[index] is CritterSpecies.EarthWorm && TryConvertDesertWorm(index))
                continue;

            var isStranded = !CanCritterRemainOnTile(index, GetIndex(_positions[index]));
            _slowApeMovementScheduled[index] = !(_commandMovement is not null && _critterIds[index]==_commandCritter) &&
                !_settlementOrders.ContainsKey(_critterIds[index].Value) && UsesSlowUnemployedApeMovement(index);
            if (_species[index] is CritterSpecies.Lich) TryRaiseDeadFromRuin(index);
            _nextMovementTicks[index] += GetCritterMovementIntervalTicks(index) *
                (isStranded && _species[index] is not CritterSpecies.ToothedWhale &&
                    !(_species[index] is CritterSpecies.EarthWorm && IsEarthWormWaterTile(GetIndex(_positions[index])))
                    ? StrandedMovementIntervalMultiplier : 1);
            if(TryPerformCommandFeeding(index,reservedPrey,out var commandMeal))
            {
                if(commandMeal is {} meal)
                {
                    reservedPrey??=[];reservedPrey.Add(meal);
                    (predations??=[]).Add((_positions[index],meal,true));
                }
                continue;
            }
            if(TryMoveSettlementUnit(index,reservedPrey))continue;
            if (TryScatterApeRefugee(index, reservedPrey)) continue;
            if (TryFeedFromCarcass(index))
                continue;

            var prey = _nuclearBombers.ContainsKey(_critterIds[index].Value) ? TryMoveNuclearBomber(index)
                : IsTraderWarrior(_critterIds[index]) ? TryMoveTraderWarrior(index, reservedPrey)
                : _species[index] is CritterSpecies.EarthWorm && IsEarthWormWaterTile(GetIndex(_positions[index]))
                    ? TryMoveEarthWorm(index,reservedPrey)
                : isStranded
                ? TryMoveStranded(index)
                : _apeConstructionWorkers.ContainsKey(_critterIds[index].Value) && TryMoveApeConstructionWorker(index, reservedPrey)
                    ? null
                : _returningWarSailors.ContainsKey(_critterIds[index].Value) && !TryGetApeWar(index, out _)
                    ? TryReturnWarSailor(index, reservedPrey)
                : TryReturnApeAfterWar(index, reservedPrey) ? null
                : TryMoveNecropolisMember(index, reservedPrey, out var necropolisPrey)
                    ? necropolisPrey
                : TryGetLichWar(index, out var lichWar) &&
                    (_species[index] is
                        CritterSpecies.ApeWarrior or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.Dog || IsBarbarianApe(index))
                    ? TryMoveLichWarMember(index, lichWar, reservedPrey)
                : (_species[index] is (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) || IsBarbarianWarFighter(index)) && TryGetApeWar(index, out _)
                    ? TryMoveWarApe(index, reservedPrey)
                : _species[index] is CritterSpecies.Dog
                    ? TryMoveDog(index, reservedPrey)
                : IsBarbarianApe(index)
                    ? TryMoveHunter(index, ApePerceptionRadius, reservedPrey, huntWhenFull: true)
                : _species[index] switch
            {
                CritterSpecies.Plankton => TryMovePlankton(index),
                CritterSpecies.Custodian => TryMoveCustodian(index, reservedPrey),
                CritterSpecies.Fish => TryMoveFish(index, reservedPrey),
                CritterSpecies.Nautilus => TryMoveNautilus(index, reservedPrey),
                CritterSpecies.Squid =>
                    TryMoveHunter(index, SquidPerceptionRadius, reservedPrey),
                CritterSpecies.SeaScorpion =>
                    TryMoveHunter(index, SeaScorpionPerceptionRadius, reservedPrey),
                CritterSpecies.MegaSpider => TryMoveMegaSpider(index, reservedPrey),
                CritterSpecies.MegaToad => TryMoveHunter(index, MegaToadPerceptionRadius, reservedPrey),
                CritterSpecies.Therapsid => TryMoveTherapsid(index, reservedPrey),
                CritterSpecies.Monkey => TryMoveMonkey(index, reservedPrey),
                CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => TryMoveApe(index, reservedPrey),
                CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor => TryMoveApeTrader(index, reservedPrey),
                CritterSpecies.ApeSailor => TryMoveApeSailor(index, reservedPrey),
                CritterSpecies.ApeScholar => TryMoveApeScholar(index, reservedPrey),
                CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop => TryMove(index, reservedPrey, allowPredation: false),
                CritterSpecies.ApeBomber => TryMoveHunter(index, ApeDefenderPerceptionRadius, reservedPrey, huntWhenFull: true),
                CritterSpecies.Dog => TryMoveDog(index, reservedPrey),
                CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard =>
                    TryMoveHunter(
                        index,
                        ApeDefenderPerceptionRadius,
                        reservedPrey,
                        huntWhenFull: true),
                CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen =>
                    TryMoveHunter(
                        index,
                        ApeChieftainDefenderPerceptionRadius,
                        reservedPrey,
                        huntWhenFull: true),
                CritterSpecies.Vampire => TryMoveVampire(index, reservedPrey),
                CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf => TryMoveHunter(index, ApePerceptionRadius, reservedPrey),
                CritterSpecies.Lich => TryMoveHunter(index, ApePerceptionRadius, reservedPrey, huntWhenFull: true),
                CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast => TryMoveUndeadWarrior(index, reservedPrey),
                CritterSpecies.Wolf => TryMoveWolf(index, reservedPrey),
                CritterSpecies.ToothedWhale =>
                    TryMoveToothedWhale(index, reservedPrey),
                CritterSpecies.BaleenWhale =>
                    TryMoveHunter(index, BaleenWhalePerceptionRadius, reservedPrey),
                CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle or CritterSpecies.MegaSlug =>
                    TryMoveGrazer(index),
                CritterSpecies.Newt or CritterSpecies.Snail => TryMoveNewt(index, reservedPrey),
                CritterSpecies.Worm or CritterSpecies.Trilobite => TryMoveTrilobiteLike(index,reservedPrey),
                CritterSpecies.EarthWorm => TryMoveEarthWorm(index,reservedPrey),
                CritterSpecies.Crab => TryMoveCrab(index),
                CritterSpecies.SquidEgg => TryMoveSquidEgg(index),
                _ => TryMove(index, reservedPrey),
            };
            if (prey is not null)
            {
                reservedPrey ??= [];
                reservedPrey.Add(prey.Value);
                (predations ??= []).Add((_positions[index], prey.Value,false));
            }
        }

        foreach (var critterId in _lethallyDisplacedCritterIds)
        {
            if (_critterIndicesById.TryGetValue(critterId, out var critterIndex))
            {
                RemoveCritterAtIndex(critterIndex);
            }
        }
        _lethallyDisplacedCritterIds.Clear();

        if (predations is not null)
        {
            foreach (var predation in predations)
                CommitEncounter(predation.Predator, predation.Prey,predation.CommandFeeding);
        }
        _villageDefenseSquads = null;
        AdvanceSandworms();
        ValidateVillageRoads();
    }

    private void AdvanceCritterLifecycles()
    {
        List<CritterId>? deaths = null;
        List<(
            CritterSpecies Species,
            GridPosition Position,
            CritterSpecies ParentSpecies,
            int ApeVillage,
            CritterId Parent)>? births = null;
        HashSet<GridPosition>? reservedBirthTiles = null;
        HashSet<GridPosition>? albinoBirthTiles = null;
        Dictionary<GridPosition, int>? wolfBirthDens = null;
        HashSet<int>? overflowRaidCamps = null;

        // Births and deaths are committed after every existing critter has had
        // one lifecycle turn. A newborn therefore never acts on its birth tick.
        for (var index = 0; index < _count; index++)
        {
            if (IsCritterHeld(_critterIds[index]) || IsCritterFrozen(_critterIds[index])) continue;
            var species = _species[index];
            CheckApeVillageReachability(index);
            if (species is CritterSpecies.SquidEgg &&
                (_terrain[GetIndex(_positions[index])] is Terrain.Shallows ||
                    HasSquidEggHatchPreyNearby(index)))
            {
                ChangeCritterSpecies(index, CritterSpecies.Squid, preserveEnergy: false);
                continue;
            }

            var isStranded = !CanCritterRemainOnTile(index, GetIndex(_positions[index]));
            var nutrition = CritterNutritions.Get(species);

            var metabolized = nutrition.HasMetabolism && Tick >= _nextMetabolismTicks[index];
            if (metabolized)
            {
                AdvanceSchedule(ref _nextMetabolismTicks[index], nutrition.MetabolismIntervalTicks);
                _energy[index] = Math.Max(0, _energy[index] - nutrition.MetabolismCost);
                if (!isStranded && species is CritterSpecies.MegaSpider)
                {
                    TryFeedMegaSpiderFromWeb(index, nutrition);
                }
            }

            if (!isStranded && (metabolized || Tick % TicksPerSecond == 0) &&
                species is (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
                    CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.Dog or
                    CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeBomber or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor))
            {
                TryFeedApeFromVillage(index, nutrition);
            }

            // Forced displacement can leave apes on hazardous terrain even when
            // their normal movement would never choose it. Keep recovery possible,
            // but apply exposure damage independently of movement and metabolism.
            if (Tick % TicksPerSecond == 0 &&
                (IsLivingApe(species) || species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.UndeadApe) &&
                (_terrain[GetIndex(_positions[index])] is Terrain.Mountain &&
                    !IsFreshwaterTile(GetIndex(_positions[index])) ||
                    HasOceans && _terrain[GetIndex(_positions[index])] is (Terrain.Ocean or Terrain.DeepOcean) &&
                    isStranded))
            {
                _energy[index] = Math.Max(0, _energy[index] - 1);
                SetDamageFlash(index);
            }

            if(IsMoltenTile(_positions[index]) && CritterHabitats.GetHabitat(species) is not CritterHabitat.Flier)_energy[index]=0;
            DrainAtmosphereEnergy(index);
            DrainRadiationEnergy(index);
            DrainPlagueEnergy(index);
            if (_energy[index] == 0)
            {
                if (TryReanimateApe(index))
                {
                    continue;
                }
                // Whale carcasses are deposited when removal is committed so
                // all death paths receive the same amount, exactly once.
                if (species is not (CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale))
                    DepositCritterDeathNutrition(index);
                (deaths ??= []).Add(_critterIds[index]);
                continue;
            }

            if (isStranded || IsCaughtInMegaSpiderWeb(index))
            {
                continue;
            }

            if (species is CritterSpecies.Plankton && IsPlanktonFeedingTick(index))
            {
                TryFeedFromTerrain(index);
            }

            var manualBirth=_commandCritter==_critterIds[index] && _commandReproductionRequested;
            if(manualBirth)_commandReproductionRequested=false;
            if (!CanSpeciesReproduce(species) || !HasCritterBirthsRemaining(index) ||
                _commandCritter==_critterIds[index] && !manualBirth ||
                _apeVillageHomes.TryGetValue(_critterIds[index].Value,out var reproductionHome) && !SettlementBirthsEnabled(reproductionHome) ||
                _energy[index] < nutrition.ReproductionThreshold)
            {
                _apeReproductionStalls.Remove(_critterIds[index].Value);
                continue;
            }

            if (species is CritterSpecies.Vampire)
            {
                if (_vampireColonists.ContainsKey(_critterIds[index].Value) || !HasVampireBirthSlot(index))
                    continue;
                reservedBirthTiles ??= [];
                var child = FindBirthPosition(index, species, reservedBirthTiles);
                if (child is null)
                    continue;
                var lair = PrepareVampireLair(index);
                if (lair < 0 || GetVampireLairPopulation(GetPosition(lair)) +
                    (births?.Count(birth => birth.Species is CritterSpecies.Vampire && birth.ApeVillage == lair) ?? 0)
                    >= VampireLairCapacity)
                    continue;
                reservedBirthTiles.Add(child.Value);
                (births ??= []).Add((species, child.Value, species, lair, _critterIds[index]));
                _energy[index] -= nutrition.ReproductionCost;
                continue;
            }

            if (species is CritterSpecies.Dog)
            {
                if (!_apeVillageHomes.TryGetValue(_critterIds[index].Value, out var dogVillage) ||
                    GetVillageDogCount(dogVillage) + (births?.Count(birth =>
                        birth.Species is CritterSpecies.Dog && birth.ApeVillage == dogVillage) ?? 0) >= GetVillageDogLimit(dogVillage))
                    continue;
                reservedBirthTiles ??= [];
                var puppyPosition = FindBirthPosition(index, CritterSpecies.Dog, reservedBirthTiles);
                if (puppyPosition is { } puppy)
                {
                    reservedBirthTiles.Add(puppy);
                    (births ??= []).Add((CritterSpecies.Dog, puppy, CritterSpecies.Dog, dogVillage, _critterIds[index]));
                    _energy[index] -= nutrition.ReproductionCost;
                }
                continue;
            }

            if (species is CritterSpecies.Wolf)
            {
                reservedBirthTiles ??= [];
                var wolfBirthPosition = TryReproduceWolfAtDen(
                    index,
                    nutrition,
                    reservedBirthTiles);
                if (wolfBirthPosition is not null)
                {
                    (wolfBirthDens ??= [])[wolfBirthPosition.Value] = _wolfDenHomes[_critterIds[index].Value];
                    reservedBirthTiles.Add(wolfBirthPosition.Value);
                    (births ??= []).Add((
                        CritterSpecies.Wolf,
                        wolfBirthPosition.Value,
                        CritterSpecies.Wolf,
                        -1,
                        _critterIds[index]));
                }
                continue;
            }

            if (species is CritterSpecies.MegaSpider &&
                (!_megaSpiderWebHomes.TryGetValue(_critterIds[index].Value, out var webTile) ||
                    !_megaSpiderWebFood.ContainsKey(webTile)))
            {
                if (TryCreateMegaSpiderWeb(index))
                {
                    _energy[index] -= nutrition.ReproductionCost;
                }
                continue;
            }

            if (IsLivingApe(species) &&
                !TryPrepareApeReproduction(index, nutrition))
            {
                continue;
            }

            reservedBirthTiles ??= [];
            var offspringSpecies = ChooseOffspringSpecies(species,_positions[index]);
            var birthPosition = FindBirthPosition(index, offspringSpecies, reservedBirthTiles);
            if (birthPosition is null)
            {
                continue;
            }

            var apeVillage = -1;
            if (IsLivingApe(species))
            {
                _apeVillageHomes.TryGetValue(_critterIds[index].Value, out apeVillage);
            }

            reservedBirthTiles.Add(birthPosition.Value);
            (births ??= []).Add((
                offspringSpecies,
                birthPosition.Value,
                species,
                apeVillage,
                _critterIds[index]));
            if (IsAlbinoApe(_critterIds[index]) && IsLivingApe(offspringSpecies))
                (albinoBirthTiles ??= []).Add(birthPosition.Value);
            _energy[index] -= nutrition.ReproductionCost;
            _apeReproductionStalls.Remove(_critterIds[index].Value);
        }

        if (deaths is not null)
        {
            foreach (var critterId in deaths)
            {
                RemoveCritter(critterId);
            }
        }

        if (births is not null)
        {
            foreach (var birth in births)
            {
                // Births may cross habitat boundaries; offspring recover from stranding normally.
                var birthTile = GetIndex(birth.Position);
                var added = LifeEnabled && _occupancy[birthTile] < 0 && CanOccupyMegaWall(birth.Species, birthTile);
                if (added)
                    AddCritterUnchecked(birth.Species, birth.Position, birthTile);
                if (added)
                {
                    RecordCritterBirth(birth.Parent, birth.ParentSpecies);
                    var offspringIndex = _occupancy[GetIndex(birth.Position)];
                    var offspringId = _critterIds[offspringIndex].Value;
                    if (albinoBirthTiles?.Contains(birth.Position) is true)
                    { _albinoApes.Add(offspringId); _albinoAppearanceOverrides[offspringId] = true; }
                    _reproductionTruces[offspringId] = (
                        birth.ParentSpecies,
                        Tick + ReproductionTruceTicks);
                }
                if (added && birth.Species is (CritterSpecies.Ape or CritterSpecies.Dog) && birth.ApeVillage >= 0)
                {
                    var offspringIndex = _occupancy[GetIndex(birth.Position)];
                    if (offspringIndex >= 0 && _species[offspringIndex] is CritterSpecies.Ape or CritterSpecies.Dog)
                    {
                        if (_species[offspringIndex] is CritterSpecies.Ape && _barbarianVillageTiles.Contains(birth.ApeVillage) &&
                            GetApeVillageResidentCountByTile(birth.ApeVillage) >= BarbarianCampPopulationLimit)
                        {
                            overflowRaidCamps ??= [];
                            HandleBarbarianCampOverflow(offspringIndex, birth.ApeVillage, overflowRaidCamps.Add(birth.ApeVillage));
                        }
                        else
                        {
                            var needsNewShanty = _species[offspringIndex] is CritterSpecies.Ape &&
                                !_barbarianVillageTiles.Contains(birth.ApeVillage) &&
                                GetApeVillageResidentCountByTile(birth.ApeVillage) >= GetApeVillagePopulationCapacityByTile(birth.ApeVillage);
                            if (!needsNewShanty || !TryFundNewbornApeSettler(offspringIndex, birth.ApeVillage))
                                SetApeVillageHome(_critterIds[offspringIndex].Value, birth.ApeVillage);
                        }
                    }
                }
                if (added && birth.Species is CritterSpecies.Vampire)
                    _vampireHomes[_critterIds[_occupancy[GetIndex(birth.Position)]].Value] = birth.ApeVillage;
                if (added && birth.Species is CritterSpecies.Wolf &&
                    wolfBirthDens?.TryGetValue(birth.Position, out var parentDen) is true)
                    AssignWolfToDenOrFoundNew(_occupancy[birthTile], parentDen);
            }
        }

    }

    private GridPosition? TryReproduceWolfAtDen(
        int wolfIndex,
        CritterNutrition nutrition,
        IReadOnlySet<GridPosition> reservedBirthTiles)
    {
        var wolfId = _critterIds[wolfIndex].Value;
        if (!_wolfDenHomes.TryGetValue(wolfId, out var denTile) ||
            !_wolfDenCharges.ContainsKey(denTile) || !WolfDenHasSpace(denTile, wolfId))
        {
            if (_wolfDenHomes.Remove(wolfId, out var formerHome))
            {
                RemoveWolfDenIfEmptyAndUnassociated(formerHome);
            }
            if (!_wolfDenTargets.TryGetValue(wolfId, out denTile) ||
                !IsValidWolfDenSite(wolfIndex, denTile))
            {
                if (_wolfDenTargets.Remove(wolfId, out var formerTarget))
                {
                    RemoveWolfDenIfEmptyAndUnassociated(formerTarget);
                }
                denTile = FindWolfDenSite(wolfIndex);
                if (denTile < 0) return null;
                _wolfDenTargets[wolfId] = denTile;
            }
        }

        if (GetIndex(_positions[wolfIndex]) != denTile)
        {
            return null;
        }

        var denPosition = new GridPosition(denTile % Width, denTile / Width);
        if (_wolfDenCharges.TryGetValue(denTile, out var charges) &&
            charges >= MaximumWolfDenCharges)
        {
            var birthPosition = FindBirthPosition(
                wolfIndex,
                CritterSpecies.Wolf,
                reservedBirthTiles);
            if (birthPosition is null)
            {
                return null;
            }

            CompleteWolfDenAssignment(wolfId, denTile);
            _energy[wolfIndex] -= nutrition.ReproductionCost;
            return birthPosition;
        }

        if (!AddWolfDenCharge(denPosition))
        {
            if (!_wolfDenCharges.ContainsKey(denTile))
            {
                _wolfDenTargets.Remove(wolfId);
            }
            return null;
        }

        CompleteWolfDenAssignment(wolfId, denTile);
        _energy[wolfIndex] -= nutrition.ReproductionCost;
        return null;
    }

    private void CompleteWolfDenAssignment(int wolfId, int denTile)
    {
        _wolfDenHomes[wolfId] = denTile;
        if (_wolfDenTargets.Remove(wolfId, out var completedTarget))
        {
            RemoveWolfDenIfEmptyAndUnassociated(completedTarget);
        }
    }

    private bool TryPrepareApeReproduction(int apeIndex, CritterNutrition nutrition)
    {
        var apeId = _critterIds[apeIndex].Value;
        if (IsScatteringApeRefugee(apeId)) return false;
        if (_apeSettlerTargets.ContainsKey(apeId))
        {
            return false;
        }

        var villageTile = -1;
        var hasVillage = _apeVillageHomes.TryGetValue(apeId, out villageTile);
        if (hasVillage &&
            (!_apeStructures.TryGetValue(villageTile, out var structure) ||
                structure is not ApeStructureKind.Village))
        {
            RemoveApeVillageHome(apeId);
            villageTile = -1;
            hasVillage = false;
        }

        if (!hasVillage)
        {
            villageTile = FindClaimableApeVillage(apeIndex);
            if (villageTile >= 0)
            {
                SetApeVillageHome(apeId, villageTile);
                _apeVillageTargets.Remove(apeId);
                hasVillage = true;
            }
        }

        if (hasVillage)
        {
            return CanApeReproduceAtCurrentPosition(_critterIds[apeIndex], villageTile,
                ignorePopulationCapacity: _barbarianVillageTiles.Contains(villageTile));
        }

        if (!_apeVillageTargets.TryGetValue(apeId, out villageTile) ||
            !TryGetApeVillageAuxiliarySite(apeIndex, villageTile, out _, out _))
        {
            villageTile = FindApeVillageSite(apeIndex);
            if (villageTile < 0)
            {
                _apeVillageTargets.Remove(apeId);
                return false;
            }
            _apeVillageTargets[apeId] = villageTile;
        }

        if (GetIndex(_positions[apeIndex]) != villageTile ||
            !TryGetApeVillageAuxiliarySite(apeIndex, villageTile, out _, out _))
        {
            return false;
        }

        SetApeStructure(villageTile, ApeStructureKind.Village);
        _apeVillageFood[villageTile] = 0;
        _apeVillageWood[villageTile] = ApeInitialWood;
        _apeVillageIds[villageTile] = _nextApeVillageId++;
        SetApeVillageHome(apeId, villageTile);
        _apeVillageTargets.Remove(apeId);
        TryFoundBarbarianCamp(villageTile);
        _energy[apeIndex] -= nutrition.ReproductionCost;
        return false;
    }

    internal bool CanApeReproduceAtCurrentPosition(CritterId apeId, int villageTile, bool ignorePopulationCapacity = false)
    {
        if(!SettlementBirthsEnabled(villageTile))return false;
        var queuedBirths=QueuedSettlementTraining(villageTile,SettlementRecruitKind.Ape);
        if(queuedBirths>0 && GetApeVillageResidentCountByTile(villageTile)+queuedBirths>=GetApeVillagePopulationCapacityByTile(villageTile))return false;
        if (!_critterIndicesById.TryGetValue(apeId.Value, out var index) ||
            !IsLivingApe(_species[index]) || !HasCritterBirthsRemaining(index) ||
            !_apeVillageHomes.TryGetValue(apeId.Value, out var home) || home != villageTile ||
            _apeSettlerTargets.ContainsKey(apeId.Value) ||
            _energy[index] < CritterNutritions.Get(_species[index]).ReproductionThreshold)
        {
            _apeReproductionStalls.Remove(apeId.Value);
            return false;
        }
        if (IsAtOrAdjacentToConnectedApeStructure(index, villageTile))
        {
            _apeReproductionStalls.Remove(apeId.Value);
            return true;
        }
        var position = _positions[index];
        if (!_apeReproductionStalls.TryGetValue(apeId.Value, out var stall) ||
            stall.VillageTile != villageTile || stall.Position != position)
        {
            _apeReproductionStalls[apeId.Value] = (villageTile, position, Tick);
            return false;
        }
        return Tick - stall.SinceTick >= ApeReproductionStallTicks;
    }

    private bool TryFeedApeFromVillage(int apeIndex, CritterNutrition nutrition)
    {
        if (GetApeHomeVillage(_critterIds[apeIndex]) is not { } village)
            return false;
        var villageTile = GetIndex(village);
        // Maintenance feeding is separate from settlement-wide growth meals.
        var feedingThreshold = nutrition.VillageFeedingThreshold;
        // Stored food must not replenish energy drained by an active plague.
        if (IsApeFeedingBlocked(apeIndex) || _plagues.ContainsKey(_critterIds[apeIndex].Value) ||
            _energy[apeIndex] > feedingThreshold ||
            !_apeVillageFood.TryGetValue(villageTile, out var food) ||
            food <= 0)
        {
            return false;
        }

        _apeVillageFood[villageTile] = food - 1;
        _energy[apeIndex] = Math.Min(nutrition.MaximumEnergy, _energy[apeIndex] + 1);
        return true;
    }

    private int FindClaimableApeVillage(int apeIndex)
    {
        var current = _positions[apeIndex];
        var bestTile = -1;
        var bestDistance = int.MaxValue;
        foreach (var pair in _apeStructures)
        {
            if (pair.Value is not ApeStructureKind.Village || !CanJoinApeVillage(_critterIds[apeIndex].Value, pair.Key))
            {
                continue;
            }

            var position = new GridPosition(pair.Key % Width, pair.Key / Width);
            var distance = WrappedManhattanDistance(current, position);
            if (distance <= ApeVillageClaimRadius && distance < bestDistance &&
                (!IsUnemployedResidentApe(apeIndex) || CanApeReachVillage(apeIndex, pair.Key)))
            {
                bestTile = pair.Key;
                bestDistance = distance;
            }
        }
        return bestTile;
    }

    private int FindApeVillageSite(int apeIndex)
    {
        var current = _positions[apeIndex];
        var bestFoodVillage = -1;
        var bestFoodDistance = int.MaxValue;
        var bestHarborVillage = -1;
        var bestHarborDistance = int.MaxValue;
        for (var offsetY = -ApeVillageSearchRadius; offsetY <= ApeVillageSearchRadius; offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }
            var horizontalReach = ApeVillageSearchRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                var candidate = OffsetTile(current, new(offsetX, offsetY));
                var villageTile = GetIndex(candidate);
                if (!TryGetApeVillageAuxiliarySite(
                        apeIndex,
                        villageTile,
                        out _,
                        out var auxiliaryKind))
                {
                    continue;
                }

                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (IsApeFoodDistrict(auxiliaryKind) && distance < bestFoodDistance)
                {
                    bestFoodVillage = villageTile;
                    bestFoodDistance = distance;
                }
                else if (auxiliaryKind is ApeStructureKind.NavalDistrict && distance < bestHarborDistance)
                {
                    bestHarborVillage = villageTile;
                    bestHarborDistance = distance;
                }
            }
        }
        return bestFoodVillage >= 0 ? bestFoodVillage : bestHarborVillage;
    }

    private bool TryGetApeVillageAuxiliarySite(
        int apeIndex,
        int villageTile,
        out int auxiliaryTile,
        out ApeStructureKind auxiliaryKind,
        int knowledgeVillageTile = -1, bool allowOccupiedCenter = false, bool requireVillageSpacing = true)
    {
        auxiliaryTile = -1;
        auxiliaryKind = default;
        if (villageTile < 0 || villageTile >= _terrain.Length ||
            HasBlockingApeStructure(villageTile) || _wolfDenCharges.ContainsKey(villageTile) || _necropolisOwners.ContainsKey(villageTile) ||
            _megaSpiderWebFood.ContainsKey(villageTile) ||
            _teleporters.Contains(villageTile) ||
            (!allowOccupiedCenter && _occupancy[villageTile] >= 0 && _occupancy[villageTile] != apeIndex) ||
            !CanBuildApeStructureOn(villageTile, ApeStructureKind.Village) ||
            !CanLiveOn(CritterSpecies.Ape, villageTile) ||
            (requireVillageSpacing && !IsFarEnoughFromApeVillages(villageTile)))
        {
            return false;
        }

        var village = new GridPosition(villageTile % Width, villageTile / Width);
        foreach (var desiredKind in new[]
        {
            ApeStructureKind.Farm,
            ApeStructureKind.RicePaddy,
            ApeStructureKind.Orchard,
            ApeStructureKind.Aquaculture,
            ApeStructureKind.NavalDistrict,
        })
        {
            foreach (var direction in MovementDirections)
            {
                var y = OffsetTile(village, direction).Y;
                if (y < 0 || y >= Height)
                {
                    continue;
                }
                var candidate = OffsetTile(village, direction);
                var candidateTile = GetIndex(candidate);
                if (!TryGetPathNeighbor(village, direction, out var reachableTile) || reachableTile != candidateTile)
                    continue;
                if (_occupancy[candidateTile] >= 0 || HasBlockingApeStructure(candidateTile) ||
                    _teleporters.Contains(candidateTile) ||
                    _wolfDenCharges.ContainsKey(candidateTile) || _necropolisOwners.ContainsKey(candidateTile) ||
                    _megaSpiderWebFood.ContainsKey(candidateTile) ||
                    !IsValidApeAuxiliaryTile(candidateTile, desiredKind))
                {
                    continue;
                }

                auxiliaryTile = candidateTile;
                auxiliaryKind = desiredKind;
                return true;
            }
        }
        return false;
    }

    private bool IsFarEnoughFromApeVillages(int candidateTile)
    {
        return IsFarEnoughFromCachedVillages(candidateTile);
    }

    private bool HasBlockingApeStructure(int tileIndex) =>
        _terraformBuildings.ContainsKey(GetPosition(tileIndex)) ||
        _apeStructures.TryGetValue(tileIndex, out var structure) && structure is not ApeStructureKind.Ruin;

    private void SetApeStructure(int tileIndex, ApeStructureKind structure)
    {
        if (structure is ApeStructureKind.Village &&
            (!_apeStructures.TryGetValue(tileIndex, out var previous) || previous is not ApeStructureKind.Village))
            _apeVillageFoundedTicks[tileIndex] = Tick;
        InvalidateApeBuildingCounts();
        InvalidateTransportNetwork();
        _apeVillageMergeCheckNeeded = true;
        _apeRuinDecayTicks.Remove(tileIndex);
        _apeResidentialUnderusedSinceTicks.Remove(tileIndex);
        _apeStructures[tileIndex] = structure;
        if (structure is ApeStructureKind.NavalDistrict) RaiseDeepHarborGround(tileIndex);
    }

    private void RaiseDeepHarborGround(int tile)
    {
        if (_terrain[tile] is not Terrain.Shallows || _surfaceWater[tile] is not SurfaceWaterKind.None) return;
        // One elevation unit is four sprite tiles: raise beds submerged by more
        // than a third of the sprite, leaving a small amount of water above them.
        var position = GetPosition(tile);
        var water = GetWaterSurfaceElevation(position) ?? SeaLevel;
        if (water - _elevation[tile] > 1f / 12f)
            SetElevation(position, water - 0.025f);
    }

    private bool IsValidApeAuxiliaryTile(int tileIndex, ApeStructureKind kind) =>
        CanBuildApeStructureOn(tileIndex, kind) &&
        _surfaceCovers[tileIndex] is SurfaceCover.None && kind switch
        {
            ApeStructureKind.Farm =>
                _terrain[tileIndex] is not Terrain.Beach &&
                _biomes[tileIndex] is Biome.Grassland or Biome.Savannah &&
                CanLiveOn(CritterSpecies.Ape, tileIndex),
            ApeStructureKind.RicePaddy =>
                _terrain[tileIndex] is not Terrain.Beach &&
                _biomes[tileIndex] is Biome.Swamp or Biome.Jungle && CanLiveOn(CritterSpecies.Ape, tileIndex),
            ApeStructureKind.Orchard =>
                _terrain[tileIndex] is not Terrain.Beach &&
                _biomes[tileIndex] is Biome.Forest && CanLiveOn(CritterSpecies.Ape, tileIndex),
            ApeStructureKind.Aquaculture => IsApeAquacultureTile(tileIndex),
            ApeStructureKind.LumberCamp =>
                _biomes[tileIndex] is
                    Biome.Forest or Biome.Jungle or Biome.Taiga or Biome.Swamp or Biome.Bog or Biome.Grassland or Biome.Savannah &&
                CanLiveOn(CritterSpecies.Ape, tileIndex),
            ApeStructureKind.NavalDistrict => IsApeHarborTile(tileIndex),
            ApeStructureKind.Market or ApeStructureKind.Library or ApeStructureKind.MilitaryDistrict or ApeStructureKind.LudditeTemple or ApeStructureKind.Castle =>
                CanLiveOn(CritterSpecies.Ape, tileIndex) &&
                _terrain[tileIndex] is not Terrain.Shallows,
            ApeStructureKind.ResidentialDistrict or ApeStructureKind.Shanty =>
                CanLiveOn(CritterSpecies.Ape, tileIndex) &&
                _terrain[tileIndex] is not Terrain.Shallows,
            _ => false,
        };

    private bool IsApeFoodDistrictStructurallyValid(
        int tileIndex,
        ApeStructureKind kind) =>
        CanBuildApeStructureOn(tileIndex, kind) &&
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        (kind is ApeStructureKind.Aquaculture
            ? IsApeAquacultureTile(tileIndex)
            : _terrain[tileIndex] is not Terrain.Beach &&
                CanLiveOn(CritterSpecies.Ape, tileIndex));

    private bool IsApeAquacultureTile(int tileIndex) =>
        _terrain[tileIndex] is Terrain.Shallows ||
        _surfaceWater[tileIndex] is SurfaceWaterKind.FreshwaterLake;

    private bool CanBuildApeStructureOn(int tileIndex, ApeStructureKind kind) =>
        !_necropolisOwners.ContainsKey(tileIndex) &&
        !_vampireLairs.Contains(tileIndex) &&
        (kind is not ApeStructureKind.Village || _terrain[tileIndex] is not Terrain.Shallows) &&
        (kind is ApeStructureKind.NavalDistrict ||
            _surfaceWater[tileIndex] is not SurfaceWaterKind.River);

    private bool IsApeHarborTile(int tileIndex) =>
        _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake ||
        (_terrain[tileIndex] is Terrain.Shallows &&
            _surfaceWater[tileIndex] is SurfaceWaterKind.None);

    private bool IsApeFoodDistrictActive(int tileIndex, ApeStructureKind kind) =>
        IsApeFoodDistrictStructurallyValid(tileIndex, kind) && kind switch
        {
            ApeStructureKind.Farm => _biomes[tileIndex] is Biome.Grassland or Biome.Savannah,
            ApeStructureKind.RicePaddy => _biomes[tileIndex] is Biome.Swamp or Biome.Jungle,
            ApeStructureKind.Orchard => _biomes[tileIndex] is Biome.Forest,
            ApeStructureKind.Aquaculture => IsApeAquacultureTile(tileIndex),
            _ => false,
        };

    public bool IsApeStructureStaffed(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_apeStructures.TryGetValue(tileIndex, out var structure))
            return false;
        if (IsApeFoodDistrict(structure))
            return HasApeFarmer(tileIndex);
        return structure switch
        {
            ApeStructureKind.LumberCamp => HasApeLumberjack(tileIndex),
            ApeStructureKind.Library =>
                _apeAuxiliaryVillages.TryGetValue(tileIndex, out var village) &&
                GetApeScholarCount(village) > 0,
            ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm => false,
            _ => true,
        };
    }

    public bool IsApeStructureOperational(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        return _apeStructures.TryGetValue(tileIndex, out var structure) &&
            structure is not (ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm) &&
            IsApeStructureStaffed(position) &&
            (!IsApeFoodDistrict(structure) || IsApeFoodDistrictActive(tileIndex, structure));
    }

    public double? GetApeStructureProductionPerMinute(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        if (!_apeStructures.TryGetValue(tileIndex, out var structure))
        {
            return null;
        }

        var interval = structure switch
        {
            ApeStructureKind.Farm or ApeStructureKind.RicePaddy or ApeStructureKind.Orchard or
                ApeStructureKind.Aquaculture =>
                GetApeFoodProductionIntervalTicks(tileIndex, structure),
            ApeStructureKind.LumberCamp =>
                GetApeLumberProductionIntervalTicks(_biomes[tileIndex]),
            _ => 0,
        };
        return interval > 0 ? 60d * TicksPerSecond / interval *
            (structure is ApeStructureKind.Orchard ? 0.75 : structure is ApeStructureKind.LumberCamp ? GetApeLumberHarvestYield(_biomes[tileIndex]) : 1) : null;
    }

    public double GetApeStructureWoodProductionPerMinute(GridPosition position) => GetApeStructure(position) switch
    {
        ApeStructureKind.Orchard => 60d * TicksPerSecond / ApeFarmFoodIntervalTicks / 4,
        ApeStructureKind.LumberCamp => GetApeStructureProductionPerMinute(position) ?? 0,
        _ => 0,
    };

    private int GetApeVillageResidentCountByTile(int villageTile) =>
        GetCachedApePopulation(villageTile).Residents;

    private int GetApeVillageSustainingPopulation(int villageTile) =>
        GetCachedApePopulation(villageTile).Sustaining;

    private int GetApeVillagePermanentPopulationCapacityByTile(int villageTile) =>
        ApeVillageBasePopulationCapacity + ApeResidentialPopulationCapacity *
            GetApeStructureCount(villageTile, ApeStructureKind.ResidentialDistrict);

    private int GetApeVillagePopulationCapacityByTile(int villageTile) =>
        GetApeVillagePermanentPopulationCapacityByTile(villageTile) +
            GetApeShantyCapacity(villageTile) * GetApeStructureCount(villageTile, ApeStructureKind.Shanty);

    private int GetApeVillageFoodCapacityByTile(int villageTile) =>
        _barbarianVillageTiles.Contains(villageTile) || _necropolisOwners.ContainsKey(villageTile)
            ? BarbarianVillageFoodCapacity
            : ApeVillageBaseFoodCapacity +
                ApeFoodDistrictStorageCapacity * GetApeFoodDistrictCount(villageTile);

    private int GetApeVillageWoodCapacityByTile(int villageTile) =>
        _barbarianVillageTiles.Contains(villageTile) || _necropolisOwners.ContainsKey(villageTile) ? 50 : ApeMaximumWood + ApeLumberCampWoodCapacity *
            GetApeStructureCount(villageTile, ApeStructureKind.LumberCamp);

    private void AddApeVillageFood(int villageTile, int amount)
    {
        _apeVillageFood.TryGetValue(villageTile, out var food);
        var capacity = GetApeVillageFoodCapacityByTile(villageTile);
        _apeVillageFood[villageTile] = Math.Min(
            Math.Max(food, capacity),
            food + amount);
    }

    private void ClampApeVillageFood(int villageTile)
    {
        if (_apeVillageFood.TryGetValue(villageTile, out var food))
        {
            _apeVillageFood[villageTile] = Math.Min(
                food,
                GetApeVillageFoodCapacityByTile(villageTile));
        }
    }

    private bool IsAtOrAdjacentToConnectedApeStructure(int apeIndex, int villageTile)
    {
        var position = _positions[apeIndex];
        if (WrappedManhattanDistance(
                position,
                new GridPosition(villageTile % Width, villageTile / Width)) <= 1)
        {
            return true;
        }

        if (Connected(position)) return true;
        foreach (var direction in CardinalDirections)
        {
            // Match WrappedManhattanDistance's cube-face neighbors and flat X wrapping.
            var neighbor = Body == WorldBody.Planetoid ? OffsetTile(position, direction)
                : new GridPosition((position.X + direction.X + Width) % Width, position.Y + direction.Y);
            if (Contains(neighbor) && Connected(neighbor)) return true;
        }
        return false;

        bool Connected(GridPosition tile) =>
            _apeAuxiliaryVillages.TryGetValue(GetIndex(tile), out var home) && home == villageTile;
    }

    private void AdvanceApeVillages()
    {
        MergeAdjacentApeVillages();
        AdvanceApeConstructionJobs();
        AdvanceSettlementTraining();
        foreach (var villageTile in _apeStructures
            .Where(pair => pair.Value is ApeStructureKind.Village)
            .Select(pair => pair.Key)
            .ToArray())
        {
            if (_barbarianVillageTiles.Contains(villageTile))
            {
                EnforceBarbarianCampPopulation(villageTile);
                EnsureApeShantyHousing(villageTile);
                RemoveUnneededApeShanties(villageTile, GetApeVillageResidentCountByTile(villageTile));
                if (GetApeVillageSustainingPopulation(villageTile) == 0)
                {
                    RemoveAbandonedApeVillage(villageTile);
                }
                else
                {
                    TrySendApeSettler(villageTile, GetApeVillageResidentCountByTile(villageTile));
                    if (!IsVillageManagementDue(villageTile, GetApeVillageResidentCountByTile(villageTile)))
                        continue;
                    // Camps use the ordinary one-chief rule, but none of the
                    // civilian infrastructure or recruitment progression.
                    TryRecruitApeChieftain(villageTile);
                    TryRecruitBarbarianPirate(villageTile);
                }
                continue;
            }
            var population = GetApeVillageResidentCountByTile(villageTile);
            RemoveUnneededApeShanties(villageTile, population);
            var sustainingPopulation = GetApeVillageSustainingPopulation(villageTile);
            if (sustainingPopulation == 0)
            {
                RemoveAbandonedApeVillage(villageTile);
                continue;
            }

            // Minute-boundary events must run even when this village's staggered
            // management phase falls on a different tick of the second.
            TrySendApeSettler(villageTile, population);
            if (!IsVillageManagementDue(villageTile, population)) continue;

            TryRecoverMissingApeLumberCamp(villageTile, population);

            if (population > 1)
                _apeVillagesWithMultipleResidents.Add(villageTile);
            else if (population == 1 && (_apeVillagesWithMultipleResidents.Contains(villageTile) ||
                HasApeFoodDistrict(villageTile)))
                TryAssignLoneApeFarmer(villageTile);

            if (TryLaunchLoneApeSailorColonist(villageTile, sustainingPopulation))
            {
                RemoveAbandonedApeVillage(villageTile);
                continue;
            }

            TryRecruitApeChieftain(villageTile);
            TryDevelopApeCulture(villageTile);
            if (population >= LargeVillageManagementPopulation || Tick % TicksPerSecond == 0)
                RecruitApeCultureUnits(villageTile);

            CheckVillageRoadPopulation(villageTile, population);
            if (PlannedVillageBuilding(villageTile) is { } plannedBuilding &&
                TryPurchaseApeStructure(villageTile, plannedBuilding))
                _apeBuildingRebuilds.Remove((villageTile, plannedBuilding));

            RemoveLongInactiveApeFoodDistricts(villageTile);

            foreach (var structureTile in _apeAuxiliaryVillages
                .Where(pair => pair.Value == villageTile)
                .Select(pair => pair.Key)
                .ToArray())
            {
                if (!_apeStructures.TryGetValue(structureTile, out var structure))
                {
                    continue;
                }
                if (IsApeFoodDistrict(structure))
                {
                    AdvanceApeFoodDistrict(villageTile, structureTile, structure);
                }
                else if (structure is ApeStructureKind.LumberCamp)
                {
                    AdvanceApeLumberCamp(villageTile, structureTile);
                }
                else if (structure is ApeStructureKind.NavalDistrict)
                {
                    AdvanceApeHarborRecruitment(villageTile, structureTile);
                }
                else if (structure is ApeStructureKind.MilitaryDistrict)
                {
                    AdvanceApeMilitaryRecruitment(villageTile, structureTile);
                }
                else if (structure is ApeStructureKind.Library)
                {
                    AdvanceApeLibrary(villageTile, structureTile);
                }
            }

            population = GetApeVillageResidentCountByTile(villageTile);
            UpdateUnderusedApeResidentialDistricts(villageTile, population);
        }
        MergeAdjacentApeVillages();
    }

    private void RemoveAbandonedApeVillage(int villageTile)
    {
        if(villageTile==_commandVillage && _apeWars.ContainsKey(villageTile))return;
        var abandonedTiles = _apeAuxiliaryVillages
            .Where(pair => pair.Value == villageTile)
            .Select(pair => pair.Key)
            .Append(villageTile)
            .ToArray();
        var villagePosition = new GridPosition(villageTile % Width, villageTile / Width);
        if (!RemoveApeStructureAt(villagePosition))
        {
            return;
        }

        foreach (var abandonedTile in abandonedTiles)
        {
            AddApeRuin(abandonedTile);
        }
    }

    private void TrySendApeSettler(int villageTile, int population)
    {
        // Camps expand through overflow births, not additional food-funded spawns.
        if (_barbarianVillageTiles.Contains(villageTile)) return;
        if (_apeWars.ContainsKey(villageTile)) return;
        if (population < ApeSettlerPopulationThreshold || Tick == 0 ||
            Tick % ApeSettlerCheckIntervalTicks != 0 || NextInt(100) >= ApeSettlerChancePercent) return;
        if (!_apeVillageFood.TryGetValue(villageTile, out var food) || food < ApeSettlerFoodCost) return;
        TryCreateApeSettler(villageTile, food);
    }

    public bool TrySendApeColonist(GridPosition position) => TrySendApeColonist(position, out _);

    public bool TrySendApeColonist(GridPosition position, out string status, bool playerOverride = false)
    {
        status = "Select a village, camp, or settlement destination";
        if (!LifeEnabled || !Contains(position)) return false;
        if (HasVampireLair(position))
            return TrySendVampireColonist(position, out status,playerOverride);
        var clickedTile = GetIndex(position);
        var owner = GetApeStructureVillage(position);
        var villageTile = owner is { } village ? GetIndex(village) : FindNearestApeVillage(clickedTile);
        if (villageTile < 0)
        {
            status = "No village or camp available to send a settler";
            return false;
        }
        var food = _apeVillageFood.GetValueOrDefault(villageTile);
        if (!playerOverride && food < ApeSettlerFoodCost)
        {
            status = $"Needs {ApeSettlerFoodCost} stored food; village has {food} (capacity {GetApeVillageFoodCapacityByTile(villageTile)})";
            return false;
        }
        var target = owner is not null ? FindManualApeSettlerDestination(villageTile) : clickedTile;
        if (target < 0 || !IsApeSettlerDestinationValid(-1, target))
        {
            status = "No valid settlement destination; choose open land away from villages";
            return false;
        }
        if (FindApeSettlerSpawnTile(villageTile) < 0)
        {
            status = "No free land tile beside this village's buildings";
            return false;
        }
        if (!TryCreateApeSettler(villageTile, food, allowInsufficientFood:playerOverride, requestedTargetVillageTile: target, keepDestination: owner is null))
            return false;
        status = $"Ape settler launched! Spent {Math.Min(food,ApeSettlerFoodCost)} food"+
            (food<ApeSettlerFoodCost?" (player supplied the rest)":"");
        return true;
    }

    private int FindManualApeSettlerDestination(int villageTile)
    {
        // A deliberate click must not be blocked by automatic searches that
        // already spent this tick's shared site budget, including while paused.
        var origin = GetPosition(villageTile);
        var minimumDistance = Math.Min(ApeSettlerMinimumDistance,
            Math.Max(ApeVillageMinimumDistance + 1, (Width + Height) / 4));
        for (var attempt = 0; attempt < ApeSettlementRandomProbes; attempt++)
        {
            var tile = NextInt(_terrain.Length);
            if (Suitable(tile)) return tile;
        }
        var start = NextInt(_terrain.Length);
        for (var offset = 0; offset < _terrain.Length; offset++)
        {
            var tile = (start + offset) % _terrain.Length;
            if (Suitable(tile)) return tile;
        }
        return -1;

        bool Suitable(int tile) => WrappedManhattanDistance(GetPosition(tile), origin) >= minimumDistance &&
            IsApeSettlerDestinationValid(-1, tile);
    }

    /// <summary>Seeds a normal two-ape village for manual testing.</summary>
    public bool TrySpawnTestApeVillage(GridPosition position)
        => TrySpawnApeVillage(position, isBarbarian: false);

    /// <summary>Seeds a barbarian two-ape village for manual testing.</summary>
    public bool TrySpawnBarbarianApeVillage(GridPosition position)
        => TrySpawnApeVillage(position, isBarbarian: true);

    private bool TrySpawnApeVillage(GridPosition position, bool isBarbarian)
    {
        var villageTile = GetIndex(position);
        if ((isBarbarian && _terrain[villageTile] is Terrain.Shallows) ||
            !TryGetApeVillageAuxiliarySite(-1, villageTile, out _, out _))
        {
            return false;
        }

        var residents = isBarbarian
            ? IsBarbarianCampCoastal(villageTile)
                ? new[]
                {
                    CritterSpecies.ApeChieftain,
                    CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior,
                    CritterSpecies.ApeSailor, CritterSpecies.ApeSailor, CritterSpecies.ApeSailor, CritterSpecies.ApeSailor, CritterSpecies.ApeSailor,
                }
                : new[]
                {
                    CritterSpecies.ApeChieftain,
                    CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior,
                    CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior, CritterSpecies.ApeWarrior,
                }
            : new[] { CritterSpecies.Ape, CritterSpecies.Ape };
        var spawnTiles = FindApeVillageSpawnTiles(villageTile, residents);
        if (spawnTiles is null)
        {
            return false;
        }

        SetApeStructure(villageTile, ApeStructureKind.Village);
        _apeVillageFood[villageTile] = 0;
        _apeVillageWood[villageTile] = ApeInitialWood;
        _apeVillageIds[villageTile] = _nextApeVillageId++;
        if (isBarbarian)
        {
            _barbarianVillageTiles.Add(villageTile);
            RefreshBarbarianCampCatalog(villageTile);
            InvalidateTransportNetwork();
            _apeVillageWood.Remove(villageTile);
        }

        for (var index = 0; index < residents.Length; index++)
        {
            var residentId = AddCritter(residents[index], GetPosition(spawnTiles[index]));
            SetApeVillageHome(residentId.Value, villageTile);
        }
        return true;
    }

    private bool TryFoundBarbarianCamp(int villageTile, int chancePercent = NaturalBarbarianVillageChancePercent)
    {
        if (_terrain[villageTile] is Terrain.Shallows || !ShouldFoundBarbarianCamp(villageTile, chancePercent))
        {
            return false;
        }

        _barbarianVillageTiles.Add(villageTile);
        RefreshBarbarianCampCatalog(villageTile);
        InvalidateTransportNetwork();
        _apeVillageWood.Remove(villageTile);
        return true;
    }

    private bool ShouldFoundBarbarianCamp(int villageTile, int chancePercent = NaturalBarbarianVillageChancePercent) =>
        (Seed ^ ((ulong)(uint)villageTile * 2_654_435_761UL)) % 100 <
        (ulong)chancePercent;

    private void TryRecruitBarbarianPirate(int villageTile)
    {
        if (!IsBarbarianCampCoastal(villageTile) || _apeVillageHomes.Any(pair =>
            pair.Value == villageTile && _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            _species[residentIndex] is CritterSpecies.ApeSailor))
        {
            return;
        }

        var recruitId = _apeVillageHomes
            .Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
                _species[residentIndex] is CritterSpecies.Ape && CanRecruitApe(residentIndex) &&
                CanLiveOn(CritterSpecies.ApeSailor, GetIndex(_positions[residentIndex])))
            .Select(pair => pair.Key)
            .OrderBy(id => id)
            .FirstOrDefault();
        if (recruitId != 0)
        {
            ChangeCritterSpecies(
                _critterIndicesById[recruitId],
                CritterSpecies.ApeSailor,
                preserveEnergy: true,
                preserveApeVillage: true);
        }
    }

    private bool IsBarbarianCampCoastal(int villageTile)
    {
        if (_terrain[villageTile] is Terrain.Beach)
        {
            return true;
        }
        var village = GetPosition(villageTile);
        return MovementDirections.Any(direction =>
        {
            var y = OffsetTile(village, direction).Y;
            return y >= 0 && y < Height &&
                _terrain[GetIndex(OffsetTile(village, direction))] is Terrain.Shallows;
        });
    }

    private int[]? FindApeVillageSpawnTiles(int villageTile, IReadOnlyList<CritterSpecies> residents)
    {
        var village = GetPosition(villageTile);
        var candidates = Enumerable.Range(0, Width * Height)
            .Where(tile => WrappedManhattanDistance(village, GetPosition(tile)) <= 3)
            .OrderBy(tile => WrappedManhattanDistance(village, GetPosition(tile)))
            .ToArray();
        var tiles = new List<int>(residents.Count);
        foreach (var species in residents)
        {
            var availableTiles = candidates.Where(tile => !tiles.Contains(tile) &&
                _occupancy[tile] < 0 && !_apeStructures.ContainsKey(tile) && CanLiveOn(species, tile));
            var spawn = availableTiles.FirstOrDefault();
            if (!availableTiles.Any())
                return null;
            tiles.Add(spawn);
        }
        return [.. tiles];
    }

    private int FindNearestApeVillage(int targetTile)
    {
        var target = GetPosition(targetTile);
        var nearestVillage = -1;
        var nearestDistance = int.MaxValue;
        foreach (var pair in _apeStructures)
        {
            if (pair.Value is not ApeStructureKind.Village)
            {
                continue;
            }

            var distance = WrappedManhattanDistance(GetPosition(pair.Key), target);
            if (distance < nearestDistance ||
                distance == nearestDistance && pair.Key < nearestVillage)
            {
                nearestVillage = pair.Key;
                nearestDistance = distance;
            }
        }
        return nearestVillage;
    }

    private bool TryCreateApeSettler(
        int villageTile,
        int food,
        bool allowInsufficientFood = false,
        int requestedTargetVillageTile = -1, bool keepDestination = false)
    {
        if(villageTile==_commandVillage)return false;
        var foodCost = ApeSettlerFoodCost;
        if (!allowInsufficientFood && food < foodCost)
        {
            return false;
        }

        var targetVillageTile = requestedTargetVillageTile >= 0
            ? requestedTargetVillageTile
            : FindDistantApeVillageSite(villageTile);
        var spawnTile = targetVillageTile >= 0 ? FindApeSettlerSpawnTile(villageTile) : -1;
        if (spawnTile < 0)
        {
            return false;
        }

        var settler = AddCritter(CritterSpecies.Ape, GetPosition(spawnTile));
        var settlerIndex = _critterIndicesById[settler.Value];
        var provisions = allowInsufficientFood?foodCost:Math.Min(food, foodCost);
        _energy[settlerIndex] = CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy + provisions;
        RememberApeColonistTechnologies(settler.Value, villageTile);
        _apeSettlerTargets[settler.Value] = (villageTile, targetVillageTile);
        if (keepDestination)
            _apeFixedSettlerDestinations.Add(settler.Value);
        _apeVillageFood[villageTile] = Math.Max(0,food-foodCost);
        return true;
    }

    private int FindDistantApeVillageSite(int originVillageTile)
    {
        if (_apeSiteBudgetTick != Tick) { _apeSiteBudgetTick = Tick; _apeSiteBudgetUsed = 0; }
        var origin = GetPosition(originVillageTile);
        var minimumDistance = Math.Min(
            ApeSettlerMinimumDistance,
            Math.Max(ApeVillageMinimumDistance + 1, (Width + Height) / 4));
        // Random probes usually find a site immediately. A bounded rolling scan
        // guarantees sparse sites are eventually visited without a whole-map stall.
        for (var attempt = 0; attempt < Math.Min(ApeSettlementRandomProbes, _terrain.Length) && _apeSiteBudgetUsed < ApeSettlementSiteBudgetPerTick; attempt++)
        {
            var tile = NextInt(_terrain.Length);
            if (Suitable(tile)) return tile;
        }
        var cursor = _apeSettlementScanOffsets.GetValueOrDefault(originVillageTile);
        for (var scanned = 0; scanned < Math.Min(ApeSettlementScanBudget, _terrain.Length) && _apeSiteBudgetUsed < ApeSettlementSiteBudgetPerTick; scanned++)
        {
            var tile = cursor;
            cursor = (cursor + 1) % _terrain.Length;
            _apeSettlementScanOffsets[originVillageTile] = cursor;
            if (Suitable(tile)) return tile;
        }
        return -1;

        bool Suitable(int tile)
        {
            ApeSettlementSiteProbes++;
            _apeSiteBudgetUsed++;
            return WrappedManhattanDistance(GetPosition(tile), origin) >= minimumDistance &&
                IsApeSettlerDestinationValid(-1, tile);
        }
    }

    private int FindApeSettlerSpawnTile(int villageTile)
    {
        foreach (var structureTile in EnumerateConnectedApeStructureTiles(villageTile))
        {
            var structure = GetPosition(structureTile);
            foreach (var direction in MovementDirections)
            {
                var y = OffsetTile(structure, direction).Y;
                if (y < 0 || y >= Height)
                {
                    continue;
                }

                var tileIndex = GetIndex(OffsetTile(structure, direction));
                if (_occupancy[tileIndex] < 0 && !_apeStructures.ContainsKey(tileIndex) &&
                    CanLiveOn(CritterSpecies.Ape, tileIndex))
                {
                    return tileIndex;
                }
            }
        }
        return -1;
    }

    private bool TryBuildNextApeVillageExpansion(int villageTile)
    {
        if (_apeVillageWood.GetValueOrDefault(villageTile) < ApeFoodDistrictWoodCost) return false;
        if (IsSavingForApeBuildingReplacement(villageTile)) return false;
        // Cheap repeatable expansion must not consume every wood delivery before
        // an eligible military district can accumulate its six-wood budget.
        // Do not hold up expansion when there is no legal military site.
        if (GetApeStructureCount(villageTile, ApeStructureKind.MilitaryDistrict) <
                GetApeMilitaryDistrictLimitForPopulation(GetApeVillageResidentCountByTile(villageTile)) &&
            GetApeConstructionCandidates(villageTile, ApeStructureKind.MilitaryDistrict).Count > 0)
            return false;
        foreach (var kind in GetApeVillageExpansionCandidates(villageTile))
        {
            if (TryPurchaseApeStructure(villageTile, kind))
            {
                return true;
            }
        }
        return false;
    }

    private IEnumerable<ApeStructureKind> GetApeVillageExpansionCandidates(int villageTile)
    {
        yield return ApeStructureKind.ResidentialDistrict;
    }

    public static int GetApeStructureFoodCost(ApeStructureKind kind) => kind is ApeStructureKind.LumberCamp or ApeStructureKind.Shanty ? 2 : 0;
    public static int GetApeStructureWealthCost(ApeStructureKind kind) => kind is ApeStructureKind.Library ? 10 : 0;

    public static int GetApeStructureWoodCost(ApeStructureKind kind) => kind switch
    {
        ApeStructureKind.Farm or ApeStructureKind.RicePaddy or ApeStructureKind.Orchard or
            ApeStructureKind.Aquaculture =>
            ApeFoodDistrictWoodCost,
        ApeStructureKind.ResidentialDistrict => ApeResidentialWoodCost,
        ApeStructureKind.Market => 10,
        ApeStructureKind.NavalDistrict => ApeHarborWoodCost,
        ApeStructureKind.Library or ApeStructureKind.MilitaryDistrict or ApeStructureKind.LudditeTemple or ApeStructureKind.Castle => ApeMilitaryDistrictWoodCost,
        _ => 0,
    };

    private int GetApeStructureCount(int villageTile, ApeStructureKind kind) =>
        GetCachedApeBuildingCount(villageTile, kind);

    private bool HasApeStructure(int villageTile, ApeStructureKind kind) =>
        GetApeStructureCount(villageTile, kind) > 0;

    internal static int GetApeMilitaryDistrictLimitForPopulation(int population) =>
        population < FirstApeMilitaryDistrictPopulation ? 0 : 1 + population / ApeMilitaryDistrictPopulationInterval;

    internal static int GetApeInfrastructureLimitForPopulation(int population) =>
        1 + Math.Max(0, population) / ApeInfrastructurePopulationInterval;

    private int GetApeFoodDistrictCount(int villageTile) =>
        GetApeStructureCount(villageTile, ApeStructureKind.Farm) +
        GetApeStructureCount(villageTile, ApeStructureKind.RicePaddy) +
        GetApeStructureCount(villageTile, ApeStructureKind.Orchard) +
        GetApeStructureCount(villageTile, ApeStructureKind.Aquaculture);

    private bool HasApeFoodDistrict(int villageTile) =>
        GetApeFoodDistrictCount(villageTile) > 0;

    private bool TryBuildApeFoodDistrict(int villageTile) =>
        PreferredFoodDistricts(villageTile).Any(kind=>TryPurchaseApeStructure(villageTile,kind));

    private static bool IsApeFoodDistrict(ApeStructureKind kind) =>
        kind is ApeStructureKind.Farm or ApeStructureKind.RicePaddy or ApeStructureKind.Orchard or
            ApeStructureKind.Aquaculture;

    internal bool TryPurchaseApeStructure(int villageTile, ApeStructureKind kind)
    {
        if (!CanStaffNewApeBuilding(villageTile, kind)) return false;
        _apeVillageFood.TryGetValue(villageTile, out var food);
        _apeVillageWood.TryGetValue(villageTile, out var wood);
        var foodCost = GetApeStructureFoodCost(kind);
        var woodCost = GetApeStructureWoodCost(kind);
        var wealthCost = GetApeStructureWealthCost(kind);
        if (food < foodCost || wood < woodCost || _apeVillageWealth.GetValueOrDefault(villageTile) < wealthCost ||
            !TryBuildApeStructure(villageTile, kind, useBuilder: true, out var constructionSite))
        {
            return false;
        }

        _apeVillageFood[villageTile] = food - foodCost;
        _apeVillageWood[villageTile] = wood - woodCost;
        AddApeVillageWealth(villageTile, -wealthCost);
        if (_apeConstructionJobs.TryGetValue(constructionSite, out var job))
        {
            job.Food = foodCost;
            job.Wood = woodCost;
            job.Wealth = wealthCost;
        }
        return true;
    }

    internal bool TryBuildApeStructure(int villageTile, ApeStructureKind kind, bool useBuilder = false) =>
        TryBuildApeStructure(villageTile, kind, useBuilder, out _);

    private bool TryBuildApeStructure(int villageTile, ApeStructureKind kind, bool useBuilder, out int site)
    {
        site = -1;
        if(!SettlementAutomaticBuildingEnabled(villageTile))return false;
        if (useBuilder && !CanStaffNewApeBuilding(villageTile, kind)) return false;
        if (kind is ApeStructureKind.NavalDistrict && HasApeStructure(villageTile, kind)) return false;
        var replacing = _apeBuildingRebuilds.TryGetValue((villageTile, kind), out var pending);
        if (replacing && Tick < pending.Due) return false;
        if ((kind is ApeStructureKind.Market && !CanBuildApeMarket(GetPosition(villageTile))) ||
            !IsApeBuildingTechnologyUnlocked(villageTile, kind) ||
            (kind is ApeStructureKind.Library &&
                (!replacing && GetApeVillageResidentCountByTile(villageTile) < ApeLibraryPopulationThreshold ||
                    HasApeStructure(villageTile, kind))))
        {
            return false;
        }
        if (kind is ApeStructureKind.Village or ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm or ApeStructureKind.LudditeTemple or ApeStructureKind.Castle)
        {
            return false;
        }
        if (useBuilder && ConstructionNeedsLumberjack(villageTile, kind) && !HasVillageLumberjack(villageTile)) return false;
        var constructionTile = FindApeConstructionSite(villageTile, kind);
        site = constructionTile;
        if (constructionTile < 0)
        {
            return false;
        }

        if (useBuilder && ConstructionNeedsLumberjack(villageTile, kind))
            return TryStartApeConstruction(villageTile, constructionTile, kind);
        var recruit = useBuilder ? AvailableBuildingRecruit(villageTile, kind) : 0;
        BuildApeStructureAt(villageTile, constructionTile, kind);
        if (useBuilder) StaffCompletedProductionBuilding(villageTile, constructionTile, kind, recruit);
        return true;
    }

    private void BuildApeStructureAt(int villageTile, int constructionTile, ApeStructureKind kind)
    {
        SetApeStructure(constructionTile, kind);
        _apeAuxiliaryVillages[constructionTile] = villageTile;
        if (IsRoadVillage(villageTile) &&
            (kind is ApeStructureKind.Market or ApeStructureKind.NavalDistrict ||
             HasApeStructure(villageTile, ApeStructureKind.Market) || HasApeStructure(villageTile, ApeStructureKind.NavalDistrict)) &&
            EnsureVillageTransportRoads(villageTile)) RebuildRoadConnections();
        if (IsApeFoodDistrict(kind))
        {
            // Let recruitment and the first harvest finish before assessing another shortage.
            _apeFoodExpansionTicks[villageTile] = Tick + 60 * TicksPerSecond;
            _apeStructureNextActionTicks[constructionTile] = Tick +
                GetApeFoodProductionIntervalTicks(constructionTile, kind);
        }
        else if (kind is ApeStructureKind.LumberCamp)
        {
            _apeLumberExpansionTicks[villageTile] = Tick + 60 * TicksPerSecond;
            _apeStructureNextActionTicks[constructionTile] =
                Tick + GetApeLumberProductionIntervalTicks(_biomes[constructionTile]);
        }
        else if (kind is ApeStructureKind.Market)
        {
            _apeStructureNextActionTicks[constructionTile] = Tick + ApeMarketRecruitmentIntervalTicks;
        }
        else if (kind is ApeStructureKind.NavalDistrict)
        {
            _apeStructureNextActionTicks[constructionTile] =
                Tick + ApeSailorRecruitmentIntervalTicks;
        }
        else if (kind is ApeStructureKind.MilitaryDistrict)
        {
            _apeStructureNextActionTicks[constructionTile] =
                Tick + ApeWarriorRecruitmentIntervalTicks;
        }
    }

    private int FindApeConstructionSite(int villageTile, ApeStructureKind kind)
    {
        if(!SettlementAutomaticBuildingEnabled(villageTile))return -1;
        if (kind is ApeStructureKind.ResidentialDistrict)
        {
            var shanty = _apeAuxiliaryVillages.Where(pair => pair.Value == villageTile &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Shanty)
                .Select(pair => pair.Key).OrderBy(tile => tile).FirstOrDefault(-1);
            if (shanty >= 0 && !_apeConstructionSites.ContainsKey(shanty)) return shanty;
        }
        var candidates = GetApeConstructionCandidates(villageTile, kind);
        if (candidates.Count == 0) return -1;
        if (kind is ApeStructureKind.NavalDistrict && candidates.Any(tile =>
            _terrain[tile] is Terrain.Shallows && _surfaceWater[tile] is SurfaceWaterKind.None))
        {
            candidates.RemoveWhere(tile => _terrain[tile] is not Terrain.Shallows ||
                _surfaceWater[tile] is not SurfaceWaterKind.None);
        }
        if (kind is ApeStructureKind.LumberCamp)
        {
            var fastestInterval = candidates.Min(tile => GetApeLumberProductionIntervalTicks(_biomes[tile]));
            candidates.RemoveWhere(tile => GetApeLumberProductionIntervalTicks(_biomes[tile]) != fastestInterval);
        }
        if(IsApeFoodDistrict(kind))
        {
            var best=candidates.Max(tile=>FoodDistrictOutputPerMinute(tile,kind));
            candidates.RemoveWhere(tile=>FoodDistrictOutputPerMinute(tile,kind)<best);
        }
        var villagePosition = GetPosition(villageTile);
        var nearbyCandidates = candidates
            .Where(tile => WrappedManhattanDistance(GetPosition(tile), villagePosition) <= ApeVillageClusterRadius)
            .OrderBy(tile => tile)
            .ToArray();
        var selectedCandidates = nearbyCandidates.Length > 0 &&
            NextInt(100) < ApeVillageClusterChancePercent
            ? nearbyCandidates
            : candidates.OrderBy(tile => tile).ToArray();
        return selectedCandidates[NextInt(selectedCandidates.Length)];
    }

    private HashSet<int> GetApeConstructionCandidates(int villageTile, ApeStructureKind kind)
    {
        var candidates = new HashSet<int>();
        foreach (var structureTile in EnumerateConnectedApeStructureTiles(villageTile).ToArray())
        {
            var structurePosition = new GridPosition(structureTile % Width, structureTile / Width);
            foreach (var direction in MovementDirections)
            {
                var y = OffsetTile(structurePosition, direction).Y;
                if (y < 0 || y >= Height)
                {
                    continue;
                }
                var candidate = OffsetTile(structurePosition, direction);
                var candidateTile = GetIndex(candidate);
                if (!TryGetPathNeighbor(structurePosition, direction, out var reachableTile) || reachableTile != candidateTile)
                    continue;
                if (_occupancy[candidateTile] < 0 && !_apeConstructionSites.ContainsKey(candidateTile) && !HasBlockingApeStructure(candidateTile) &&
                    !_teleporters.Contains(candidateTile) &&
                    !_wolfDenCharges.ContainsKey(candidateTile) &&
                    !_megaSpiderWebFood.ContainsKey(candidateTile) &&
                    IsValidApeAuxiliaryTile(candidateTile, kind))
                {
                    candidates.Add(candidateTile);
                }
            }
        }

        return candidates;
    }

    private void RemoveLongInactiveApeFoodDistricts(int villageTile)
    {
        foreach (var structureTile in _apeAuxiliaryVillages
            .Where(pair => pair.Value == villageTile)
            .Select(pair => pair.Key)
            .ToArray())
        {
            if (!_apeStructures.TryGetValue(structureTile, out var structure) ||
                !IsApeFoodDistrict(structure))
            {
                continue;
            }

            if (IsApeFoodDistrictActive(structureTile, structure) && HasApeFarmer(structureTile))
            {
                _apeFoodDistrictInactiveSinceTicks.Remove(structureTile);
                continue;
            }

            if (!_apeFoodDistrictInactiveSinceTicks.TryGetValue(structureTile, out var inactiveSince))
            {
                _apeFoodDistrictInactiveSinceTicks[structureTile] = Tick;
            }
            else if (Tick - inactiveSince > (HasApeFarmer(structureTile)
                ? 2L * SeasonSystem.TicksPerYear : SeasonSystem.TicksPerYear / 2L))
            {
                ConvertApeStructureToRuin(structureTile);
            }
        }
    }

    private bool TryLaunchLoneApeSailorColonist(int villageTile, int population)
    {
        if(villageTile==_commandVillage)return false;
        var sailorId = population == 1
            ? _apeVillageHomes
                .Where(pair => pair.Value == villageTile &&
                    _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
                    _species[residentIndex] is CritterSpecies.ApeSailor)
                .Select(pair => pair.Key)
                .FirstOrDefault()
            : 0;
        if (sailorId == 0)
        {
            _loneApeSailorSinceTicks.Remove(villageTile);
            return false;
        }

        if (!_loneApeSailorSinceTicks.TryGetValue(villageTile, out var aloneSince))
        {
            _loneApeSailorSinceTicks[villageTile] = Tick;
            return false;
        }
        if (Tick - aloneSince < LoneApeSailorColonistDelayTicks)
        {
            return false;
        }

        var targetVillageTile = FindDistantApeVillageSite(villageTile);
        if (targetVillageTile < 0)
        {
            _loneApeSailorSinceTicks[villageTile] = Tick;
            return false;
        }

        var sailorIndex = _critterIndicesById[sailorId];
        RememberApeColonistTechnologies(sailorId, villageTile);
        ChangeCritterSpecies(sailorIndex, CritterSpecies.Ape, preserveEnergy: false);
        _energy[sailorIndex] = CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy;
        _apeSettlerTargets[sailorId] = (villageTile, targetVillageTile);
        _loneApeSailorSinceTicks.Remove(villageTile);
        return true;
    }

    private void UpdateUnderusedApeResidentialDistricts(int villageTile, int population)
    {
        var villagePosition = GetPosition(villageTile);
        var districts = _apeAuxiliaryVillages
            .Where(pair => pair.Value == villageTile &&
                _apeStructures.TryGetValue(pair.Key, out var structure) &&
                structure is ApeStructureKind.ResidentialDistrict)
            .Select(pair => pair.Key)
            .OrderBy(tile => WrappedManhattanDistance(GetPosition(tile), villagePosition))
            .ThenBy(tile => tile)
            .ToArray();
        var requiredDistricts = Math.Clamp(
            (population - ApeVillageBasePopulationCapacity + ApeResidentialPopulationCapacity - 1) /
                ApeResidentialPopulationCapacity,
            0,
            districts.Length);

        for (var index = 0; index < requiredDistricts; index++)
        {
            _apeResidentialUnderusedSinceTicks.Remove(districts[index]);
        }

        for (var index = requiredDistricts; index < districts.Length; index++)
        {
            var districtTile = districts[index];
            if (!_apeResidentialUnderusedSinceTicks.TryGetValue(districtTile, out var underusedSince))
            {
                _apeResidentialUnderusedSinceTicks[districtTile] = Tick;
            }
            else if (Tick - underusedSince >= ApeResidentialUnderuseTicks)
            {
                ConvertApeStructureToRuin(districtTile);
            }
        }
    }

    private void ConvertApeStructureToRuin(int tileIndex)
    {
        if (RemoveApeStructureAt(GetPosition(tileIndex)))
        {
            AddApeRuin(tileIndex);
        }
    }

    private void AddApeRuin(int tileIndex)
    {
        SetApeStructure(tileIndex, ApeStructureKind.Ruin);
        var decayTick = Tick + ApeRuinDecayTicks;
        _apeRuinDecayTicks[tileIndex] = decayTick;
        _nextApeRuinDecayTick = Math.Min(_nextApeRuinDecayTick, decayTick);
    }

    private void AdvanceApeRuins()
    {
        if (Tick < _nextApeRuinDecayTick)
        {
            return;
        }

        foreach (var tileIndex in _apeRuinDecayTicks
            .Where(pair => Tick >= pair.Value)
            .Select(pair => pair.Key)
            .ToArray())
        {
            if (_apeStructures.TryGetValue(tileIndex, out var structure) &&
                structure is ApeStructureKind.Ruin)
            {
                _apeStructures.Remove(tileIndex);
                InvalidateTransportNetwork();
            }
            _apeRuinDecayTicks.Remove(tileIndex);
        }
        _nextApeRuinDecayTick = _apeRuinDecayTicks.Count == 0
            ? long.MaxValue
            : _apeRuinDecayTicks.Values.Min();
    }

    private void AdvanceApeFoodDistrict(
        int villageTile,
        int farmTile,
        ApeStructureKind structure)
    {
        AdvanceApeFarmerRecruitment(villageTile, farmTile, structure);
        if (!HasApeFarmer(farmTile))
        {
            _apeStructureNextActionTicks[farmTile] = Tick + GetApeFoodProductionIntervalTicks(farmTile, structure);
            return;
        }
        if (!IsApeFoodDistrictActive(farmTile, structure))
        {
            _apeStructureNextActionTicks[farmTile] = Tick + ApeFarmFoodIntervalTicks;
            return;
        }

        var interval = GetApeFoodProductionIntervalTicks(farmTile, structure);
        if (!_apeStructureNextActionTicks.TryGetValue(farmTile, out var nextTick))
        {
            nextTick = Tick + interval;
        }
        if (Tick < nextTick)
        {
            _apeStructureNextActionTicks[farmTile] = nextTick;
            return;
        }

        do
        {
            // One of each four orchard harvests supplies wood instead of food:
            // three food and one wood per staffed minute.
            var orchardWood = structure is ApeStructureKind.Orchard &&
                (_apeOrchardHarvests[farmTile] = (_apeOrchardHarvests.GetValueOrDefault(farmTile) + 1) % 4) == 0;
            if (orchardWood)
                DepositVillageIncome(villageTile, 1, VillageIncomeResource.Wood);
            else DepositVillageIncome(villageTile, 1, VillageIncomeResource.Food);
            nextTick += interval;
        }
        while (nextTick <= Tick);
        _apeStructureNextActionTicks[farmTile] = nextTick;
    }

    private int GetApeFoodProductionIntervalTicks(
        int structureTile,
        ApeStructureKind structure) => structure switch
        {
            ApeStructureKind.Farm when _biomes[structureTile] is Biome.Savannah =>
                20 * TicksPerSecond,
            ApeStructureKind.Aquaculture => GetApeAquacultureProductionIntervalTicks(
                CalculateTileNutritionCapacity(structureTile)),
            _ => ApeFarmFoodIntervalTicks,
        };

    internal static int GetApeAquacultureProductionIntervalTicks(int nutritionCapacity) =>
        60 * TicksPerSecond / Math.Clamp(nutritionCapacity - 2, 2, 4);

    private void AdvanceApeLumberCamp(int villageTile, int lumberCampTile)
    {
        var interval = GetApeLumberProductionIntervalTicks(_biomes[lumberCampTile]);
        AdvanceApeLumberjackRecruitment(villageTile, lumberCampTile);
        if (!HasApeLumberjack(lumberCampTile))
        {
            _apeStructureNextActionTicks[lumberCampTile] = Tick + interval;
            return;
        }
        if (_apeConstructionWorkers.ContainsKey(_apeLumberjacks[lumberCampTile]))
        {
            _apeStructureNextActionTicks[lumberCampTile] = Tick + interval;
            return;
        }
        if (!_apeStructureNextActionTicks.TryGetValue(lumberCampTile, out var nextTick))
        {
            nextTick = Tick + interval;
        }
        if (Tick < nextTick)
        {
            _apeStructureNextActionTicks[lumberCampTile] = nextTick;
            return;
        }

        do
        {
            DepositVillageIncome(villageTile, GetApeLumberHarvestYield(_biomes[lumberCampTile]), VillageIncomeResource.Wood);
            nextTick += interval;
        }
        while (nextTick <= Tick);
        _apeStructureNextActionTicks[lumberCampTile] = nextTick;
    }

    internal static int GetApeLumberProductionIntervalTicks(Biome biome) =>
        biome switch
        {
            Biome.Jungle => 30 * TicksPerSecond,
            Biome.Forest or Biome.Taiga => 24 * TicksPerSecond,
            Biome.Swamp or Biome.Bog => 60 * TicksPerSecond,
            Biome.Grassland or Biome.Savannah => 120 * TicksPerSecond,
            _ => 40 * TicksPerSecond,
        };

    internal static int GetApeLumberHarvestYield(Biome biome) => 2;

    private void AdvanceApeHarborRecruitment(int villageTile, int harborTile)
    {
        RaiseDeepHarborGround(harborTile);
        if (!_apeStructureNextActionTicks.TryGetValue(harborTile, out var nextTick))
        {
            nextTick = Tick + ApeSailorRecruitmentIntervalTicks;
        }
        if (Tick < nextTick)
        {
            _apeStructureNextActionTicks[harborTile] = nextTick;
            return;
        }

        do
        {
            nextTick += ApeSailorRecruitmentIntervalTicks;
        }
        while (nextTick <= Tick);
        _apeStructureNextActionTicks[harborTile] = nextTick;
        TryRecruitApeSailor(villageTile, harborTile);
    }

    private bool TryRecruitApeSailor(int villageTile, int harborTile)
    {
        if(!SettlementRecruitmentEnabled(villageTile,SettlementRecruitKind.Sailor))return false;
        if (_occupancy[harborTile] >= 0)
        {
            return false;
        }

        var harborCount = _apeAuxiliaryVillages.Count(pair =>
            pair.Value == villageTile &&
            _apeStructures.TryGetValue(pair.Key, out var structure) &&
            structure is ApeStructureKind.NavalDistrict);
        var sailorCount = _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            _species[residentIndex] is CritterSpecies.ApeSailor);
        var population = GetApeVillageResidentCountByTile(villageTile);
        var sailorLimit = GetApeSailorLimitForPopulation(population, harborCount);
        var plannedSailors=sailorCount+QueuedSettlementTraining(villageTile,SettlementRecruitKind.Sailor);
        if (plannedSailors >= sailorLimit)
        {
            return false;
        }

        _apeVillageWood.TryGetValue(villageTile, out var wood);
        var woodCost = plannedSailors == 0 ? 0 : ApeSailorWoodCost;
        if (wood < woodCost)
        {
            return false;
        }

        var harbor = new GridPosition(harborTile % Width, harborTile / Width);
        var civilians = _apeVillageHomes
            .Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
                _species[residentIndex] is CritterSpecies.Ape && CanRecruitApeForRole(residentIndex,CritterSpecies.ApeSailor) &&
                !_apeCarriedFood.ContainsKey(pair.Key))
            .Select(pair => pair.Key)
            .ToArray();
        if (civilians.Length <= 1)
        {
            return false;
        }

        var recruitId = civilians
            .OrderBy(id => WrappedManhattanDistance(
                _positions[_critterIndicesById[id]],
                harbor))
            .ThenBy(id => id)
            .First();
        var recruitIndex = _critterIndicesById[recruitId];
        ChangeCritterSpecies(
            recruitIndex,
            CritterSpecies.ApeSailor,
            preserveEnergy: true,
            preserveApeVillage: true);
        MoveCritter(recruitIndex, harborTile, harbor);
        _apeVillageWood[villageTile] = wood - woodCost;
        return true;
    }

    internal static int GetApeSailorLimitForPopulation(int population) =>
        GetApeSailorLimitForPopulation(population, harborCount: 1);

    internal static int GetApeSailorLimitForPopulation(int population, int harborCount) =>
        Math.Min(
            ApeSailorsPerHarbor * Math.Max(0, harborCount),
            Math.Max(0, population) / 5);

    private void AdvanceApeMilitaryRecruitment(int villageTile, int militaryDistrictTile)
    {
        if (!_apeStructureNextActionTicks.TryGetValue(militaryDistrictTile, out var nextTick))
        {
            nextTick = Tick + ApeWarriorRecruitmentIntervalTicks;
        }
        if (Tick < nextTick)
        {
            _apeStructureNextActionTicks[militaryDistrictTile] = nextTick;
            return;
        }

        do
        {
            nextTick += ApeWarriorRecruitmentIntervalTicks;
        }
        while (nextTick <= Tick);
        _apeStructureNextActionTicks[militaryDistrictTile] = nextTick;
        TryRecruitApeWarrior(villageTile, militaryDistrictTile);
    }

    private bool TryRecruitApeWarrior(int villageTile, int militaryDistrictTile)
    {
        if(!SettlementRecruitmentEnabled(villageTile,SettlementRecruitKind.Warrior))return false;
        if (_occupancy[militaryDistrictTile] >= 0 || _apeVillageWealth.GetValueOrDefault(villageTile) < 1)
        {
            return false;
        }

        var militaryDistrictCount = GetApeStructureCount(
            villageTile,
            ApeStructureKind.MilitaryDistrict);
        var warriorCount = _apeVillageHomes.Count(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            IsApeMilitary(_species[residentIndex]) && _species[residentIndex] is not CritterSpecies.ApeRoyalGuard && !IsApeConscript(_critterIds[residentIndex]));
        var plannedWarriors=warriorCount+QueuedSettlementTraining(villageTile,SettlementRecruitKind.Warrior);
        if (plannedWarriors >= GetApeWarriorLimitForMilitaryDistricts(militaryDistrictCount))
        {
            return false;
        }

        _apeVillageWood.TryGetValue(villageTile, out var wood);
        var woodCost = ProfessionalRecruitmentWoodCost;
        if (wood < woodCost || _apeVillageWealth.GetValueOrDefault(villageTile) < ProfessionalRecruitmentWealthCost)
        {
            return false;
        }

        var district = GetPosition(militaryDistrictTile);
        var civilians = _apeVillageHomes
            .Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
                _species[residentIndex] is CritterSpecies.Ape && CanRecruitApe(residentIndex) &&
                !_apeCarriedFood.ContainsKey(pair.Key))
            .Select(pair => pair.Key)
            .ToArray();
        if (civilians.Length <= 1)
        {
            return false;
        }

        var recruitId = civilians
            .OrderBy(id => WrappedManhattanDistance(
                _positions[_critterIndicesById[id]],
                district))
            .ThenBy(id => id)
            .First();
        var recruitIndex = _critterIndicesById[recruitId];
        ChangeCritterSpecies(
            recruitIndex,
            CritterSpecies.ApeWarrior,
            preserveEnergy: true,
            preserveApeVillage: true);
        MoveCritter(recruitIndex, militaryDistrictTile, district);
        _apeVillageWood[villageTile] = wood - woodCost;
        _barracksWarriors.Add(recruitId);
        AddApeVillageWealth(villageTile, -ProfessionalRecruitmentWealthCost);
        return true;
    }

    private bool TryRecruitApeChieftain(int villageTile)
    {
        if(!SettlementRecruitmentEnabled(villageTile,SettlementRecruitKind.Chief))return false;
        if(QueuedSettlementTraining(villageTile,SettlementRecruitKind.Chief)>0)return false;
        if (!_barbarianVillageTiles.Contains(villageTile) && GetApeVillageResidentCountByTile(villageTile) <= 4)
        {
            _apeStructureNextActionTicks.Remove(villageTile);
            return false;
        }
        if (!_barbarianVillageTiles.Contains(villageTile) && !CanStaffNewApeBuilding(villageTile, ApeStructureKind.Farm)) return false;
        if (GetApeCultureDefinition(villageTile)?.ReplacesChieftain is true)
            return RecruitApeCultureLeader(villageTile);
        var hasChieftain = _apeVillageHomes.Any(pair =>
            pair.Value == villageTile &&
            _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
            _species[residentIndex] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen);
        if (hasChieftain)
        {
            // A subsequent vacancy begins a fresh recruitment cooldown.
            _apeStructureNextActionTicks.Remove(villageTile);
            return false;
        }

        if (!_apeStructureNextActionTicks.TryGetValue(villageTile, out var nextTick))
        {
            _apeStructureNextActionTicks[villageTile] = Tick + ApeChieftainRecruitmentIntervalTicks;
            return false;
        }
        if (Tick < nextTick)
        {
            return false;
        }

        var village = GetPosition(villageTile);
        var civilians = _apeVillageHomes
            .Where(pair => pair.Value == villageTile &&
                _critterIndicesById.TryGetValue(pair.Key, out var residentIndex) &&
                _species[residentIndex] is CritterSpecies.Ape && CanRecruitApeForRole(residentIndex,CritterSpecies.ApeChieftain) &&
                !_apeCarriedFood.ContainsKey(pair.Key))
            .Select(pair => pair.Key)
            .ToArray();
        if (civilians.Length <= 1)
        {
            return false;
        }

        var recruitId = civilians
            .OrderBy(id => WrappedManhattanDistance(
                _positions[_critterIndicesById[id]],
                village))
            .ThenBy(id => id)
            .First();
        ChangeCritterSpecies(
            _critterIndicesById[recruitId],
            CritterSpecies.ApeChieftain,
            preserveEnergy: true,
            preserveApeVillage: true);
        _apeStructureNextActionTicks.Remove(villageTile);
        return true;
    }

    internal static int GetApeWarriorLimitForMilitaryDistricts(int militaryDistrictCount) =>
        ApeWarriorsPerMilitaryDistrict * Math.Max(0, militaryDistrictCount);

    internal static bool CanSpeciesReproduce(CritterSpecies species) =>
        CritterNutritions.Get(species).CanReproduce;

    private int FindWolfDenSite(int wolfIndex, bool allowExisting = true)
    {
        var current = _positions[wolfIndex];
        var fallback = -1;
        var fallbackDistance = int.MaxValue;
        var bestHill = -1;
        var bestHillDistance = int.MaxValue;
        var hillTies = 0;
        var bestExistingDen = -1;
        var bestExistingDistance = int.MaxValue;
        var existingTies = 0;
        for (var offsetY = -WolfDenSearchRadius; offsetY <= WolfDenSearchRadius; offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }
            var horizontalReach = WolfDenSearchRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                var candidate = OffsetTile(current, new(offsetX, offsetY));
                var tileIndex = GetIndex(candidate);
                if (!IsValidWolfDenSite(wolfIndex, tileIndex) ||
                    (!allowExisting && _wolfDenCharges.ContainsKey(tileIndex)))
                {
                    continue;
                }

                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (_wolfDenCharges.ContainsKey(tileIndex))
                {
                    if (distance < bestExistingDistance)
                    {
                        bestExistingDen = tileIndex;
                        bestExistingDistance = distance;
                        existingTies = 1;
                    }
                    else if (distance == bestExistingDistance && NextInt(++existingTies) == 0)
                    {
                        bestExistingDen = tileIndex;
                    }
                    continue;
                }

                if (distance < fallbackDistance)
                {
                    fallback = tileIndex;
                    fallbackDistance = distance;
                }

                if (_terrain[tileIndex] is Terrain.Hills or Terrain.Highlands && distance < bestHillDistance)
                {
                    bestHill = tileIndex;
                    bestHillDistance = distance;
                    hillTies = 1;
                }
                else if (_terrain[tileIndex] is Terrain.Hills or Terrain.Highlands &&
                    distance == bestHillDistance && NextInt(++hillTies) == 0)
                {
                    bestHill = tileIndex;
                }
            }
        }
        return bestExistingDen >= 0 ? bestExistingDen : bestHill >= 0 ? bestHill : fallback;
    }

    private bool IsValidWolfDenSite(int wolfIndex, int tileIndex) =>
        tileIndex >= 0 && tileIndex < _terrain.Length &&
        _terrain[tileIndex] is not Terrain.Shallows &&
        !_apeStructures.ContainsKey(tileIndex) && !_necropolisOwners.ContainsKey(tileIndex) &&
        !_megaSpiderWebFood.ContainsKey(tileIndex) && !_teleporters.Contains(tileIndex) &&
        (_wolfDenCharges.ContainsKey(tileIndex) || HasWolfDenSpacing(tileIndex)) &&
        WolfDenHasSpace(tileIndex, _critterIds[wolfIndex].Value) &&
        (_occupancy[tileIndex] < 0 || _occupancy[tileIndex] == wolfIndex) &&
        CanLiveOn(CritterSpecies.Wolf, tileIndex);

    internal CritterSpecies ChooseOffspringSpecies(CritterSpecies parentSpecies,GridPosition? reproductionTile=null)
    {
        if (!SentienceEnabled && parentSpecies is CritterSpecies.Monkey)
            return CritterSpecies.Monkey;

        if (parentSpecies is CritterSpecies.Squid)
        {
            return CritterSpecies.SquidEgg;
        }
        if (parentSpecies is CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or
            CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack)
        {
            return CritterSpecies.Ape;
        }

        var branchCount = CritterEvolution.GetEvolvedSpeciesCount(parentSpecies);
        var branchIndex = branchCount > 0 ? NextInt(branchCount) : 0;
        return CritterEvolution.ChooseOffspring(
            parentSpecies,
            NextInt(CritterEvolution.MaximumChanceSteps),
            CritterEvolution.GetOffspringEvolutionChanceSteps(
                parentSpecies,
                EvolutionChanceSteps,reproductionTile is {} tile?GetRadiation(tile):0),
            branchIndex);
    }

    private bool TryChangeCritterSpecies(GridPosition position, bool evolve)
    {
        if (!Contains(position))
        {
            return false;
        }

        var tileIndex = GetIndex(position);
        var critterIndex = _occupancy[tileIndex];
        if (critterIndex < 0)
        {
            return false;
        }

        var currentSpecies = _species[critterIndex];
        _slowApeMovementScheduled[critterIndex] = false;
        if (evolve && !SentienceEnabled && currentSpecies is CritterSpecies.Monkey)
            return false;

        var branchCount = CritterEvolution.GetEvolvedSpeciesCount(currentSpecies);
        var changed = evolve
            ? CritterEvolution.TryGetEvolvedSpecies(
                currentSpecies,
                branchCount > 0 ? NextInt(branchCount) : 0,
                out var targetSpecies)
            : CritterEvolution.TryGetDevolvedSpecies(currentSpecies, out targetSpecies);
        if (!changed)
        {
            return false;
        }

        ChangeCritterSpecies(critterIndex, targetSpecies, preserveEnergy: true);
        return true;
    }

    private void ChangeCritterSpecies(
        int critterIndex,
        CritterSpecies targetSpecies,
        bool preserveEnergy,
        bool preserveApeVillage = false)
    {
        if (IsCritterHeld(_critterIds[critterIndex])) return;
        var currentSpecies = _species[critterIndex];
        // Recruitment and war-role restoration must never employ infected apes
        // or turn an undead resident back into a living specialist.
        if (preserveApeVillage && targetSpecies != currentSpecies &&
            IsLivingApe(targetSpecies) &&
            (!IsLivingApe(currentSpecies) || targetSpecies is not CritterSpecies.Ape && !CanRecruitApeForRole(critterIndex,targetSpecies)))
            return;
        if (targetSpecies is CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast && currentSpecies is not (CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast) &&
            _lichArmy.TryGetValue(_critterIds[critterIndex].Value, out var lichOwner) &&
            GetLichUndeadWarriorCount(new CritterId(lichOwner)) >= LichUndeadWarriorLimit) return;
        if (IsLivingApe(currentSpecies) && targetSpecies is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.Vampire)
            DiscardApeEquipment(critterIndex);
        UntrackLichWarrior(_critterIds[critterIndex].Value);
        _speciesCounts[(int)currentSpecies]--;
        _speciesCounts[(int)targetSpecies]++;
        RecordCritterExistence(_critterIds[critterIndex], targetSpecies);
        if (PlanktonRecoveryEnabled && currentSpecies is CritterSpecies.Plankton &&
            targetSpecies is not CritterSpecies.Plankton &&
            GetCritterCount(CritterSpecies.Plankton) == 0)
        {
            _nextPlanktonRecoveryTick = Tick + PlanktonRecoveryIntervalTicks;
        }
        _species[critterIndex] = targetSpecies;
        if(!IsLivingApe(currentSpecies))RegisterAlbinoApe(_critterIds[critterIndex],targetSpecies);
        if (!IsLivingApe(targetSpecies)) _discardedApeEquipment.Remove(_critterIds[critterIndex].Value);
        TrackLichWarrior(critterIndex);
        RefreshApePopulationMember(_critterIds[critterIndex].Value);
        var critterId = _critterIds[critterIndex].Value;
        if (!IsLivingApe(targetSpecies)) _apeRefugees.Remove(critterId);
        _chieftainAttackTargets.Remove(critterId);
        if (currentSpecies != targetSpecies)
            DetachApeWorker(critterId);
        DetachVampireFromLair(critterId);
        if (!CanEarnWarriorVeterancy(critterIndex) ||
            (!preserveApeVillage && targetSpecies is not (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard)))
        {
            _warriorCombatKills.Remove(critterId);
        }
        _toothedWhaleHunts.Remove(critterId);
        if (!IsLivingApe(targetSpecies) || targetSpecies is CritterSpecies.ApeSailor)
        {
            _plagues.Remove(critterId);
        }
        DetachWolfFromDens(critterId);
        DetachMegaSpiderFromWeb(critterId);
        if (!preserveApeVillage)
        {
            DetachApeFromVillage(critterId, countedAsResident: currentSpecies is not CritterSpecies.Dog);
        }
        var nutrition = CritterNutritions.Get(targetSpecies);
        _energy[critterIndex] = preserveEnergy && nutrition.MaximumEnergy > 0
            ? Math.Clamp(_energy[critterIndex], 1, nutrition.MaximumEnergy)
            : nutrition.InitialEnergy;
        _nextMovementTicks[critterIndex] = GetFirstMovementTick(
            targetSpecies,
            _critterIds[critterIndex]);
        _nextMetabolismTicks[critterIndex] = GetFirstMetabolismTick(nutrition, _critterIds[critterIndex]);
        _preyTargets[critterIndex] = -1;
        _damageFlashUntilTicks[critterIndex] = 0;
        _sicknessDamageFlashes[critterIndex] = false;
        _radiationDamageFlashes[critterIndex] = false;
        _radiationExposureTicks[critterIndex] = 0;
        _atmosphereExposureTicks[critterIndex] = 0;
        _atmosphereDamageFlashes[critterIndex] = false;
    }

    private bool HasSquidEggHatchPreyNearby(int eggIndex)
    {
        var eggPosition = _positions[eggIndex];
        for (var offsetY = -SquidEggHatchRadius; offsetY <= SquidEggHatchRadius; offsetY++)
        {
            var y = eggPosition.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }

            var horizontalRadius = SquidEggHatchRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalRadius; offsetX <= horizontalRadius; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }

                var occupant = _occupancy[GetIndex(OffsetTile(eggPosition, new(offsetX, offsetY)))];
                if (occupant >= 0 && CanPursuePreyAtDistance(
                    CritterSpecies.Squid,
                    _species[occupant],
                    Math.Abs(offsetX) + Math.Abs(offsetY)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private GridPosition? FindBirthPosition(
        int parentIndex,
        CritterSpecies offspringSpecies,
        IReadOnlySet<GridPosition> reservedBirthTiles)
    {
        // A mutation is placed without checking whether the new species can
        // live or feed there. Ordinary fish breeding retains its water preference.
        var prefersWater = offspringSpecies is CritterSpecies.Fish && _species[parentIndex] is CritterSpecies.Fish;
        var birthDirections = offspringSpecies is CritterSpecies.Fish
            ? MovementDirections
            : CardinalDirections;
        var startDirection = NextInt(birthDirections.Length);
        var parentPosition = _positions[parentIndex];
        GridPosition? fallback = null;
        for (var offset = 0; offset < birthDirections.Length; offset++)
        {
            var direction = birthDirections[(startDirection + offset) % birthDirections.Length];
            var candidate = OffsetTile(parentPosition, direction);
            if (!Contains(candidate) || reservedBirthTiles.Contains(candidate))
            {
                continue;
            }

            var tileIndex = GetIndex(candidate);
            if (_occupancy[tileIndex] >= 0 || !CanOccupyMegaWall(offspringSpecies, tileIndex))
                continue;

            if (!prefersWater || CanLiveOn(offspringSpecies, tileIndex))
                return candidate;

            fallback ??= candidate;
        }

        return fallback;
    }

    private long GetFirstMetabolismTick(CritterNutrition nutrition, CritterId id) =>
        nutrition.HasMetabolism
            // Spread simultaneous spawns over one second without consuming random numbers.
            ? Tick + nutrition.MetabolismIntervalTicks + (id.Value - 1) % TicksPerSecond
            : long.MaxValue;

    private void AdvanceSchedule(ref long nextTick, int intervalTicks)
    {
        do
        {
            nextTick += intervalTicks;
        }
        while (nextTick <= Tick);
    }

    private GridPosition? TryMove(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null,
        bool allowPredation = true)
    {
        var startDirection = NextInt(MovementDirections.Length);
        var current = _positions[critterIndex];
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            if (!TryGetPathNeighbor(current, direction, out var destinationIndex)) continue;
            var candidate = GetPosition(destinationIndex);
            if (reservedPrey?.Contains(candidate) is true) continue;
            if (_occupancy[destinationIndex] >= 0)
            {
                var preyIndex = _occupancy[destinationIndex];
                if (_species[critterIndex] is CritterSpecies.Fish &&
                    _species[preyIndex] is CritterSpecies.Worm &&
                    TryShoveWorm(critterIndex, destinationIndex, reservedPrey))
                {
                    MoveCritter(critterIndex, destinationIndex, candidate);
                    return null;
                }
                if (CanPursuePrey(critterIndex, preyIndex))
                {
                    if (allowPredation && reservedPrey?.Contains(candidate) is not true)
                    {
                        return candidate;
                    }
                    if (!allowPredation)
                    {
                        continue;
                    }
                }
                if (CanCritterLiveOn(critterIndex, destinationIndex) &&
                    TryShoveMovementBlocker(critterIndex, destinationIndex, reservedPrey))
                {
                    MoveCritter(critterIndex, destinationIndex, candidate);
                    return null;
                }
                if (CanSquadLeaderSwap(critterIndex, destinationIndex, reservedPrey) &&
                    TrySwapPastMovementBlocker(critterIndex, destinationIndex, reservedPrey))
                    return null;
                continue;
            }

            if (!CanCritterLiveOn(critterIndex, destinationIndex))
            {
                continue;
            }

            MoveCritter(critterIndex, destinationIndex, candidate);
            return null;
        }

        return null;
    }

    private GridPosition? TryMoveStranded(int critterIndex)
    {
        var species = _species[critterIndex];
        var current = _positions[critterIndex];
        var startDirection = NextInt(MovementDirections.Length);

        // Escape immediately when valid habitat is directly reachable.
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var destinationIndex = GetIndex(candidate);
            if (_occupancy[destinationIndex] < 0 && CanLiveOn(species, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, candidate);
                return null;
            }
        }

        var recoveryTarget = FindNearestOpenHabitat(
            species,
            current,
            StrandedRecoverySearchRadius);
        GridPosition? bestStep = null;
        var bestDistance = int.MaxValue;
        var ties = 0;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height ||
                _occupancy[GetIndex(candidate)] >= 0 ||
                !CanOccupyMegaWall(species, GetIndex(candidate)) ||
                IsWhaleMountain(species, GetIndex(candidate)))
            {
                continue;
            }

            if (recoveryTarget is null)
            {
                bestStep = candidate;
                break;
            }

            var distance = WrappedManhattanDistance(candidate, recoveryTarget.Value);
            if (distance < bestDistance)
            {
                bestStep = candidate;
                bestDistance = distance;
                ties = 1;
            }
            else if (distance == bestDistance && NextInt(++ties) == 0)
            {
                bestStep = candidate;
            }
        }

        if (bestStep is not null)
        {
            MoveCritter(critterIndex, GetIndex(bestStep.Value), bestStep.Value);
        }
        return null;
    }

    private GridPosition? FindNearestOpenHabitat(
        CritterSpecies species,
        GridPosition origin,
        int searchRadius)
    {
        GridPosition? selected = null;
        var bestDistance = int.MaxValue;
        var ties = 0;
        for (var offsetY = -searchRadius; offsetY <= searchRadius; offsetY++)
        {
            var y = origin.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }
            var horizontalReach = searchRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                var candidate = OffsetTile(origin, new(offsetX, offsetY));
                var candidateIndex = GetIndex(candidate);
                if (_occupancy[candidateIndex] >= 0 || !CanLiveOn(species, candidateIndex))
                {
                    continue;
                }

                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (distance < bestDistance)
                {
                    selected = candidate;
                    bestDistance = distance;
                    ties = 1;
                }
                else if (distance == bestDistance && NextInt(++ties) == 0)
                {
                    selected = candidate;
                }
            }
        }
        return selected;
    }

    private GridPosition? TryMovePlankton(int critterIndex)
    {
        return TryMove(critterIndex);
    }

    private bool IsPlanktonFeedingTick(int critterIndex) =>
        Tick % PlanktonFeedingIntervalTicks ==
            _critterIds[critterIndex].Value % PlanktonFeedingIntervalTicks;

    private GridPosition? TryMoveSquidEgg(int critterIndex)
    {
        TryMove(critterIndex);
        if (_terrain[GetIndex(_positions[critterIndex])] is Terrain.Shallows)
        {
            ChangeCritterSpecies(critterIndex, CritterSpecies.Squid, preserveEnergy: false);
        }
        return null;
    }

    private GridPosition? TryMoveTrilobiteLike(int critterIndex,IReadOnlySet<GridPosition>? reservedPrey)
    {
        var species = _species[critterIndex];
        if (TryFleePredators(critterIndex, TrilobitePredatorFleeRadius))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(species);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyFeedingTile(
                critterIndex,
                species,
                TrilobitePerceptionRadius,
                reservedPrey))
        {
            return null;
        }

        if(species is CritterSpecies.Worm)
            return TryMoveHunter(critterIndex,TrilobitePerceptionRadius,reservedPrey);

        if (TryReturnToDeepSeaTerrain(critterIndex, species))
        {
            return null;
        }

        return TryMove(critterIndex);
    }

    private bool TryReturnToDeepSeaTerrain(int critterIndex, CritterSpecies species)
    {
        var current = _positions[critterIndex];
        if (IsPreferredDeepSeaTerrain(species, GetIndex(current)))
        {
            return false;
        }

        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var destinationIndex = GetIndex(candidate);
            if (IsPreferredDeepSeaTerrain(species, destinationIndex) &&
                CanLiveOn(species, destinationIndex) &&
                CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, candidate);
                return true;
            }
        }

        return false;
    }

    private bool IsPreferredDeepSeaTerrain(CritterSpecies species, int tileIndex) =>
        species is CritterSpecies.Nautilus
            ? _terrain[tileIndex] is Terrain.Ocean || IsNautilusFeedingTile(tileIndex)
            : species is CritterSpecies.Worm
                ? IsWormFeedingTile(tileIndex)
                : IsTrilobiteFeedingTile(tileIndex);

    private GridPosition? TryMoveHunter(
        int critterIndex,
        int perceptionRadius,
        IReadOnlySet<GridPosition>? reservedPrey,
        bool huntWhenFull = false,
        GridPosition? preferredTarget = null)
    {
        var predatorSpecies = _species[critterIndex];
        var prioritizeTargetDirection = predatorSpecies is CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale;
        if (TryFollowVillageChieftain(critterIndex, reservedPrey, out var escortPrey))
            return escortPrey;
        if (predatorSpecies is CritterSpecies.ApeWarrior &&
            TryMoveVillageDefenseWarrior(critterIndex, reservedPrey, out var squadPrey))
            return squadPrey;
        if (predatorSpecies is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen && !IsBarbarianApe(critterIndex) &&
            TryHandleApeSettlementReturn(critterIndex, reservedPrey, out var returnMovement))
            return returnMovement;
        var engagingRivalFaction = false;
        if (IsApeMilitary(predatorSpecies) && !IsBarbarianApe(critterIndex))
        {
            var defensiveTarget = FindHunterPrey(critterIndex, predatorSpecies, perceptionRadius, reservedPrey);
            preferredTarget ??= defensiveTarget;
            if (defensiveTarget is { } position && IsBarbarianApe(_occupancy[GetIndex(position)]))
            {
                preferredTarget = position;
                engagingRivalFaction = true;
            }
        }
        if (IsBarbarianApe(critterIndex) && FindHunterPrey(critterIndex, predatorSpecies,
            perceptionRadius, reservedPrey, rivalFactionsOnly: true) is { } rivalPosition)
        {
            preferredTarget = rivalPosition;
            engagingRivalFaction = true;
        }
        if (IsLivingApe(predatorSpecies) &&
            (IsBarbarianApe(critterIndex) ||
                predatorSpecies is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) &&
            !engagingRivalFaction && TryPrioritizeApeReproduction(critterIndex, reservedPrey))
        {
            return null;
        }
        if (!engagingRivalFaction && IsBarbarianApe(critterIndex) && IsLivingApe(predatorSpecies))
        {
            if (TryFeedApeFoliage(critterIndex) ||
                (_energy[critterIndex] < CritterNutritions.Get(predatorSpecies).MaximumEnergy &&
                    TryMoveToAdjacentApeFoliage(critterIndex)))
            {
                _preyTargets[critterIndex] = -1;
                return null;
            }
        }
        if (!engagingRivalFaction && IsBarbarianApe(critterIndex) && !ShouldApeHunt(critterIndex))
        {
            _preyTargets[critterIndex] = -1;
            return TryMove(critterIndex, reservedPrey, allowPredation: false);
        }
        if ((UsesEnergyHuntingRule(predatorSpecies) &&
                !CritterNutritions.Get(predatorSpecies).WantsToHuntAt(_energy[critterIndex])) ||
            (!huntWhenFull && predatorSpecies is not (CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf) &&
                _energy[critterIndex] >= CritterNutritions.Get(predatorSpecies).MaximumEnergy))
        {
            _preyTargets[critterIndex] = -1;
            return TryMove(critterIndex, reservedPrey,
                allowPredation: !UsesEnergyHuntingRule(predatorSpecies));
        }

        var target = preferredTarget ?? FindHunterPrey(
            critterIndex,
            predatorSpecies,
            perceptionRadius,
            reservedPrey);
        if (target is null)
        {
            _preyTargets[critterIndex] = -1;
            return TryMove(critterIndex, reservedPrey);
        }

        _preyTargets[critterIndex] = GetIndex(target.Value);
        RememberChieftainTarget(critterIndex, _occupancy[GetIndex(target.Value)]);
        var current = _positions[critterIndex];
        var currentDistance = WrappedManhattanDistance(current, target.Value);
        var bestDistance = currentDistance;
        GridPosition? best = null;
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            if (!TryGetPathNeighbor(current, direction, out var destinationIndex)) continue;
            var candidate = GetPosition(destinationIndex);
            if (reservedPrey?.Contains(candidate) is true) continue;
            if (_occupancy[destinationIndex] >= 0)
            {
                var preyIndex = _occupancy[destinationIndex];
                if (candidate == target &&
                    (CanCritterLiveOn(critterIndex, destinationIndex) ||
                        CanWolfStrikeAdjacentFish(critterIndex, preyIndex) ||
                        CanMonkeyEatAdjacentPrey(critterIndex, preyIndex) ||
                        CanStrikeAdjacentSmallPrey(critterIndex, preyIndex)) &&
                    reservedPrey?.Contains(candidate) is not true)
                {
                    return candidate;
                }
                if (CanCritterLiveOn(critterIndex, destinationIndex) &&
                    !prioritizeTargetDirection &&
                    TryShoveMovementBlocker(critterIndex, destinationIndex, reservedPrey))
                {
                    MoveCritter(critterIndex, destinationIndex, candidate);
                    return null;
                }
                if (prioritizeTargetDirection && CanCritterLiveOn(critterIndex, destinationIndex) &&
                    CanShoveMovementBlocker(critterIndex, destinationIndex, reservedPrey))
                {
                    var blockedDistance = WrappedManhattanDistance(candidate, target.Value);
                    if (blockedDistance < bestDistance)
                    {
                        bestDistance = blockedDistance;
                        best = candidate;
                    }
                }
                continue;
            }
            if (!CanCritterLiveOn(critterIndex, destinationIndex))
            {
                continue;
            }

            var distance = WrappedManhattanDistance(candidate, target.Value);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        if (best is null)
        {
            return TryMove(critterIndex, reservedPrey);
        }

        if (_occupancy[GetIndex(best.Value)] >= 0 &&
            !TryShoveMovementBlocker(critterIndex, GetIndex(best.Value), reservedPrey))
            return TryMove(critterIndex, reservedPrey);
        MoveCritter(critterIndex, GetIndex(best.Value), best.Value);
        return null;
    }

    private GridPosition? TryMoveFish(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryFleePredators(critterIndex, FishPredatorFleeRadius))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Fish);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyFeedingTile(
                critterIndex,
                CritterSpecies.Fish,
                FishPerceptionRadius,
                reservedPrey))
        {
            return null;
        }

        return TryMoveHunter(critterIndex, FishPerceptionRadius, reservedPrey);
    }

    private GridPosition? TryMoveTherapsid(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (FindAdjacentSmallPrey(critterIndex, reservedPrey) is { } prey)
            return prey;
        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Therapsid);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyFeedingTile(
                critterIndex,
                CritterSpecies.Therapsid,
                TherapsidPerceptionRadius,
                reservedPrey))
        {
            return null;
        }

        return TryMove(critterIndex, reservedPrey, allowPredation: false);
    }

    private GridPosition? TryMoveNautilus(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryFleePredators(critterIndex, TrilobitePredatorFleeRadius))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Nautilus);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyFeedingTile(
                critterIndex,
                CritterSpecies.Nautilus,
                NautilusPerceptionRadius,
                reservedPrey))
        {
            return null;
        }

        if (TryReturnToDeepSeaTerrain(critterIndex, CritterSpecies.Nautilus))
        {
            return null;
        }

        return TryMoveHunter(critterIndex, NautilusPerceptionRadius, reservedPrey);
    }

    private GridPosition? TryMoveCrab(int critterIndex)
    {
        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Crab);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyFeedingTile(
                critterIndex,
                CritterSpecies.Crab,
                CrabFeedingPerceptionRadius,
                reservedPrey: null))
        {
            return null;
        }

        return TryMove(critterIndex);
    }

    private bool TryApproachNearbyFeedingTile(
        int critterIndex,
        CritterSpecies species,
        int perceptionRadius,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var current = _positions[critterIndex];
        GridPosition? target = null;
        var bestTargetDistance = int.MaxValue;
        var targetTies = 0;
        for (var offsetY = -perceptionRadius; offsetY <= perceptionRadius; offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }

            var horizontalReach = perceptionRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }

                var candidate = OffsetTile(current, new(offsetX, offsetY));
                var candidateIndex = GetIndex(candidate);
                if (_occupancy[candidateIndex] >= 0 ||
                    !CanFeedFromEnvironment(species, candidateIndex))
                {
                    continue;
                }

                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (distance < bestTargetDistance)
                {
                    bestTargetDistance = distance;
                    target = candidate;
                    targetTies = 1;
                }
                else if (distance == bestTargetDistance && NextInt(++targetTies) == 0)
                {
                    target = candidate;
                }
            }
        }

        if (target is null)
        {
            return false;
        }

        var bestDistance = WrappedManhattanDistance(current, target.Value);
        GridPosition? best = null;
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height ||
                reservedPrey?.Contains(candidate) is true)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (!CanLiveOn(species, candidateIndex) ||
                (_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex, reservedPrey) &&
                    !(species is CritterSpecies.Fish &&
                        CanShoveWorm(critterIndex, candidateIndex, reservedPrey))))
            {
                continue;
            }

            var distance = WrappedManhattanDistance(candidate, target.Value);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        if (best is null)
        {
            return false;
        }

        var destinationIndex = GetIndex(best.Value);
        if (_occupancy[destinationIndex] >= 0 &&
            !TryShoveMovementBlocker(critterIndex, destinationIndex, reservedPrey) &&
            !(species is CritterSpecies.Fish &&
                TryShoveWorm(critterIndex, destinationIndex, reservedPrey)))
        {
            return false;
        }

        MoveCritter(critterIndex, destinationIndex, best.Value);
        return true;
    }

    private GridPosition? TryMoveMonkey(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryFleePredators(critterIndex, LandPreyFleeRadius))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        if (FindHunterPrey(critterIndex, CritterSpecies.Monkey, MonkeyPerceptionRadius, reservedPrey) is { } prey)
            return TryMoveHunter(critterIndex, MonkeyPerceptionRadius, reservedPrey, preferredTarget: prey);

        var nutrition = CritterNutritions.Get(CritterSpecies.Monkey);
        if (_energy[critterIndex] < nutrition.MaximumEnergy)
        {
            var current = _positions[critterIndex];
            var startDirection = NextInt(MovementDirections.Length);
            for (var offset = 0; offset < MovementDirections.Length; offset++)
            {
                var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
                var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
                if (candidate.Y < 0 || candidate.Y >= Height)
                {
                    continue;
                }

                var destinationIndex = GetIndex(candidate);
                if (CanFeedFromEnvironment(CritterSpecies.Monkey, destinationIndex) &&
                    CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
                {
                    MoveCritter(critterIndex, destinationIndex, candidate);
                    return null;
                }
            }
        }

        return TryMove(critterIndex, reservedPrey);
    }

    private GridPosition? TryMoveWolf(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var nutrition = CritterNutritions.Get(CritterSpecies.Wolf);
        if (_energy[critterIndex] >= nutrition.ReproductionThreshold && HasCritterBirthsRemaining(critterIndex))
        {
            var wolfId = _critterIds[critterIndex].Value;
            if ((_wolfDenHomes.TryGetValue(wolfId, out var denTile) ||
                    _wolfDenTargets.TryGetValue(wolfId, out denTile)) &&
                GetIndex(_positions[critterIndex]) != denTile)
            {
                return TryMoveTowardWolfDen(critterIndex, denTile, reservedPrey);
            }
        }

        return TryMoveHunter(critterIndex, WolfPerceptionRadius, reservedPrey);
    }

    private GridPosition? TryMoveApe(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryScatterApeRefugee(critterIndex, reservedPrey)) return null;
        var workerId = _critterIds[critterIndex].Value;
        if (_species[critterIndex] is CritterSpecies.ApeLumberjack &&
            TryMoveApeConstructionWorker(critterIndex, reservedPrey)) return null;
        var workplace = GetApeWorkplace(workerId, _species[critterIndex]);
        if (_species[critterIndex] is (CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack) && workplace >= 0)
        {
            _preyTargets[critterIndex] = -1;
            if (GetIndex(_positions[critterIndex]) != workplace)
                return TryMoveApeWorkerToward(critterIndex, workplace, reservedPrey);
            _apeWorkerPaths.Remove(workerId);
            if(_species[critterIndex] is CritterSpecies.ApeFarmer)TryFeedFarmerAtWork(critterIndex);
            if (_apeCarriedFood.TryGetValue(workerId, out var food) && food > 0 &&
                _apeVillageHomes.TryGetValue(workerId, out var home))
                DepositApeCarriedFood(workerId, home, food);
            return null;
        }
        if (TryHandleApeVillageSeparation(critterIndex, reservedPrey, out var separationMovement))
            return separationMovement;

        if (workplace >= 0 && WrappedManhattanDistance(_positions[critterIndex], GetPosition(workplace)) > 1)
        {
            _preyTargets[critterIndex] = -1;
            return TryMoveApeWorkerToward(critterIndex, workplace, reservedPrey);
        }

        if (TryAdvanceApeSettler(critterIndex))
        {
            return null;
        }

        if (TryHandleApeSettlementReturn(critterIndex, reservedPrey, out var returnMovement))
        {
            return returnMovement;
        }

        if (TryFeedApeFoliage(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Ape);
        if (_energy[critterIndex] >= nutrition.ReproductionThreshold)
        {
            var apeId = _critterIds[critterIndex].Value;
            if ((_apeVillageHomes.TryGetValue(apeId, out var villageTile) ||
                    _apeVillageTargets.TryGetValue(apeId, out villageTile)) &&
                (_apeVillageHomes.ContainsKey(apeId)
                    ? !IsAtOrAdjacentToConnectedApeStructure(critterIndex, villageTile)
                    : GetIndex(_positions[critterIndex]) != villageTile))
            {
                return TryMoveTowardApeStructure(
                    critterIndex,
                    FindNearestConnectedApeStructure(critterIndex, villageTile),
                    reservedPrey);
            }
        }

        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryMoveToAdjacentApeFoliage(critterIndex))
        {
            return null;
        }

        if (!ShouldApeHunt(critterIndex))
        {
            _preyTargets[critterIndex] = -1;
            return TryMove(critterIndex, reservedPrey, allowPredation: false);
        }

        return TryMoveHunter(critterIndex, ApePerceptionRadius, reservedPrey);
    }

    private bool TryAdvanceApeSettler(int apeIndex)
    {
        var apeId = _critterIds[apeIndex].Value;
        if (IsScatteringApeRefugee(apeId)) return _apeSettlerTargets.ContainsKey(apeId);
        if (!_apeSettlerTargets.TryGetValue(apeId, out var settler))
        {
            return false;
        }

        var currentTile = GetIndex(_positions[apeIndex]);
        if (TryJoinSettlerVillage(apeIndex)) return true;
        var fixedDestination = _apeFixedSettlerDestinations.Contains(apeId);
        var emergencySettlement = _energy[apeIndex] <= 6 &&
            IsApeSettlerDestinationValid(apeIndex, currentTile, requireVillageSpacing: false);
        var targetVillageTile = emergencySettlement ? currentTile : settler.TargetVillageTile;
        if (!emergencySettlement && !IsApeSettlerDestinationValid(apeIndex, targetVillageTile))
        {
            if (fixedDestination)
            {
                MoveApeSettlerToward(apeIndex, targetVillageTile);
                return true;
            }
            targetVillageTile = FindDistantApeVillageSite(settler.OriginVillageTile);
            if (targetVillageTile < 0)
            {
                return true; // A bounded site search can continue on the next turn.
            }
            _apeSettlerTargets[apeId] = (settler.OriginVillageTile, targetVillageTile);
        }

        if (currentTile == targetVillageTile || ArePathNeighbors(currentTile, targetVillageTile))
        {
            if (!emergencySettlement &&
                !HasApeColonistFoundingSite(apeIndex, targetVillageTile))
            {
                if (fixedDestination)
                    return true;
                targetVillageTile = FindDistantApeVillageSite(settler.OriginVillageTile);
                if (targetVillageTile < 0)
                {
                    return true;
                }
                _apeSettlerTargets[apeId] = (settler.OriginVillageTile, targetVillageTile);
                return true;
            }

            SetApeStructure(targetVillageTile, ApeStructureKind.Village);
            var retainedEnergy = CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy;
            // Founding provisions may exceed storage capacity once. Later
            // deliveries still obey capacity while these provisions are used up.
            _apeVillageFood[targetVillageTile] = Math.Max(0, _energy[apeIndex] - retainedEnergy);
            _apeVillageWood[targetVillageTile] = ApeInitialWood;
            _apeVillageIds[targetVillageTile] = _nextApeVillageId++;
            SetApeVillageHome(apeId, targetVillageTile);
            _apeFixedSettlerDestinations.Remove(apeId);
            _apeSettlerTargets.Remove(apeId);
            _apeSettlerPaths.Remove(apeId);
            var apeNutrition = CritterNutritions.Get(CritterSpecies.Ape);
            _apeWorkerSearches.Remove(apeId);
            _apeWorkerPathFailures.Remove(apeId);
            _energy[apeIndex] = Math.Min(_energy[apeIndex], retainedEnergy);
            _nextMetabolismTicks[apeIndex] = GetFirstMetabolismTick(apeNutrition, _critterIds[apeIndex]);
            if (TryFoundBarbarianCamp(targetVillageTile, _barbarianVillageTiles.Contains(settler.OriginVillageTile) ? 50 : 25))
            {
                _apeColonistTechnologies.Remove(apeId);
            }
            else
            {
                InheritApeColonistTechnologies(apeId, targetVillageTile);
                TryAssignLoneApeFarmer(targetVillageTile);
            }
            return true;
        }

        MoveApeSettlerToward(apeIndex, targetVillageTile);
        return true;
    }

    private bool TryJoinSettlerVillage(int index)
    {
        var id = _critterIds[index].Value;
        if (IsScatteringApeRefugee(id)) return false;
        if (!_apeSettlerTargets.TryGetValue(id, out var journey) ||
            GetApeStructureVillage(_positions[index]) is not { } center)
            return false;
        var village = GetIndex(center);
        if (village == journey.OriginVillageTile || !CanJoinApeVillage(id, village)) return false;

        var nutrition = CritterNutritions.Get(CritterSpecies.Ape);
        _apeVillageFood[village] = _apeVillageFood.GetValueOrDefault(village) +
            Math.Max(0, _energy[index] - nutrition.MaximumEnergy);
        _energy[index] = Math.Min(_energy[index], nutrition.MaximumEnergy);
        SetApeVillageHome(id, village);
        _apeFixedSettlerDestinations.Remove(id);
        _apeSettlerTargets.Remove(id);
        _apeSettlerPaths.Remove(id);
        _apeWorkerSearches.Remove(id);
        _apeWorkerPathFailures.Remove(id);
        _apeColonistTechnologies.Remove(id);
        _nextMetabolismTicks[index] = GetFirstMetabolismTick(nutrition, _critterIds[index]);
        return true;
    }

    // Residents occasionally check in at a connected structure.  Besides making
    // settlements feel coherent, this gives the separation timer a clear reset
    // point without continually pulling every ape away from its normal work.
    private bool TryHandleApeVillageSeparation(int apeIndex,
        IReadOnlySet<GridPosition>? reservedPrey, out GridPosition? movement)
    {
        movement = null;
        var apeId = _critterIds[apeIndex].Value;
        if (!IsUnemployedResidentApe(apeIndex) ||
            !_apeVillageHomes.TryGetValue(apeId, out var villageTile) ||
            _barbarianVillageTiles.Contains(villageTile))
        {
            _apeVillageSeparationSinceTicks.Remove(apeId);
            return false;
        }

        var nearest = FindNearestConnectedApeStructure(apeIndex, villageTile);
        if (nearest < 0 || IsAtOrAdjacentToConnectedApeStructure(apeIndex, villageTile))
        {
            _apeVillageSeparationSinceTicks.Remove(apeId);
            return false;
        }

        var distance = WrappedManhattanDistance(_positions[apeIndex], GetPosition(nearest));
        if (distance <= ApeVillageSeparationDistance)
        {
            _apeVillageSeparationSinceTicks.Remove(apeId);
            if (NextInt(100) < ApeVillageReturnChancePercent)
            {
                movement = TryMoveApeWorkerToward(apeIndex, nearest, reservedPrey);
                return true;
            }
            return false;
        }

        if (!_apeVillageSeparationSinceTicks.TryGetValue(apeId, out var separation) ||
            separation.VillageTile != villageTile)
        {
            _apeVillageSeparationSinceTicks[apeId] = (villageTile, Tick);
            return false;
        }
        if (Tick - separation.SinceTick < ApeVillageSeparationTicks)
            return false;

        TryFoundStrandedApeVillage(apeIndex);
        return false;
    }

    private void TryFoundStrandedApeVillage(int founderIndex)
    {
        var founderId = _critterIds[founderIndex].Value;
        var villageTile = GetIndex(_positions[founderIndex]);
        if (!TryGetApeVillageAuxiliarySite(founderIndex, villageTile, out _, out _))
            return;

        SetApeStructure(villageTile, ApeStructureKind.Village);
        _apeVillageFood[villageTile] = 0;
        _apeVillageWood[villageTile] = ApeInitialWood;
        _apeVillageIds[villageTile] = _nextApeVillageId++;
        SetApeVillageHome(founderId, villageTile);
        _apeVillageSeparationSinceTicks.Remove(founderId);

        // Nearby marooned apes can join together, using shanties as needed.
        foreach (var (id, home) in _apeVillageHomes.ToArray())
        {
            if (id == founderId || home == villageTile ||
                !_apeVillageSeparationSinceTicks.ContainsKey(id) ||
                !_critterIndicesById.TryGetValue(id, out var index) ||
                !IsUnemployedResidentApe(index) ||
                WrappedManhattanDistance(_positions[index], _positions[founderIndex]) > ApeStrandedVillageJoinRadius)
            {
                continue;
            }
            SetApeVillageHome(id, villageTile);
            _apeVillageSeparationSinceTicks.Remove(id);

        }
        TryFoundBarbarianCamp(villageTile);
    }

    private GridPosition? TryMoveApeWorkerToward(int apeIndex, int targetTile,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var apeId = _critterIds[apeIndex].Value;
        var walkingOnly=_settlementOrders.ContainsKey(apeId);
        var currentTile = GetIndex(_positions[apeIndex]);
        if (_apeWorkerPathFailures.TryGetValue(apeId, out var failure) && failure.Origin == currentTile &&
            failure.Target == targetTile && failure.Species == _species[apeIndex] &&
            failure.Revision == _transportRevision && Tick < failure.Retry) return null;
        if (!_apeWorkerPaths.TryGetValue(apeId, out var route) || route.TargetTile != targetTile ||
            route.Tiles.Count == 0 || !ArePathNeighbors(currentTile, route.Tiles.Peek()) ||
            !CanCritterOccupyTile(apeIndex, route.Tiles.Peek()))
        {
            var path = FindBudgetedApeWorkerPath(apeIndex, currentTile, targetTile, reservedPrey, out var searchPending);
            if (searchPending) return null;
            if (path is null || path.Count == 0)
            {
                _apeWorkerPaths.Remove(apeId);
                _apeWorkerPathFailures[apeId] = (currentTile, targetTile, _species[apeIndex], _transportRevision,
                Tick + 10 * TicksPerSecond);
                return null;
            }
            route = (targetTile, path);
            _apeWorkerPaths[apeId] = route;
        }

        var nextTile = route.Tiles.Peek();
        if(walkingOnly && !MovementDirections.Any(direction=>OffsetTile(_positions[apeIndex],direction)==GetPosition(nextTile)))
        { _apeWorkerPaths.Remove(apeId);return null; }
        if (reservedPrey?.Contains(GetPosition(nextTile)) is true)
            return null;
        if (_occupancy[nextTile] >= 0 && !TryShoveMovementBlocker(apeIndex, nextTile, reservedPrey) &&
            !TrySwapPastMovementBlocker(apeIndex, nextTile, reservedPrey))
        {
            _apeWorkerPaths.Remove(apeId);
            _apeWorkerPathFailures[apeId] = (currentTile, targetTile, _species[apeIndex], _transportRevision,
                Tick + TicksPerSecond);
            return null;
        }
        route.Tiles.Dequeue();
        _apeWorkerPathFailures.Remove(apeId);
        MoveCritter(apeIndex, nextTile, GetPosition(nextTile));
        return null;
    }

    private bool HasApeColonistFoundingSite(int founderIndex, int villageTile, bool requireVillageSpacing = true) =>
        IsApeSettlerDestinationValid(founderIndex, villageTile, requireVillageSpacing);
    private bool IsApeSettlerDestinationValid(int apeIndex, int villageTile, bool requireVillageSpacing = true) =>
        villageTile >= 0 && villageTile < _terrain.Length &&
        !HasBlockingApeStructure(villageTile) &&
        !_wolfDenCharges.ContainsKey(villageTile) &&
        !_megaSpiderWebFood.ContainsKey(villageTile) &&
        !_teleporters.Contains(villageTile) &&
        CanBuildApeStructureOn(villageTile, ApeStructureKind.Village) &&
        CanLiveOn(CritterSpecies.Ape, villageTile) &&
        (!requireVillageSpacing || IsFarEnoughFromApeVillages(villageTile));

    private void MoveApeSettlerToward(int apeIndex, int targetVillageTile)
    {
        var apeId = _critterIds[apeIndex].Value;
        var currentTile = GetIndex(_positions[apeIndex]);
        if (_apeWorkerPathFailures.TryGetValue(apeId, out var failed) && failed.Origin == currentTile &&
            failed.Target == targetVillageTile && failed.Species == _species[apeIndex] &&
            failed.Revision == _transportRevision && Tick < failed.Retry) return;
        if (!_apeSettlerPaths.TryGetValue(apeId, out var route) ||
            route.TargetVillageTile != targetVillageTile || route.Tiles.Count == 0 ||
            !ArePathNeighbors(currentTile, route.Tiles.Peek()) ||
            !IsApeSettlerTransitTile(apeIndex, route.Tiles.Peek()))
        {
            // Found from a neighboring tile whether the center is occupied or
            // empty. Transient occupants must not restart a long search.
            var path = FindBudgetedApeWorkerPath(apeIndex, currentTile, targetVillageTile, null, out var searchPending,
                settler: true, stopAdjacent: !_vampireColonists.ContainsKey(apeId));
            if (searchPending)
            {
                // Finish the search before moving. Following its changing
                // frontier can send a settler back over the same tiles.
                return;
            }
            if (path is null || path.Count == 0)
            {
                _apeSettlerPaths.Remove(apeId);
                if (!_apeFixedSettlerDestinations.Contains(apeId) &&
                    _apeSettlerTargets.TryGetValue(apeId, out var colony))
                {
                    // A completed settler search ignores traffic, so failure
                    // means terrain blocks this destination. Pick another site
                    // rather than circling the camp and retrying forever.
                    var replacement = FindDistantApeVillageSite(colony.OriginVillageTile);
                    if (replacement >= 0 && replacement != targetVillageTile)
                    {
                        _apeSettlerTargets[apeId] = (colony.OriginVillageTile, replacement);
                        _apeWorkerPathFailures.Remove(apeId);
                        return;
                    }
                }
                _apeWorkerPathFailures[apeId] = (currentTile, targetVillageTile, _species[apeIndex], _transportRevision,
                    Tick + 10 * TicksPerSecond);
                return;
            }
            route = (targetVillageTile, path);
            _apeSettlerPaths[apeId] = route;
        }

        var destinationIndex = route.Tiles.Peek();
        if (_occupancy[destinationIndex] >= 0 &&
            !TryShoveMovementBlocker(apeIndex, destinationIndex, reservedPrey: null) &&
            !TrySwapPastMovementBlocker(apeIndex, destinationIndex, null))
        {
            // Keep the route through temporary traffic instead of stepping back
            // and repeatedly rebuilding it from the other side of the blocker.
            _apeWorkerPathFailures[apeId] = (currentTile, targetVillageTile, _species[apeIndex], _transportRevision,
                Tick + TicksPerSecond);
            return;
        }
        route.Tiles.Dequeue();
        _apeWorkerPathFailures.Remove(apeId);
        if (GetIndex(_positions[apeIndex]) != destinationIndex)
            MoveCritter(apeIndex, destinationIndex, GetPosition(destinationIndex));
    }

    private Queue<int>? FindApeSettlerPath(int apeIndex, int startTile, int targetTile,
        HashSet<int>? sailorGoals = null, IReadOnlySet<GridPosition>? reservedPrey = null,
        CritterSpecies? pathSpecies = null, bool stopAdjacent = false)
    {
        var sailorRoute = sailorGoals is not null;
        var targetPosition = GetPosition(targetTile);
        var cameFrom = _apePathParents ??= new int[_terrain.Length];
        var stepsFromStart = _apePathSteps ??= new int[_terrain.Length];
        var visits = _apePathVisits ??= new int[_terrain.Length];
        if (_apePathGeneration == int.MaxValue)
        {
            Array.Clear(visits);
            _apePathGeneration = 0;
        }
        var generation = ++_apePathGeneration;
        visits[startTile] = generation;
        stepsFromStart[startTile] = 0;

        var frontier = _apePathFrontier;
        frontier.Clear();
        var order = 0;
        frontier.Enqueue((startTile, 0), (Estimate(startTile), order++));
        var reachedTile = -1;
        while (frontier.TryDequeue(out var node, out _))
        {
            if (node.Steps != stepsFromStart[node.Tile])
            {
                continue;
            }
            if (sailorGoals is null
                ? node.Tile == targetTile || (stopAdjacent && WrappedManhattanDistance(GetPosition(node.Tile), targetPosition) <= 1)
                : sailorGoals.Contains(node.Tile))
            {
                reachedTile = node.Tile;
                break;
            }
            ApePathExpandedTiles++;

            var position = GetPosition(node.Tile);
            foreach (var direction in MovementDirections)
            {
                if (!TryGetPathNeighbor(position, direction, out var neighborTile)) continue;
                var nextSteps = node.Steps + 1;
                if (!(pathSpecies is { } species
                        ? species == _species[apeIndex] ? CanCritterOccupyTile(apeIndex, neighborTile) : CanLiveOn(species, neighborTile) :
                        !sailorRoute ? IsApeSettlerTransitTile(apeIndex, neighborTile) :
                        CanLiveOn(CritterSpecies.ApeSailor, neighborTile)) ||
                    reservedPrey?.Contains(GetPosition(neighborTile)) is true ||
                    (_occupancy[neighborTile] >= 0 && _occupancy[neighborTile] != apeIndex &&
                        (pathSpecies is CritterSpecies.Custodian ||
                            !CanShoveMovementBlocker(apeIndex, neighborTile, reservedPrey) &&
                            !CanSwapPastMovementBlocker(apeIndex, neighborTile, reservedPrey, node.Tile))) ||
                    (visits[neighborTile] == generation && nextSteps >= stepsFromStart[neighborTile]))
                {
                    continue;
                }

                cameFrom[neighborTile] = node.Tile;
                stepsFromStart[neighborTile] = nextSteps;
                visits[neighborTile] = generation;
                frontier.Enqueue(
                    (neighborTile, nextSteps),
                    (nextSteps + Estimate(neighborTile), order++));
            }
        }

        if (reachedTile < 0)
        {
            return null;
        }

        var reversePath = _apePathReverse;
        reversePath.Clear();
        for (var tile = reachedTile; tile != startTile; tile = cameFrom[tile])
        {
            reversePath.Push(tile);
        }
        return new Queue<int>(reversePath);

        int Estimate(int tile) => sailorRoute || _mountainTunnels.Count > 0 ? 0 : Math.Max(0,
            (Body == WorldBody.Planetoid ? SurfacePathLowerBound(tile, targetTile)
                : GetApeSettlerPathEstimate(tile, targetTile)) - (stopAdjacent ? 1 : 0));
    }

    private int GetApeSettlerPathEstimate(int firstTile, int secondTile)
    {
        if (Body == WorldBody.Planetoid)
            return firstTile == secondTile ? 0 : ArePathNeighbors(firstTile, secondTile) ? 1
                : Math.Max(2, WrappedManhattanDistance(GetPosition(firstTile), GetPosition(secondTile)));
        var first = GetPosition(firstTile);
        var second = GetPosition(secondTile);
        var horizontal = Math.Abs(first.X - second.X);
        horizontal = Math.Min(horizontal, Width - horizontal);
        return Math.Max(horizontal, Math.Abs(first.Y - second.Y));
    }

    private bool ShouldApeHunt(int critterIndex)
    {
        var apeId = _critterIds[critterIndex].Value;
        return !_apeVillageHomes.TryGetValue(apeId, out var villageTile) ||
            !_apeVillageFood.TryGetValue(villageTile, out var villageFood) ||
            villageFood <= VillageFoodReserve(villageTile);
    }

    internal bool ShouldApeHunt(CritterId apeId) =>
        _critterIndicesById.TryGetValue(apeId.Value, out var critterIndex) &&
        (IsBarbarianApe(critterIndex) ||
            _species[critterIndex] is (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack)) &&
        ShouldApeHunt(critterIndex);

    private bool TryFeedApeFoliage(int critterIndex)
    {
        if (IsApeFeedingBlocked(critterIndex) || !ShouldApeHunt(critterIndex))
            return false;
        var nutrition = CritterNutritions.Get(_species[critterIndex]);
        var tileIndex = GetIndex(_positions[critterIndex]);
        if (_energy[critterIndex] >= nutrition.MaximumEnergy ||
            !IsApeFoliageTile(tileIndex) ||
            !TryConsumeNaturalTileNutrition(tileIndex))
        {
            return false;
        }

        _energy[critterIndex]++;
        return true;
    }

    private bool TryMoveToAdjacentApeFoliage(int critterIndex)
    {
        if (IsApeFeedingBlocked(critterIndex) || !ShouldApeHunt(critterIndex))
            return false;
        var current = _positions[critterIndex];
        var hasAdjacentFoliage = false;
        foreach (var direction in MovementDirections)
        {
            var y = OffsetTile(current, direction).Y;
            if (y < 0 || y >= Height)
            {
                continue;
            }

            var tileIndex = GetIndex(OffsetTile(current, direction));
            if (CanCritterLiveOn(critterIndex, tileIndex) &&
                IsApeFoliageTile(tileIndex) && HasNaturalTileNutrition(tileIndex))
            {
                hasAdjacentFoliage = true;
                break;
            }
        }
        if (!hasAdjacentFoliage)
        {
            return false;
        }

        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var destinationIndex = GetIndex(candidate);
            if (CanCritterLiveOn(critterIndex, destinationIndex) &&
                IsApeFoliageTile(destinationIndex) &&
                HasNaturalTileNutrition(destinationIndex) &&
                CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, candidate);
                return true;
            }
        }

        return false;
    }

    private GridPosition? TryMoveApeSailor(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryPrioritizeApeReproduction(critterIndex, reservedPrey))
        {
            return null;
        }
        if (TryHandleApeSettlementReturn(critterIndex, reservedPrey, out var returnMovement))
        {
            return returnMovement;
        }

        return TryMoveHunter(critterIndex, ApePerceptionRadius, reservedPrey);
    }

    private bool TryPrioritizeApeReproduction(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var id = _critterIds[critterIndex].Value;
        if (!CanSpeciesReproduce(_species[critterIndex]) || !HasCritterBirthsRemaining(critterIndex) ||
            _energy[critterIndex] < CritterNutritions.Get(_species[critterIndex]).ReproductionThreshold ||
            _apeSettlerTargets.ContainsKey(id) ||
            !_apeVillageHomes.TryGetValue(id, out var villageTile) || !SettlementBirthsEnabled(villageTile))
        {
            return false;
        }

        _preyTargets[critterIndex] = -1;
        if (!IsAtOrAdjacentToConnectedApeStructure(critterIndex, villageTile))
        {
            if (IsBarbarianApe(critterIndex))
            {
                var before = _positions[critterIndex];
                TryMoveAlongSurfacePath(critterIndex, villageTile, reservedPrey, stopAdjacent: true);
                if (_positions[critterIndex] == before)
                    TryMove(critterIndex, reservedPrey, allowPredation: false);
                return true;
            }
            if (_species[critterIndex] is CritterSpecies.ApeSailor)
            {
                MoveApeSailorTowardVillage(_critterIds[critterIndex], villageTile, reservedPrey);
                return true;
            }
            var target = FindNearestConnectedApeStructure(critterIndex, villageTile);
            if (target >= 0)
            {
                TryMoveTowardApeStructure(critterIndex, target, reservedPrey);
            }
        }
        // Stay near the village so the lifecycle pass can create the offspring.
        return true;
    }

    internal void MoveApeSailorTowardVillage(CritterId sailorId, int villageTile,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        if (!_critterIndicesById.TryGetValue(sailorId.Value, out var index) ||
            _species[index] is not CritterSpecies.ApeSailor)
        {
            return;
        }
        var goals = new HashSet<int>();
        foreach (var structureTile in EnumerateConnectedApeStructureTiles(villageTile))
        {
            var position = GetPosition(structureTile);
            foreach (var direction in CardinalDirections.Append(new GridPosition(0, 0)))
            {
                var y = OffsetTile(position, direction).Y;
                if (y < 0 || y >= Height)
                {
                    continue;
                }
                var tile = GetIndex(OffsetTile(position, direction));
                if (CanLiveOn(CritterSpecies.ApeSailor, tile))
                {
                    goals.Add(tile);
                }
            }
        }
        var current = GetIndex(_positions[index]);
        if (goals.Count == 0 || goals.Contains(current))
        {
            _apeSailorReturnPaths.Remove(sailorId.Value);
            return;
        }
        if (!_apeSailorReturnPaths.TryGetValue(sailorId.Value, out var route) ||
            route.VillageTile != villageTile || route.Tiles.Count == 0 ||
            !goals.Contains(route.Tiles.Last()) ||
            !ArePathNeighbors(current, route.Tiles.Peek()) ||
            !CanLiveOn(CritterSpecies.ApeSailor, route.Tiles.Peek()) ||
            reservedPrey?.Contains(GetPosition(route.Tiles.Peek())) is true ||
            (_occupancy[route.Tiles.Peek()] >= 0 &&
                !CanShoveMovementBlocker(index, route.Tiles.Peek(), reservedPrey)))
        {
            var path = FindApeSettlerPath(index, current, villageTile, goals, reservedPrey);
            if (path is null || path.Count == 0)
            {
                _apeSailorReturnPaths.Remove(sailorId.Value);
                return;
            }
            route = (villageTile, path);
            _apeSailorReturnPaths[sailorId.Value] = route;
        }
        var next = route.Tiles.Peek();
        if (!CanEnterOrShoveMovementBlocker(index, next, reservedPrey))
        {
            _apeSailorReturnPaths.Remove(sailorId.Value);
            return;
        }
        route.Tiles.Dequeue();
        MoveCritter(index, next, GetPosition(next));
    }

    private bool TryHandleApeSettlementReturn(
        int critterIndex,
        IReadOnlySet<GridPosition>? reservedPrey,
        out GridPosition? movement)
    {
        movement = null;
        var apeId = _critterIds[critterIndex].Value;
        if (!_apeCarriedFood.TryGetValue(apeId, out var carriedFood) || carriedFood <= 0 ||
            !_apeVillageHomes.TryGetValue(apeId, out var villageTile))
        {
            _apeFoodReturnProgress.Remove(apeId);
            return false;
        }

        if (IsAtOrAdjacentToConnectedApeStructure(critterIndex, villageTile))
        {
            DepositApeCarriedFood(apeId, villageTile, carriedFood);
            return true;
        }

        var target = FindNearestConnectedApeStructure(critterIndex, villageTile);
        var distance = target < 0
            ? int.MaxValue
            : WrappedManhattanDistance(
                _positions[critterIndex],
                new GridPosition(target % Width, target / Width));
        if (!_apeFoodReturnProgress.TryGetValue(apeId, out var progress) ||
            distance < progress.BestDistance)
        {
            _apeFoodReturnProgress[apeId] = (distance, Tick);
        }
        else if (Tick - progress.LastProgressTick >= ApeFoodReturnStallTicks)
        {
            DepositApeCarriedFood(apeId, villageTile, carriedFood);
            return true;
        }

        if (target < 0)
        {
            return false;
        }

        movement = TryMoveTowardApeStructure(critterIndex, target, reservedPrey);
        return true;
    }

    private void DepositApeCarriedFood(int apeId, int villageTile, int carriedFood)
    {
        DepositVillageIncome(villageTile, carriedFood, VillageIncomeResource.Food);
        _apeCarriedFood.Remove(apeId);
        _apeFoodReturnProgress.Remove(apeId);
    }

    private int FindNearestConnectedApeStructure(int apeIndex, int villageTile)
    {
        var species = _species[apeIndex];
        var current = _positions[apeIndex];
        var bestTile = -1;
        var bestDistance = int.MaxValue;
        foreach (var tile in EnumerateConnectedApeStructureTiles(villageTile))
        {
            if (species is CritterSpecies.ApeSailor &&
                (!_apeStructures.TryGetValue(tile, out var structure) ||
                    structure is not ApeStructureKind.NavalDistrict))
            {
                continue;
            }
            var position = new GridPosition(tile % Width, tile / Width);
            var distance = WrappedManhattanDistance(current, position);
            if (distance < bestDistance)
            {
                bestTile = tile;
                bestDistance = distance;
            }
        }
        return bestTile;
    }

    private IEnumerable<int> EnumerateConnectedApeStructureTiles(int villageTile)
    {
        yield return villageTile;
        foreach (var pair in _apeAuxiliaryVillages)
        {
            if (pair.Value == villageTile)
            {
                yield return pair.Key;
            }
        }
    }

    private GridPosition? TryMoveTowardApeStructure(
        int critterIndex,
        int structureTile,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (Body == WorldBody.Planetoid)
            return TryMoveAlongSurfacePath(critterIndex, structureTile, reservedPrey);
        var current = _positions[critterIndex];
        var target = new GridPosition(structureTile % Width, structureTile / Width);
        var bestDistance = WrappedManhattanDistance(current, target);
        GridPosition? best = null;
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }
            var candidateIndex = GetIndex(candidate);
            if (!CanCritterLiveOn(critterIndex, candidateIndex) ||
                (_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex, reservedPrey) &&
                    !CanSquadLeaderSwap(critterIndex, candidateIndex, reservedPrey)))
            {
                continue;
            }
            var distance = WrappedManhattanDistance(candidate, target);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        if (best is not null)
        {
            var destination = GetIndex(best.Value);
            if (_occupancy[destination] >= 0 && !TryShoveMovementBlocker(critterIndex, destination, reservedPrey))
            {
                if (CanSquadLeaderSwap(critterIndex, destination, reservedPrey))
                    TrySwapPastMovementBlocker(critterIndex, destination, reservedPrey);
                return null;
            }
            MoveCritter(critterIndex, destination, best.Value);
        }
        return null;
    }

    private GridPosition? TryMoveTowardWolfDen(
        int critterIndex,
        int denTile,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (Body == WorldBody.Planetoid)
            return TryMoveAlongSurfacePath(critterIndex, denTile, reservedPrey);
        var current = _positions[critterIndex];
        var target = new GridPosition(denTile % Width, denTile / Width);
        var bestDistance = WrappedManhattanDistance(current, target);
        GridPosition? best = null;
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }
            var candidateIndex = GetIndex(candidate);
            if (!CanLiveOn(CritterSpecies.Wolf, candidateIndex) ||
                (_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex, reservedPrey)))
            {
                continue;
            }
            var distance = WrappedManhattanDistance(candidate, target);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        if (best is not null)
        {
            MoveCritter(critterIndex, GetIndex(best.Value), best.Value);
        }
        return null;
    }

    private GridPosition? TryMoveGrazer(int critterIndex)
    {
        if (TryFleePredators(critterIndex, LandPreyFleeRadius))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var species = _species[critterIndex];
        var nutrition = CritterNutritions.Get(species);
        if (_energy[critterIndex] < nutrition.MaximumEnergy)
        {
            var current = _positions[critterIndex];
            var startDirection = NextInt(MovementDirections.Length);
            for (var offset = 0; offset < MovementDirections.Length; offset++)
            {
                var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
                var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
                if (candidate.Y < 0 || candidate.Y >= Height)
                {
                    continue;
                }

                var destinationIndex = GetIndex(candidate);
                if (CanFeedFromEnvironment(species, destinationIndex) &&
                    CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
                {
                    MoveCritter(critterIndex, destinationIndex, candidate);
                    return null;
                }
            }
        }

        return TryMove(critterIndex);
    }

    private bool TryFleePredators(int critterIndex, int fleeRadius)
    {
        var current = _positions[critterIndex];
        Span<GridPosition> threats = stackalloc GridPosition[
            2 * fleeRadius * (fleeRadius + 1)];
        var threatCount = 0;
        for (var offsetY = -fleeRadius;
            offsetY <= fleeRadius;
            offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }

            var horizontalReach = fleeRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }

                var position = OffsetTile(current, new(offsetX, offsetY));
                var occupant = _occupancy[GetIndex(position)];
                if (occupant >= 0 &&
                    CanEatInCurrentContext(occupant, critterIndex) &&
                    CanHuntPreyOnCurrentTile(occupant, critterIndex))
                {
                    threats[threatCount++] = position;
                }
            }
        }

        if (threatCount == 0)
        {
            return false;
        }

        var currentScore = GetFleeDistance(current, threats[..threatCount]);
        var bestScore = currentScore;
        GridPosition? best = null;
        var ties = 0;
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (!CanCritterLiveOn(critterIndex, candidateIndex) ||
                (_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex)))
            {
                continue;
            }

            var score = GetFleeDistance(candidate, threats[..threatCount]);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
                ties = 1;
            }
            else if (score == bestScore && score > currentScore && NextInt(++ties) == 0)
            {
                best = candidate;
            }
        }

        if (best is not null)
        {
            var destinationIndex = GetIndex(best.Value);
            if (CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, best.Value);
            }
        }

        // A detected predator suppresses hunting even when escape is blocked.
        return true;
    }

    private GridPosition? TryMoveNewt(int critterIndex, IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (TryFleeMegaToads(critterIndex))
        {
            return null;
        }

        if (TryFeedFromTerrain(critterIndex))
        {
            return null;
        }

        var nutrition = CritterNutritions.Get(CritterSpecies.Newt);
        if (_energy[critterIndex] < nutrition.MaximumEnergy &&
            TryApproachNearbyNewtFood(critterIndex))
        {
            return null;
        }

        return TryWanderNewt(critterIndex);
    }

    private bool TryFleeMegaToads(int critterIndex)
    {
        var current = _positions[critterIndex];
        Span<GridPosition> threats = stackalloc GridPosition[40];
        var threatCount = 0;
        for (var offsetY = -NewtMegaToadFleeRadius;
            offsetY <= NewtMegaToadFleeRadius;
            offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }

            var horizontalReach = NewtMegaToadFleeRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }

                var position = OffsetTile(current, new(offsetX, offsetY));
                var occupant = _occupancy[GetIndex(position)];
                if (occupant >= 0 && _species[occupant] is CritterSpecies.MegaToad)
                {
                    threats[threatCount++] = position;
                }
            }
        }

        if (threatCount == 0)
        {
            return false;
        }

        var currentScore = GetFleeDistance(current, threats[..threatCount]);
        var bestScore = currentScore;
        GridPosition? best = null;
        var ties = 0;
        var ordinaryHabitat = IsNewtOrdinaryTile(GetIndex(current));
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if ((_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex)) ||
                (ordinaryHabitat
                    ? !IsNewtOrdinaryTile(candidateIndex)
                    : !IsNewtTransitTile(candidateIndex)))
            {
                continue;
            }

            var score = GetFleeDistance(candidate, threats[..threatCount]);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
                ties = 1;
            }
            else if (score == bestScore && score > currentScore && NextInt(++ties) == 0)
            {
                best = candidate;
            }
        }

        if (best is not null)
        {
            var destinationIndex = GetIndex(best.Value);
            if (CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, best.Value);
            }
        }

        // Detecting a toad suppresses feeding waits and ordinary wandering even
        // if every safer step is temporarily blocked.
        return true;
    }

    private int GetFleeDistance(GridPosition position, ReadOnlySpan<GridPosition> threats)
    {
        var nearest = int.MaxValue;
        foreach (var threat in threats)
        {
            nearest = Math.Min(nearest, WrappedManhattanDistance(position, threat));
        }
        return nearest;
    }

    private bool TryApproachNearbyNewtFood(int critterIndex)
    {
        var current = _positions[critterIndex];
        GridPosition? target = null;
        var bestDistance = int.MaxValue;
        var ties = 0;
        for (var offsetY = -NewtFreshwaterPerceptionRadius;
            offsetY <= NewtFreshwaterPerceptionRadius;
            offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }

            var horizontalReach = NewtFreshwaterPerceptionRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                var candidate = OffsetTile(current, new(offsetX, offsetY));
                if (!CanFeedFromEnvironment(_species[critterIndex], GetIndex(candidate)))
                {
                    continue;
                }

                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    target = candidate;
                    ties = 1;
                }
                else if (distance == bestDistance && NextInt(++ties) == 0)
                {
                    target = candidate;
                }
            }
        }

        if (target is null)
        {
            return false;
        }

        GridPosition? best = null;
        bestDistance = WrappedManhattanDistance(current, target.Value);
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if ((_occupancy[candidateIndex] >= 0 &&
                    !CanShoveMovementBlocker(critterIndex, candidateIndex)) ||
                !IsNewtTransitTile(candidateIndex) ||
                WrappedManhattanDistance(candidate, target.Value) >= bestDistance)
            {
                continue;
            }

            best = candidate;
            bestDistance = WrappedManhattanDistance(candidate, target.Value);
        }

        if (best is not null)
        {
            var destinationIndex = GetIndex(best.Value);
            if (CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, best.Value);
            }
        }

        // Detecting food is enough to suppress random wandering when the best
        // step is temporarily blocked.
        return true;
    }

    private GridPosition? TryWanderNewt(int critterIndex)
    {
        var current = _positions[critterIndex];
        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height)
            {
                continue;
            }

            var destinationIndex = GetIndex(candidate);
            if (IsNewtOrdinaryTile(destinationIndex) &&
                CanEnterOrShoveMovementBlocker(critterIndex, destinationIndex))
            {
                MoveCritter(critterIndex, destinationIndex, candidate);
                return null;
            }
        }

        return null;
    }

    internal GridPosition? FindHunterPrey(
        int critterIndex,
        CritterSpecies predatorSpecies,
        int perceptionRadius,
        IReadOnlySet<GridPosition>? reservedPrey,
        bool nonCombatPreyOnly = false,
        GridPosition? defenseCenter = null,
        bool rivalFactionsOnly = false)
    {
        var current = _positions[critterIndex];
        GridPosition? selected = null;
        var bestDistance = int.MaxValue;
        var prioritizeBarbarians = IsApeMilitary(predatorSpecies) && !IsBarbarianApe(critterIndex);
        var selectedBarbarian = false;
        var selectedSurvivesVampireHit = false;
        var ties = 0;
        for (var offsetY = -perceptionRadius; offsetY <= perceptionRadius; offsetY++)
        {
            var y = current.Y + offsetY;
            if (Body != WorldBody.Planetoid && (y < 0 || y >= Height))
            {
                continue;
            }
            var horizontalReach = perceptionRadius - Math.Abs(offsetY);
            for (var offsetX = -horizontalReach; offsetX <= horizontalReach; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                var candidate = OffsetTile(current, new(offsetX, offsetY));
                if (reservedPrey?.Contains(candidate) is true)
                {
                    continue;
                }
                var candidateIndex = GetIndex(candidate);
                var occupant = _occupancy[candidateIndex];
                var distance = Math.Abs(offsetX) + Math.Abs(offsetY);
                if (occupant < 0 || occupant == critterIndex ||
                    (rivalFactionsOnly && !AreRivalApeFactions(critterIndex, occupant)) ||
                    (defenseCenter is { } center &&
                        WrappedManhattanDistance(center, candidate) > ApeDefenderPerceptionRadius) ||
                    (nonCombatPreyOnly && CanCritterFight(_species[occupant])) ||
                    !CanPursuePrey(critterIndex, occupant) ||
                    !IsPreyPursuitAllowedAtDistance(
                        predatorSpecies,
                        _species[occupant],
                        GetPreyPursuitDistance(critterIndex, occupant)) ||
                    (!CanCritterLiveOn(critterIndex, candidateIndex) &&
                        !CanWolfStrikeAdjacentFish(critterIndex, occupant) &&
                        !CanMonkeyEatAdjacentPrey(critterIndex, occupant) &&
                        !CanStrikeAdjacentSmallPrey(critterIndex, occupant)))
                {
                    continue;
                }

                var barbarian = prioritizeBarbarians && IsBarbarianApe(occupant);
                var survivesVampireHit = predatorSpecies is CritterSpecies.Vampire &&
                    _energy[occupant] > GetMaximumHitDamage(critterIndex, occupant);
                if (selectedSurvivesVampireHit && !survivesVampireHit)
                    continue;
                if (selectedBarbarian && !barbarian)
                    continue;
                // Warriors defend against barbarians first, then choose the nearest
                // eligible target within the same priority, with random ties.
                if ((survivesVampireHit && !selectedSurvivesVampireHit) ||
                    (barbarian && !selectedBarbarian) || distance < bestDistance)
                {
                    selectedSurvivesVampireHit = survivesVampireHit;
                    selectedBarbarian = barbarian;
                    bestDistance = distance;
                    selected = candidate;
                    ties = 1;
                }
                else if (distance == bestDistance && defenseCenter is null && NextInt(++ties) == 0)
                {
                    selected = candidate;
                }
            }
        }

        return selected;
    }

    internal void CommitEncounter(GridPosition predatorPosition, GridPosition preyPosition,bool commandFeeding=false)
    {
        foreach (var direction in MovementDirections)
            if (OffsetTile(predatorPosition, direction) == preyPosition &&
                !IsMovementDiagonalClear(predatorPosition, direction)) return;
        var predatorIndex = _occupancy[GetIndex(predatorPosition)];
        var preyIndex = _occupancy[GetIndex(preyPosition)];
        if (predatorIndex < 0 || preyIndex < 0)
        {
            return;
        }
        if (!CanPursuePreyCore(predatorIndex, preyIndex,commandFeeding))
        {
            return;
        }
        RememberChieftainTarget(predatorIndex, preyIndex);
        if (_species[predatorIndex] is CritterSpecies.MegaSpider &&
            !CanCritterFight(_species[preyIndex]) &&
            TryStoreCaughtPrey(predatorIndex, preyIndex))
        {
            return;
        }
        if (_species[predatorIndex] is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf)
        {
            TrySpreadCritterPlague(predatorIndex, preyPosition, PlagueKind.Zombie, GetPlagueImmunityRemainder(predatorIndex));
        }
        if (_species[preyIndex] is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf)
        {
            TrySpreadCritterPlague(preyIndex, predatorPosition, PlagueKind.Zombie, GetPlagueImmunityRemainder(preyIndex));
        }
        // Combat-capable prey must be defeated before any special feeding path runs.
        if (CanCritterFight(_species[preyIndex]))
        {
            CommitMutualPredatorCombat(predatorPosition, preyPosition);
            return;
        }
        if (CanMonkeyEatAdjacentPrey(predatorIndex, preyIndex))
        {
            var food = _species[preyIndex];
            RemovePredationVictimAt(preyPosition);
            FeedPredatorAt(predatorPosition, food);
            return;
        }
        if (CanWolfStrikeAdjacentFish(predatorIndex, preyIndex))
        {
            var shorelinePreySpecies = _species[preyIndex];
            RemovePredationVictimAt(preyPosition);
            FeedPredatorAt(predatorPosition, shorelinePreySpecies);
            return;
        }

        if (CanStrikeAdjacentSmallPrey(predatorIndex, preyIndex) &&
            !CanCritterLiveOn(predatorIndex, GetIndex(preyPosition)))
        {
            var food=_species[preyIndex];
            RemovePredationVictimAt(preyPosition);
            FeedPredatorAt(predatorPosition, food);
            return;
        }

        var predatorSpecies = _species[predatorIndex];
        var preySpecies = _species[preyIndex];
        if (predatorSpecies != preySpecies &&
            CanEat(predatorSpecies, preySpecies) &&
            (CanEat(preySpecies, predatorSpecies) ||
                CanFightBackAgainst(preySpecies, predatorSpecies) ||
                predatorSpecies is (CritterSpecies.MegaSpider or CritterSpecies.ToothedWhale) &&
                    IsPredator(preySpecies)))
        {
            CommitMutualPredatorCombat(predatorPosition, preyPosition);
            return;
        }

        CommitPredation(predatorPosition, preyPosition);
    }

    private void CommitMutualPredatorCombat(
        GridPosition attackerPosition,
        GridPosition defenderPosition)
    {
        var attackerIndex = _occupancy[GetIndex(attackerPosition)];
        var defenderIndex = _occupancy[GetIndex(defenderPosition)];
        if (attackerIndex < 0 || defenderIndex < 0)
        {
            return;
        }

        TryDeclareWarOnAttackingLich(attackerIndex, defenderIndex);
        TryDeclareVillageRetaliationWar(attackerIndex, defenderIndex);
        var attackerSpecies = _species[attackerIndex];
        var defenderSpecies = _species[defenderIndex];
        var attackerId = _critterIds[attackerIndex];
        var defenderId = _critterIds[defenderIndex];
        try
        {
            var defenderWins = !IsReservedVillageDog(defenderIndex) && NextInt(2) == 0;
            if (defenderWins)
            {
                ApplyCombatDamage(defenderIndex, attackerIndex);
                SetDamageFlash(attackerIndex);
                BlockApeFeedingAfterDamage(attackerIndex);
                if (_energy[attackerIndex] == 0)
                {
                    var commandMeal=RewardIndividualCommandKill(defenderIndex,attackerIndex);
                    if (TryLichConversion(defenderIndex, attackerIndex))
                        return;
                    RecordLichKill(defenderIndex, attackerIndex);
                    if (_species[defenderIndex] is CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast && IsLichPrey(attackerSpecies))
                        RestoreUndeadKillEnergy(defenderIndex);
                    if (TryReanimateApe(attackerIndex))
                    {
                        return;
                    }
                    RecordWarriorCombatKill(defenderIndex);
                    var apeCombatDeath = !commandMeal && IsLivingApe(defenderSpecies) && IsLivingApe(attackerSpecies);
                    if (apeCombatDeath) DepositCritterDeathNutrition(attackerIndex);
                    RemovePredationVictimAt(attackerPosition, commandMeal || PredatorConsumesVictim(defenderSpecies, attackerSpecies));
                    if (!commandMeal && !apeCombatDeath && defenderSpecies is not CritterSpecies.Jellyfish)
                        FeedPredatorAt(defenderPosition, attackerSpecies);
                }
                return;
            }

            ApplyCombatDamage(attackerIndex, defenderIndex);
            SetDamageFlash(defenderIndex);
            BlockApeFeedingAfterDamage(defenderIndex);
            if (_energy[defenderIndex] == 0)
            {
                CommitPredation(attackerPosition, defenderPosition, combatKill: true);
            }
        }
        finally
        {
            RemoveSpentBomber(attackerId);
            RemoveSpentBomber(defenderId);
        }
    }

    private void CommitPredation(GridPosition predatorPosition, GridPosition preyPosition, bool combatKill = false)
    {
        var predatorIndex = _occupancy[GetIndex(predatorPosition)];
        var preyIndex = _occupancy[GetIndex(preyPosition)];
        if (predatorIndex < 0 || preyIndex < 0 ||
            !CanEatInCurrentContext(predatorIndex, preyIndex))
        {
            return;
        }

        var predatorSpecies = _species[predatorIndex];
        var preySpecies = _species[preyIndex];
        if (CanCritterFight(preySpecies) && _energy[preyIndex] > 0)
        {
            CommitMutualPredatorCombat(predatorPosition, preyPosition);
            return;
        }
        if (predatorSpecies is CritterSpecies.MegaSpider &&
            TryStoreCaughtPrey(predatorIndex, preyIndex))
        {
            return;
        }
        if (_species[predatorIndex] is CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast && IsLichPrey(preySpecies))
            RestoreUndeadKillEnergy(predatorIndex);
        var commandedMeal=RewardIndividualCommandKill(predatorIndex,preyIndex);
        if (TryLichConversion(predatorIndex, preyIndex))
            return;
        RecordLichKill(predatorIndex, preyIndex);
        if (predatorSpecies is not CritterSpecies.Custodian && TryReanimateApe(preyIndex))
        {
            // The risen body still occupies its tile; it cannot also become a meal.
            _preyTargets[predatorIndex] = -1;
            return;
        }
        if (combatKill || IsPredator(preySpecies))
            RecordWarriorCombatKill(predatorIndex);
        var apeCombatDeath = !commandedMeal && IsLivingApe(predatorSpecies) && IsLivingApe(preySpecies);
        if (apeCombatDeath) DepositCritterDeathNutrition(preyIndex);
        var predatorId = _critterIds[predatorIndex];
        RemovePredationVictimAt(preyPosition, commandedMeal || PredatorConsumesVictim(predatorSpecies, preySpecies));
        // Death cleanup can remove other critters (for example a lich's army),
        // as well as compact their indices. Only continue for the same survivor.
        if (!_critterIndicesById.TryGetValue(predatorId.Value, out predatorIndex)) return;
        var destinationIndex = GetIndex(preyPosition);
        MoveCritter(predatorIndex, destinationIndex, preyPosition);
        _preyTargets[predatorIndex] = -1;
        if (!commandedMeal && !apeCombatDeath) FeedPredatorAt(_positions[predatorIndex], preySpecies);
    }

    private void BlockApeFeedingAfterDamage(int index)
    {
        if (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog)
            _apeFeedingBlockedUntilTicks[_critterIds[index].Value] = Tick + ApeCombatFeedingCooldownTicks;
    }

    private bool IsApeFeedingBlocked(int index) => (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog) &&
        (IsScatteringApeRefugee(_critterIds[index].Value) ||
            _apeFeedingBlockedUntilTicks.TryGetValue(_critterIds[index].Value, out var until) && Tick < until);

    private void FeedPredatorAt(GridPosition predatorPosition, CritterSpecies preySpecies)
    {
        var predatorIndex = _occupancy[GetIndex(predatorPosition)];
        if (predatorIndex < 0)
        {
            return;
        }

        var predatorSpecies = _species[predatorIndex];
        var nutrition = CritterNutritions.Get(predatorSpecies);
        if (IsScatteringApeRefugee(_critterIds[predatorIndex].Value)) return;
        if (predatorSpecies is CritterSpecies.Custodian or CritterSpecies.Vampire or CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.ApeBomber)
            return;
        if (preySpecies is CritterSpecies.Wolf)
            TryRecruitDogFromWolfKill(predatorIndex);
        var foodEnergy = CritterNutritions.Get(preySpecies).FoodEnergy;
        var personalFood = foodEnergy;
        var settlementFood = 0;
        var apeId = _critterIds[predatorIndex].Value;
        if (IsBarbarianApe(predatorIndex))
        {
            personalFood = Math.Min(foodEnergy, Math.Max(0, nutrition.MaximumEnergy - _energy[predatorIndex]));
            settlementFood = foodEnergy - personalFood;
        }
        else if (predatorSpecies is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen &&
            _apeVillageHomes.ContainsKey(apeId))
        {
            var personalReserve = predatorSpecies is CritterSpecies.ApeSailor
                ? nutrition.MaximumEnergy
                : nutrition.ReproductionThreshold;
            personalFood = Math.Min(
                foodEnergy,
                Math.Max(0, personalReserve - _energy[predatorIndex]));
            settlementFood = foodEnergy - personalFood;
        }
        _energy[predatorIndex] = Math.Min(
            nutrition.MaximumEnergy,
            _energy[predatorIndex] + personalFood);
        if (settlementFood > 0)
        {
            if (IsBarbarianApe(predatorIndex) &&
                _apeVillageHomes.TryGetValue(apeId, out var barbarianVillageTile))
            {
                AddApeVillageFood(barbarianVillageTile, settlementFood);
            }
            else
            {
                _apeCarriedFood.TryGetValue(apeId, out var carriedFood);
                _apeCarriedFood[apeId] = carriedFood + settlementFood;
            }
        }
    }

    internal static bool CanEat(CritterSpecies predator, CritterSpecies prey) =>
        prey is CritterSpecies.EarthWorm ? IsEarthWormPredator(predator) :
        predator is CritterSpecies.Monkey ? IsMonkeyPrey(prey) :
        predator is CritterSpecies.Therapsid ? prey is CritterSpecies.Crab :
        prey is CritterSpecies.Custodian ? false :
        predator is CritterSpecies.MegaSpider && prey is (CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast) ? false :
        predator is CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast ? IsLichPrey(prey) :
        predator is CritterSpecies.Vampire ? IsLivingApe(prey) :
        CanEatSpecies(NormalizeApeCombatSpecies(predator), NormalizeApeCombatSpecies(prey));

    private static CritterSpecies NormalizeApeCombatSpecies(CritterSpecies species) => species switch
    {
        CritterSpecies.Dog or CritterSpecies.ApeBomber or CritterSpecies.ApeRoyalGuard => CritterSpecies.ApeWarrior,
        CritterSpecies.ApeKing or CritterSpecies.ApeQueen => CritterSpecies.ApeChieftain,
        CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop => CritterSpecies.ApeScholar,
        _ => species,
    };

    private static bool CanEatSpecies(CritterSpecies predator, CritterSpecies prey) =>
        CanEatSpeciesCore(predator, prey switch
        {
            CritterSpecies.Snail => CritterSpecies.Newt,
            CritterSpecies.MegaSlug or CritterSpecies.Goat => CritterSpecies.Deer,
            _ => prey,
        });

    private static bool CanEatSpeciesCore(CritterSpecies predator, CritterSpecies prey) =>
        (prey is CritterSpecies.Crab && IsCrabFeederPredator(predator)) ||
        predator switch
    {
        CritterSpecies.Jellyfish => prey is CritterSpecies.Plankton,
        CritterSpecies.Worm => prey is CritterSpecies.Plankton,
        CritterSpecies.Fish => prey is CritterSpecies.Plankton,
        CritterSpecies.SeaScorpion =>
            prey is CritterSpecies.Fish or CritterSpecies.Worm or CritterSpecies.Trilobite or CritterSpecies.Newt or
                CritterSpecies.Crab or CritterSpecies.Squid or CritterSpecies.Nautilus or CritterSpecies.Jellyfish or
                CritterSpecies.Therapsid or CritterSpecies.Monkey or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or
                CritterSpecies.Wolf or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
                CritterSpecies.ApeSailor or CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or
                CritterSpecies.Gazelle,
        CritterSpecies.MegaSpider => true,
        CritterSpecies.Nautilus => prey is CritterSpecies.Plankton,
        CritterSpecies.Squid =>
            prey is CritterSpecies.Fish or CritterSpecies.Worm or CritterSpecies.Trilobite or
                CritterSpecies.Nautilus or CritterSpecies.Crab or CritterSpecies.Jellyfish or
                CritterSpecies.Newt or CritterSpecies.SeaScorpion or
                CritterSpecies.ApeSailor or CritterSpecies.Therapsid or
                CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle,
        CritterSpecies.MegaToad => IsMegaToadPrey(prey),
        CritterSpecies.Therapsid => prey is CritterSpecies.Fish,
        CritterSpecies.Monkey => IsMonkeyPrey(prey),
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf => IsLichPrey(prey),
        CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast => IsLichPrey(prey),
        CritterSpecies.Vampire => IsLivingApe(prey),
        CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => prey is not
            (CritterSpecies.Plankton or CritterSpecies.Worm or CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale or
                CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen),
        CritterSpecies.ApeSailor =>
            prey is CritterSpecies.Jellyfish or CritterSpecies.Trilobite or
                CritterSpecies.SeaScorpion or CritterSpecies.Nautilus or CritterSpecies.Fish or
                CritterSpecies.Crab or CritterSpecies.Squid or CritterSpecies.SquidEgg or
                CritterSpecies.BaleenWhale or CritterSpecies.ToothedWhale,
        CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard => IsApePredator(prey),
        CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen => prey is not CritterSpecies.Vampire && CanEatSpecies(CritterSpecies.Ape, prey),
        CritterSpecies.Wolf =>
            prey is not (CritterSpecies.Wolf or CritterSpecies.MegaToad) &&
            IsLargeLandPredatorPrey(prey),
        CritterSpecies.ToothedWhale => prey is
            CritterSpecies.Fish or CritterSpecies.SeaScorpion or
            CritterSpecies.Squid or
            CritterSpecies.ApeSailor or CritterSpecies.ApeTraderSailor || IsToothedWhaleShallowsPrey(prey),
        CritterSpecies.BaleenWhale => prey is CritterSpecies.Plankton,
        _ => false,
    };

    private bool CanEatInCurrentContext(int predatorIndex, int preyIndex)
    {
        if (_apeVillageHomes.TryGetValue(_critterIds[predatorIndex].Value, out var politicalHome) &&
            _apeVillageHomes.TryGetValue(_critterIds[preyIndex].Value, out var politicalOther) &&
            SameEmpire(politicalHome, politicalOther)) return false;
        if (IsProtectedCampOverflow(predatorIndex, preyIndex) || IsProtectedCampOverflow(preyIndex, predatorIndex)) return false;
        // Colonists travel independently of village armies and do not fight apes.
        if (_apeSettlerTargets.ContainsKey(_critterIds[predatorIndex].Value) &&
            (IsLivingApe(_species[preyIndex]) || _species[preyIndex] is CritterSpecies.Dog)) return false;
        if (_apeSettlerTargets.ContainsKey(_critterIds[preyIndex].Value) &&
            !IsBarbarianApe(predatorIndex) &&
            (IsLivingApe(_species[predatorIndex]) || _species[predatorIndex] is CritterSpecies.Dog)) return false;
        if (IsTraderWarriorThreat(predatorIndex, preyIndex)) return true;
        if (IsLichUndead(_species[predatorIndex]) && IsLichUndead(_species[preyIndex]))
            return false;
        if (_species[predatorIndex] is CritterSpecies.Therapsid)
            return _species[preyIndex] is CritterSpecies.Crab or CritterSpecies.EarthWorm;
        if (_species[predatorIndex] is CritterSpecies.Wolf && _species[preyIndex] is CritterSpecies.Fish &&
            GetPreyPursuitDistance(predatorIndex, preyIndex) > 1)
            return false;
        // Mechanical drones are never prey, including faction and war overrides.
        if (_species[preyIndex] is CritterSpecies.Custodian)
            return false;
        if (_species[predatorIndex] is CritterSpecies.MegaSpider &&
            _species[preyIndex] is CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast)
            return false;
        if (_species[predatorIndex] is CritterSpecies.Custodian)
            return IsCustodianTarget(preyIndex);
        if (AreLichWarEnemies(predatorIndex, preyIndex))
            return true;
        if (_species[predatorIndex] is CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf)
            return CanEat(_species[predatorIndex], _species[preyIndex]);
        if (_species[preyIndex] is CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast)
            return IsLichPrey(_species[predatorIndex]) || CanEat(_species[predatorIndex], _species[preyIndex]);
        // Departing colonists remain protected by their origin camp, including its dogs.
        if (_apeSettlerTargets.TryGetValue(_critterIds[preyIndex].Value, out var colony) &&
            _apeVillageHomes.TryGetValue(_critterIds[predatorIndex].Value, out var home) &&
            home == colony.OriginVillageTile &&
            (IsLivingApe(_species[predatorIndex]) || _species[predatorIndex] is CritterSpecies.Dog))
            return false;
        if (_apeSettlerTargets.TryGetValue(_critterIds[preyIndex].Value, out var foreignColony) &&
            IsBarbarianApe(predatorIndex) &&
            (!_apeVillageHomes.TryGetValue(_critterIds[predatorIndex].Value, out var raiderHome) ||
                raiderHome != foreignColony.OriginVillageTile))
            return true;
        // Vampire diet takes precedence over inherited village/faction context.
        if (_species[predatorIndex] is CritterSpecies.Vampire)
            return IsLivingApe(_species[preyIndex]);
        if (AreWolfDenWarEnemies(preyIndex, predatorIndex)) return true;
        if (AreWarEnemies(predatorIndex, preyIndex))
            return (IsBarbarianWarFighter(predatorIndex) || _species[predatorIndex] is (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen)) &&
                CanTargetWarApe(predatorIndex, preyIndex);
        if (IsReservedVillageDog(predatorIndex))
            return false;
        if (_species[preyIndex] is CritterSpecies.Vampire &&
            _species[predatorIndex] is (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.Dog))
            return false;
        if (IsChieftainEscortTarget(predatorIndex, preyIndex))
            return true;
        // Sailors hunt whales at sea; other apes only attack them in village defense.
        if ((IsLivingApe(_species[predatorIndex]) || _species[predatorIndex] is CritterSpecies.Dog) &&
            _species[preyIndex] is CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale)
            return _species[predatorIndex] is CritterSpecies.ApeSailor || CanDefendVillageAgainstWhale(predatorIndex, preyIndex);
        if (IsBarbarianApe(predatorIndex))
        {
            var outsider = !_apeVillageHomes.TryGetValue(_critterIds[preyIndex].Value, out var preyVillage) ||
                !_apeVillageHomes.TryGetValue(_critterIds[predatorIndex].Value, out var predatorVillage) ||
                preyVillage != predatorVillage;
            return outsider && (AreRivalApeFactions(predatorIndex, preyIndex) || ShouldApeHunt(predatorIndex));
        }
        if (AreRivalApeFactions(predatorIndex, preyIndex))
        {
            // Warriors proactively defend against raiders; other peaceful roles retaliate.
            return IsApeMilitary(_species[predatorIndex]);
        }
        if (_species[predatorIndex] is CritterSpecies.MegaSpider &&
            _species[preyIndex] is CritterSpecies.MegaSpider)
        {
            return CanMegaSpiderCannibalize(predatorIndex);
        }
        if (CanEat(_species[predatorIndex], _species[preyIndex]))
        {
            if (_species[predatorIndex] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen && !IsApePredator(_species[preyIndex]))
                return ShouldApeHunt(predatorIndex);
            return true;
        }

        if (_species[predatorIndex] is not (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack) ||
            _species[preyIndex] is not CritterSpecies.Worm ||
            !_apeVillageHomes.TryGetValue(_critterIds[predatorIndex].Value, out var villageTile))
        {
            return false;
        }

        return !_apeVillageFood.TryGetValue(villageTile, out var villageFood) || villageFood == 0;
    }

    private bool IsBarbarianApe(int critterIndex) =>
        _apeVillageHomes.TryGetValue(_critterIds[critterIndex].Value, out var villageTile) &&
        _barbarianVillageTiles.Contains(villageTile);

    private bool AreRivalApeFactions(int firstIndex, int secondIndex) =>
        (IsLivingApe(_species[firstIndex]) || _species[firstIndex] is CritterSpecies.Dog) &&
        (IsLivingApe(_species[secondIndex]) || _species[secondIndex] is CritterSpecies.Dog) &&
        (IsBarbarianApe(firstIndex) || IsBarbarianApe(secondIndex)) &&
        (!_apeVillageHomes.TryGetValue(_critterIds[firstIndex].Value, out var firstHome) ||
            !_apeVillageHomes.TryGetValue(_critterIds[secondIndex].Value, out var secondHome) || firstHome != secondHome);

    private static bool IsCrabFeederPredator(CritterSpecies species) => species is
        CritterSpecies.Jellyfish or CritterSpecies.SeaScorpion or
        CritterSpecies.Nautilus or CritterSpecies.Squid or CritterSpecies.MegaToad or CritterSpecies.MegaSpider or
        CritterSpecies.Therapsid or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
        CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.Wolf or CritterSpecies.ToothedWhale;

    internal static bool CanFightBackAgainst(CritterSpecies defender, CritterSpecies attacker) =>
        defender switch
        {
            CritterSpecies.BaleenWhale => attacker is CritterSpecies.ApeSailor,
            CritterSpecies.Jellyfish => attacker is CritterSpecies.Squid or CritterSpecies.SeaScorpion,
            CritterSpecies.Therapsid => attacker is CritterSpecies.MegaToad or CritterSpecies.Wolf,
            CritterSpecies.SeaScorpion or CritterSpecies.Squid =>
                attacker is CritterSpecies.MegaToad,
            CritterSpecies.Wolf => attacker is CritterSpecies.MegaToad,
            _ => false,
        };

    internal static int GetCombatDamage(CritterSpecies species) =>
        species switch
        {
            CritterSpecies.Ape => 3,
            CritterSpecies.EarthWorm => 0,
            CritterSpecies.Custodian => 10,
            CritterSpecies.Elk => 2,
            CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Gazelle or CritterSpecies.MegaSlug => 1,
            CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor => 1,
            CritterSpecies.ApeChieftain => 5,
            CritterSpecies.ApeKing or CritterSpecies.ApeQueen => 2,
            CritterSpecies.MegaToad or CritterSpecies.Wolf => 4,
            CritterSpecies.Vampire => 4,
            CritterSpecies.UndeadApe => 1,
            // Dogs deal 3 versus an ape's 2: scale undead damage by 3/2 and round up.
            CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf => 2,
            CritterSpecies.Lich => 7,
            CritterSpecies.UndeadWarrior => 3,
            CritterSpecies.UndeadBeast => 5,
            CritterSpecies.MegaSpider => 3,
            CritterSpecies.Jellyfish => 1,
            CritterSpecies.SeaScorpion or CritterSpecies.Squid => 3,
            CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => 2,
            CritterSpecies.ToothedWhale => 6,
            CritterSpecies.Dog => 3,
            CritterSpecies.ApeWarrior => 4,
            CritterSpecies.ApeRoyalGuard => 5,
            CritterSpecies.ApeBomber => 20,
            CritterSpecies.ApeSailor => 3,
            _ => IsHeavyCombatPredator(species) ? 2 : 1,
        };

    private int GetCombatDamage(int critterIndex)
    {
        var species = _species[critterIndex];
        var damage = species is CritterSpecies.ApeBomber ? 20 :
            (IsBarbarianApe(critterIndex)
                ? GetCombatDamage(CritterSpecies.ApeWarrior) - 1 +
                    (species is CritterSpecies.ApeChieftain ? 1 : 0)
                : GetCombatDamage(species)) + (IsVeteranWarrior(critterIndex) ? 2 : 0);

        if(IsApeConscript(_critterIds[critterIndex]))damage--;
        return IsCaughtInMegaSpiderWeb(critterIndex) ? Math.Max(1, damage - 2) : damage;
    }

    private static bool CanCritterFight(CritterSpecies species) =>
        IsLivingApe(species) || IsPredator(species) || species is CritterSpecies.Custodian or CritterSpecies.BaleenWhale or
            CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or
            CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle or CritterSpecies.MegaSlug;

    // Sandworms swallow prey rather than dealing ordinary combat damage.
    private static bool IsMonkeyPrey(CritterSpecies species) =>
        species is not (CritterSpecies.Plankton or CritterSpecies.Jellyfish or CritterSpecies.Monkey or CritterSpecies.Sandworm) && !CanCritterFight(species);

    internal static bool IsPredator(CritterSpecies species) => species is
        CritterSpecies.Dog or
        CritterSpecies.ToothedWhale or CritterSpecies.SeaScorpion or CritterSpecies.MegaToad or
        CritterSpecies.MegaSpider or CritterSpecies.Wolf or CritterSpecies.Squid or
        CritterSpecies.Therapsid or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or
        CritterSpecies.Vampire or CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast;

    private static bool IsHeavyCombatPredator(CritterSpecies species) => species is
        CritterSpecies.ToothedWhale or CritterSpecies.SeaScorpion or CritterSpecies.MegaToad or
        CritterSpecies.Wolf or CritterSpecies.Squid;

    private static bool IsApePredator(CritterSpecies species) => species is
        CritterSpecies.SeaScorpion or CritterSpecies.MegaSpider or CritterSpecies.MegaToad or
        CritterSpecies.Wolf or CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast;

    internal static bool CanPursuePreyAtDistance(
        CritterSpecies predator,
        CritterSpecies prey,
        int distance) =>
        CanEat(predator, prey) &&
        IsPreyPursuitAllowedAtDistance(predator, prey, distance);

    private int GetPreyPursuitDistance(int predatorIndex, int preyIndex)
    {
        var predator = _positions[predatorIndex];
        var prey = _positions[preyIndex];
        if (Body == WorldBody.Planetoid)
            return ArePathNeighbors(GetIndex(predator), GetIndex(prey)) ? 1
                : WrappedManhattanDistance(predator, prey);
        var dx = Math.Abs(predator.X - prey.X);
        dx = Math.Min(dx, Width - dx);
        var dy = Math.Abs(predator.Y - prey.Y);
        return _species[predatorIndex] is CritterSpecies.Monkey || IsSmallAdjacentOnlyPrey(_species[preyIndex]) ||
            _species[predatorIndex] is CritterSpecies.Wolf && _species[preyIndex] is CritterSpecies.Fish
            ? Math.Max(dx, dy) : dx + dy;
    }

    private static bool IsSmallAdjacentOnlyPrey(CritterSpecies prey) =>
        prey is CritterSpecies.Nautilus or CritterSpecies.Newt or CritterSpecies.Snail or CritterSpecies.Crab or
            CritterSpecies.Monkey or CritterSpecies.Trilobite or CritterSpecies.Worm or CritterSpecies.EarthWorm;
    private static bool IsPreyPursuitAllowedAtDistance(
        CritterSpecies predator,
        CritterSpecies prey,
        int distance) =>
        !(distance > 1 &&
            (predator is CritterSpecies.Monkey || IsSmallAdjacentOnlyPrey(prey) ||
                predator is CritterSpecies.Wolf && prey is CritterSpecies.Fish ||
                predator is CritterSpecies.MegaToad && prey is CritterSpecies.MegaToad ||
                predator is CritterSpecies.MegaToad && prey is CritterSpecies.Worm ||
                predator is (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack) && prey is CritterSpecies.Fish ||
                (predator is CritterSpecies.Squid or CritterSpecies.SeaScorpion) &&
                    prey is CritterSpecies.Worm ||
                (predator is CritterSpecies.Squid or CritterSpecies.ToothedWhale) &&
                    prey is CritterSpecies.Nautilus ||
                predator is CritterSpecies.SeaScorpion &&
                    prey is CritterSpecies.Trilobite or CritterSpecies.Nautilus));

    internal static bool CanDisplace(CritterSpecies mover, CritterSpecies blocker) =>
        blocker is not CritterSpecies.Sandworm &&
        ((mover is CritterSpecies.Lich && blocker is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast) ||
            CanDisplaceOrdinaryCritter(mover, blocker));

    private static bool CanDisplaceOrdinaryCritter(CritterSpecies mover, CritterSpecies blocker) =>
        mover is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor
            ? blocker is not (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) :
        (IsApeMilitary(mover) && blocker is (CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.Ape or
            CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeScholar or
            CritterSpecies.ApeSailor or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)) ||
        (mover is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen &&
            (blocker is CritterSpecies.Dog || (IsLivingApe(blocker) && blocker is not (CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen)))) ||
        CritterNutritions.Get(mover).BodySize > CritterNutritions.Get(blocker).BodySize;

    internal static bool CanDisplacePlankton(CritterSpecies mover) =>
        mover is not CritterSpecies.SquidEgg;

    private static bool IsLargeLandPredatorPrey(CritterSpecies prey) =>
        prey is CritterSpecies.Trilobite or CritterSpecies.Nautilus or
            CritterSpecies.Fish or CritterSpecies.Newt or CritterSpecies.Snail or CritterSpecies.Crab or
            CritterSpecies.MegaToad or CritterSpecies.Therapsid or CritterSpecies.Monkey or
            CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle or CritterSpecies.MegaSlug or
            CritterSpecies.Wolf or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
            CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen;

    private static bool IsMegaToadPrey(CritterSpecies prey) =>
        IsLargeLandPredatorPrey(prey) ||
        prey is CritterSpecies.Worm or CritterSpecies.SeaScorpion or CritterSpecies.Squid;

    private static bool IsToothedWhaleShallowsPrey(CritterSpecies prey) => prey is
        CritterSpecies.Dog or
        CritterSpecies.MegaToad or CritterSpecies.MegaSpider or CritterSpecies.Therapsid or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or
        CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
        CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle or CritterSpecies.MegaSlug or
        CritterSpecies.Wolf;

    // Village feeding, military defense, and supernatural attacks have separate rules.
    private static bool UsesEnergyHuntingRule(CritterSpecies species) => species is
        CritterSpecies.Fish or CritterSpecies.Nautilus or CritterSpecies.Jellyfish or
        CritterSpecies.SeaScorpion or CritterSpecies.Squid or CritterSpecies.MegaSpider or
        CritterSpecies.MegaToad or CritterSpecies.Wolf or CritterSpecies.ToothedWhale or
        CritterSpecies.BaleenWhale or CritterSpecies.Vampire or CritterSpecies.Monkey;

    public bool CanCritterHunt(CritterId id) =>
        _critterIndicesById.TryGetValue(id.Value, out var index) &&
        (UsesEnergyHuntingRule(_species[index]) ||
            (_species[index] is CritterSpecies.Dog && !IsReservedVillageDog(index)) ||
            (_species[index] is not (CritterSpecies.Dog or CritterSpecies.Therapsid) &&
                IsPredator(_species[index])) ||
            _species[index] is CritterSpecies.Custodian);

    private bool IsCritterHunting(int index)
    {
        var species = _species[index];
        var id = _critterIds[index].Value;
        if (_apeSettlerTargets.ContainsKey(id) || _vampireColonists.ContainsKey(id))
            return false;
        if (UsesEnergyHuntingRule(species))
            return CritterNutritions.Get(species).WantsToHuntAt(_energy[index]);
        if (species is CritterSpecies.Dog)
            return !IsReservedVillageDog(index);
        if (species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack)
            return ShouldApeHunt(index) && _energy[index] < CritterNutritions.Get(species).MaximumEnergy;
        return species is CritterSpecies.Custodian or CritterSpecies.Sandworm or CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.Lich or
            CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or
            CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or
            CritterSpecies.ApeKing or CritterSpecies.ApeQueen;
    }

    private bool CanPursuePrey(int predatorIndex, int preyIndex)
        =>CanPursuePreyCore(predatorIndex,preyIndex,false);
    private bool CanPursuePreyCore(int predatorIndex,int preyIndex,bool commandFeeding)
    {
        if (_species[predatorIndex] is CritterSpecies.Monkey && !CanMonkeyEatAdjacentPrey(predatorIndex, preyIndex)) return false;
        if (!commandFeeding && UsesEnergyHuntingRule(_species[predatorIndex]) &&
            !CritterNutritions.Get(_species[predatorIndex]).WantsToHuntAt(_energy[predatorIndex]) &&
            !IsMegaSpiderWebCatch(predatorIndex, preyIndex))
            return false;
        if (!CanEatInCurrentContext(predatorIndex, preyIndex))
        {
            return false;
        }

        if (IsSmallAdjacentOnlyPrey(_species[preyIndex]) &&
            GetPreyPursuitDistance(predatorIndex, preyIndex) > 1)
        {
            return false;
        }
        if (!CanHuntPreyOnCurrentTile(predatorIndex, preyIndex))
        {
            return false;
        }

        if (!AreWarEnemies(predatorIndex, preyIndex) && !AreWolfDenWarEnemies(predatorIndex, preyIndex) &&
            !AreWolfDenWarEnemies(preyIndex, predatorIndex) && !AreLichWarEnemies(predatorIndex, preyIndex) &&
            (HasActiveReproductionTruceWith(predatorIndex, _species[preyIndex]) ||
                HasActiveReproductionTruceWith(preyIndex, _species[predatorIndex])))
        {
            return false;
        }

        return true;
    }

    private bool CanHuntPreyOnCurrentTile(int predatorIndex, int preyIndex) =>
        _species[predatorIndex] is not CritterSpecies.ToothedWhale ||
        !IsToothedWhaleShallowsPrey(_species[preyIndex]) ||
        _terrain[GetIndex(_positions[preyIndex])] is Terrain.Shallows ||
        (IsLivingApe(_species[preyIndex]) &&
            CanLiveOn(CritterSpecies.ToothedWhale, GetIndex(_positions[preyIndex])) &&
            CanCritterRemainOnTile(preyIndex, GetIndex(_positions[preyIndex])));

    private bool HasActiveReproductionTruceWith(int childIndex, CritterSpecies otherSpecies)
    {
        var childId = _critterIds[childIndex].Value;
        if (!_reproductionTruces.TryGetValue(childId, out var truce))
        {
            return false;
        }
        if (Tick >= truce.UntilTick)
        {
            _reproductionTruces.Remove(childId);
            return false;
        }
        return truce.ParentSpecies == otherSpecies;
    }

    private bool CanWolfStrikeAdjacentFish(int predatorIndex, int preyIndex)
    {
        if (_species[predatorIndex] is not CritterSpecies.Wolf ||
            _species[preyIndex] is not CritterSpecies.Fish ||
            !IsFishTile(GetIndex(_positions[preyIndex])))
        {
            return false;
        }

        var predator = _positions[predatorIndex];
        var prey = _positions[preyIndex];
        if (Body == WorldBody.Planetoid)
            return ArePathNeighbors(GetIndex(predator), GetIndex(prey));
        var horizontal = Math.Abs(predator.X - prey.X);
        horizontal = Math.Min(horizontal, Width - horizontal);
        return Math.Max(horizontal, Math.Abs(predator.Y - prey.Y)) == 1;
    }

    private bool CanStrikeAdjacentSmallPrey(int predatorIndex, int preyIndex) =>
        (_species[preyIndex] is CritterSpecies.Crab && IsCrabFeederPredator(_species[predatorIndex]) ||
            _species[preyIndex] is CritterSpecies.EarthWorm && IsEarthWormPredator(_species[predatorIndex])) &&
        WrappedManhattanDistance(_positions[predatorIndex], _positions[preyIndex]) == 1;

    private bool CanMonkeyEatAdjacentPrey(int monkey, int prey)
    {
        if (_species[monkey] is not CritterSpecies.Monkey || !IsMonkeyPrey(_species[prey]) ||
            GetPreyPursuitDistance(monkey, prey) != 1) return false;
        foreach (var direction in MovementDirections)
            if (OffsetTile(_positions[monkey], direction) == _positions[prey] && IsMovementDiagonalClear(_positions[monkey], direction)) return true;
        return false;
    }

    private GridPosition? FindAdjacentSmallPrey(int critterIndex, IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (_energy[critterIndex] >= CritterNutritions.Get(_species[critterIndex]).MaximumEnergy)
            return null;
        var current = _positions[critterIndex];
        foreach (var direction in CardinalDirections)
        {
            var candidate = OffsetTile(current, direction);
            if (!IsMovementDiagonalClear(current, direction)) continue;
            if (candidate.Y < 0 || candidate.Y >= Height || reservedPrey?.Contains(candidate) is true)
                continue;
            var occupant = _occupancy[GetIndex(candidate)];
            if (occupant >= 0 && CanStrikeAdjacentSmallPrey(critterIndex, occupant) &&
                CanPursuePrey(critterIndex, occupant))
                return candidate;
        }
        return null;
    }

    private bool CanFeedFromEnvironment(CritterSpecies species, int tileIndex)
        => FindEnvironmentalFoodTile(species, tileIndex) >= 0;

    private bool TryFeedFromCarcass(int critterIndex)
    {
        var species = _species[critterIndex];
        var tileIndex = GetIndex(_positions[critterIndex]);
        var ordinary=HasOrdinaryCarcassNutrition(species,tileIndex);
        if (!CanCritterEatCarcasses(critterIndex) || (!ordinary && !HasWhaleFallNutrition(species, tileIndex)) ||
            _energy[critterIndex] >= CritterNutritions.Get(species).MaximumEnergy ||
            IsApeFeedingBlocked(critterIndex))
        {
            return false;
        }

        if(ordinary){_ordinaryCarcassNutrition[tileIndex]--;_depositedTileNutrition[tileIndex]--;}
        else _whaleFallNutrition[tileIndex]--;
        _frozenRemains.Remove(tileIndex);
        _energy[critterIndex]++;
        return true;
    }

    private bool TryFeedFromTerrain(int critterIndex)
    {
        if (BeachBlocksEnvironmentalFeeding(_species[critterIndex], GetIndex(_positions[critterIndex])))
            return false;
        var nutrition = CritterNutritions.Get(_species[critterIndex]);
        if (!nutrition.FeedsFromEnvironment || _energy[critterIndex] >= nutrition.MaximumEnergy)
        {
            return false;
        }

        if (nutrition.FeedingStrategy is not CritterFeedingStrategy.Photosynthetic &&
            !TryConsumeEnvironmentalNutrition(
                _species[critterIndex],
                GetIndex(_positions[critterIndex])))
        {
            return false;
        }

        _energy[critterIndex]++;
        return true;
    }

    private bool TryConsumeEnvironmentalNutrition(CritterSpecies species, int tileIndex)
    {
        var foodTile = FindEnvironmentalFoodTile(species, tileIndex);
        if (foodTile < 0)
        {
            return false;
        }

        if (HasEdibleDepositedNutrition(species,foodTile))
        {
            var ateCarcass=HasOrdinaryCarcassNutrition(species,foodTile);
            _depositedTileNutrition[foodTile]--;
            if(ateCarcass){_ordinaryCarcassNutrition[foodTile]--;_frozenRemains.Remove(foodTile);}
            return true;
        }

        if (HasWhaleFallNutrition(species, foodTile))
        {
            _whaleFallNutrition[foodTile]--;
            _frozenRemains.Remove(foodTile);
            return true;
        }

        return TryConsumeNaturalTileNutrition(foodTile);
    }

    private bool TryConsumeNaturalTileNutrition(int tileIndex)
    {
        if (!HasNaturalTileNutrition(tileIndex))
        {
            return false;
        }

        if (_tileNutrition[tileIndex] == _tileNutritionCapacities[tileIndex])
        {
            _tileNutritionLastTicks[tileIndex] = Tick;
        }
        _tileNutrition[tileIndex]--;
        return true;
    }

    private int FindEnvironmentalFoodTile(CritterSpecies species, int tileIndex)
    {
        // Carcasses are a separate food source from the species' usual foraging terrain.
        if (HasWhaleFallNutrition(species, tileIndex) || HasOrdinaryCarcassNutrition(species,tileIndex))
            return tileIndex;
        if (_terrain[tileIndex] is Terrain.Mountain && !IsFreshwaterTile(tileIndex) &&
            species is not CritterSpecies.Goat)
            return -1;
        if (BeachBlocksEnvironmentalFeeding(species, tileIndex))
            return -1;
        if (species is CritterSpecies.Nautilus && !IsNautilusFeedingTile(tileIndex))
            return -1;
        if (species is CritterSpecies.Crab && !IsCrabFeedingTile(tileIndex))
            return -1;
        if (IsFreshwaterTile(tileIndex) && !CanFeedInFreshwater(species) &&
            !(species is CritterSpecies.EarthWorm && HasDepositedTileNutrition(species,tileIndex)))
        {
            return -1;
        }
        if (species is CritterSpecies.Deer or CritterSpecies.Goat or CritterSpecies.Elk or CritterSpecies.Gazelle or CritterSpecies.MegaSlug &&
            !IsGrazerFoliageTile(species, tileIndex))
        {
            return -1;
        }

        if (HasDepositedTileNutrition(species, tileIndex) ||
            (IsEnvironmentalFoodSourceForSpecies(species, tileIndex) &&
                HasNaturalTileNutrition(tileIndex)))
        {
            return tileIndex;
        }

        if (species is not (CritterSpecies.Newt or CritterSpecies.Snail))
        {
            return -1;
        }

        var position = new GridPosition(tileIndex % Width, tileIndex / Width);
        foreach (var direction in CardinalDirections)
        {
            var y = OffsetTile(position, direction).Y;
            if (y < 0 || y >= Height)
            {
                continue;
            }
            var candidateTile = GetIndex(OffsetTile(position, direction));
            if ((_terrain[candidateTile] is not Terrain.Beach || IsFreshwaterTile(candidateTile)) &&
                IsNewtFeedingTile(candidateTile) &&
                (!IsFreshwaterTile(candidateTile) || CanFeedInFreshwater(species)) &&
                (HasDepositedTileNutrition(species, candidateTile) ||
                    HasNaturalTileNutrition(candidateTile)))
            {
                return candidateTile;
            }
        }
        return -1;
    }

    private bool HasWhaleFallNutrition(CritterSpecies species, int tileIndex) =>
        _whaleFallNutrition[tileIndex] > 0 && CanEatCarcasses(species);

    private bool HasDepositedTileNutrition(CritterSpecies species, int tileIndex) =>
        HasEdibleDepositedNutrition(species,tileIndex) ||
        HasWhaleFallNutrition(species, tileIndex);

    private bool HasNaturalTileNutrition(int tileIndex)
    {
        RefreshTileNutrition(tileIndex);
        return _tileNutrition[tileIndex] > 0;
    }

    private void DepositTileNutrition(int tileIndex) => AddTileNutrition(tileIndex,1);

    private void AddTileNutrition(int tileIndex, int amount) =>
        _depositedTileNutrition[tileIndex] =
            (byte)Math.Min(byte.MaxValue, _depositedTileNutrition[tileIndex] + amount);

    private bool IsEnvironmentalFoodSourceForSpecies(CritterSpecies species, int tileIndex) =>
        species switch
    {
        CritterSpecies.Worm => IsWormFeedingTile(tileIndex),
        CritterSpecies.EarthWorm => IsEarthWormFeedingTile(tileIndex),
        CritterSpecies.Trilobite => IsTrilobiteFeedingTile(tileIndex),
        CritterSpecies.Nautilus => IsNautilusFeedingTile(tileIndex),
        CritterSpecies.Crab => IsCrabFeedingTile(tileIndex),
        CritterSpecies.Fish => IsFishForagingTile(tileIndex),
        CritterSpecies.Therapsid => IsTherapsidFoliageTile(tileIndex),
        CritterSpecies.Snail =>
            IsNewtFeedingTile(tileIndex) || IsNewtFoliageTile(tileIndex) ||
            (IsNewtOrdinaryTile(tileIndex) && _biomes[tileIndex] is Biome.Bog or Biome.Forest),
        CritterSpecies.Newt =>
            IsNewtFeedingTile(tileIndex) || IsNewtFoliageTile(tileIndex),
        CritterSpecies.Monkey => IsMonkeyFoliageTile(tileIndex),
        CritterSpecies.Deer => IsGrazerFoliageTile(CritterSpecies.Deer, tileIndex),
        CritterSpecies.Goat => IsGrazerFoliageTile(CritterSpecies.Goat, tileIndex),
        CritterSpecies.MegaSlug => IsGrazerFoliageTile(CritterSpecies.MegaSlug, tileIndex),
        CritterSpecies.Elk => IsGrazerFoliageTile(CritterSpecies.Elk, tileIndex),
        CritterSpecies.Gazelle => IsGrazerFoliageTile(CritterSpecies.Gazelle, tileIndex),
        _ => true,
    };

    private bool IsFreshwaterTile(int tileIndex) =>
        _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake;

    private bool BeachBlocksEnvironmentalFeeding(CritterSpecies species, int tileIndex) =>
        _terrain[tileIndex] is Terrain.Beach && species is not CritterSpecies.Crab &&
        !(species is CritterSpecies.EarthWorm && HasDepositedTileNutrition(species,tileIndex)) &&
        !(IsFreshwaterTile(tileIndex) && CanFeedInFreshwater(species));

    private static bool CanFeedInFreshwater(CritterSpecies species) => species is
        CritterSpecies.Fish or CritterSpecies.Newt;

    private int CalculateTileNutritionCapacity(int tileIndex)
    {
        var radiation=GetRadiation(GetPosition(tileIndex));
        if(radiation>=RadiationSystem.BarrenThreshold)return 0;
        var capacity=CalculateUnirradiatedTileNutritionCapacity(tileIndex);
        return Math.Max(0,capacity-RadiationSystem.NutritionPenalty(radiation));
    }

    private int CalculateUnirradiatedTileNutritionCapacity(int tileIndex)
    {
        var stoneOnWater = _surfaceCovers[tileIndex] is SurfaceCover.Stone &&
            (_surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake ||
                _terrain[tileIndex] is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice);
        if (_surfaceCovers[tileIndex] is not SurfaceCover.None && !stoneOnWater)
        {
            return 0;
        }

        var temperatureBand = ClimateSystem.ClassifyTemperature(_temperature[tileIndex]);
        if (_surfaceWater[tileIndex] is SurfaceWaterKind.River)
        {
            if (_terrain[tileIndex] is Terrain.Mountain) return 3;
            var biome = ClimateSystem.GetClimateBiome(this, GetPosition(tileIndex));
            return Math.Max(3, GetBiomeNutritionCapacity(biome));
        }
        if (_surfaceWater[tileIndex] is SurfaceWaterKind.FreshwaterLake)
        {
            return 3;
        }

        return GetUnderlyingTileNutritionCapacity(tileIndex, temperatureBand);
    }

    private int GetUnderlyingTileNutritionCapacity(
        int tileIndex,
        TemperatureBand temperatureBand) =>
        GetSurfaceTerrain(GetPosition(tileIndex)) switch
        {
            Terrain.Beach => temperatureBand is TemperatureBand.Freezing ? 1 : 2,
            Terrain.Shallows => temperatureBand switch
            {
                TemperatureBand.Freezing => 6,
                TemperatureBand.Cold => 5,
                TemperatureBand.Temperate => 4,
                _ => 3,
            },
            Terrain.DeepOcean => 0,
            Terrain.Ocean => temperatureBand switch
            {
                TemperatureBand.Cold => 3,
                _ => 2,
            },
            Terrain.Ice => IsIceOverOcean(tileIndex) ? 1 : 0,
            Terrain.Mountain => temperatureBand is TemperatureBand.Freezing ? 0 : 1,
            Terrain.MegaWall or Terrain.Glacier => 0,
            _ => GetBiomeNutritionCapacity(_biomes[tileIndex]),
        };

    internal static int GetBiomeNutritionCapacity(Biome biome) => biome switch
    {
        Biome.IrradiatedWasteland => 0,
        Biome.Jungle => 6,
        Biome.Swamp => 5,
        Biome.Forest => 4,
        Biome.Grassland or Biome.Taiga or Biome.Bog => 3,
        Biome.Savannah or Biome.Arid => 1,
        Biome.Tundra => 1,
        Biome.Desert => 0,
        _ => 0,
    };

    internal void InitializeFullTileNutrition()
    {
        for (var tile = 0; tile < _terrain.Length; tile++)
        {
            var capacity = (byte)CalculateTileNutritionCapacity(tile);
            _tileNutritionCapacities[tile] = capacity;
            _tileNutrition[tile] = capacity;
            _tileNutritionLastTicks[tile] = Tick;
        }
    }

    private void RefreshTileNutrition(int tileIndex)
    {
        var capacity = CalculateTileNutritionCapacity(tileIndex);
        var previousCapacity = _tileNutritionCapacities[tileIndex];
        if (_tileNutritionLastTicks[tileIndex] < 0)
        {
            _tileNutritionCapacities[tileIndex] = (byte)capacity;
            _tileNutrition[tileIndex] = (byte)capacity;
            _tileNutritionLastTicks[tileIndex] = Tick;
            return;
        }

        if (capacity != previousCapacity)
        {
            // Nutrition regenerates lazily. Settle recovery at the old capacity
            // before changing it, so an uninspected full tile stays full across seasons.
            RegenerateTileNutrition(tileIndex, previousCapacity);
            _tileNutritionCapacities[tileIndex] = (byte)capacity;
            // Full tiles stay full as initial rivers/lakes grow or climate changes.
            // Previously consumed nutrition still follows normal regeneration.
            _tileNutrition[tileIndex] = _tileNutrition[tileIndex] == previousCapacity
                ? (byte)capacity
                : (byte)Math.Min(_tileNutrition[tileIndex], capacity);
            _tileNutritionLastTicks[tileIndex] = Tick;
        }
        RegenerateTileNutrition(tileIndex, capacity);
    }

    private void RegenerateTileNutrition(int tileIndex, int capacity)
    {
        if (capacity == 0 || _tileNutrition[tileIndex] >= capacity)
        {
            return;
        }

        var regenerationInterval = TileNutritionRegenerationSeconds * TicksPerSecond / capacity;
        var elapsed = Tick - _tileNutritionLastTicks[tileIndex];
        var regenerated = (int)(elapsed / regenerationInterval);
        if (regenerated <= 0)
        {
            return;
        }

        _tileNutrition[tileIndex] = (byte)Math.Min(
            capacity,
            _tileNutrition[tileIndex] + regenerated);
        _tileNutritionLastTicks[tileIndex] += (long)regenerated * regenerationInterval;
    }

    private bool IsTrilobiteFeedingTile(int tileIndex) =>
        IsTrilobiteFeedingTerrain(_terrain[tileIndex]) || IsIceOverOcean(tileIndex);

    private bool IsWormFeedingTile(int tileIndex) =>
        IsTrilobiteFeedingTile(tileIndex);

    private static bool IsTrilobiteFeedingTerrain(Terrain terrain) =>
        terrain is Terrain.Ocean or Terrain.Shallows;

    private bool IsIceOverOcean(int tileIndex) =>
        GetSurfaceTerrain(GetPosition(tileIndex)) is Terrain.Ice &&
        SeaLevel - _elevation[tileIndex] > 0 &&
        SeaLevel - _elevation[tileIndex] <= TerrainClassifier.DeepOceanDepthThreshold;

    private static bool IsNautilusFeedingTerrain(Terrain terrain) =>
        terrain is Terrain.Ocean or Terrain.Shallows;

    private bool IsNautilusFeedingTile(int tileIndex) =>
        IsNautilusFeedingTerrain(_terrain[tileIndex]) || IsIceOverOcean(tileIndex);

    private bool IsCrabFeedingTile(int tileIndex) =>
        _terrain[tileIndex] is Terrain.Beach or Terrain.Shallows ||
        (_biomes[tileIndex] is Biome.Swamp or Biome.Jungle &&
            _terrain[tileIndex] is not Terrain.Ocean &&
            IsCrabTile(tileIndex));

    private bool IsFishForagingTile(int tileIndex) =>
        _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake ||
        _terrain[tileIndex] is Terrain.Shallows || IsIceOverOcean(tileIndex);

    private bool IsMonkeyFoliageTile(int tileIndex) =>
        !IsFreshwaterTile(tileIndex) &&
        _biomes[tileIndex] is Biome.Swamp or Biome.Jungle or Biome.Forest or Biome.Bog or Biome.Taiga &&
        CanLiveOn(CritterSpecies.Monkey, tileIndex);

    private bool IsApeFoliageTile(int tileIndex) =>
        _terrain[tileIndex] is not Terrain.Beach &&
        !IsFreshwaterTile(tileIndex) &&
        _biomes[tileIndex] is Biome.Swamp or Biome.Jungle &&
        CanLiveOn(CritterSpecies.Ape, tileIndex);

    private bool IsTherapsidFoliageTile(int tileIndex) =>
        _terrain[tileIndex] is not Terrain.Beach &&
        !IsFreshwaterTile(tileIndex) &&
        _biomes[tileIndex] is Biome.Swamp or Biome.Jungle or Biome.Bog &&
        CanLiveOn(CritterSpecies.Therapsid, tileIndex);

    private bool IsGrazerFoliageTile(CritterSpecies species, int tileIndex) =>
        _terrain[tileIndex] is not Terrain.Beach &&
        !IsFreshwaterTile(tileIndex) && CanLiveOn(species, tileIndex) && species switch
        {
            CritterSpecies.Deer =>
                _biomes[tileIndex] is Biome.Grassland or Biome.Forest or Biome.Savannah,
            CritterSpecies.Goat =>
                _terrain[tileIndex] is Terrain.Mountain
                    ? ClimateSystem.ClassifyTemperature(_temperature[tileIndex]) is not TemperatureBand.Freezing
                    : _biomes[tileIndex] is Biome.Grassland,
            CritterSpecies.MegaSlug =>
                _biomes[tileIndex] is Biome.Swamp or Biome.Jungle or Biome.Bog or Biome.Forest or Biome.Grassland,
            CritterSpecies.Elk =>
                _biomes[tileIndex] is Biome.Grassland or Biome.Tundra or Biome.Taiga,
            CritterSpecies.Gazelle =>
                _biomes[tileIndex] is Biome.Savannah or Biome.Arid or Biome.Grassland or Biome.Desert,
            _ => false,
        };

    private int WrappedManhattanDistance(GridPosition first, GridPosition second)
    {
        if (Body == WorldBody.Planetoid)
        {
            if (first == second) return 0;
            foreach (var direction in CardinalDirections)
                if (OffsetTile(first, direction) == second) return 1;
            // Surface proximity for ranking and perception, independent of the atlas.
            // Route searches use the neighbor graph rather than this approximation.
            var dot = System.Numerics.Vector3.Dot(GetPlanetoidTileDirection(first), GetPlanetoidTileDirection(second));
            return Math.Max(2, (int)MathF.Ceiling(MathF.Acos(Math.Clamp(dot, -1f, 1f)) *
                PlanetoidLayout.FaceSize(Width) / (MathF.PI / 2)));
        }
        var horizontal = Math.Abs(first.X - second.X);
        horizontal = Math.Min(horizontal, Width - horizontal);
        return horizontal + Math.Abs(first.Y - second.Y);
    }

    private bool CanEnterOrShoveMovementBlocker(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        if (IsOwnTraderWarrior(moverIndex, destinationIndex)) return true;
        if (_occupancy[destinationIndex] < 0)
        {
            return true;
        }

        return TryShoveMovementBlocker(moverIndex, destinationIndex, reservedPrey);
    }

    private bool CanShoveMovementBlocker(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        if (_species[moverIndex] is CritterSpecies.ApeLumberjack && reservedPrey?.Contains(_positions[moverIndex]) is true) return false;
        if (_occupancy[destinationIndex] is var siteBlocker && siteBlocker >= 0 &&
            HasConstructionSiteTrafficPriority(moverIndex, siteBlocker))
            return reservedPrey?.Contains(_positions[siteBlocker]) is not true &&
                (FindConstructionSiteShoveTile(moverIndex, siteBlocker, reservedPrey) >= 0 ||
                 CanSwapPastMovementBlocker(moverIndex, destinationIndex, reservedPrey));
        if (CanPreferApeSwap(moverIndex, destinationIndex, reservedPrey)) return true;
        var blockerIndex = _occupancy[destinationIndex];
        return blockerIndex >= 0 && !IsCaughtInMegaSpiderWeb(blockerIndex) &&
            (CanShovePlankton(moverIndex, destinationIndex, reservedPrey) ||
                CanShoveCritter(moverIndex, destinationIndex, reservedPrey) ||
                CanShoveNewt(moverIndex, destinationIndex, reservedPrey));
    }

    private bool TryShoveMovementBlocker(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        if (_species[moverIndex] is CritterSpecies.ApeLumberjack && reservedPrey?.Contains(_positions[moverIndex]) is true) return false;
        if (_occupancy[destinationIndex] is var siteBlocker && siteBlocker >= 0 &&
            HasConstructionSiteTrafficPriority(moverIndex, siteBlocker))
        {
            if (reservedPrey?.Contains(_positions[siteBlocker]) is true) return false;
            var free = FindConstructionSiteShoveTile(moverIndex, siteBlocker, reservedPrey);
            if (free < 0) return TrySwapPastMovementBlocker(moverIndex, destinationIndex, reservedPrey);
            if (!MoveCritter(siteBlocker, free, GetPosition(free), activateTeleporter: false)) return false;
            DelayShovedApeMovement(siteBlocker);
            return _occupancy[destinationIndex] < 0 || _occupancy[destinationIndex] == moverIndex ||
                IsOwnTraderWarrior(siteBlocker, destinationIndex) &&
                TryShoveMovementBlocker(moverIndex, destinationIndex, reservedPrey);
        }
        if (CanPreferApeSwap(moverIndex, destinationIndex, reservedPrey))
            return TrySwapPastMovementBlocker(moverIndex, destinationIndex, reservedPrey);
        var blockerIndex = _occupancy[destinationIndex];
        return blockerIndex >= 0 && !IsCaughtInMegaSpiderWeb(blockerIndex) &&
            (TryShovePlankton(moverIndex, destinationIndex, reservedPrey) ||
                TryShoveCritter(moverIndex, destinationIndex, reservedPrey) ||
                TryShoveNewt(moverIndex, destinationIndex, reservedPrey));
    }

    private bool CanShoveCritter(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var blockerIndex = _occupancy[destinationIndex];
        return blockerIndex >= 0 &&
            _species[blockerIndex] is not CritterSpecies.Plankton &&
            CanMoverDisplace(moverIndex, blockerIndex) &&
            CanCritterRemainOnTile(moverIndex, destinationIndex) &&
            reservedPrey?.Contains(_positions[blockerIndex]) is not true &&
            FindCritterShoveDestination(moverIndex, blockerIndex, reservedPrey) is not null;
    }

    private bool TryShoveCritter(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (!CanShoveCritter(moverIndex, destinationIndex, reservedPrey))
        {
            return false;
        }

        var blockerIndex = _occupancy[destinationIndex];
        var shoveDestination = FindCritterShoveDestination(
            moverIndex,
            blockerIndex,
            reservedPrey)!.Value;
        if (!MoveCritter(blockerIndex, GetIndex(shoveDestination), shoveDestination, activateTeleporter: false)) return false;
        DelayShovedApeMovement(blockerIndex);
        // A trader's escort follows into its previous tile. Clear that escort too,
        // rather than telling the mover it can overwrite a still-occupied tile.
        return _occupancy[destinationIndex] < 0 || _occupancy[destinationIndex] == moverIndex ||
            IsOwnTraderWarrior(blockerIndex, destinationIndex) &&
            TryShoveMovementBlocker(moverIndex, destinationIndex, reservedPrey);
    }

    private GridPosition? FindCritterShoveDestination(
        int moverIndex,
        int blockerIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var blockerPosition = _positions[blockerIndex];
        var blockerSpecies = _species[blockerIndex];
        var startDirection = (moverIndex + blockerIndex) % MovementDirections.Length;
        GridPosition? strandedDestination = null;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(blockerPosition, direction);
            if (candidate.Y < 0 || candidate.Y >= Height ||
                reservedPrey?.Contains(candidate) is true)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (!ArePathNeighbors(GetIndex(blockerPosition), candidateIndex)) continue;
            if (_occupancy[candidateIndex] < 0 && CanCritterLiveOn(blockerIndex, candidateIndex) &&
                CanBeShovedOnto(blockerIndex, candidateIndex) && CanTraderRecoverFromShove(blockerIndex, candidateIndex))
            {
                return candidate;
            }
            if (strandedDestination is null && _occupancy[candidateIndex] < 0 &&
                CanBeShovedOnto(blockerIndex, candidateIndex) &&
                !CanCritterLiveOn(blockerIndex, candidateIndex))
                strandedDestination = candidate;
        }

        return strandedDestination;
    }

    private bool CanShovePlankton(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        var planktonIndex = _occupancy[destinationIndex];
        if (planktonIndex < 0 || planktonIndex == moverIndex ||
            !CanDisplacePlankton(_species[moverIndex]) ||
            _species[planktonIndex] is not CritterSpecies.Plankton ||
            !CanCritterRemainOnTile(moverIndex, destinationIndex))
        {
            return false;
        }

        var planktonPosition = _positions[planktonIndex];
        if (reservedPrey?.Contains(planktonPosition) is true)
        {
            return false;
        }

        return true;
    }

    private bool TryShovePlankton(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey = null)
    {
        if (!CanShovePlankton(moverIndex, destinationIndex, reservedPrey))
        {
            return false;
        }

        var planktonIndex = _occupancy[destinationIndex];
        var shoveDestination = FindPlanktonShoveDestination(
            moverIndex,
            planktonIndex,
            reservedPrey);
        if (shoveDestination is not null)
        {
            return MoveCritter(
                planktonIndex,
                GetIndex(shoveDestination.Value),
                shoveDestination.Value,
                activateTeleporter: false);
        }

        if (TryShovePlanktonChain(moverIndex, planktonIndex, reservedPrey))
        {
            return true;
        }

        var moverSpecies = _species[moverIndex];
        var moverPosition = _positions[moverIndex];
        _lethallyDisplacedCritterIds.Add(_critterIds[planktonIndex].Value);
        if (CanEat(moverSpecies, CritterSpecies.Plankton))
        {
            FeedPredatorAt(moverPosition, CritterSpecies.Plankton);
        }
        return true;
    }

    private GridPosition? FindPlanktonShoveDestination(
        int moverIndex,
        int planktonIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var planktonPosition = _positions[planktonIndex];
        var startDirection = (moverIndex + planktonIndex) % MovementDirections.Length;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(planktonPosition, direction);
            if (candidate.Y < 0 || candidate.Y >= Height ||
                reservedPrey?.Contains(candidate) is true)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (_occupancy[candidateIndex] < 0 &&
                CanLiveOn(CritterSpecies.Plankton, candidateIndex))
            {
                return candidate;
            }
        }

        return null;
    }

    private bool CanShoveNewt(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var newtIndex = _occupancy[destinationIndex];
        if (newtIndex < 0 ||
            _species[newtIndex] is not (CritterSpecies.Newt or CritterSpecies.Snail) ||
            (_species[moverIndex] is not CritterSpecies.Fish &&
                !CanDisplace(_species[moverIndex], _species[newtIndex])) ||
            !CanCritterRemainOnTile(moverIndex, destinationIndex) ||
            reservedPrey?.Contains(_positions[newtIndex]) is true)
        {
            return false;
        }

        return FindNewtShoveDestination(moverIndex, newtIndex, reservedPrey) is not null;
    }

    private bool TryShoveNewt(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (!CanShoveNewt(moverIndex, destinationIndex, reservedPrey))
        {
            return false;
        }

        var newtIndex = _occupancy[destinationIndex];
        var shoveDestination = FindNewtShoveDestination(
            moverIndex,
            newtIndex,
            reservedPrey)!.Value;
        return MoveCritter(newtIndex, GetIndex(shoveDestination), shoveDestination, activateTeleporter: false);
    }

    private GridPosition? FindNewtShoveDestination(
        int moverIndex,
        int newtIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var newtPosition = _positions[newtIndex];
        var startDirection = (moverIndex + newtIndex) % MovementDirections.Length;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(newtPosition, direction);
            if (candidate.Y < 0 || candidate.Y >= Height ||
                reservedPrey?.Contains(candidate) is true)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (_occupancy[candidateIndex] < 0 && CanLiveOn(CritterSpecies.Newt, candidateIndex))
            {
                return candidate;
            }
        }

        return null;
    }

    private bool CanShoveWorm(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var wormIndex = _occupancy[destinationIndex];
        if (wormIndex < 0 || IsCaughtInMegaSpiderWeb(wormIndex) ||
            !CanDisplace(_species[moverIndex], _species[wormIndex]) ||
            _species[wormIndex] is not CritterSpecies.Worm ||
            !CanLiveOn(CritterSpecies.Fish, destinationIndex) ||
            reservedPrey?.Contains(_positions[wormIndex]) is true)
        {
            return false;
        }

        return FindWormShoveDestination(moverIndex, wormIndex, reservedPrey) is not null;
    }

    private bool TryShoveWorm(
        int moverIndex,
        int destinationIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        if (!CanShoveWorm(moverIndex, destinationIndex, reservedPrey))
        {
            return false;
        }

        var wormIndex = _occupancy[destinationIndex];
        var shoveDestination = FindWormShoveDestination(
            moverIndex,
            wormIndex,
            reservedPrey)!.Value;
        return MoveCritter(wormIndex, GetIndex(shoveDestination), shoveDestination, activateTeleporter: false);
    }

    private GridPosition? FindWormShoveDestination(
        int moverIndex,
        int wormIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var wormPosition = _positions[wormIndex];
        var startDirection = (moverIndex + wormIndex) % MovementDirections.Length;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var candidate = OffsetTile(wormPosition, direction);
            if (candidate.Y < 0 || candidate.Y >= Height ||
                reservedPrey?.Contains(candidate) is true)
            {
                continue;
            }

            var candidateIndex = GetIndex(candidate);
            if (_occupancy[candidateIndex] < 0 && CanLiveOn(CritterSpecies.Worm, candidateIndex))
            {
                return candidate;
            }
        }

        return null;
    }

    private (GridPosition Direction, int Length)? FindPlanktonShoveChain(
        int moverIndex,
        int firstPlanktonIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var firstPosition = _positions[firstPlanktonIndex];
        var moverPosition = _positions[moverIndex];
        var startDirection = (moverIndex + firstPlanktonIndex) % MovementDirections.Length;
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var current = firstPosition;
            for (var length = 1; length <= MaximumPlanktonShoveChainLength; length++)
            {
                var candidate = new GridPosition(Mod(current.X + direction.X, Width), current.Y + direction.Y);
                if (Body == WorldBody.Planetoid && candidate != OffsetTile(current, direction)) break;
                if (candidate.Y < 0 || candidate.Y >= Height || candidate == moverPosition ||
                    candidate == firstPosition || reservedPrey?.Contains(candidate) is true)
                {
                    break;
                }

                var candidateIndex = GetIndex(candidate);
                if (_terrain[candidateIndex] is Terrain.MegaWall)
                {
                    break;
                }

                var occupant = _occupancy[candidateIndex];
                if (occupant < 0)
                {
                    if (CanLiveOn(CritterSpecies.Plankton, candidateIndex))
                    {
                        return (direction, length);
                    }
                    break;
                }
                if (_species[occupant] is not CritterSpecies.Plankton)
                {
                    break;
                }

                current = candidate;
            }
        }

        return null;
    }

    private bool TryShovePlanktonChain(
        int moverIndex,
        int firstPlanktonIndex,
        IReadOnlySet<GridPosition>? reservedPrey)
    {
        var shove = FindPlanktonShoveChain(moverIndex, firstPlanktonIndex, reservedPrey);
        if (shove is null)
        {
            return false;
        }

        var firstPosition = _positions[firstPlanktonIndex];
        for (var step = shove.Value.Length; step >= 1; step--)
        {
            var source = new GridPosition(
                Mod(firstPosition.X + shove.Value.Direction.X * (step - 1), Width),
                firstPosition.Y + shove.Value.Direction.Y * (step - 1));
            var destination = new GridPosition(
                Mod(firstPosition.X + shove.Value.Direction.X * step, Width),
                firstPosition.Y + shove.Value.Direction.Y * step);
            var planktonIndex = _occupancy[GetIndex(source)];
            MoveCritter(planktonIndex, GetIndex(destination), destination, activateTeleporter: false);
        }

        return true;
    }

    private bool MoveCritter(
        int critterIndex,
        int destinationIndex,
        GridPosition destination,
        bool activateTeleporter = true)
    {
        if (IsCritterHeld(_critterIds[critterIndex]) || IsCritterFrozen(_critterIds[critterIndex]) ||
            IsCritterRaging(_critterIds[critterIndex]) && !_advancingRageMovement ||
            IsCritterAfraid(_critterIds[critterIndex]) && !_advancingFearMovement) return false;
        var origin = _positions[critterIndex];
        if (!activateTeleporter && IsLandTeleportHop(GetIndex(origin), destinationIndex) &&
            (_traderJourneys.ContainsKey(_critterIds[critterIndex].Value) || TryGetApeWar(critterIndex, out _) ||
                _postwarReturningApes.Contains(_critterIds[critterIndex].Value) ||
                _returningWarSailors.ContainsKey(_critterIds[critterIndex].Value)))
            return TryRoutedTeleport(critterIndex, destinationIndex);
        // Flying custodians can cross mountain corners; the ground-unit corner
        // restriction otherwise rejects their chosen patrol step indefinitely.
        if (_species[critterIndex] is not CritterSpecies.Custodian)
            foreach (var direction in MovementDirections)
                if (OffsetTile(origin, direction) == destination && !IsMovementDiagonalClear(origin, direction)) return false;
        var movingSpecies = _species[critterIndex];
        if (_mountainTunnels.TryGetValue(TunnelKey(GetIndex(origin), destinationIndex), out var directTunnel) &&
            (!IsTunnelUsable(directTunnel) || (_occupancy[destinationIndex] >= 0 && !IsOwnTraderWarrior(critterIndex, destinationIndex)) ||
                !CanCritterOccupyTile(critterIndex, destinationIndex))) return false;
        if (TryGetTunnelExit(GetIndex(origin), destinationIndex, out var tunnelExit))
        {
            if (_occupancy[tunnelExit] >= 0 || !CanCritterLiveOn(critterIndex, tunnelExit)) return false;
            destinationIndex = tunnelExit;
            destination = GetPosition(tunnelExit);
        }
        if (!CanOccupyMegaWall(movingSpecies, destinationIndex) || IsWhaleMountain(movingSpecies, destinationIndex))
            return false;

        var occupant = _occupancy[destinationIndex];
        if (occupant >= 0 && occupant != critterIndex &&
            !_lethallyDisplacedCritterIds.Contains(_critterIds[occupant].Value) &&
            !(IsOwnTraderWarrior(critterIndex, destinationIndex) && CanTraderWarriorFollow(critterIndex, destinationIndex)))
            return false;

        if (_occupancy[GetIndex(origin)] == critterIndex) _occupancy[GetIndex(origin)] = -1;
        _occupancy[destinationIndex] = critterIndex;
        _positions[critterIndex] = destination;
        MoveTraderWarriorWithTrader(critterIndex, GetIndex(origin));
        if (activateTeleporter)
        {
            TryActivateTeleporterAt(destination);
        }
        TriggerWolfDenNear(origin, _positions[critterIndex], movingSpecies);
        TryJoinSettlerVillage(critterIndex);
        if (movingSpecies is CritterSpecies.Lich) TryRaiseDeadFromRuin(critterIndex);
        return true;
    }

    internal bool TryActivateTeleporterAt(GridPosition position)
    {
        if (!Contains(position))
        {
            return false;
        }

        var sourceTile = GetIndex(position);
        var critterIndex = _occupancy[sourceTile];
        if (critterIndex < 0 || _species[critterIndex] is CritterSpecies.Sandworm || !_teleporters.Contains(sourceTile))
        {
            return false;
        }

        var arrival = FindTeleporterArrival(position, _species[critterIndex]);
        if (arrival is null)
        {
            return false;
        }

        var arrivalTile = GetIndex(arrival.Value);
        _occupancy[sourceTile] = -1;
        _occupancy[arrivalTile] = critterIndex;
        _positions[critterIndex] = arrival.Value;
        _preyTargets[critterIndex] = -1;
        CritterTeleported?.Invoke(arrival.Value);
        return true;
    }

    /// <summary>Chooses an empty, non-portal arrival for a traveler, including the first-person player.</summary>
    public GridPosition? FindTeleporterArrival(GridPosition source) =>
        FindTeleporterArrival(source, species: null);

    private GridPosition? FindTeleporterArrival(GridPosition source, CritterSpecies? species)
    {
        if (!HasTeleporter(source)) return null;
        return _teleporters.Count == 1
            ? FindRandomUnoccupiedTeleporterArrival(species)
            : FindLinkedTeleporterArrival(GetIndex(source), species) ?? FindRandomUnoccupiedTeleporterArrival(species);
    }

    private GridPosition? FindRandomUnoccupiedTeleporterArrival(CritterSpecies? species)
    {
        if(IsGasGiant)return RandomAtmosphericArrival();
        var candidates = new List<int>();
        for (var tileIndex = 0; tileIndex < _terrain.Length; tileIndex++)
        {
            if (_occupancy[tileIndex] < 0 && !_teleporters.Contains(tileIndex) &&
                _terrain[tileIndex] is not Terrain.MegaWall && !IsWhaleMountain(species, tileIndex))
            {
                candidates.Add(tileIndex);
            }
        }

        return candidates.Count == 0
            ? null
            : GetPosition(candidates[NextInt(candidates.Count)]);
    }

    private GridPosition? FindLinkedTeleporterArrival(int sourceTile, CritterSpecies? species)
    {
        var destinations = new List<(int PortalTile, List<int> ArrivalTiles)>();
        foreach (var portalTile in _teleporters)
        {
            if (portalTile == sourceTile)
            {
                continue;
            }

            var portal = GetPosition(portalTile);
            var arrivals = new List<int>();
            foreach (var direction in MovementDirections)
            {
                var y = OffsetTile(portal, direction).Y;
                if (y < 0 || y >= Height)
                {
                    continue;
                }

                var candidate = OffsetTile(portal, direction);
                var candidateTile = GetIndex(candidate);
                if (_occupancy[candidateTile] < 0 && !_teleporters.Contains(candidateTile) &&
                    (IsGasGiant || _terrain[candidateTile] is not Terrain.MegaWall) &&
                    !IsWhaleMountain(species, candidateTile) && !arrivals.Contains(candidateTile))
                {
                    arrivals.Add(candidateTile);
                }
            }

            if (arrivals.Count > 0)
            {
                destinations.Add((portalTile, arrivals));
            }
        }

        if (destinations.Count == 0)
        {
            return null;
        }

        var destination = destinations[NextInt(destinations.Count)];
        return GetPosition(destination.ArrivalTiles[NextInt(destination.ArrivalTiles.Count)]);
    }

    private void TriggerWolfDenNear(
        GridPosition origin,
        GridPosition destination,
        CritterSpecies movingSpecies)
    {
        if (!CanEat(CritterSpecies.Wolf, movingSpecies) ||
            movingSpecies is CritterSpecies.MegaToad or CritterSpecies.Therapsid)
        {
            return;
        }

        if (!TryTriggerWolfDenAround(destination))
        {
            TryTriggerWolfDenAround(origin);
        }
    }

    private bool TryTriggerWolfDenAround(GridPosition center)
    {
        var startDirection = NextInt(MovementDirections.Length + 1);
        for (var offset = 0; offset <= MovementDirections.Length; offset++)
        {
            var directionIndex = (startDirection + offset) % (MovementDirections.Length + 1);
            var direction = directionIndex == MovementDirections.Length
                ? new GridPosition(0, 0)
                : MovementDirections[directionIndex];
            var y = OffsetTile(center, direction).Y;
            if (y < 0 || y >= Height)
            {
                continue;
            }
            var denPosition = OffsetTile(center, direction);
            var denTile = GetIndex(denPosition);
            if (!_wolfDenCharges.TryGetValue(denTile, out var charges) || charges <= 0 ||
                GetWolfDenAssociatedWolfCount(denPosition) >= MaximumWolfDenPopulation)
            {
                continue;
            }

            var spawnPosition = FindWolfDenSpawnPosition(denPosition);
            if (spawnPosition is null || !TryAddCritter(CritterSpecies.Wolf, spawnPosition.Value))
            {
                continue;
            }

            var spawnedWolfIndex = _occupancy[GetIndex(spawnPosition.Value)];
            var spawnedWolfId = _critterIds[spawnedWolfIndex].Value;
            _wolfDenHomes[spawnedWolfId] = denTile;
            _wolfDenCharges[denTile] = charges - 1;
            return true;
        }
        return false;
    }

    private GridPosition? FindWolfDenSpawnPosition(GridPosition denPosition)
    {
        var denTile = GetIndex(denPosition);
        if (_occupancy[denTile] < 0 && CanLiveOn(CritterSpecies.Wolf, denTile))
        {
            return denPosition;
        }

        var startDirection = NextInt(MovementDirections.Length);
        for (var offset = 0; offset < MovementDirections.Length; offset++)
        {
            var direction = MovementDirections[(startDirection + offset) % MovementDirections.Length];
            var y = OffsetTile(denPosition, direction).Y;
            if (y < 0 || y >= Height)
            {
                continue;
            }
            var candidate = OffsetTile(denPosition, direction);
            var tileIndex = GetIndex(candidate);
            if (_occupancy[tileIndex] < 0 && CanLiveOn(CritterSpecies.Wolf, tileIndex))
            {
                return candidate;
            }
        }
        return null;
    }

    internal bool RemoveCritterAt(GridPosition position)
    {
        var tileIndex = GetIndex(position);
        var removed = false;

        // A tile should have exactly one critter. Still, resolve the position
        // defensively as well as the occupancy index: if an interrupted or
        // formerly buggy compact-array move left a duplicate entry behind,
        // terrain destruction must remove every critter at the tile instead of
        // leaving an unreachable immortal entry.
        while (true)
        {
            var critterIndex = _occupancy[tileIndex];
            if (critterIndex < 0 || critterIndex >= _count ||
                _positions[critterIndex] != position)
            {
                critterIndex = -1;
                for (var index = 0; index < _count; index++)
                {
                    if (_positions[index] == position && !IsCritterHeld(_critterIds[index]))
                    {
                        critterIndex = index;
                        break;
                    }
                }
            }

            if (critterIndex < 0)
            {
                _occupancy[tileIndex] = -1;
                return removed;
            }

            RemoveCritterAtIndex(critterIndex);
            removed = true;
        }
    }

    private bool RemoveCritter(CritterId critterId)
    {
        if (!critterId.IsValid ||
            !_critterIndicesById.TryGetValue(critterId.Value, out var critterIndex))
        {
            return false;
        }

        return RemoveCritterAtIndex(critterIndex);
    }

    private bool RemoveCritterAtIndex(int critterIndex, bool transferring = false)
    {
        if (IsCritterHeld(_critterIds[critterIndex])) return false;
        if (!transferring)
        {
            RecordWarDeath(critterIndex);
            NotifyCritterDeath(critterIndex);
        }
        if (transferring) _nuclearBombers.Remove(_critterIds[critterIndex].Value);
        DetachTraderWarrior(_critterIds[critterIndex].Value);
        _postwarReturningApes.Remove(_critterIds[critterIndex].Value);
        var tileIndex = GetIndex(_positions[critterIndex]);
        if (!transferring && !IsGasGiant) DepositShipwreck(critterIndex, tileIndex);
        _discardedApeEquipment.Remove(_critterIds[critterIndex].Value);
        var lastIndex = _count - 1;
        var removedId = _critterIds[critterIndex];
        _albinoApes.Remove(removedId.Value);
        _settlementOrders.Remove(removedId.Value);
        _albinoAppearanceOverrides.Remove(removedId.Value);_custodianAppearanceOverrides.Remove(removedId.Value);
        _fearUntil.Remove(removedId.Value);
        _rageUntil.Remove(removedId.Value); _frozenCritters.Remove(removedId.Value);
        _pendingBanishArrivals.Remove(removedId.Value);
        _spellRaisedUndead.Remove(removedId.Value); _undeadBeastOrigins.Remove(removedId.Value);
        _apeRefugees.Remove(removedId.Value);
        RemoveSandworm(removedId.Value);
        _custodianPatrols.Remove(removedId.Value);
        _nexusCustodianRoutes.Remove(removedId.Value);
        _surfacePaths.Remove(removedId.Value);
        _warriorPatrolTargets.Remove(removedId.Value);
        _custodianCreatedTicks.Remove(removedId.Value);
        DetachNecropolisWarrior(removedId.Value);
        RemoveLichArmyOwner(removedId.Value);
        _traderJourneys.Remove(removedId.Value);
        _barracksWarriors.Remove(removedId.Value);
        _settlementConscripts.Remove(removedId.Value);
        _demobilizingConscripts.Remove(removedId.Value);
        _earthWormNextBurrowTicks.Remove(removedId.Value);
        DetachVampireFromLair(removedId.Value);
        _chieftainAttackTargets.Remove(removedId.Value);
        _returningWarSailors.Remove(removedId.Value);
        _warriorCombatKills.Remove(removedId.Value);
        _toothedWhaleHunts.Remove(removedId.Value);
        var removedSpecies = _species[critterIndex];
        _critterIndicesById.Remove(removedId.Value);
        _plagues.Remove(removedId.Value);
        _plagueImmunityRemainders.Remove(removedId.Value);
        _apeColonistTechnologies.Remove(removedId.Value);
        DetachWolfFromDens(removedId.Value);
        DetachMegaSpiderFromWeb(removedId.Value);
        DetachApeFromVillage(removedId.Value, countedAsResident: removedSpecies is not CritterSpecies.Dog);
        _reproductionTruces.Remove(removedId.Value);
        _critterBirthCounts.Remove(removedId.Value);
        _barbarianOverflowOrigins.Remove(removedId.Value);
        _warArmyDetours.Remove(removedId.Value);
        _failedArmyDetours.Remove(removedId.Value);
        _apeFeedingBlockedUntilTicks.Remove(removedId.Value);
        _speciesCounts[(int)removedSpecies]--;
        _recordedCritterForms.Remove(removedId.Value);
        _barbarianCatalogSeen.Remove(removedId.Value);
        if (PlanktonRecoveryEnabled && removedSpecies is CritterSpecies.Plankton &&
            GetCritterCount(CritterSpecies.Plankton) == 0)
        {
            _nextPlanktonRecoveryTick = Tick + PlanktonRecoveryIntervalTicks;
        }
        if (_occupancy[tileIndex] == critterIndex)
        {
            _occupancy[tileIndex] = -1;
        }
        if (critterIndex != lastIndex)
        {
            _critterIds[critterIndex] = _critterIds[lastIndex];
            _critterIndicesById[_critterIds[critterIndex].Value] = critterIndex;
            _species[critterIndex] = _species[lastIndex];
            _positions[critterIndex] = _positions[lastIndex];
            _nextMovementTicks[critterIndex] = _nextMovementTicks[lastIndex];
            _slowApeMovementScheduled[critterIndex] = _slowApeMovementScheduled[lastIndex];
            _energy[critterIndex] = _energy[lastIndex];
            _nextMetabolismTicks[critterIndex] = _nextMetabolismTicks[lastIndex];
            _preyTargets[critterIndex] = _preyTargets[lastIndex];
            _damageFlashUntilTicks[critterIndex] = _damageFlashUntilTicks[lastIndex];
            _sicknessDamageFlashes[critterIndex] = _sicknessDamageFlashes[lastIndex];
            _radiationDamageFlashes[critterIndex] = _radiationDamageFlashes[lastIndex];
            _radiationExposureTicks[critterIndex] = _radiationExposureTicks[lastIndex];
            _atmosphereExposureTicks[critterIndex] = _atmosphereExposureTicks[lastIndex];
            _atmosphereDamageFlashes[critterIndex] = _atmosphereDamageFlashes[lastIndex];
            var movedTileIndex = GetIndex(_positions[critterIndex]);
            if (_occupancy[movedTileIndex] == lastIndex)
            {
                _occupancy[movedTileIndex] = critterIndex;
            }
        }

        _count--;
        if (removedSpecies is CritterSpecies.Lich)
            CollapseLichArmy(removedId.Value);
        return true;
    }

    private bool IsPlanktonSeedHabitat(GridPosition position) => !HasMoltenSurface &&
        (GetSurfaceTerrain(position) is Terrain.Ocean ||
        (GetSurfaceTerrain(position) is Terrain.Ice && GetSurfaceWater(position) is SurfaceWaterKind.None));

    private bool EnsurePlanktonPopulation()
    {
        if (GetCritterCount(CritterSpecies.Plankton) > 0)
        {
            return false;
        }

        GridPosition? selected = null;
        var candidateCount = 0;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var position = new GridPosition(x, y);
                var index = y * Width + x;
                if (!IsPlanktonSeedHabitat(position) || _occupancy[index] >= 0 ||
                    _surfaceCovers[index] is not SurfaceCover.None)
                {
                    continue;
                }

                candidateCount++;
                if (NextInt(candidateCount) == 0)
                {
                    selected = position;
                }
            }
        }

        return selected is not null && TryAddCritter(CritterSpecies.Plankton, selected.Value);
    }

    internal GridPosition OffsetTile(GridPosition position, GridPosition direction) => Body == WorldBody.Planetoid
        ? PlanetoidLayout.Offset(position, direction.X, direction.Y, PlanetoidLayout.FaceSize(Width))
        : new GridPosition(Mod(position.X + direction.X, Width), position.Y + direction.Y);

    private int GetIndex(GridPosition position)
    {
        if (position.X < 0 || position.X >= Width || position.Y < 0 || position.Y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        return position.Y * Width + position.X;
    }

    private GridPosition GetPosition(int tileIndex) =>
        new(tileIndex % Width, tileIndex / Width);

    private static bool IsWhaleSpecies(CritterSpecies? species) =>
        species is CritterSpecies.ToothedWhale or CritterSpecies.BaleenWhale;

    private bool IsWhaleMountain(CritterSpecies? species, int tileIndex) =>
        !IsGasGiant && _terrain[tileIndex] is Terrain.Mountain && IsWhaleSpecies(species);

    private bool CanOccupyMegaWall(CritterSpecies species, int tileIndex) =>
        IsGasGiant || _terrain[tileIndex] is not Terrain.MegaWall || species is CritterSpecies.Custodian;

    private bool CanLiveOn(CritterSpecies species, int tileIndex) =>
        IsGasGiant ? species is CritterSpecies.Custodian :
        species is CritterSpecies.Sandworm ? IsSandwormHabitat(GetPosition(tileIndex)) :
        CanOccupyMegaWall(species, tileIndex) &&
        (Body is not WorldBody.Nexus || (species is CritterSpecies.Custodian
            ? NexusLayout.ContainsAirspace(this, GetPosition(tileIndex))
            : NexusLayout.Contains(this, GetPosition(tileIndex)))) &&
        (species is CritterSpecies.Custodian ||
        GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Ice &&
            _surfaceCovers[tileIndex] is SurfaceCover.None ||
        (species is CritterSpecies.Goat && GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Mountain
            ? _surfaceCovers[tileIndex] is SurfaceCover.None &&
                _surfaceWater[tileIndex] is not SurfaceWaterKind.FreshwaterLake
            : species is CritterSpecies.Fish
            ? IsFishTile(tileIndex)
            : species is CritterSpecies.Trilobite
                ? IsTrilobiteTile(tileIndex)
            : species is CritterSpecies.ApeTraderSailor
                ? IsTraderWater(tileIndex)
            : species is CritterSpecies.ApeSailor
                ? IsApeSailorTile(tileIndex)
            : species is CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack
                ? CanLiveOn(CritterSpecies.Ape, tileIndex) || CanLiveOn(CritterSpecies.ApeSailor, tileIndex)
            : species is CritterSpecies.EarthWorm
                ? IsEarthWormTile(tileIndex)
            : species is CritterSpecies.Worm
                ? IsTrilobiteTile(tileIndex)
            : species is CritterSpecies.Newt or CritterSpecies.Snail
            ? IsNewtTransitTile(tileIndex)
            : species is CritterSpecies.MegaToad
                ? IsMegaToadTile(tileIndex)
                : species is CritterSpecies.Crab
                    ? IsCrabTile(tileIndex)
                : CritterHabitats.CanOccupy(
                    CritterHabitats.GetHabitat(species),
                    GetMovementTerrain(GetPosition(tileIndex)),
                    _surfaceWater[tileIndex],
                    _biomes[tileIndex],
                    _surfaceCovers[tileIndex])));

    private bool CanCritterLiveOn(int critterIndex, int tileIndex)
    {
        if (TryGetTunnelExit(GetIndex(_positions[critterIndex]), tileIndex, out var exit))
            return _occupancy[exit] < 0 && CanCritterOccupyTile(critterIndex, exit);
        return CanCritterOccupyTile(critterIndex, tileIndex);
    }

    private bool CanCritterOccupyTile(int critterIndex, int tileIndex) =>
        (IsLivingApe(_species[critterIndex]) && IsBarbarianApe(critterIndex)) ||
        IsApeMilitary(_species[critterIndex]) || CanWarApeSail(critterIndex)
            ? CanLiveOn(CritterSpecies.Ape, tileIndex) || CanLiveOn(CritterSpecies.ApeSailor, tileIndex)
            : CanLiveOn(_species[critterIndex], tileIndex);

    public bool IsApePirate(CritterId id) =>
        _critterIndicesById.TryGetValue(id.Value, out var index) &&
        IsLivingApe(_species[index]) && IsBarbarianApe(index) &&
        (_terrain[GetIndex(_positions[index])] is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice ||
            _surfaceWater[GetIndex(_positions[index])] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake);

    private bool CanCritterRemainOnTile(int critterIndex, int tileIndex) =>
        (_species[critterIndex] is (CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack) &&
            _apeSettlerTargets.ContainsKey(_critterIds[critterIndex].Value) ||
            _species[critterIndex] is CritterSpecies.Vampire && _vampireColonists.ContainsKey(_critterIds[critterIndex].Value))
                ? IsApeSettlerTransitTile(critterIndex, tileIndex)
                : CanCritterLiveOn(critterIndex, tileIndex);

    private bool IsApeSettlerTransitTile(int critterIndex, int tileIndex) =>
        GetMovementTerrain(GetPosition(tileIndex)) is not (Terrain.Mountain or Terrain.MegaWall) &&
        _surfaceCovers[tileIndex] is not SurfaceCover.Lava;

    private bool IsTrilobiteTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        GetMovementTerrain(GetPosition(tileIndex)) is
            Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows;

    private bool IsApeSailorTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Beach ||
            _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake);

    private bool IsFishTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        GetMovementTerrain(GetPosition(tileIndex)) is not Terrain.MegaWall &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows ||
            _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake);

    private bool IsCrabTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        GetMovementTerrain(GetPosition(tileIndex)) is not Terrain.Ice &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Beach ||
            (_biomes[tileIndex] is not (Biome.Arctic or Biome.FrozenLake) &&
                GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Ocean or Terrain.Shallows or Terrain.Plains or Terrain.Hills or Terrain.Highlands or
                    Terrain.Lowlands or Terrain.Canyon or Terrain.Trench));

    internal bool IsValidReproductionSite(CritterSpecies species, GridPosition position) => true;

    internal bool IsValidBirthSite(CritterSpecies species, GridPosition position) =>
        CanOccupyMegaWall(species, GetIndex(position));

    private bool IsMegaToadTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Shallows or Terrain.Beach or Terrain.Plains or
            Terrain.Hills or Terrain.Highlands or Terrain.Lowlands or Terrain.Canyon or Terrain.Trench ||
            IsFreshwaterMountain(tileIndex));

    private bool IsNewtTransitTile(int tileIndex) =>
        _surfaceCovers[tileIndex] is SurfaceCover.None &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or
            Terrain.Beach or Terrain.Plains or Terrain.Hills or Terrain.Highlands or Terrain.Lowlands or
            Terrain.Canyon or Terrain.Trench || IsFreshwaterMountain(tileIndex));

    private bool IsNewtOrdinaryTile(int tileIndex) =>
        IsNewtTransitTile(tileIndex) &&
        (GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Beach or Terrain.Plains or Terrain.Hills or Terrain.Highlands or
            Terrain.Lowlands or Terrain.Canyon or Terrain.Trench ||
            IsFreshwaterMountain(tileIndex));

    private bool IsFreshwaterMountain(int tileIndex) =>
        GetMovementTerrain(GetPosition(tileIndex)) is Terrain.Mountain &&
        _surfaceWater[tileIndex] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake;

    private bool IsNewtFeedingTile(int tileIndex) =>
        _surfaceWater[tileIndex] is SurfaceWaterKind.River ||
        (_surfaceWater[tileIndex] is SurfaceWaterKind.FreshwaterLake &&
            _biomes[tileIndex] is not (Biome.Arctic or Biome.FrozenLake));

    private bool IsNewtFoliageTile(int tileIndex) =>
        GetMovementTerrain(GetPosition(tileIndex)) is not Terrain.Beach &&
        IsNewtOrdinaryTile(tileIndex) &&
        _biomes[tileIndex] is Biome.Swamp or Biome.Jungle or Biome.Bog;

    private bool IsAtOrAdjacentToNewtFood(int tileIndex)
    {
        if (IsNewtFeedingTile(tileIndex))
        {
            return true;
        }

        var position = new GridPosition(tileIndex % Width, tileIndex / Width);
        foreach (var direction in CardinalDirections)
        {
            var y = OffsetTile(position, direction).Y;
            if (y < 0 || y >= Height)
            {
                continue;
            }

            var neighborIndex = GetIndex(OffsetTile(position, direction));
            if (IsNewtFeedingTile(neighborIndex))
            {
                return true;
            }
        }

        return false;
    }

    internal static int GetMovementIntervalTicks(CritterSpecies species) => species switch
    {
        CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeBomber => 3 * TicksPerSecond,
        CritterSpecies.Plankton => PlanktonMovementIntervalTicks,
        CritterSpecies.Jellyfish => 5 * TicksPerSecond,
        CritterSpecies.Worm => 7 * TicksPerSecond,
        CritterSpecies.EarthWorm => 7 * TicksPerSecond,
        CritterSpecies.Sandworm => TicksPerSecond / 2,
        CritterSpecies.Trilobite => 6 * TicksPerSecond,
        CritterSpecies.SeaScorpion => 4 * TicksPerSecond,
        CritterSpecies.MegaSpider => 4 * TicksPerSecond,
        CritterSpecies.Nautilus => 4 * TicksPerSecond,
        CritterSpecies.Custodian => 5 * TicksPerSecond,
        CritterSpecies.Squid => 3 * TicksPerSecond,
        CritterSpecies.SquidEgg => PlanktonMovementIntervalTicks,
        CritterSpecies.Fish => 2 * TicksPerSecond,
        CritterSpecies.Newt => 5 * TicksPerSecond,
        CritterSpecies.Snail => 6 * TicksPerSecond,
        CritterSpecies.MegaSlug => 8 * TicksPerSecond,
        CritterSpecies.MegaToad => 6 * TicksPerSecond,
        CritterSpecies.Therapsid => 6 * TicksPerSecond,
        CritterSpecies.Monkey => 5 * TicksPerSecond,
        CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => 3 * TicksPerSecond,
        CritterSpecies.ApeTrader => 3 * TicksPerSecond,
        CritterSpecies.ApeTraderSailor => 2 * TicksPerSecond,
        CritterSpecies.ApeSailor => 2 * TicksPerSecond,
        CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard => 3 * TicksPerSecond,
        CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen => 3 * TicksPerSecond,
        CritterSpecies.ApeScholar => 3 * TicksPerSecond,
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or
        CritterSpecies.Vampire or CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast => 3 * TicksPerSecond,
        CritterSpecies.Deer or CritterSpecies.Goat => 3 * TicksPerSecond,
        CritterSpecies.Elk => 4 * TicksPerSecond,
        CritterSpecies.Gazelle => 3 * TicksPerSecond,
        CritterSpecies.Wolf or CritterSpecies.Dog => 5 * TicksPerSecond / 2,
        CritterSpecies.Crab => 4 * TicksPerSecond,
        CritterSpecies.ToothedWhale => 7 * TicksPerSecond / 2,
        CritterSpecies.BaleenWhale => 4 * TicksPerSecond,
        _ => throw new ArgumentOutOfRangeException(nameof(species)),
    };

    private long GetFirstMovementTick(CritterSpecies species, CritterId id)
    {
        if (species is CritterSpecies.ToothedWhale)
            return Tick + 1;
        var interval = GetMovementIntervalTicks(species);
        // Distribute large drifting cohorts and perception-heavy hunters across
        // their interval so newly born groups do not all act on the same tick.
        if (species is CritterSpecies.Plankton or CritterSpecies.SquidEgg)
        {
            var phase = ((ulong)id.Value * 131UL + Seed) % (uint)interval;
            return Tick + 1 + (long)phase;
        }

        return species is CritterSpecies.Fish or CritterSpecies.Nautilus or
            CritterSpecies.Squid or CritterSpecies.SeaScorpion or CritterSpecies.MegaToad or
            CritterSpecies.MegaSpider or
            CritterSpecies.Therapsid or CritterSpecies.Monkey or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or
            CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.Wolf or CritterSpecies.ToothedWhale or
            CritterSpecies.BaleenWhale or CritterSpecies.Dog
            ? Tick + 1 + NextInt(interval)
            : Tick + interval;
    }

    internal int NextInt(int exclusiveMaximum)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(exclusiveMaximum);
        _randomState ^= _randomState << 13;
        _randomState ^= _randomState >> 7;
        _randomState ^= _randomState << 17;
        return (int)(_randomState % (uint)exclusiveMaximum);
    }

    internal float NextUnitFloat() => NextInt(1 << 24) * (1f / (1 << 24));

    private static int Mod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }
}




