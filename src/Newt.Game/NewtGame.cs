using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System.Diagnostics;
using Newt.Simulation;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Newt.Game;

/// <summary>MonoGame host responsible only for input, timing, and presentation.</summary>
public sealed partial class NewtGame : Microsoft.Xna.Framework.Game
{
    private static readonly Color MegaWallColor = new(112, 126, 136);
    private GridPosition? _warAttacker;
    private CritterId? _warAttackerLich;
    private string _warToolStatus = "L select attacker / settlement at war: stop";
    private GridPosition? _roadStartVillage;
    private const string DefaultRoadToolStatus = "L select start village, then destination / R remove";
    private string _roadToolStatus = DefaultRoadToolStatus;
    private string _colonistToolStatus = "L village/camp/lair: auto; tile: target; player supplies missing provisions";
    private string _cultureToolStatus = "L village: assign Luddite culture (any population)";
    private string _monarchyToolStatus = "L village: assign Monarchy culture (any population)";
    private string _anarchyToolStatus = "L village: unemployed apes form camps of 11; dogs join";
    private static readonly Color MenuBackgroundColor = new(23, 30, 36);
    private const int HudHeight = 156;
    private const int HudPadding = 12;
    private const double ToolRepeatDelaySeconds = 0.25;
    private const double ToolRepeatIntervalSeconds = 0.075;
    private const int PopulationSampleIntervalTicks = 5 * SimulationWorld.TicksPerSecond;
    private const int PopulationHistoryLength = 90;
    private static readonly int[] ZoomLevels = [1, 2, 4, 8, 16, 24, 32, 48, 64, 96, 128];
    private static readonly WorldPreset[] MenuSizes =
        [WorldPreset.Micro, WorldPreset.Small, WorldPreset.Standard, WorldPreset.Large, WorldPreset.Huge];
    private static readonly WorldPreset[] RingMenuSizes = [WorldPreset.Ring, WorldPreset.RingLarge, WorldPreset.RingMega];
    private static readonly WorldPreset[] CylinderMenuSizes =
        [WorldPreset.ONeillCylinder, WorldPreset.ONeillCylinderLarge, WorldPreset.ONeillCylinderMega];
    private static readonly WorldPreset[] ShellMenuSizes = [WorldPreset.ShellStandard, WorldPreset.ShellMega];
    private static readonly WorldPreset[] NexusMenuSizes = [WorldPreset.Nexus, WorldPreset.NexusMega];
    private static readonly WorldPreset[] PlanetoidMenuSizes = [WorldPreset.PlanetoidMicro, WorldPreset.PlanetoidSmall,
        WorldPreset.PlanetoidStandard, WorldPreset.PlanetoidLarge, WorldPreset.PlanetoidHuge];
    private static readonly WorldMapShape[] MenuMapShapes = Enum.GetValues<WorldMapShape>();
    private static readonly WorldMapType[] PlanetaryMenuMapTypes =
        [WorldMapType.Earth, WorldMapType.Moon, WorldMapType.Mars, WorldMapType.Archipelago,
            WorldMapType.Continents, WorldMapType.Pangaea, WorldMapType.Marble, WorldMapType.GasGiant];
    private static readonly WorldMapType[] ProceduralMenuMapTypes =
        [WorldMapType.Archipelago, WorldMapType.Continents, WorldMapType.Pangaea, WorldMapType.Marble];
    // The extra slow step is manual only; the automatic guard retains its 0.25x floor.
    private static readonly double[] SimulationRates = [0.125, .. SimulationSpeedGuard.Rates];
    private static readonly ToolCategory[] ToolCategoryOrder =
        [ToolCategory.WorldTools, ToolCategory.TerrainTools, ToolCategory.CritterTools,
            ToolCategory.BuildingTools, ToolCategory.Culture, ToolCategory.Magic, ToolCategory.Plagues, ToolCategory.Events, ToolCategory.Weapons, ToolCategory.Other];
    private static readonly WorldTool[] EventToolOrder =
        [WorldTool.Meteor, WorldTool.Comet, WorldTool.Tsunami, WorldTool.WatershedShift,
            WorldTool.Evolve, WorldTool.NaturalEvents, WorldTool.Colonist,
            WorldTool.War, WorldTool.BloodWar, WorldTool.NuclearWar, WorldTool.CivilWar, WorldTool.Anarchy];
    private static readonly WorldTool[] WorldToolOrder =
        [WorldTool.OceanSeed, WorldTool.EvolutionChance, WorldTool.Sentience, WorldTool.DayNightCycle];
    private static readonly WorldTool[] PlagueToolOrder =
        [WorldTool.Plague, WorldTool.ZombiePlague, WorldTool.VampirePlague, WorldTool.Blight, WorldTool.MegaPlague];
    private static readonly WorldTool[] CritterToolOrder =
        [WorldTool.Plankton, WorldTool.Jellyfish, WorldTool.Worm, WorldTool.EarthWorm, WorldTool.Trilobite,
            WorldTool.SeaScorpion, WorldTool.Nautilus, WorldTool.Squid,
            WorldTool.Fish, WorldTool.Newt, WorldTool.Snail, WorldTool.MegaSlug, WorldTool.MegaToad, WorldTool.MegaSpider,
            WorldTool.Sandworm, WorldTool.Therapsid, WorldTool.Monkey, WorldTool.Ape, WorldTool.Deer, WorldTool.Goat, WorldTool.Elk,
            WorldTool.Gazelle, WorldTool.Wolf, WorldTool.Dog, WorldTool.Crab, WorldTool.ToothedWhale,
            WorldTool.BaleenWhale, WorldTool.Lich, WorldTool.Custodian];
    private static readonly WorldTool[] BuildingToolOrder =
        [WorldTool.WolfDen, WorldTool.Necropolis, WorldTool.Teleporter, WorldTool.ApeVillage, WorldTool.BarbarianApeVillage,
            WorldTool.Farm, WorldTool.LumberCamp, WorldTool.Harbor, WorldTool.ResidentialDistrict,
            WorldTool.MilitaryDistrict, WorldTool.Library, WorldTool.Market, WorldTool.Road,
            WorldTool.GeothermalHeater,WorldTool.HeatExtractor,WorldTool.FieldGenerator,WorldTool.FieldDampener,WorldTool.AtmosphereGenerator,WorldTool.AtmosphericScrubber,WorldTool.Terraformer];
    private static readonly WorldTool[] OtherToolOrder =
        [WorldTool.JumpStart, WorldTool.Inspect, WorldTool.PickUp, WorldTool.AltSprite, WorldTool.CommandSettlement, WorldTool.Lightning, WorldTool.ScreenShot];
    private static readonly WorldTool[] MagicToolOrder =
        [WorldTool.RaiseUndead, WorldTool.MassTeleport, WorldTool.Teleport, WorldTool.Banish, WorldTool.Rage, WorldTool.Fear, WorldTool.Resurrect, WorldTool.Cure, WorldTool.VanquishUndead, WorldTool.FlashFreeze];
    private static readonly WorldTool[] WeaponToolOrder =
        [WorldTool.AntiMaterielRifle, WorldTool.GuidedMissiles, WorldTool.Nuke, WorldTool.RocketPod, WorldTool.Laser];
    private static readonly WorldTool[] CultureToolOrder = [WorldTool.LudditeCulture, WorldTool.MonarchyCulture];
    private static readonly (string Title, string[] Lines)[] ControlSections =
    [
        ("GENERAL", [
            "?  Open / close controls",
            "H  Toggle HUD",
            "N  Regenerate current view",
            "[  Cycle population charts",
            "Esc  Quit game"]),
        ("TOOLS", [
            "Left click  Use tool",
            "Right click  Alternate action",
            "Q / E  Previous / next tool",
            "R / T  Previous / next category",
            "- / +  Change tool strength"]),
        ("SIMULATION", [
            "P  Pause / resume",
            "< / >  Slower / faster",
            "G  Auto speed"]),
        ("CAMERA & VIEWS", [
            "Tab  Switch 2D / 3D",
            "V  Free camera / first person (also in space)",
            "C  First / third person",
            "Wheel  Zoom between first / third person",
            "Z  Zoom 1x / 2x / 4x",
            "- / +  Zoom or adjust active tool",
            "F  Cycle special views",
            "Middle mouse / arrows  Rotate camera",
            "Right drag  Pan camera when tool allows",
            "L  Change 3D render distance"]),
        ("MOVEMENT", [
            "WASD  Move; Left Shift  Faster",
            "Space  Fly / swim",
            "Ctrl  Descend in flight",
            "Middle click  Free mouse"]),
        ("SYSTEM & WORLDS", [
            "M  Open system view",
            "Fly off a world  System flight",
            "Fly beyond a system  Galactic flight",
            "Spaceship: Wheel  Zoom in / out",
            "Galactic flight: L  Toggle connections",
            "In space: Space/Ctrl up/down; Q/E roll; X brake",
            "Flight: Click or T to lock; T unlocks",
            "Double click a world  Visit"]),
    ];
    private static readonly WorldTool[] TerrainToolOrder =
        [WorldTool.Elevation, WorldTool.Smoothing, WorldTool.River, WorldTool.Volcano, WorldTool.Stone, WorldTool.Lava];
    private static readonly TimeSpan SimulationStep = TimeSpan.FromSeconds(1d / SimulationWorld.TicksPerSecond);
    private readonly GraphicsDeviceManager _graphics;
    private SimulationWorld _world = null!;
    private WorldPreset _preset = WorldPreset.Standard;
    private WorldMapType _mapType;
    private double _mapTypeTransitionSeconds;
    private WorldMapShape _mapShape = RandomStartingShape(Random.Shared);
    private ulong _seed = CreateRandomSeed();
    private string _seedText;
    private SpriteBatch? _spriteBatch;
    private Texture2D? _pixel;
    private Texture2D? _carcassSprite;
    private Texture2D? _jellyfishGlowSprite;
    private SpriteFont? _hudFont;
    private readonly Dictionary<CritterSpecies, Texture2D> _critterSprites = [];
    private readonly Dictionary<CritterSpecies, Texture2D> _critterFlashSprites = [];
    private Texture2D? _ancientCustodianSprite, _ancientCustodianFlashSprite;
    private Texture2D? _albinoApeSprite,_albinoApeFlashSprite,_albinoFarmerSprite,_albinoFarmerFlashSprite;
    private readonly Dictionary<(bool Pirate,bool Veteran),(Texture2D Sprite,Texture2D Flash)> _albinoBarbarianSprites=[];
    private readonly Dictionary<(bool Sailing,bool Veteran),(Texture2D Sprite,Texture2D Flash)> _albinoWarriorSprites=[];
    private Texture2D? _albinoSailorFarmerSprite,_albinoSailorFarmerFlashSprite;
    private readonly Dictionary<string,(Texture2D Sprite,Texture2D Flash)> _albinoJobSprites=[];
    private Texture2D? _sickApeSprite;
    private Texture2D? _sickApeFlashSprite;
    private Texture2D? _apeColonistSprite;
    private Texture2D? _vampireColonistSprite;
    private Texture2D? _vampireColonistFlashSprite;
    private Texture2D? _vampireColonistSailorSprite;
    private Texture2D? _vampireColonistSailorFlashSprite;
    private Texture2D? _apeColonistFlashSprite;
    private Texture2D? _apeColonistSailorSprite;
    private Texture2D? _apeColonistSailorFlashSprite;
    private Texture2D? _apeBarbarianSprite;
    private Texture2D? _apeBarbarianFlashSprite;
    private Texture2D? _barbarianDogSprite;
    private Texture2D? _barbarianDogFlashSprite;
    private Texture2D? _apeBarbarianVeteranSprite, _apeBarbarianVeteranFlashSprite;
    private Texture2D? _apeBarbarianChiefSprite;
    private Texture2D? _apeBarbarianChiefFlashSprite;
    private Texture2D? _apePirateSprite;
    private Texture2D? _apePirateFlashSprite;
    private Texture2D? _apePirateVeteranSprite, _apePirateVeteranFlashSprite;
    private Texture2D? _apePirateChiefSprite;
    private Texture2D? _apePirateChiefFlashSprite;
    private Texture2D? _apeWarriorVeteranSprite;
    private Texture2D? _apeWarriorVeteranFlashSprite;
    private Texture2D? _apeSailorWarriorSprite, _apeSailorWarriorFlashSprite;
    private Texture2D? _apeSailorWarriorVeteranSprite, _apeSailorWarriorVeteranFlashSprite;
    private Texture2D? _apeSailorChiefSprite, _apeSailorChiefFlashSprite;
    private Texture2D? _apeBaronSprite, _apeBaronFlashSprite;
    private Texture2D? _apeSailorBaronSprite, _apeSailorBaronFlashSprite;
    private Texture2D? _apeSailorFarmerSprite, _apeSailorFarmerFlashSprite;
    private Texture2D? _apeSailorLumberjackSprite, _apeSailorLumberjackFlashSprite;
    private Texture2D? _apeGreenWarriorSprite, _apeGreenWarriorFlashSprite;
    private Texture2D? _apeBomberSailorSprite, _apeBomberSailorFlashSprite;
    private Texture2D? _apeGreenSailorWarriorSprite, _apeGreenSailorWarriorFlashSprite;
    private readonly Dictionary<(bool Attacking, bool Sailing, bool Veteran), (Texture2D Sprite, Texture2D Flash)> _apeWarTeamSprites = [];
    private readonly Dictionary<(bool Attacking, bool Pirate, bool Veteran), (Texture2D Sprite, Texture2D Flash)> _barbarianWarTeamSprites = [];
    private readonly Dictionary<(bool Sailing, bool Veteran), (Texture2D Sprite, Texture2D Flash)> _apeMonarchyWarSprites = [];
    private readonly Dictionary<(CritterSpecies Species, bool Sailing, bool Veteran), (Texture2D Sprite, Texture2D Flash)> _apeRoyalSprites = [];
    private TimeSpan _accumulator;
    private double _environmentAnimationSeconds;
    private KeyboardState _previousKeyboard;
    private MouseState _previousMouse;
    private bool _waitingForInputRelease = true;
    private int _cameraX;
    private int _cameraY;
    private int _zoomIndex = 3;
    private int _toolCategoryIndex = Array.IndexOf(ToolCategoryOrder, ToolCategory.CritterTools);
    private int _toolIndex;
    private WorldTool? _repeatingTool;
    private int _repeatingButton;
    private double _toolHoldSeconds;
    private double _nextToolRepeatSeconds;
    private int _eventMagnitudeIndex = 3;
    private int _meteorMagnitudeIndex = 3;
    private int _cometMagnitudeIndex = 3;
    private int _terrainMagnitudeIndex = 3;
    private int TerrainBrushRadius => 1 + 2 * _terrainMagnitudeIndex;
    private float ElevationBrushStrength => 0.12f + 0.08f * _terrainMagnitudeIndex;
    private float SmoothingBrushStrength => 0.10f + 0.08f * _terrainMagnitudeIndex;
    private int _simulationRateIndex = Array.IndexOf(SimulationRates, 1d);
    private readonly SimulationSpeedGuard _simulationSpeedGuard = new() { Enabled = true };
    private long _lastPerformanceUpdateTimestamp;
    private bool _lifeEnabled = true;
    private bool _sentienceEnabled = true;
    private bool _paused;
    private bool _hudHidden;
    private bool _setupMenuOpen;
    private bool _seedTypingActive;
    private int _setupRow;
    private int _menuSizeIndex = 2;
    private int _menuRingSizeIndex;
    private WorldMapType _menuMapType;
    private int _menuMapShapeIndex;
    private CritterId _inspectedCritterId;
    private int _populationWindowMode;
    private bool PopulationChartVisible => !_hudHidden && _populationWindowMode != 0;
    private readonly List<int> _combinedApeHistory = [];
    private bool _controlsWindowOpen = true;
    private readonly Dictionary<CritterSpecies, List<int>> _populationHistory =
        Enum.GetValues<CritterSpecies>().ToDictionary(species => species, _ => new List<int>());
    private readonly List<int> _sickApeHistory = [];
    private readonly List<int> _apeColonistHistory = [];
    private readonly List<int> _barbarianHistory = [];
    private readonly List<int> _barbarianChiefHistory = [];
    private readonly List<int> _baronHistory = [];
    private long _nextPopulationSampleTick;

    public NewtGame()
    {
        (_systemStarType,_systemBinary,_systemCompanionType)=SystemStarSettings.RandomConfiguration(Random.Shared);
        SelectStartingWorld();
        SetDefaultMenuSize(_mapShape);
        _seedText = _seed.ToString(CultureInfo.InvariantCulture);
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 960,
            PreferredBackBufferHeight = 640,
            PreferredDepthStencilFormat = DepthFormat.Depth24Stencil8,
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Newt";
        Window.TextInput += (_, input) => AcceptSystemNameCharacter(input.Character);
        RandomizeStartingClimate();
        GenerateWorld();
    }

    private int TileSize => _drawing3DAtlas ? 32 : ZoomLevels[_zoomIndex];

    private int MapBaseOffsetX => _drawing3DAtlas || IsPlanetoid3D ? 0 : Math.Max(0,
        (GraphicsDevice.Viewport.Width - MapWidth2D * TileSize) / 2);

    private int MapBaseOffsetY => _drawing3DAtlas || IsPlanetoid3D ? 0 : Math.Max(0,
        (MapViewportHeight - MapHeight2D * TileSize) / 2);

    private int MapOffsetX => MapBaseOffsetX - (_view3D || _drawing3DAtlas ? 0 : (int)MathF.Round(_chartCameraFraction.X * TileSize));
    private int MapOffsetY => MapBaseOffsetY - (_view3D || _drawing3DAtlas ? 0 : (int)MathF.Round(_chartCameraFraction.Y * TileSize));

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);
        _hudFont = Content.Load<SpriteFont>("HudFont");
        // The atlas contains printable ASCII. Fall back instead of crashing on
        // an unsupported character in HUD text.
        _hudFont.DefaultCharacter = '?';
        LoadCritterSprite(CritterSpecies.Plankton, "plankton.png");
        LoadCritterSprite(CritterSpecies.Jellyfish, "jellyfish.png");
        LoadCritterSprite(CritterSpecies.Worm, "sea-worm.png");
        LoadCritterSprite(CritterSpecies.EarthWorm, "earth-worm.png");
        LoadSandwormSprites();
        LoadCritterSprite(CritterSpecies.Trilobite, "trilobite.png");
        LoadCritterSprite(CritterSpecies.SeaScorpion, "sea-scorpion.png");
        LoadCritterSprite(CritterSpecies.MegaSpider, "mega-spider.png");
        LoadCritterSprite(CritterSpecies.Nautilus, "nautilus.png");
        LoadCritterSprite(CritterSpecies.Squid, "squid.png");
        LoadCritterSprite(CritterSpecies.SquidEgg, "squid_egg.png");
        LoadCritterSprite(CritterSpecies.Fish, "fish.png");
        LoadCritterSprite(CritterSpecies.Newt, "newt.png");
        LoadCritterSprite(CritterSpecies.Snail, "snail.png");
        LoadCritterSprite(CritterSpecies.MegaSlug, "mega-slug.png");
        LoadCritterSprite(CritterSpecies.Custodian, "Custodian.png");
        if (TryLoadCritterSprite("ancient-custodian.png", out var ancientCustodian, out var ancientCustodianFlash))
            (_ancientCustodianSprite, _ancientCustodianFlashSprite) = (ancientCustodian, ancientCustodianFlash);
        LoadCritterSprite(CritterSpecies.MegaToad, "mega-toad.png");
        LoadCritterSprite(CritterSpecies.Therapsid, "therapsid.png");
        LoadCritterSprite(CritterSpecies.Monkey, "monkey.png");
        LoadCritterSprite(CritterSpecies.Ape, "ape.png");
        LoadCritterSprite(CritterSpecies.ApeSailor, "ape-sailor.png");
        LoadCritterSprite(CritterSpecies.ApeTrader, "ape-trader.png");
        LoadCritterSprite(CritterSpecies.ApeTraderSailor, "ape-trader-sailor.png");
        LoadTraderWarriorSprites();
        LoadCritterSprite(CritterSpecies.ApeWarrior, "ape-warrior.png");
        LoadCritterSprite(CritterSpecies.ApeScholar, "ape-scholar.png");
        LoadCritterSprite(CritterSpecies.ApeFarmer, "ape-farmer.png");
        LoadCritterSprite(CritterSpecies.ApeLumberjack, "ape-lumberjack.png");
        LoadCritterSprite(CritterSpecies.Dog, "dog.png");
        LoadCritterSprite(CritterSpecies.ApeChieftain, "ape-chieftain.png");
        LoadCritterSprite(CritterSpecies.ApeKing, "ape-king.png");
        LoadCritterSprite(CritterSpecies.ApeQueen, "ape-queen.png");
        LoadCritterSprite(CritterSpecies.ApeBishop, "ape-bishop.png");
        LoadCritterSprite(CritterSpecies.ApeRoyalGuard, "ape-royal-guard.png");
        LoadCritterSprite(CritterSpecies.UndeadApe, "undead-ape.png");
        LoadCritterSprite(CritterSpecies.Lich, "lich.png");
        LoadCritterSprite(CritterSpecies.UndeadWarrior, "undead-warrior.png");
        LoadCritterSprite(CritterSpecies.UndeadDog, "undead-dog.png");
        LoadCritterSprite(CritterSpecies.UndeadWolfDog, "undead-wolf-dog.png");
        LoadCritterSprite(CritterSpecies.UndeadWolf, "undead-wolf.png");
        LoadCritterSprite(CritterSpecies.UndeadBeast, "undead-beast.png");
        LoadCritterSprite(CritterSpecies.ApeLudditePriest, "ape-luddite-priest.png");
        LoadCritterSprite(CritterSpecies.ApeBomber, "ape-bomber.png");
        LoadCritterSprite(CritterSpecies.Vampire, "vampire.png");
        LoadApeVariantSprites();
        LoadCritterSprite(CritterSpecies.Deer, "deer.png");
        LoadCritterSprite(CritterSpecies.Goat, "goat.png");
        LoadCritterSprite(CritterSpecies.Elk, "elk.png");
        LoadCritterSprite(CritterSpecies.Gazelle, "gazelle.png");
        LoadCritterSprite(CritterSpecies.Wolf, "wolf.png");
        LoadCritterSprite(CritterSpecies.Crab, "crab.png");
        LoadCritterSprite(CritterSpecies.ToothedWhale, "toothed-whale.png");
        LoadCritterSprite(CritterSpecies.BaleenWhale, "baleen-whale.png");
        LoadRemainingPlayerGhostSprites();
        var carcassPath = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "Buildings", "whale-fall.png");
        if (File.Exists(carcassPath))
        {
            using var carcassStream = File.OpenRead(carcassPath);
            _carcassSprite = Texture2D.FromStream(GraphicsDevice, carcassStream);
        }
        SetWindowIconFromNewtSprite();
        LoadZoomSounds();
        LoadRadiationClickSound();
        LoadRifleSound();
        LoadShipwreckSprites();
        LoadBuildingSprites();
        LoadItemSprites();
        PopulateStartingSystem();
        EnsureGalaxy();
    }

    protected override void OnDeactivated(object sender, EventArgs args)
    {
        _firstPersonMouseReady = false;
        IsMouseVisible = true;
        _waitingForInputRelease = true;
        ResetToolRepeat();
        base.OnDeactivated(sender, args);
    }

    protected override void Update(GameTime gameTime)
    {
        DiscoverPresentCritters();
        SurveyCritterpediaAppearances();
        var summaryMouse = Mouse.GetState();
        if (Keyboard.GetState().GetPressedKeyCount() != 0 || summaryMouse.LeftButton == ButtonState.Pressed ||
            summaryMouse.RightButton == ButtonState.Pressed || summaryMouse.MiddleButton == ButtonState.Pressed ||
            summaryMouse.ScrollWheelValue != _previousMouse.ScrollWheelValue)
        {
            _populationSummary = null;
            _warSummary = null;
        }
        UpdateHeldCritter((float)gameTime.ElapsedGameTime.TotalSeconds);
        if(_systemGenerationSteps is not null)
        {
            AdvanceSystemRegeneration();
            _previousKeyboard=Keyboard.GetState();_previousMouse=Mouse.GetState();
            _accumulator=TimeSpan.Zero;
            base.Update(gameTime);
            return;
        }
        if (GalaxyVoyageActive)
        {
            if (IsActive) AdvanceGalaxyVoyage((float)gameTime.ElapsedGameTime.TotalSeconds);
            _previousKeyboard=Keyboard.GetState();_previousMouse=Mouse.GetState();_accumulator=TimeSpan.Zero;
            base.Update(gameTime);return;
        }
        UpdateRadiationAudio(gameTime);
        if (IsActive && !_systemViewOpen) _skyBoundaryFadeSeconds += gameTime.ElapsedGameTime.TotalSeconds;
        var performanceTimestamp = Stopwatch.GetTimestamp();
        var frameSeconds = _lastPerformanceUpdateTimestamp > 0
            ? Stopwatch.GetElapsedTime(_lastPerformanceUpdateTimestamp, performanceTimestamp).TotalSeconds
            : TargetElapsedTime.TotalSeconds;
        _lastPerformanceUpdateTimestamp = performanceTimestamp;
        if (!_systemViewOpen && FoldingPlanetoid)
        {
            if (IsActive)
            {
                _planetoidFoldAge += (float)gameTime.ElapsedGameTime.TotalSeconds;
                if (_planetoidFoldAge >= PlanetoidFoldSeconds && _planetoidFoldReversed)
                {
                    _view3D = false;
                    _viewZoomStep3D = 0;
                }
            }
            _previousKeyboard = Keyboard.GetState();
            _previousMouse = Mouse.GetState();
            ResetToolRepeat();
            base.Update(gameTime);
            return;
        }
        var keyboard = Keyboard.GetState();
        var mouse = Mouse.GetState();
        var gamePad = GamePad.GetState(PlayerIndex.One);
        var acceptInput = IsActive && !_waitingForInputRelease;
        if (!acceptInput || _setupMenuOpen || (_galaxyViewOpen && _galaxyEditorOpen) ||
            (_systemViewOpen && _systemRenameSlot >= 0))
            _zoomRepeat.Advance(false, false, 0);
        UpdateIdleAutoSpeed(gameTime.ElapsedGameTime.TotalSeconds,keyboard,mouse);
        if (!acceptInput)
        {
            _flightThrustPower=0;
            ResetToolMenuKeyRepeat();
            _firstPersonMouseReady = false;
            ResetToolRepeat();
            // Discard background input, wheel changes, and the click used to regain focus.
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            _waitingForInputRelease = !IsActive || keyboard.GetPressedKeyCount() != 0 ||
                mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed ||
                mouse.MiddleButton == ButtonState.Pressed || mouse.XButton1 == ButtonState.Pressed ||
                mouse.XButton2 == ButtonState.Pressed || gamePad.Buttons.Back == ButtonState.Pressed;
        }

        if (_galaxyViewOpen)
        {
            UpdateGalaxyView(gameTime, keyboard, mouse, acceptInput);
            _previousKeyboard = keyboard; _previousMouse = mouse;
            base.Update(gameTime); return;
        }
        if (_systemViewOpen)
        {
            UpdateSystemView(gameTime, keyboard, mouse, acceptInput);
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            base.Update(gameTime);
            return;
        }
        var handlingSetupMenu = _setupMenuOpen;
        if (handlingSetupMenu)
        {
            _flightThrustPower=0;
            ResetToolMenuKeyRepeat();
            ResetToolRepeat();
            if (acceptInput)
                HandleSetupMenu(keyboard, mouse);
        }

        if (_world.IsMapTypeTransitioning)
        {
            if (IsActive)
            {
                _mapTypeTransitionSeconds += gameTime.ElapsedGameTime.TotalSeconds;
                if (_mapTypeTransitionSeconds >= 0.5)
                {
                    _mapTypeTransitionSeconds = 0;
                    _world.AdvanceMapTypeTransition();
                    if(!_world.IsMapTypeTransitioning && _completeVisitedEditAfterTransition)
                    {
                        _completeVisitedEditAfterTransition=false;
                        CompleteVisitedWorldEdit();
                    }
                }
            }
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            base.Update(gameTime);
            return;
        }

        if (acceptInput && !handlingSetupMenu && (gamePad.Buttons.Back == ButtonState.Pressed || keyboard.IsKeyDown(Keys.Escape)))
        {
            Exit();
            return;
        }

        if((!acceptInput || handlingSetupMenu) && CommandCritterWalkingCamera)
            _world.SetCommandCritterMovement(default(GridPosition));
        if (acceptInput && !handlingSetupMenu)
        {
            ValidateSettlementCommandMode();
            if(HandleWorldRegenerationShortcut(keyboard,gameTime.TotalGameTime.TotalSeconds))
            {
                _previousKeyboard=keyboard;_previousMouse=mouse;
                base.Update(gameTime);
                return;
            }
            HandleWorldShortcuts(keyboard, mouse, gameTime.ElapsedGameTime.TotalSeconds, out var zoomStep);
            if (_systemViewOpen)
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                base.Update(gameTime);
                return;
            }
            if (WasPressed(keyboard, Keys.Tab)) Toggle3DView();
            if (FoldingPlanetoid)
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                base.Update(gameTime);
                return;
            }
            if (WasPressed(keyboard, Keys.V)) ToggleWalkingCamera();
            if (WasPressed(keyboard, Keys.F)) CycleMapView();
            if (WasPressed(keyboard, Keys.C)) TogglePlayerPerspective();
            if (WasPressed(keyboard, Keys.Z)) CycleViewZoom3D();
            if (_view3D && WasPressed(keyboard, Keys.L)) CycleRenderDistance3D();
            HandlePlayerCursorToggle(mouse);
            var pointerBlockedByUi = !PlayerMouseCaptured &&
                (_viewMenuOpen && ViewMenuBounds.Contains(mouse.Position) && HandleViewMenuInput(mouse) ||
                 HandleSettlementCommandPanel(mouse) || HandleControlsHelpButtonInput(mouse) || HandleControlsWindowInput(mouse) || HandleWorldHudSpeedInput(mouse) || HandleWorldSettingsInput(mouse) || HandleViewMenuInput(mouse) || HandleToolMenuInput(mouse));
            if (PlayerMouseCaptured) _uiMouseCaptured = false;
            var worldBeforeSkyClick = _world;
            pointerBlockedByUi |= HandleSkyWorldTravel(mouse, gameTime.ElapsedGameTime.TotalSeconds, pointerBlockedByUi);
            if (_systemViewOpen || !ReferenceEquals(worldBeforeSkyClick, _world))
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                base.Update(gameTime);
                return;
            }
            CancelChartCameraPanForInput(keyboard, mouse, pointerBlockedByUi);
            if (zoomStep != 0) CancelChartCameraPan();
            HandleWorldCameraDrag(mouse,pointerBlockedByUi);
            if (_view3D)
                HandleCamera3D(keyboard, mouse, (float)gameTime.ElapsedGameTime.TotalSeconds, !pointerBlockedByUi, zoomStep);
            else
                HandleCamera(keyboard, mouse, !pointerBlockedByUi, zoomStep);
            if (_systemViewOpen)
            {
                _previousKeyboard = keyboard;
                _previousMouse = mouse;
                base.Update(gameTime);
                return;
            }
            if (pointerBlockedByUi)
            {
                if(mouse.LeftButton is ButtonState.Released)_commandDragging=false;
                ResetToolRepeat();
            }
            else
                HandleActiveTool(mouse, gameTime.ElapsedGameTime.TotalSeconds);
        }

        if (ApplyPlayerTeleportWaves())
        {
            _previousKeyboard = keyboard;
            _previousMouse = mouse;
            base.Update(gameTime);
            return;
        }

        // Projectile arrival applies damage, so it must advance alongside the
        // background simulation rather than waiting for window focus to return.
        if (!_paused) AdvanceRifleShots((float)gameTime.ElapsedGameTime.TotalSeconds);

        if (!_paused && (IsActive || _world.CritterCount == 0 && _simulationSpeedGuard.Enabled))
        {
            var rate = SimulationRates[_simulationRateIndex];
            var adjusted = _simulationSpeedGuard.GetRate(rate, _world.CritterCount);
            if (adjusted != rate)
            {
                _simulationRateIndex = Array.IndexOf(SimulationRates, adjusted);
                _accumulator = TimeSpan.Zero;
            }
        }

        if (!_paused)
        {
            var simulationStarted = Stopwatch.GetTimestamp();
            var completedTicks = 0;
            var budgetLimited = false;
            _environmentAnimationSeconds += gameTime.ElapsedGameTime.TotalSeconds;
            _accumulator += gameTime.ElapsedGameTime * SimulationRates[_simulationRateIndex];
            AlignOrbitalSeasons();
            while (_accumulator >= SimulationStep)
            {
                _world.AdvanceOneTick();
                completedTicks++;
                if (_world.Tick >= _nextPopulationSampleTick)
                {
                    RecordPopulationSample();
                }
                _accumulator -= SimulationStep;
                // Check every simulation tick so fast speeds cannot skip a front.
                if (ApplyPlayerTeleportWaves()) { _accumulator = TimeSpan.Zero; break; }
                if (_simulationSpeedGuard.Enabled && _accumulator >= SimulationStep &&
                    Stopwatch.GetElapsedTime(simulationStarted).TotalSeconds >=
                        SimulationSpeedGuard.UpdateBudgetSeconds(TargetElapsedTime.TotalSeconds))
                {
                    budgetLimited = true;
                    _accumulator = TimeSpan.Zero;
                    break;
                }
            }
            _systemOrbitSeconds += completedTicks / (double)SimulationWorld.TicksPerSecond;
            if (IsActive)
                _simulationSpeedGuard.ObserveFrame(frameSeconds,
                    completedTicks > 0 ? Stopwatch.GetElapsedTime(simulationStarted).TotalSeconds : 0,
                    completedTicks, SimulationStep.TotalSeconds, budgetLimited, gameTime.IsRunningSlowly,
                    TargetElapsedTime.TotalSeconds);
        }

        UpdateWarCharts();
        UpdateTeleportArrivalEffects((float)gameTime.ElapsedGameTime.TotalSeconds);
        UpdateEarthWormBurrows((float)gameTime.ElapsedGameTime.TotalSeconds);
        UpdateLightning();
        if (!_paused) UpdateItemDrops((float)gameTime.ElapsedGameTime.TotalSeconds);
        UpdateInspectedCritterFollow();
        UpdateChartCameraPan((float)gameTime.ElapsedGameTime.TotalSeconds);

        _previousKeyboard = keyboard;
        _previousMouse = mouse;
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (_screenShotRequested) CaptureScreenShot(gameTime);
        DrawFrame(gameTime);
    }

    private void DrawFrame(GameTime gameTime)
    {
        if (!_capturingSystemPreview && !_drawingSystemDeparture) PrepareHeldCritterSprite();
        if(_systemGenerationSteps is not null && !_capturingSystemPreview && !_drawingSystemDeparture)
        {
            DrawSystemGenerationProgress(gameTime);
            DrawTravelCritterOverlay();
            return;
        }
        if (GalaxyVoyageActive && !_capturingSystemPreview && !_drawingSystemDeparture)
        { DrawGalaxyVoyage(gameTime); DrawTravelCritterOverlay(); return; }
        if (_galaxyViewOpen) { DrawGalaxyView(); DrawTravelCritterOverlay(); return; }
        if (!_capturingSystemPreview && !_drawingSystemDeparture) _skyGalaxyTargets.Clear();
        PrepareRageGlyphs();
        if (_systemViewOpen)
        {
            DrawSystemView(gameTime);
            DrawTravelCritterOverlay();
            return;
        }
        GraphicsDevice.Clear(_capturingSystemPreview ? Color.Transparent : Color.Black);
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        UpdateSettlementHover();
        if (_view3D)
        {
            if (FoldingPlanetoid) DrawPlanetoidFold();
            else DrawWorld3D(_environmentAnimationSeconds);
            _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
            if (!_capturingSystemPreview) DrawFirstPersonUnderwaterTint();
            DrawInterface();
            _spriteBatch.End();
            base.Draw(gameTime);
            return;
        }

        RefreshSpringSourceTiles();
        var visibleColumns = MapBaseOffsetX > 0
            ? MapWidth2D
            : GraphicsDevice.Viewport.Width / TileSize + 2;
        var visibleRows = MapBaseOffsetY > 0
            ? MapHeight2D
            : MapViewportHeight / TileSize + 2;
        _spriteBatch.Begin(samplerState: SamplerState.PointClamp);
        for (var screenY = 0; screenY < visibleRows; screenY++)
        {
            var worldY = _cameraY + screenY;
            if (worldY >= MapHeight2D)
            {
                break;
            }

            for (var screenX = 0; screenX < visibleColumns; screenX++)
            {
                var worldX = _cameraX + screenX;
                if (!WrapsMapX && worldX >= MapWidth2D)
                    break;
                if (MapTile2D(worldX, worldY) is not { } position) continue;
                if (_world.Body is WorldBody.Nexus && !NexusLayout.Contains(_world, position))
                    continue;
                var biome = _world.GetBiome(position);
                var temperatureBand = _world.GetTemperatureBand(position);
                var bed = UnfrozenBedTerrain(position);
                var tileRectangle = new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize,
                    TileSize, TileSize);
                _spriteBatch.Draw(
                    _pixel,
                    tileRectangle,
                    GetTileColor(position, bed, biome, temperatureBand));
                if (MapViewActive)
                {
                    if (!IsIce3D(position)) DrawMapViewWaterSheet2D(position, tileRectangle);
                    DrawMapViewWaterMarks2D(position, tileRectangle);
                    if(_mapView is MapView.Nutrient && !IsIce3D(position))DrawCarcass(screenX,screenY,position);
                    if (SettlementObjectsMapView && !IsIce3D(position)) DrawSettlementBuildings2D(screenX, screenY, position);
                    if (DataViewShowsObjects) DrawSandwormSegment(screenX, screenY, position);
                    continue;
                }
                var water = _world.HasMoltenSurface?SurfaceWaterKind.None:_world.GetSurfaceWater(position);
                if (water is not SurfaceWaterKind.None && !IsIce3D(position))
                {
                    DrawSurfaceWater(screenX, screenY, position, water, _environmentAnimationSeconds);
                }
                else if (water is SurfaceWaterKind.None &&
                    !IsIce3D(position) && WaterElevation3D(position) is { } surface &&
                    _world.GetElevation(position) < surface)
                {
                    _spriteBatch.Draw(_pixel, tileRectangle, OceanWaterColor * (WaterSurfaceTintAlpha3D / 255f));
                }
                DrawCarcass(screenX, screenY, position);
                if (TileSize >= 4)
                {
                    DrawWaterSurfaceArt(screenX, screenY, position, _environmentAnimationSeconds);
                }
                if (!IsIce3D(position)) DrawTileObjects2D(screenX, screenY, position);
            }
        }

        if (!MapViewActive || DataViewShowsObjects)
            DrawVisibleCritters2D(visibleColumns, visibleRows, aboveIce: false);
        // Ice lies above aquatic critters, with terrestrial critters and buildings on top.
        for (var screenY = 0; screenY < visibleRows && _cameraY + screenY < MapHeight2D; screenY++)
        for (var screenX = 0; screenX < visibleColumns; screenX++)
        {
            var x = _cameraX + screenX;
            if (!WrapsMapX && x >= MapWidth2D) break;
            if (MapTile2D(x, _cameraY + screenY) is not { } position) continue;
            if (_world.Body == WorldBody.Nexus && !NexusLayout.Contains(_world, position)) continue;
            if (!IsIce3D(position)) continue;
            var iceBounds = new Rectangle(MapOffsetX + screenX * TileSize,
                MapOffsetY + screenY * TileSize, TileSize, TileSize);
            if (MapViewActive)
            {
                DrawMapViewWaterSheet2D(position, iceBounds);
                DrawMapViewWaterMarks2D(position, iceBounds);
                if(_mapView is MapView.Nutrient)DrawCarcass(screenX,screenY,position);
                if (SettlementObjectsMapView) DrawSettlementBuildings2D(screenX, screenY, position);
                continue;
            }
            var ice = GetTerrainColor(Terrain.Ice, _world.GetTemperatureBand(position));
            _spriteBatch.Draw(_pixel, iceBounds, ice * (210f / 255));
            DrawTileObjects2D(screenX, screenY, position);
        }
        if (!MapViewActive || DataViewShowsObjects)
            DrawVisibleCritters2D(visibleColumns, visibleRows, aboveIce: true);
        if (!MapViewActive || SettlementObjectsMapView)
        {
            DrawRifleShots2D();
            DrawItemDrops2D();
        }
        if (SettlementObjectsMapView && HasVisibleImpactWave)
            for (var screenY = 0; screenY < visibleRows; screenY++)
            for (var screenX = 0; screenX < visibleColumns; screenX++)
                if (MapTile2D(_cameraX + screenX, _cameraY + screenY) is { } tile)
                    DrawImpactWave(screenX, screenY, tile);
        DrawLightning2D();

        DrawInterface();
        _spriteBatch.End();
        base.Draw(gameTime);
    }

    private void DrawCarcass(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _carcassSprite is null || _world.GetCarcassNutrition(position) <= 0 ||
            _mapView is not MapView.Nutrient && _world.HasFrozenCritterRemains(position))
            return;
        DrawRemainsSprite(_carcassSprite, screenX, screenY, position, shipwreck: false);
    }

    private void DrawTileObjects2D(int screenX, int screenY, GridPosition position)
    {
        DrawTunnelEntrances2D(screenX, screenY, position);
        DrawShipwreck(screenX, screenY, position);
        DrawVillageRoad(screenX, screenY, position);
        DrawTerraformBuilding(screenX,screenY,position);
        DrawApeStructure(screenX, screenY, position);
        DrawWolfDen(screenX, screenY, position);
        DrawNecropolis(screenX, screenY, position);
        DrawMegaSpiderWeb(screenX, screenY, position);
        DrawTeleporter(screenX, screenY, position);
        DrawCustodianFabricator(screenX, screenY, position);
        DrawVolcanoVent(screenX, screenY, position);
        DrawImpactWave(screenX, screenY, position);
        DrawSandwormSegment(screenX, screenY, position);
        if (IsHighlightedSettlementCenter(position)) DrawSettlementHighlight(screenX, screenY);
    }

    private void DrawVisibleCritters2D(int visibleColumns, int visibleRows, bool aboveIce)
    {
        RefreshFrozenCubeTiles();
        for (var index = 0; index < _world.CritterCount; index++)
        {
            var critter = _world.GetCritter(index);
            if (critter.IsHeld || critter.Species is CritterSpecies.Sandworm) continue;
            var standsOnIce = IsIce3D(critter.Position) &&
                ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species));
            if (standsOnIce != aboveIce) continue;
            if (_world.Body == WorldBody.Nexus && !(critter.Species == CritterSpecies.Custodian
                ? NexusLayout.ContainsAirspace(_world, critter.Position)
                : NexusLayout.Contains(_world, critter.Position))) continue;
            var location = MapLocation2D(critter.Position);
            var screenX = WrappedScreenX(location.X);
            var screenY = location.Y - _cameraY;
            if (screenX < 0 || screenX >= visibleColumns || screenY < 0 || screenY >= visibleRows)
            {
                continue;
            }

            DrawCritter(critter, screenX, screenY);
        }

    }

    private void DrawInterface()
    {
        if (_capturingScreenShot) return;
        DrawEconomyLabels();
        DrawMagicEffects2D();
        DrawEarthWormBurrows();
        DrawFirstPersonCrosshair();
        DrawSettlementCommandOverlay();
        if (!_hudHidden)
        {
            DrawHud();
        }
        if (PopulationChartVisible)
        {
            DrawPopulationWindow();
        }
        DrawWarCharts();
        if (MarketHistoryVisible) DrawMarketHistoryWindow();
        if (WarHistoryVisible) DrawWarHistoryWindow();
        DrawMapViewChart();
        DrawCritterpedia();
        DrawWorldSettings();
        if (!_hudHidden && _toolMenuOpen) DrawToolMenu();
        if (_controlsWindowOpen)
        {
            DrawControlsWindow();
        }
        if (_setupMenuOpen)
        {
            DrawSetupMenu();
        }
        DrawViewMenu();
        DrawHeldCritter();
    }

    private void LoadCritterSprite(CritterSpecies species, string fileName)
    {
        if (!TryLoadCritterSprite(fileName, out var sprite, out var flashSprite))
        {
            return;
        }

        _critterSprites.Add(species, sprite);
        _critterFlashSprites.Add(species, flashSprite);
        if (species is CritterSpecies.Jellyfish)
            _jellyfishGlowSprite = CreateJellyfishGlow(sprite);
    }

    private Texture2D CreateJellyfishGlow(Texture2D sprite)
    {
        var source = new Color[sprite.Width * sprite.Height];
        var glow = new Color[source.Length];
        sprite.GetData(source);
        var core = new Color(252, 188, 244) * 0.86f;
        var halo = new Color(231, 155, 240) * 0.18f;
        for (var y = 0; y < sprite.Height; y++)
        for (var x = 0; x < sprite.Width; x++)
        {
            var index = y * sprite.Width + x;
            if (IsPink(x, y))
                glow[index] = core;
            else if (IsPink(x - 1, y) || IsPink(x + 1, y) || IsPink(x, y - 1) || IsPink(x, y + 1))
                glow[index] = halo;
        }

        var texture = new Texture2D(GraphicsDevice, sprite.Width, sprite.Height);
        texture.SetData(glow);
        return texture;

        bool IsPink(int x, int y) =>
            x >= 0 && x < sprite.Width && y >= 0 && y < sprite.Height &&
            source[y * sprite.Width + x] == new Color(164, 191, 233);
    }

    private void LoadApeVariantSprites()
    {
        if(TryLoadCritterSprite("ape-albino.png",out var albino,out var albinoFlash))(_albinoApeSprite,_albinoApeFlashSprite)=(albino,albinoFlash);
        if(TryLoadCritterSprite("ape-albino-farmer.png",out var farmer,out var farmerFlash))(_albinoFarmerSprite,_albinoFarmerFlashSprite)=(farmer,farmerFlash);
        if(TryLoadCritterSprite("ape-albino-farmer-sailor.png",out var sailingFarmer,out var sailingFarmerFlash))
            (_albinoSailorFarmerSprite,_albinoSailorFarmerFlashSprite)=(sailingFarmer,sailingFarmerFlash);
        foreach(var job in new[]{"lumberjack","sailor-lumberjack","baron","sailor-baron","chieftain","pirate-chieftain","barbarian-chieftain",
            "royal-guard","royal-guard-veteran","royal-guard-sailor","royal-guard-sailor-veteran",
            "bishop","bomber","bomber-sailor","bomber-pirate","bomber-red","colonist","colonist-sailor","sailor",
            "queen","sailor-queen","king","sailor-king","sailor-chieftain","trader","trader-sailor","scholar","luddite-priest",
            "warrior-trader","warrior-trader-veteran","trader-sailor-warrior","trader-sailor-warrior-veteran"})
            if(TryLoadCritterSprite($"ape-albino-{job}.png",out var jobSprite,out var jobFlash))_albinoJobSprites[job]=(jobSprite,jobFlash);
        foreach(var (role,file) in new[]{("sick","sick-ape-albino.png"),("undead","undead-ape-albino.png")})
            if(TryLoadCritterSprite(file,out var stateSprite,out var stateFlash))_albinoJobSprites[role]=(stateSprite,stateFlash);
        foreach(var sailing in new[]{false,true})foreach(var veteranVariant in new[]{false,true})
        {
            var filename=$"ape-albino-{(sailing?"sailor-warrior":"warrior")}{(veteranVariant?"-veteran":"")}.png";
            if(TryLoadCritterSprite(filename,out var warrior,out var warriorFlash))_albinoWarriorSprites[(sailing,veteranVariant)]=(warrior,warriorFlash);
        }
        foreach(var albinoPirate in new[]{false,true})
        foreach(var albinoVeteran in new[]{false,true})
        {
            var filename=$"ape-albino-{(albinoPirate?"pirate":"barbarian")}{(albinoVeteran?"-veteran":"")}.png";
            if(TryLoadCritterSprite(filename,out var variant,out var flash))_albinoBarbarianSprites[(albinoPirate,albinoVeteran)]=(variant,flash);
        }
        foreach (var attacking in new[] { true, false })
        foreach (var pirate in new[] { true, false })
        foreach (var barbarianVeteran in new[] { true, false })
        {
            var role = pirate ? "ape-pirate" : "ape-barbarian";
            var suffix = barbarianVeteran ? "-veteran" : "";
            var color = attacking ? "red" : "blue";
            if (TryLoadCritterSprite($"{role}{suffix}-{color}.png", out var warSprite, out var warFlash))
                _barbarianWarTeamSprites[(attacking, pirate, barbarianVeteran)] = (warSprite, warFlash);
        }
        foreach (var (royalSpecies, royalSailing, royalVeteran, royalFilename) in new[]
        {
            (CritterSpecies.ApeRoyalGuard, false, false, "ape-royal-guard.png"),
            (CritterSpecies.ApeRoyalGuard, false, true, "ape-royal-guard-veteran.png"),
            (CritterSpecies.ApeRoyalGuard, true, false, "ape-royal-guard-sailor.png"),
            (CritterSpecies.ApeRoyalGuard, true, true, "ape-royal-guard-sailor-veteran.png"),
            (CritterSpecies.ApeKing, true, false, "ape-sailor-king.png"),
            (CritterSpecies.ApeQueen, true, false, "ape-sailor-queen.png"),
        })
        {
            if (TryLoadCritterSprite(royalFilename, out var royalSprite, out var royalFlash))
                _apeRoyalSprites[(royalSpecies, royalSailing, royalVeteran)] = (royalSprite, royalFlash);
        }
        if (TryLoadCritterSprite("ape-bomber-red.png", out var nuclearBomber, out var nuclearFlash))
        {
            _nuclearBomberSprite = nuclearBomber; _nuclearBomberFlashSprite = nuclearFlash;
        }
        if (TryLoadCritterSprite("ape-bomber-pirate.png", out var nuclearPirate, out var nuclearPirateFlash))
        {
            _nuclearPirateSprite = nuclearPirate; _nuclearPirateFlashSprite = nuclearPirateFlash;
        }
        if (TryLoadCritterSprite("ape-bomber-sailor.png", out var bomberSailor, out var bomberSailorFlash))
        {
            _apeBomberSailorSprite = bomberSailor;
            _apeBomberSailorFlashSprite = bomberSailorFlash;
        }
        foreach (var sailing in new[] { false, true })
            foreach (var monarchyVeteran in new[] { false, true })
            {
                var role = sailing ? "ape-sailor-warrior" : "ape-warrior";
                var suffix = monarchyVeteran ? "-veteran" : "";
                if (TryLoadCritterSprite($"{role}-purple{suffix}.png", out var monarchySprite, out var monarchyFlash))
                    _apeMonarchyWarSprites[(sailing, monarchyVeteran)] = (monarchySprite, monarchyFlash);
            }
        foreach (var attacking in new[] { true, false })
            foreach (var sailing in new[] { false, true })
            foreach (var isVeteran in new[] { false, true })
            {
                var color = attacking ? "red" : "blue";
                var role = sailing ? "ape-sailor-warrior" : "ape-warrior";
                var suffix = isVeteran ? "-veteran" : "";
                if (TryLoadCritterSprite($"{role}-{color}{suffix}.png", out var teamSprite, out var teamFlash))
                    _apeWarTeamSprites[(attacking, sailing, isVeteran)] = (teamSprite, teamFlash);
            }
        if (TryLoadCritterSprite("ape-sailor-warrior-veteran.png", out var sailorVeteran, out var sailorVeteranFlash))
        {
            _apeSailorWarriorVeteranSprite = sailorVeteran;
            _apeSailorWarriorVeteranFlashSprite = sailorVeteranFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-warrior.png", out var sailorWarrior, out var sailorWarriorFlash))
        {
            _apeSailorWarriorSprite = sailorWarrior;
            _apeSailorWarriorFlashSprite = sailorWarriorFlash;
        }
        if (TryLoadCritterSprite("ape-warrior-green.png", out var greenWarrior, out var greenWarriorFlash))
        {
            _apeGreenWarriorSprite = greenWarrior;
            _apeGreenWarriorFlashSprite = greenWarriorFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-warrior-green.png", out var greenSailor, out var greenSailorFlash))
        {
            _apeGreenSailorWarriorSprite = greenSailor;
            _apeGreenSailorWarriorFlashSprite = greenSailorFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-chieftain.png", out var sailorChief, out var sailorChiefFlash))
        {
            _apeSailorChiefSprite = sailorChief;
            _apeSailorChiefFlashSprite = sailorChiefFlash;
        }
        if (TryLoadCritterSprite("ape-baron.png", out var baron, out var baronFlash))
        {
            _apeBaronSprite = baron;
            _apeBaronFlashSprite = baronFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-baron.png", out var sailorBaron, out var sailorBaronFlash))
        {
            _apeSailorBaronSprite = sailorBaron;
            _apeSailorBaronFlashSprite = sailorBaronFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-farmer.png", out var sailorFarmer, out var sailorFarmerFlash))
        {
            _apeSailorFarmerSprite = sailorFarmer;
            _apeSailorFarmerFlashSprite = sailorFarmerFlash;
        }
        if (TryLoadCritterSprite("ape-sailor-lumberjack.png", out var sailorLumberjack, out var sailorLumberjackFlash))
        {
            _apeSailorLumberjackSprite = sailorLumberjack;
            _apeSailorLumberjackFlashSprite = sailorLumberjackFlash;
        }
        if (TryLoadCritterSprite("ape-warrior-veteran.png", out var veteran, out var veteranFlash))
        {
            _apeWarriorVeteranSprite = veteran;
            _apeWarriorVeteranFlashSprite = veteranFlash;
        }
        if (TryLoadCritterSprite("sick-ape.png", out var sprite, out var flashSprite))
        {
            _sickApeSprite = sprite;
            _sickApeFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-colonist.png", out sprite, out flashSprite))
        {
            _apeColonistSprite = sprite;
            _apeColonistFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("vampire-colonist.png", out sprite, out flashSprite))
        {
            _vampireColonistSprite = sprite;
            _vampireColonistFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("vampire-colonist-sailor.png", out sprite, out flashSprite))
        {
            _vampireColonistSailorSprite = sprite;
            _vampireColonistSailorFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-colonist-sailor.png", out sprite, out flashSprite))
        {
            _apeColonistSailorSprite = sprite;
            _apeColonistSailorFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-barbarian.png", out sprite, out flashSprite))
        {
            _apeBarbarianSprite = sprite;
            _apeBarbarianFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("wolf-dog.png", out sprite, out flashSprite))
        {
            _barbarianDogSprite = sprite;
            _barbarianDogFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-barbarian-veteran.png", out sprite, out flashSprite))
        {
            _apeBarbarianVeteranSprite = sprite;
            _apeBarbarianVeteranFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-pirate-veteran.png", out sprite, out flashSprite))
        {
            _apePirateVeteranSprite = sprite;
            _apePirateVeteranFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-barbarian-chieftain.png", out sprite, out flashSprite))
        {
            _apeBarbarianChiefSprite = sprite;
            _apeBarbarianChiefFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-pirate.png", out sprite, out flashSprite))
        {
            _apePirateSprite = sprite;
            _apePirateFlashSprite = flashSprite;
        }
        if (TryLoadCritterSprite("ape-pirate-chieftain.png", out sprite, out flashSprite))
        {
            _apePirateChiefSprite = sprite;
            _apePirateChiefFlashSprite = flashSprite;
        }
    }

    private bool TryLoadCritterSprite(
        string fileName,
        out Texture2D sprite,
        out Texture2D flashSprite)
    {
        if (LoadCritterTexture(fileName) is not { } texture)
        {
            sprite = null!;
            flashSprite = null!;
            return false;
        }

        sprite = texture;
        // Include base sprites and every cosmetic variant, using the original
        // texture rather than its damage flash. Sandworm parts use their own loader.
        _playerGhostSprites.TryAdd(fileName, sprite);

        var flashPixels = new Color[sprite.Width * sprite.Height];
        sprite.GetData(flashPixels);
        for (var index = 0; index < flashPixels.Length; index++)
        {
            var alpha = flashPixels[index].A;
            flashPixels[index] = new Color(alpha, alpha, alpha, alpha);
        }

        flashSprite = new Texture2D(GraphicsDevice, sprite.Width, sprite.Height);
        flashSprite.SetData(flashPixels);
        return true;
    }

    private Texture2D? LoadCritterTexture(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "Critters", fileName);
        if (!File.Exists(path)) return null;
        using var stream = File.OpenRead(path);
        var texture = Texture2D.FromStream(GraphicsDevice, stream);
        _critterpediaSpriteFiles[texture] = fileName;
        return texture;
    }

    private void SetWindowIconFromNewtSprite()
    {
        if (!_critterSprites.TryGetValue(CritterSpecies.Newt, out var sprite))
        {
            return;
        }

        var colors = new Color[sprite.Width * sprite.Height];
        sprite.GetData(colors);
        var pixels = new byte[colors.Length * 4];
        for (var index = 0; index < colors.Length; index++)
        {
            var pixelOffset = index * 4;
            pixels[pixelOffset] = colors[index].R;
            pixels[pixelOffset + 1] = colors[index].G;
            pixels[pixelOffset + 2] = colors[index].B;
            pixels[pixelOffset + 3] = colors[index].A;
        }

        var pinnedPixels = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            var surface = SdlCreateRgbSurfaceFrom(
                pinnedPixels.AddrOfPinnedObject(),
                sprite.Width,
                sprite.Height,
                32,
                sprite.Width * 4,
                0x000000ff,
                0x0000ff00,
                0x00ff0000,
                0xff000000);
            if (surface == IntPtr.Zero)
            {
                return;
            }

            try
            {
                SdlSetWindowIcon(Window.Handle, surface);
            }
            finally
            {
                SdlFreeSurface(surface);
            }
        }
        finally
        {
            pinnedPixels.Free();
        }
    }

    [DllImport("SDL2", EntryPoint = "SDL_CreateRGBSurfaceFrom", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr SdlCreateRgbSurfaceFrom(
        IntPtr pixels,
        int width,
        int height,
        int depth,
        int pitch,
        uint redMask,
        uint greenMask,
        uint blueMask,
        uint alphaMask);

    [DllImport("SDL2", EntryPoint = "SDL_SetWindowIcon", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SdlSetWindowIcon(IntPtr window, IntPtr icon);

    [DllImport("SDL2", EntryPoint = "SDL_FreeSurface", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SdlFreeSurface(IntPtr surface);

    private static readonly Point[] CustodianEyePixels =
        [new(6, 3), new(8, 3), new(5, 4), new(9, 4), new(5, 6), new(9, 6)];
    private static readonly Point[] MegaSpiderEyePixels =
        [new(2, 9), new(4, 9), new(1, 10), new(5, 10), new(1, 12), new(5, 12)];
    private static readonly Point[] UndeadApeEyePixels = [new(5, 3), new(7, 3)];
    private static readonly Point[] LichEyePixels = [new(6, 4), new(9, 4)];
    private static readonly Point[] UndeadWarriorEyePixels = [new(6, 2), new(9, 2)];
    private static readonly Point[] UndeadDogEyePixels = [new(4, 8)];
    private static readonly Point[] MegaToadEyePixels =
    [
        new(0, 2), new(1, 2), new(2, 2), new(7, 2), new(8, 2), new(9, 2),
        new(0, 4), new(1, 4), new(2, 4), new(7, 4), new(8, 4), new(9, 4),
    ];

    private string _altSpriteToolStatus="L / R cycle appearance";
    private (Texture2D Sprite,Texture2D? FlashSprite)? AlbinoApeDrawSprites(CritterSnapshot critter,bool barbarian,bool pirate,bool inWater)
    {
        if(!critter.IsAlbinoApe)return null;
        if(critter.Species is CritterSpecies.UndeadApe)return AlbinoJobSprite("undead");
        if(critter.Plague is PlagueKind.Plague or PlagueKind.Zombie or PlagueKind.Vampire or PlagueKind.Mega)
            return AlbinoJobSprite("sick");
        if(critter.IsColonist)return AlbinoJobSprite(inWater?"colonist-sailor":"colonist");
        if(_world.IsTraderWarrior(critter.Id))
        {
            var escort=AlbinoTraderWarriorSprites(critter,inWater);
            return escort is {} pair?(pair.Sprite,pair.Flash):null;
        }
        if(_world.IsApeBaron(critter.Id))return AlbinoJobSprite(inWater?"sailor-baron":"baron");
        if(critter.Species is CritterSpecies.ApeQueen)return AlbinoJobSprite(inWater?"sailor-queen":"queen");
        if(critter.Species is CritterSpecies.ApeKing)return AlbinoJobSprite(inWater?"sailor-king":"king");
        if(critter.Species is CritterSpecies.ApeScholar)return AlbinoJobSprite("scholar");
        if(critter.Species is CritterSpecies.ApeLudditePriest)return AlbinoJobSprite("luddite-priest");
        if(critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)
            return AlbinoJobSprite(inWater || critter.Species is CritterSpecies.ApeTraderSailor?"trader-sailor":"trader");
        if(critter.Species is CritterSpecies.ApeChieftain)
            return AlbinoJobSprite(barbarian?(pirate?"pirate-chieftain":"barbarian-chieftain"):inWater?"sailor-chieftain":"chieftain");
        if(critter.Species is CritterSpecies.ApeLumberjack)return AlbinoJobSprite(inWater?"sailor-lumberjack":"lumberjack");
        if(critter.Species is CritterSpecies.ApeRoyalGuard)
        {
            var role=inWater?"royal-guard-sailor":"royal-guard";
            return (critter.IsVeteranWarrior?AlbinoJobSprite(role+"-veteran"):null) ?? AlbinoJobSprite(role);
        }
        if(critter.Species is CritterSpecies.ApeBishop)return AlbinoJobSprite("bishop");
        if(critter.Species is CritterSpecies.ApeBomber)
            return critter.IsNuclearBomber?AlbinoJobSprite(inWater?"bomber-pirate":"bomber-red"):AlbinoJobSprite(inWater?"bomber-sailor":"bomber");
        // War-team and culture headbands do not require separate alt artwork.
        // The role, sailing state and veterancy choose the actual sprite.
        if(barbarian && critter.Species is CritterSpecies.Ape or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior)
            return _albinoBarbarianSprites.TryGetValue((pirate,critter.IsVeteranWarrior),out var barbarianSprite)?barbarianSprite:null;
        if(critter.Species is CritterSpecies.ApeWarrior)
            return _albinoWarriorSprites.TryGetValue((inWater,critter.IsVeteranWarrior),out var warrior)?warrior:null;
        if(critter.Species is CritterSpecies.ApeFarmer)
        {
            var farmer=inWater?_albinoSailorFarmerSprite:_albinoFarmerSprite;
            return farmer is null?null:(farmer,inWater?_albinoSailorFarmerFlashSprite:_albinoFarmerFlashSprite);
        }
        if(critter.Species is CritterSpecies.ApeSailor || critter.Species is CritterSpecies.Ape && inWater)
            return AlbinoJobSprite("sailor");
        return critter.Species is CritterSpecies.Ape && _albinoApeSprite is {} ape?(ape,_albinoApeFlashSprite):null;
    }

    private (Texture2D Sprite,Texture2D? FlashSprite)? AlbinoJobSprite(string job)=>_albinoJobSprites.TryGetValue(job,out var sprite)?sprite:null;

    private (Texture2D? Sprite, Texture2D? FlashSprite) GetCritterDrawSprites(CritterSnapshot critter)
    {
        Texture2D? sprite;
        Texture2D? flashSprite;
        var walkingOnIce = IsIce3D(critter.Position) &&
            ThreeDGeometry.StandsOnIce(CritterHabitats.GetHabitat(critter.Species));
        var inWater = !walkingOnIce && IsWaterTile(critter.Position);
        var isBarbarian = _world.IsBarbarianApe(critter.Id);
        var usePirateSprite = isBarbarian && !walkingOnIce && _world.IsApePirate(critter.Id);
        var colonistInWater = critter.IsColonist && inWater;
        if(AlbinoApeDrawSprites(critter,isBarbarian,usePirateSprite,inWater) is {} albinoSprites)
        {
            (sprite,flashSprite)=albinoSprites;
        }
        else if (TraderWarriorSprites(critter) is { } traderWarrior)
        {
            (sprite, flashSprite) = traderWarrior;
        }
        else if (critter.Species is CritterSpecies.Dog && isBarbarian &&
            _barbarianDogSprite is not null)
        {
            sprite = _barbarianDogSprite;
            flashSprite = _barbarianDogFlashSprite;
        }
        else if (critter.Species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
            CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or
            CritterSpecies.ApeQueen or CritterSpecies.ApeScholar or CritterSpecies.ApeBishop or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBomber or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor &&
            critter.Plague is PlagueKind.Plague or PlagueKind.Zombie or PlagueKind.Vampire or PlagueKind.Mega &&
            _sickApeSprite is not null)
        {
            sprite = _sickApeSprite;
            flashSprite = _sickApeFlashSprite;
        }
        else if (critter.IsColonist && critter.Species is CritterSpecies.Vampire &&
            (colonistInWater ? _vampireColonistSailorSprite : _vampireColonistSprite) is not null)
        {
            sprite = colonistInWater ? _vampireColonistSailorSprite : _vampireColonistSprite;
            flashSprite = colonistInWater ? _vampireColonistSailorFlashSprite : _vampireColonistFlashSprite;
        }
        else if (critter.IsColonist && critter.Species is not CritterSpecies.Vampire &&
            (colonistInWater ? _apeColonistSailorSprite : _apeColonistSprite) is not null)
        {
            sprite = colonistInWater ? _apeColonistSailorSprite : _apeColonistSprite;
            flashSprite = colonistInWater
                ? _apeColonistSailorFlashSprite
                : _apeColonistFlashSprite;
        }
        else if (critter.Species is CritterSpecies.ApeFarmer && inWater && _apeSailorFarmerSprite is not null)
        {
            sprite = _apeSailorFarmerSprite;
            flashSprite = _apeSailorFarmerFlashSprite;
        }
        else if (critter.Species is CritterSpecies.ApeLumberjack && inWater && _apeSailorLumberjackSprite is not null)
        {
            sprite = _apeSailorLumberjackSprite;
            flashSprite = _apeSailorLumberjackFlashSprite;
        }
        else if (_world.IsApeBaron(critter.Id) &&
            (inWater ? _apeSailorBaronSprite ?? _apeBaronSprite : _apeBaronSprite) is not null)
        {
            var sailing = inWater && _apeSailorBaronSprite is not null;
            sprite = sailing ? _apeSailorBaronSprite : _apeBaronSprite;
            flashSprite = sailing ? _apeSailorBaronFlashSprite : _apeBaronFlashSprite;
        }
        else if (_apeRoyalSprites.TryGetValue((critter.Species, inWater, critter.IsVeteranWarrior), out var royalSprites) ||
            _apeRoyalSprites.TryGetValue((critter.Species, inWater, false), out royalSprites))
        {
            (sprite, flashSprite) = royalSprites;
        }
        else if (critter.IsNuclearBomber && _nuclearBomberSprite is not null)
        {
            sprite = inWater ? _nuclearPirateSprite ?? _nuclearBomberSprite : _nuclearBomberSprite;
            flashSprite = inWater ? _nuclearPirateFlashSprite ?? _nuclearBomberFlashSprite : _nuclearBomberFlashSprite;
        }
        else if (critter.Species is CritterSpecies.ApeBomber && inWater &&
            _apeBomberSailorSprite is not null)
        {
            sprite = _apeBomberSailorSprite;
            flashSprite = _apeBomberSailorFlashSprite;
        }
        else if (_world.UsesMonarchyWarriorAppearance(critter.Id) &&
            (_apeMonarchyWarSprites.TryGetValue((inWater, critter.IsVeteranWarrior), out var monarchySprites) ||
             _apeMonarchyWarSprites.TryGetValue((inWater, false), out monarchySprites) ||
             _apeMonarchyWarSprites.TryGetValue((false, critter.IsVeteranWarrior), out monarchySprites) ||
             _apeMonarchyWarSprites.TryGetValue((false, false), out monarchySprites)))
        {
            (sprite, flashSprite) = monarchySprites;
        }
        else if (_world.UsesLudditeWarriorAppearance(critter.Id) && _apeGreenWarriorSprite is not null)
        {
            var sailing = inWater && _apeGreenSailorWarriorSprite is not null;
            sprite = sailing ? _apeGreenSailorWarriorSprite : _apeGreenWarriorSprite;
            flashSprite = sailing ? _apeGreenSailorWarriorFlashSprite : _apeGreenWarriorFlashSprite;
        }
        else if (critter.Species is CritterSpecies.ApeWarrior &&
            !isBarbarian &&
            _world.TryGetApeConscriptSide(critter.Id, out var attacking) &&
            (_apeWarTeamSprites.TryGetValue((attacking, inWater, critter.IsVeteranWarrior), out var teamSprites) ||
             _apeWarTeamSprites.TryGetValue((attacking, inWater, false), out teamSprites)))
        {
            (sprite, flashSprite) = teamSprites;
        }
        else if (critter.Species is not CritterSpecies.ApeBomber && critter.IsVeteranWarrior && !isBarbarian &&
            inWater && _apeSailorWarriorVeteranSprite is not null)
        {
            sprite = _apeSailorWarriorVeteranSprite;
            flashSprite = _apeSailorWarriorVeteranFlashSprite;
        }
        else if (critter.Species is (CritterSpecies.ApeWarrior or CritterSpecies.ApeChieftain) &&
            !isBarbarian && inWater &&
            (critter.Species == CritterSpecies.ApeWarrior ? _apeSailorWarriorSprite : _apeSailorChiefSprite) is not null)
        {
            sprite = critter.Species == CritterSpecies.ApeWarrior ? _apeSailorWarriorSprite : _apeSailorChiefSprite;
            flashSprite = critter.Species == CritterSpecies.ApeWarrior ? _apeSailorWarriorFlashSprite : _apeSailorChiefFlashSprite;
        }
        else if (critter.Species is not CritterSpecies.ApeBomber && critter.IsVeteranWarrior && !isBarbarian && _apeWarriorVeteranSprite is not null)
        {
            sprite = _apeWarriorVeteranSprite;
            flashSprite = _apeWarriorVeteranFlashSprite;
        }
        else if (isBarbarian && critter.Species is not (CritterSpecies.Dog or CritterSpecies.ApeChieftain) &&
            _world.TryGetApeWarSide(critter.Id, out var barbarianAttacking) &&
            (_barbarianWarTeamSprites.TryGetValue((barbarianAttacking, usePirateSprite, critter.IsVeteranWarrior), out var barbarianTeam) ||
             _barbarianWarTeamSprites.TryGetValue((barbarianAttacking, usePirateSprite, false), out barbarianTeam)))
        {
            (sprite, flashSprite) = barbarianTeam;
        }
        else if (critter.IsVeteranWarrior && isBarbarian &&
            (usePirateSprite ? _apePirateVeteranSprite : _apeBarbarianVeteranSprite) is not null)
        {
            sprite = usePirateSprite ? _apePirateVeteranSprite : _apeBarbarianVeteranSprite;
            flashSprite = usePirateSprite ? _apePirateVeteranFlashSprite : _apeBarbarianVeteranFlashSprite;
        }
        else if (critter.Species is not CritterSpecies.Dog && isBarbarian &&
            (critter.Species switch
            {
                CritterSpecies.ApeChieftain when usePirateSprite => _apePirateChiefSprite,
                _ when usePirateSprite => _apePirateSprite,
                CritterSpecies.ApeChieftain => _apeBarbarianChiefSprite,
                _ => _apeBarbarianSprite,
            }) is not null)
        {
            (sprite, flashSprite) = critter.Species switch
            {
                CritterSpecies.ApeChieftain when usePirateSprite => (_apePirateChiefSprite, _apePirateChiefFlashSprite),
                _ when usePirateSprite => (_apePirateSprite, _apePirateFlashSprite),
                CritterSpecies.ApeChieftain => (_apeBarbarianChiefSprite, _apeBarbarianChiefFlashSprite),
                _ => (_apeBarbarianSprite, _apeBarbarianFlashSprite),
            };
        }
        else
        {
            if(critter.Species is CritterSpecies.Sandworm){sprite=_sandwormHead;flashSprite=null;}
            else
            {
                _critterSprites.TryGetValue(critter.Species, out sprite);
                _critterFlashSprites.TryGetValue(critter.Species, out flashSprite);
            }
        }

        if (critter.IsAncientCustodian && _ancientCustodianSprite is not null)
            (sprite, flashSprite) = (_ancientCustodianSprite, _ancientCustodianFlashSprite);

        ObserveCritterpediaSprite(critter.Species, sprite);
        return (sprite, flashSprite);
    }

    private void DrawCritter(CritterSnapshot critter, int screenX, int screenY, float brightness = 1f, bool drawHeld = false)
    {
        if (critter.IsHeld && !drawHeld) return;
        if(IsEarthWormBurrowing(critter))return;
        var originX = MapOffsetX + screenX * TileSize;
        var originY = MapOffsetY + screenY * TileSize;
        if (!_view3D && !_drawing3DAtlas && StandsBesideFrozenCube(critter))
        {
            var side = ThreeDGeometry.FrozenCubeNeighbor(critter.Id);
            originX += (int)MathF.Round(side.X * TileSize);
            originY += (int)MathF.Round(side.Z * TileSize);
        }
        var (sprite, flashSprite) = GetCritterDrawSprites(critter);
        if (sprite is not null)
        {
            if (!_drawing3DAtlas && (IsCommandSelectionHighlighted(critter.Id) || _hoveredWarMembers.Contains(critter.Id) ||
                IsHoveredSettlementMember(critter)))
            {
                var outline = _hoveringWarType && _hoveredWarMembers.Contains(critter.Id)
                    ? _warTypeHoverTints.GetValueOrDefault(critter.Id, SettlementCritterColor(critter)) : Color.White;
                outline = _warHoverOutlineTints.GetValueOrDefault(critter.Id, outline);
                DrawSettlementHighlight(screenX, screenY, outline);
            }
            if (EconomyMapView)
            {
                var bounds = new Rectangle(originX, originY, TileSize, TileSize);
                var settlementTint = _warTypeHoverTints.GetValueOrDefault(critter.Id, SettlementCritterColor(critter));
                var inhabitant = IsSettlementCritter(critter);
                if (!inhabitant) settlementTint *= SettlementWildlifeOpacity;
                if (inhabitant && critter.IsDamageFlashing)
                {
                    settlementTint = new Color(Color.Lerp(settlementTint, GetDamageFlashColor(critter), 0.7f), settlementTint.A);
                    if (flashSprite is not null) sprite = flashSprite;
                }
                _spriteBatch!.Draw(NutrientCritterSprite(sprite), bounds, settlementTint);
                return;
            }
            if (_mapView is MapView.Nutrient || RadiationMapView)
            {
                var bounds = new Rectangle(originX, originY, TileSize, TileSize);
                _spriteBatch!.Draw(NutrientCritterSprite(sprite), bounds,
                    (RadiationMapView?Color.White:_warTypeHoverTints.GetValueOrDefault(critter.Id, Color.White)) * (RadiationMapView && _drawing3DAtlas?1f:NutrientCritterOpacity));
                return;
            }
            if (critter.IsDamageFlashing && flashSprite is not null)
            {
                sprite = flashSprite;
            }

            var destination = new Rectangle(originX, originY,
                TileSize, TileSize);
            var color = critter.IsDamageFlashing ? GetDamageFlashColor(critter) : Color.White;
            var tint = WithSpriteBrightness(color, brightness);
            if (critter.Species is CritterSpecies.Jellyfish && !critter.IsDamageFlashing)
            {
                _spriteBatch!.Draw(sprite, destination, tint * 0.78f);
                if (_jellyfishGlowSprite is not null)
                    _spriteBatch.Draw(_jellyfishGlowSprite, destination, Color.White);
                return;
            }

            _spriteBatch!.Draw(sprite, destination, tint);
            if (brightness < 1f && !critter.IsDamageFlashing && sprite.Width == 16 && sprite.Height == 16)
            {
                var brightPixels = critter.Species switch
                {
                    CritterSpecies.Custodian => CustodianEyePixels,
                    CritterSpecies.MegaSpider => MegaSpiderEyePixels,
                    CritterSpecies.MegaToad => MegaToadEyePixels,
                    CritterSpecies.UndeadApe or CritterSpecies.Vampire => UndeadApeEyePixels,
                    CritterSpecies.Lich => LichEyePixels,
                    CritterSpecies.UndeadWarrior => UndeadWarriorEyePixels,
                    CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadBeast => UndeadDogEyePixels,
                    _ => Array.Empty<Point>(),
                };
                var offset = critter.Species switch
                {
                    CritterSpecies.Vampire when sprite == _vampireColonistSailorSprite => new Point(0, 3),
                    _ => Point.Zero,
                };
                var scale = TileSize / sprite.Width;
                foreach (var brightPixel in brightPixels)
                {
                    var pixel = brightPixel + offset;
                    var source = new Rectangle(pixel.X, pixel.Y, 1, 1);
                    var target = new Rectangle(destination.X + pixel.X * scale, destination.Y + pixel.Y * scale,
                        scale, scale);
                    _spriteBatch.Draw(sprite, target, source, Color.White);
                }
            }
            return;
        }

        _spriteBatch!.Draw(
            _pixel,
            new Rectangle(
                originX + GetCritterMarkerInset(),
                originY + GetCritterMarkerInset(),
                GetCritterMarkerSize(),
                GetCritterMarkerSize()),
            _mapView is MapView.Nutrient || RadiationMapView ? new Color(155, 155, 155) * NutrientCritterOpacity :
            EconomyMapView ? _warTypeHoverTints.GetValueOrDefault(critter.Id, SettlementCritterColor(critter)) *
                (IsSettlementCritter(critter) ? 1f : SettlementWildlifeOpacity) :
                WithSpriteBrightness(GetCritterColor(critter), brightness));
    }

    private static Color WithSpriteBrightness(Color color, float brightness) => brightness == 1f
        ? color
        : new Color(color.ToVector4() * new Vector4(brightness, brightness, brightness, 1f));

    private bool IsWaterTile(GridPosition position) =>
        _world.GetTerrain(position) is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows ||
        _world.GetSurfaceWater(position) is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake;

    private int GetCritterMarkerSize() => TileSize <= 2
        ? 1
        : TileSize - 2 * Math.Max(1, TileSize / 5);

    private int GetCritterMarkerInset() => (TileSize - GetCritterMarkerSize()) / 2;

    private readonly ZoomKeyRepeat _zoomRepeat = new(ToolRepeatDelaySeconds, ToolRepeatIntervalSeconds);

    private int ZoomKeyStep(KeyboardState keyboard, double elapsedSeconds)
    {
        var minus = keyboard.IsKeyDown(Keys.OemMinus) || keyboard.IsKeyDown(Keys.Subtract);
        var plus = keyboard.IsKeyDown(Keys.OemPlus) || keyboard.IsKeyDown(Keys.Add);
        return _zoomRepeat.Advance(minus, plus, elapsedSeconds);
    }

    private int CameraZoomDelta(MouseState mouse, int step, bool allowMouseInput = true) =>
        step != 0 ? step * 120 : allowMouseInput ? mouse.ScrollWheelValue - _previousMouse.ScrollWheelValue : 0;

    private void HandleWorldShortcuts(KeyboardState keyboard, MouseState mouse, double elapsedSeconds, out int zoomStep)
    {
        zoomStep = 0;
        var step = ZoomKeyStep(keyboard, elapsedSeconds);
        if (WasPressed(keyboard, Keys.OemQuestion))
        {
            _controlsWindowOpen = !_controlsWindowOpen;
        }
        else if (WasPressed(keyboard, Keys.OemOpenBrackets))
        {
            CyclePopulationChart();
        }
        else if (step != 0)
        {
            if (SettlementCommandActive || !TryAdjustActiveToolMagnitude(step)) zoomStep = step;
        }
        else if (WasPressed(keyboard, Keys.H))
        {
            _hudHidden = !_hudHidden;
        }
        else if (WasPressed(keyboard, Keys.M))
        {
            OpenSystemView();
            return;
        }

        if (HandleToolMenuKeyboard(keyboard, elapsedSeconds))
        {
            // Tool navigation takes priority over other world shortcuts.
        }
        else if (WasPressed(keyboard, Keys.G))
        {
            _simulationSpeedGuard.Enabled = !_simulationSpeedGuard.Enabled;
        }
        else if (WasPressed(keyboard, Keys.OemComma)) AdjustSimulationSpeed(-1);
        else if (WasPressed(keyboard, Keys.OemPeriod)) AdjustSimulationSpeed(1);
        else if (WasPressed(keyboard, Keys.P))
        {
            _paused = !_paused;
        }
    }

    private bool TryAdjustActiveToolMagnitude(int change)
    {
        switch (CurrentTool)
        {
            case WorldTool.Nuke:
                _nukeMegatons=Math.Clamp(_nukeMegatons+change,1,10);
                break;
            case WorldTool.ScreenShot:
                ChangeScreenShotResolution(change);
                break;
            case WorldTool.Elevation or WorldTool.Smoothing:
                _terrainMagnitudeIndex = Math.Clamp(_terrainMagnitudeIndex + change, 0, 10);
                break;
            case WorldTool.Comet:
                _cometMagnitudeIndex = Math.Clamp(_cometMagnitudeIndex + change, 0, 10);
                break;
            case WorldTool.Meteor:
                _meteorMagnitudeIndex = Math.Clamp(_meteorMagnitudeIndex + change, 0, 20);
                break;
            case WorldTool.Tsunami or WorldTool.MassTeleport or WorldTool.RaiseUndead or WorldTool.Banish or WorldTool.Rage or WorldTool.Fear or WorldTool.Resurrect or WorldTool.Cure or WorldTool.VanquishUndead or WorldTool.FlashFreeze:
                _eventMagnitudeIndex = Math.Clamp(_eventMagnitudeIndex + change, 0, 10);
                break;
            default:
                return false;
        }
        return true;
    }

    private void HandleActiveTool(MouseState mouse, double elapsedSeconds)
    {
        if(SettlementCommandActive){HandleSettlementCommandWorldInput(mouse,Keyboard.GetState());return;}
        if(_world.IsGasGiant && !GasNavigationToolAllowed)return;
        var primaryPressed = mouse.LeftButton is ButtonState.Pressed &&
            _previousMouse.LeftButton is ButtonState.Released;
        var secondaryPressed = mouse.RightButton is ButtonState.Pressed &&
            _previousMouse.RightButton is ButtonState.Released;
        var primaryActivated = primaryPressed || (CurrentTool is (WorldTool.GuidedMissiles or WorldTool.RocketPod or WorldTool.Laser) &&
            mouse.LeftButton is ButtonState.Pressed && mouse.RightButton is ButtonState.Released);
        var secondaryActivated = secondaryPressed;
        if (IsContinuousTool(CurrentTool))
        {
            var heldButton = mouse.LeftButton is ButtonState.Pressed &&
                mouse.RightButton is ButtonState.Released
                    ? 1
                    : mouse.RightButton is ButtonState.Pressed &&
                        mouse.LeftButton is ButtonState.Released
                        ? -1
                        : 0;
            if (heldButton == 0)
            {
                ResetToolRepeat();
            }
            else if (_repeatingTool != CurrentTool || _repeatingButton != heldButton)
            {
                _repeatingTool = CurrentTool;
                _repeatingButton = heldButton;
                _toolHoldSeconds = 0;
                _nextToolRepeatSeconds = ToolRepeatDelaySeconds;
            }
            else
            {
                _toolHoldSeconds += elapsedSeconds;
                if (_toolHoldSeconds >= _nextToolRepeatSeconds)
                {
                    primaryActivated |= heldButton > 0;
                    secondaryActivated |= heldButton < 0;
                    _nextToolRepeatSeconds += ToolRepeatIntervalSeconds;
                }
            }
        }
        else
        {
            ResetToolRepeat();
        }

        if (CurrentTool is WorldTool.Laser && secondaryPressed)
        {
            ChangeLaserPower(1);
            return;
        }

        if (CurrentTool is WorldTool.Nuke && secondaryPressed)
        {
            _nukeBombMode=!_nukeBombMode;
            return;
        }
        if (CurrentTool is WorldTool.GuidedMissiles && secondaryPressed)
        {
            _guidedMissileFollowsCursor = !_guidedMissileFollowsCursor;
            return;
        }

        if (!primaryActivated && !secondaryActivated)
        {
            return;
        }

        if (CurrentTool is WorldTool.ScreenShot)
        {
            if (primaryActivated) RequestScreenShot();
            else ChangeScreenShotResolution(1);
            return;
        }

        if (IsMapViewTool(CurrentTool))
        {
            CycleMapView(primaryActivated ? 1 : -1);
            return;
        }
        if (CurrentTool is WorldTool.WorldSettings)
        {
            ToggleWorldSettings();
            return;
        }

        if (CurrentTool is WorldTool.JumpStart && primaryActivated)
        {
            _lifeEnabled = true;
            _world.JumpStartPlankton();
            return;
        }

        if (WorldToolOrder.Contains(CurrentTool) && CurrentTool is not WorldTool.OceanSeed)
        {
            ApplyWorldTool(CurrentTool, primaryActivated);
            return;
        }

        if (CurrentTool is WorldTool.Inspect && secondaryActivated)
        {
            _inspectedCritterId = default;
            return;
        }

        if (CurrentTool is WorldTool.Road && secondaryActivated && _roadStartVillage is not null)
        {
            ResetRoadToolSelection();
            return;
        }

        var position = (IsWalkingCamera && CurrentTool is WorldTool.Teleport) ||
            (PickUpUsesCrosshair && CurrentTool is (WorldTool.PickUp or WorldTool.AltSprite))
            ? ScreenToWorld(GraphicsDevice.Viewport.Width / 2, MapViewportHeight / 2)
            : ScreenToWorld(mouse.X, mouse.Y);
        if (position is null)
        {
            return;
        }
        if(IsGasNavigationTile(position.Value) && !GasNavigationToolAllowed)return;

        if(TerraformToolKind(CurrentTool) is {} terraformKind)
        {
            if(primaryActivated)_world.TryPlaceTerraformBuilding(position.Value,terraformKind);
            else if(secondaryActivated)_world.RemoveTerraformBuilding(position.Value);
            return;
        }
        switch (CurrentTool)
        {
            case WorldTool.CommandSettlement when primaryActivated:
                BeginSettlementCommand(position.Value);
                break;
            case WorldTool.AltSprite when primaryActivated || secondaryActivated:
                _altSpriteToolStatus=_world.TryCycleCritterSpriteAt(position.Value)?"L / R cycle appearance":"No alternative sprite for this critter";
                break;
            case WorldTool.PickUp when primaryActivated:
                UsePickUpTool(position.Value, mouse);
                break;
            case WorldTool.PickUp:
                break;
            case WorldTool.Lightning when primaryActivated:
                StrikeLightningAt(position.Value);
                break;
            case WorldTool.MassTeleport when primaryActivated:
                _world.CreateMassTeleport(position.Value, _eventMagnitudeIndex / 10f);
                break;
            case WorldTool.RaiseUndead or WorldTool.Banish or WorldTool.Rage or WorldTool.Fear or WorldTool.Resurrect or WorldTool.Cure or WorldTool.VanquishUndead or WorldTool.FlashFreeze when primaryActivated:
                _world.CastMagicSpell(position.Value, MagicWaveForTool(CurrentTool), _eventMagnitudeIndex / 10f);
                break;
            case WorldTool.Laser when primaryActivated:
                FireLaser(position.Value);
                break;
            case WorldTool.RocketPod when primaryActivated:
                FireMissile(position.Value, rocketPod: true);
                break;
            case WorldTool.Nuke when primaryActivated:
                if(_nukeBombMode)DropNuclearBomb(position.Value);
                else FireMissile(position.Value,nuclear: true);
                break;
            case WorldTool.GuidedMissiles when primaryActivated:
                FireMissile(position.Value);
                break;
            case WorldTool.AntiMaterielRifle when primaryActivated:
                FireAntiMaterielRifle(position.Value);
                break;
            case WorldTool.Teleport when primaryActivated:
                TeleportCameraToTile(position.Value);
                ShowTeleportArrival(position.Value);
                break;
            case WorldTool.Plague when primaryActivated:
                _world.TryInfectApeAt(position.Value, PlagueKind.Plague);
                break;
            case WorldTool.Blight when primaryActivated:
                _world.TryBlightFarmAt(position.Value);
                break;
            case WorldTool.MegaPlague when primaryActivated:
                _world.TryInfectApeAt(position.Value, PlagueKind.Mega);
                break;
            case WorldTool.ZombiePlague when primaryActivated:
                _world.TryInfectApeAt(position.Value, PlagueKind.Zombie);
                break;
            case WorldTool.VampirePlague when primaryActivated:
                _world.TryInfectApeAt(position.Value, PlagueKind.Vampire);
                break;
            case WorldTool.Elevation when primaryActivated:
                Geology.ApplyRadialUplift(_world, position.Value, TerrainBrushRadius, ElevationBrushStrength);
                break;
            case WorldTool.Elevation:
                Geology.ApplyRadialLowering(_world, position.Value, TerrainBrushRadius, ElevationBrushStrength);
                break;
            case WorldTool.Smoothing when primaryActivated:
                Geology.ApplyRadialSmoothing(_world, position.Value, TerrainBrushRadius, SmoothingBrushStrength);
                break;
            case WorldTool.Smoothing:
                break;
            case WorldTool.SeaLevel when !_world.HasOceans:
                break;
            case WorldTool.SeaLevel when primaryActivated:
                Geology.ChangeSeaLevel(_world, Geology.SeaLevelEditStep);
                break;
            case WorldTool.SeaLevel:
                Geology.ChangeSeaLevel(_world, -Geology.SeaLevelEditStep);
                break;
            case WorldTool.OceanSeed when primaryActivated:
                Geology.MoveOceanSeed(_world, position.Value);
                break;
            case WorldTool.OceanSeed:
                if (!Hydrology.TryConvertOversizedLakeToOcean(_world, position.Value))
                {
                    Geology.TryAddOceanSeed(_world, position.Value);
                }
                break;
            case WorldTool.Temperature when primaryActivated:
                ClimateSystem.AdjustGlobalTemperature(_world, ClimateSystem.GlobalClimateEditStep);
                break;
            case WorldTool.Temperature:
                ClimateSystem.AdjustGlobalTemperature(_world, -ClimateSystem.GlobalClimateEditStep);
                break;
            case WorldTool.Moisture when primaryActivated:
                _world.SetMoistureLevel(WorldMoistureSettings.Step(_world.MoistureLevel,1));
                break;
            case WorldTool.Moisture:
                _world.SetMoistureLevel(WorldMoistureSettings.Step(_world.MoistureLevel,-1));
                break;
            case WorldTool.EvolutionChance when primaryActivated:
                _world.AdjustEvolutionChance(1);
                break;
            case WorldTool.EvolutionChance:
                _world.AdjustEvolutionChance(-1);
                break;
            case WorldTool.Seasons when primaryActivated:
                SeasonSystem.SetEnabled(_world, true);
                break;
            case WorldTool.Sentience:
                _sentienceEnabled = primaryActivated;
                _world.SentienceEnabled = _sentienceEnabled;
                break;
            case WorldTool.Seasons:
                SeasonSystem.SetEnabled(_world, false);
                break;
            case WorldTool.DayNightCycle:
                _dayNightCycleEnabled = primaryActivated;
                break;
            case WorldTool.Life when primaryActivated:
                _lifeEnabled = true;
                LifeSystem.SetEnabled(_world, true);
                break;
            case WorldTool.Life:
                _lifeEnabled = false;
                LifeSystem.SetEnabled(_world, false);
                break;
            case WorldTool.Volcano when primaryActivated:
                Volcanism.SpawnVolcano(_world, position.Value);
                break;
            case WorldTool.Comet when primaryActivated:
                LaunchComet(position.Value, _cometMagnitudeIndex / 10f);
                break;
            case WorldTool.Meteor when primaryActivated:
                LaunchMeteor(position.Value, _meteorMagnitudeIndex / 10f);
                break;
            case WorldTool.Tsunami when primaryActivated:
                Tsunamis.Create(_world, position.Value, _eventMagnitudeIndex / 10f);
                break;
            case WorldTool.WatershedShift when primaryActivated:
                Hydrology.ShiftNaturalWatershed(_world);
                break;
            case WorldTool.WatershedShift:
                break;
            case WorldTool.Evolve when primaryActivated:
                _world.TryEvolveCritterAt(position.Value);
                break;
            case WorldTool.Evolve:
                _world.TryDevolveCritterAt(position.Value);
                break;
            case WorldTool.NaturalEvents when primaryActivated:
                NaturalEvents.SetEnabled(_world, true);
                break;
            case WorldTool.NaturalEvents:
                NaturalEvents.SetEnabled(_world, false);
                break;
            case WorldTool.Anarchy when primaryActivated:
                var camps = _world.TriggerAnarchy(position.Value);
                _anarchyToolStatus = camps > 0
                    ? $"Created {camps} camps; {camps * SimulationWorld.AnarchyCampSize} apes and village dogs recruited"
                    : "Select a village with 11+ unemployed apes and room for camps";
                break;
            case WorldTool.River when primaryActivated:
                var riverSourceTerrain = _world.GetTerrain(position.Value);
                if (riverSourceTerrain is not (Terrain.Mountain or Terrain.Hills or Terrain.Highlands or
                    Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.MegaWall))
                {
                    _world.SetTerrain(position.Value, Terrain.Hills);
                }
                Hydrology.StartSnowmeltSpring(_world, position.Value, SpringOrigin.Player);
                break;
            case WorldTool.River:
                Hydrology.RemoveFreshwaterAt(_world, position.Value);
                break;
            case WorldTool.Plankton or WorldTool.Jellyfish or WorldTool.Worm or WorldTool.EarthWorm or WorldTool.Sandworm or
                WorldTool.Trilobite or WorldTool.SeaScorpion or WorldTool.Nautilus or
                WorldTool.Squid or WorldTool.SquidEgg or
         
                WorldTool.Fish or WorldTool.Newt or WorldTool.Snail or WorldTool.MegaSlug or WorldTool.MegaToad or
                WorldTool.MegaSpider or
                WorldTool.Therapsid or WorldTool.Monkey or WorldTool.Deer or WorldTool.Goat or
                WorldTool.Ape or WorldTool.Elk or WorldTool.Gazelle or
                WorldTool.Wolf or WorldTool.Dog or WorldTool.Crab or WorldTool.ToothedWhale or WorldTool.BaleenWhale or
                WorldTool.Lich or WorldTool.UndeadWarrior or WorldTool.Custodian
                when primaryActivated:
                var species = GetCritterSpecies(CurrentTool);
                _world.TrySpawnCritter(species, position.Value);
                break;
            case WorldTool.WolfDen when primaryActivated:
                _world.TryPlaceWolfDen(position.Value);
                break;
            case WorldTool.WolfDen:
                _world.RemoveWolfDenAt(position.Value);
                break;
            case WorldTool.Necropolis when primaryActivated:
                _world.TryPlaceNecropolis(position.Value);
                break;
            case WorldTool.Necropolis:
                _world.RemoveNecropolisAt(position.Value);
                break;
            case WorldTool.Teleporter when primaryActivated:
                _world.TryPlaceTeleporter(position.Value);
                break;
            case WorldTool.Teleporter:
                _world.RemoveTeleporterAt(position.Value);
                break;
            case WorldTool.Stone when primaryActivated:
                Volcanism.PlaceStone(_world, position.Value);
                break;
            case WorldTool.Stone:
                Volcanism.ClearGeologicalCover(_world, position.Value);
                break;
            case WorldTool.Lava when primaryActivated:
                Volcanism.PlaceLava(_world, position.Value);
                break;
            case WorldTool.Lava:
                Volcanism.ClearGeologicalCover(_world, position.Value);
                break;
            case WorldTool.Colonist when primaryActivated:
                if (_world.HasVampireLair(position.Value))
                    _world.TrySendVampireColonist(position.Value, out _colonistToolStatus,playerOverride:true);
                else
                    _world.TrySendApeColonist(position.Value, out _colonistToolStatus,playerOverride:true);
                break;
            case WorldTool.MonarchyCulture when primaryActivated:
                _monarchyToolStatus = _world.TryAssignApeCulture(position.Value, ApeCulture.Monarchy, ignorePopulationRequirement: true)
                    ? "Monarchy assigned: castle, monarch, bishop, and four royal guards"
                    : "Select an uncultured village at peace with room for a castle";
                break;
            case WorldTool.LudditeCulture when primaryActivated:
                _cultureToolStatus = _world.TryAssignApeCulture(position.Value, ApeCulture.Luddite, ignorePopulationRequirement: true)
                    ? "Luddite culture assigned: temple and three priests"
                    : "Select a normal village without a culture or active war; temple needs room";
                break;
            case WorldTool.War when primaryActivated:
            case WorldTool.BloodWar when primaryActivated:
            case WorldTool.NuclearWar when primaryActivated:
            case WorldTool.CivilWar when primaryActivated:
                if ((CurrentTool == WorldTool.CivilWar ? _world.GetApeStructureVillage(position.Value) :
                    _world.GetWarToolParticipant(position.Value)) is { } warVillage)
                {
                    if (_world.TryStopApeWar(warVillage))
                    {
                        _warAttacker = null; _warAttackerLich = null;
                        _warToolStatus = "War stopped! L select another attacker";
                    }
                    else if (CurrentTool == WorldTool.CivilWar)
                    {
                        _warAttacker = null; _warAttackerLich = null;
                        _warToolStatus = _world.TryStartApeCivilWar(warVillage)
                            ? "Civil war started! L village at war: stop"
                            : "Cannot start: need at least two village apes";
                    }
                    else if (_warAttacker is not { } attacker)
                    {
                        _warAttacker = warVillage;
                        _warAttackerLich = _world.TryGetCritterAt(warVillage, out var selected) &&
                            selected.Species is CritterSpecies.Lich ? selected.Id : null;
                        _warToolStatus = "L select settlement or nearby predator/den/web / at war: stop / R cancel";
                    }
                    else if (StartSelectedWar(
                        _warAttackerLich is { } selectedLich
                            ? _world.TryGetCritter(selectedLich, out var movingLich) ? movingLich.Position :
                                new GridPosition(-1, -1)
                            : attacker,
                        warVillage, CurrentTool == WorldTool.BloodWar))
                    {
                        _warAttacker = null; _warAttackerLich = null;
                        _warToolStatus = "War started! L select another attacker";
                    }
                    else
                        _warToolStatus = "Cannot start: check armies, access or war; lich vs lich is not allowed";
                }
                break;
            case WorldTool.War when secondaryActivated:
            case WorldTool.BloodWar when secondaryActivated:
            case WorldTool.NuclearWar when secondaryActivated:
            case WorldTool.CivilWar when secondaryActivated:
                _warAttacker = null; _warAttackerLich = null;
                _warToolStatus = "L select attacker / settlement at war: stop";
                break;
            case WorldTool.ApeVillage when primaryActivated:
                _world.TrySpawnTestApeVillage(position.Value);
                break;
            case WorldTool.BarbarianApeVillage when primaryActivated:
                _world.TrySpawnBarbarianApeVillage(position.Value);
                break;
            case WorldTool.Farm or WorldTool.LumberCamp or WorldTool.Harbor or
                WorldTool.ResidentialDistrict or WorldTool.MilitaryDistrict or WorldTool.Library or WorldTool.Market
                when primaryActivated:
                _world.TryPlaceApeBuilding(position.Value, CurrentTool switch
                {
                    WorldTool.Farm => ApeStructureKind.Farm,
                    WorldTool.LumberCamp => ApeStructureKind.LumberCamp,
                    WorldTool.Harbor => ApeStructureKind.NavalDistrict,
                    WorldTool.Market => ApeStructureKind.Market,
                    WorldTool.ResidentialDistrict => ApeStructureKind.ResidentialDistrict,
                    WorldTool.MilitaryDistrict => ApeStructureKind.MilitaryDistrict,
                    _ => ApeStructureKind.Library,
                });
                break;
            case WorldTool.Road when primaryActivated:
                if (_world.GetApeStructureVillage(position.Value) is not { } roadVillage ||
                    _world.IsBarbarianVillage(roadVillage))
                    _roadToolStatus = "Select a non-barbarian village or its district / R cancel";
                else if (_roadStartVillage is not { } roadStart)
                {
                    _roadStartVillage = roadVillage;
                    _roadToolStatus = "L select destination village; reuses connected roads / R cancel";
                }
                else if (_world.TryConnectVillageRoad(roadStart, roadVillage, out var roadStatus))
                {
                    _roadStartVillage = null;
                    _roadToolStatus = roadStatus;
                }
                else
                    _roadToolStatus = roadStatus + " / R cancel";
                break;
            case WorldTool.Inspect when primaryActivated:
                if (_world.TryGetCritterAt(position.Value, out var inspected))
                {
                    _inspectedCritterId = inspected.Id;
                }
                else if (_world.TryGetSandwormSegment(position.Value, out var sandwormSegment))
                {
                    _inspectedCritterId = sandwormSegment.Worm;
                }
                break;
            case WorldTool.Inspect:
                break;
            case WorldTool.Road:
                _world.RemoveVillageRoadAt(position.Value);
                ResetRoadToolSelection();
                break;
        }
    }

    private static bool IsContinuousTool(WorldTool tool) => tool is
        WorldTool.Elevation or WorldTool.Smoothing or WorldTool.SeaLevel or WorldTool.Temperature or
        WorldTool.Moisture or WorldTool.EvolutionChance;

    private static CritterSpecies GetCritterSpecies(WorldTool tool) => tool switch
    {
        WorldTool.Plankton => CritterSpecies.Plankton,
        WorldTool.Jellyfish => CritterSpecies.Jellyfish,
        WorldTool.Worm => CritterSpecies.Worm,
        WorldTool.EarthWorm => CritterSpecies.EarthWorm,
        WorldTool.Sandworm => CritterSpecies.Sandworm,
        WorldTool.Trilobite => CritterSpecies.Trilobite,
        WorldTool.SeaScorpion => CritterSpecies.SeaScorpion,
        WorldTool.MegaSpider => CritterSpecies.MegaSpider,
        WorldTool.Nautilus => CritterSpecies.Nautilus,
        WorldTool.Squid => CritterSpecies.Squid,
        WorldTool.SquidEgg => CritterSpecies.SquidEgg,
        WorldTool.Fish => CritterSpecies.Fish,
        WorldTool.Newt => CritterSpecies.Newt,
        WorldTool.Snail => CritterSpecies.Snail,
        WorldTool.MegaSlug => CritterSpecies.MegaSlug,
        WorldTool.MegaToad => CritterSpecies.MegaToad,
        WorldTool.Therapsid => CritterSpecies.Therapsid,
        WorldTool.Monkey => CritterSpecies.Monkey,
        WorldTool.Ape => CritterSpecies.Ape,
        WorldTool.Deer => CritterSpecies.Deer,
        WorldTool.Goat => CritterSpecies.Goat,
        WorldTool.Elk => CritterSpecies.Elk,
        WorldTool.Gazelle => CritterSpecies.Gazelle,
        WorldTool.Wolf => CritterSpecies.Wolf,
        WorldTool.Dog => CritterSpecies.Dog,
        WorldTool.Lich => CritterSpecies.Lich,
        WorldTool.Custodian => CritterSpecies.Custodian,
        WorldTool.UndeadWarrior => CritterSpecies.UndeadWarrior,
        WorldTool.Crab => CritterSpecies.Crab,
        WorldTool.ToothedWhale => CritterSpecies.ToothedWhale,
        WorldTool.BaleenWhale => CritterSpecies.BaleenWhale,
        _ => throw new ArgumentOutOfRangeException(nameof(tool)),
    };

    private void ResetRoadToolSelection()
    {
        _roadStartVillage = null;
        _roadToolStatus = DefaultRoadToolStatus;
    }

    private void ResetToolRepeat()
    {
        _repeatingTool = null;
        _repeatingButton = 0;
        _toolHoldSeconds = 0;
        _nextToolRepeatSeconds = 0;
    }

    private ToolCategory CurrentToolCategory => ToolCategoryOrder[_toolCategoryIndex];

    private WorldTool CurrentTool => GetTools(CurrentToolCategory)[_toolIndex];

    private void CycleToolCategory(int step)
    {
        ResetRoadToolSelection();
        _toolCategoryIndex = Mod(_toolCategoryIndex + step, ToolCategoryOrder.Length);
        _toolIndex = 0;
        ActivateMapViewTool();
        SyncToolMenuKeyboardSelection();
    }

    private void CycleTool(int step)
    {
        ResetRoadToolSelection();
        var tools = GetTools(CurrentToolCategory);
        _toolIndex = Mod(_toolIndex + step, tools.Length);
        ActivateMapViewTool();
        SyncToolMenuKeyboardSelection();
    }

    private static WorldTool[] GetTools(ToolCategory category) => category switch
    {
        ToolCategory.WorldTools => WorldToolOrder,
        ToolCategory.TerrainTools => TerrainToolOrder,
        ToolCategory.CritterTools => CritterToolOrder,
        ToolCategory.BuildingTools => BuildingToolOrder,
        ToolCategory.Culture => CultureToolOrder,
        ToolCategory.Plagues => PlagueToolOrder,
        ToolCategory.Events => EventToolOrder,
        ToolCategory.Weapons => WeaponToolOrder,
        ToolCategory.Other => OtherToolOrder,
        ToolCategory.Magic => MagicToolOrder,
        _ => throw new ArgumentOutOfRangeException(nameof(category)),
    };

    private void HandleCamera(KeyboardState keyboard, MouseState mouse, bool allowMouseInput, int zoomStep)
    {
        var panStep = keyboard.IsKeyDown(Keys.LeftShift) ? 4 : 1;
        if (keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.Left))
        {
            _cameraX -= panStep;
        }
        if (keyboard.IsKeyDown(Keys.D) || keyboard.IsKeyDown(Keys.Right))
        {
            _cameraX += panStep;
        }
        if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.Up))
        {
            _cameraY -= panStep;
        }
        if (keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.Down))
        {
            _cameraY += panStep;
        }

        var delta = CameraZoomDelta(mouse, zoomStep, allowMouseInput);
        if (TryOpenSystemFromZoom(_zoomIndex == 0, delta, allowMouseInput || zoomStep != 0)) return;
        var zoomDirection = Math.Sign(delta);
        var point = zoomStep == 0 ? mouse.Position : new Point(GraphicsDevice.Viewport.Width / 2, MapViewportHeight / 2);
        var anchor = zoomDirection == 0 ? null : ScreenToWorld(point.X, point.Y);
        if (anchor is { } tile) anchor = MapLocation2D(tile);
        if (zoomDirection != 0 && IsPlanetoid3D && point.Y >= 0 && point.Y < MapViewportHeight)
            anchor = new GridPosition(_cameraX + FloorDiv(point.X - MapOffsetX, TileSize),
                _cameraY + FloorDiv(point.Y - MapOffsetY, TileSize));
        var previousZoomIndex = _zoomIndex;
        if (zoomDirection > 0)
        {
            _zoomIndex = Math.Min(_zoomIndex + 1, ZoomLevels.Length - 1);
        }
        else if (zoomDirection < 0)
        {
            _zoomIndex = Math.Max(_zoomIndex - 1, 0);
        }

        if (_zoomIndex != previousZoomIndex && anchor is not null)
        {
            _cameraX = anchor.Value.X - (point.X - MapOffsetX) / TileSize;
            _cameraY = anchor.Value.Y - (point.Y - MapOffsetY) / TileSize;
        }

        _cameraX = ConstrainCameraX(_cameraX);
        _cameraY = ConstrainCameraY(_cameraY);
    }

    private void TeleportCameraToTile(GridPosition tile)
    {
        CancelChartCameraPan();
        _inspectedCritterId = default;
        _focus3D = new Vector2(tile.X + 0.5f, tile.Y + 0.5f);
        if (_view3D)
        {
            WrapCamera3D();
            if (IsWalkingCamera)
                _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
            return;
        }

        var location = MapLocation2D(tile);
        _cameraX = ConstrainCameraX((int)MathF.Round(location.X + 0.5f -
            (GraphicsDevice.Viewport.Width / 2f - MapOffsetX) / TileSize));
        _cameraY = ConstrainCameraY((int)MathF.Round(location.Y + 0.5f -
            (MapViewportHeight / 2f - MapOffsetY) / TileSize));
    }

    private void UpdateInspectedCritterFollow()
    {
        if (IsWalkingCamera) return;
        if (!_inspectedCritterId.IsValid)
        {
            return;
        }
        if (!_world.TryGetCritter(_inspectedCritterId, out var critter))
        {
            _inspectedCritterId = default;
            return;
        }

        if (_view3D)
        {
            _focus3D = new Vector2(critter.Position.X + 0.5f, critter.Position.Y + 0.5f);
            return;
        }
        var visibleColumns = Math.Max(1, GraphicsDevice.Viewport.Width / TileSize);
        var visibleRows = Math.Max(1, MapViewportHeight / TileSize);
        var location = MapLocation2D(critter.Position);
        _cameraX = ConstrainCameraX(location.X - visibleColumns / 2);
        _cameraY = ConstrainCameraY(location.Y - visibleRows / 2);
    }

    private int MapViewportHeight => _hudHidden
        ? GraphicsDevice.Viewport.Height
        : Math.Max(1, GraphicsDevice.Viewport.Height - HudHeight);

    private int ConstrainCameraX(int x) => IsPlanetoid3D
        ? PlanetoidCameraLimits.Constrain(x, MapWidth2D, GraphicsDevice.Viewport.Width / TileSize)
        : !WrapsMapX
        ? Math.Clamp(x, 0, Math.Max(0, MapWidth2D - Math.Max(1, GraphicsDevice.Viewport.Width / TileSize)))
        : Mod(x, MapWidth2D);

    private int ConstrainCameraY(int y) => IsPlanetoid3D
        ? PlanetoidCameraLimits.Constrain(y, MapHeight2D, MapViewportHeight / TileSize)
        : Math.Clamp(y, 0, Math.Max(0, MapHeight2D - Math.Max(1, MapViewportHeight / TileSize)));

    private void DrawHud()
    {
        if (_spriteBatch is null || _pixel is null || _hudFont is null)
        {
            return;
        }

        var mouse = Mouse.GetState();
        var hudY = MapViewportHeight;
        var width = GraphicsDevice.Viewport.Width;
        _spriteBatch.Draw(_pixel, new Rectangle(0, hudY, width, HudHeight), MenuBackgroundColor);
        _spriteBatch.Draw(_pixel, new Rectangle(0, hudY, width, 1), UiBorder);

        var worldX = width / 5;
        var tileX = width * 2 / 5;
        var critterX = width * 3 / 5;
        var buildingX = width * 4 / 5;
        DrawHudDivider(worldX, hudY);
        DrawHudDivider(tileX, hudY);
        DrawHudDivider(critterX, hudY);
        DrawHudDivider(buildingX, hudY);

        DrawWorldHud(hudY, worldX, tileX - worldX);

        DrawToolHud(hudY, worldX, mouse);

        var position = ScreenToWorld(mouse.X, mouse.Y);
        var inspectionPointer=IsWalkingCamera && !_playerCursorFree
            ? new Point(Viewport3D().Width/2,Viewport3D().Height/2):mouse.Position;
        var inspectingWorld=DrawSkyGalaxyInspection(tileX+HudPadding,hudY+8,inspectionPointer) || DrawSkyWorldInspection(tileX+HudPadding,hudY+8,inspectionPointer) ||
            DrawSkyStarInspection(tileX+HudPadding,hudY+8,inspectionPointer);
        if(inspectingWorld)position=null;
        else DrawTileInspection(tileX + HudPadding, hudY + 8, position);
        DrawCritterInspection(critterX + HudPadding, hudY + 8, position);
        DrawBuildingInspection(buildingX + HudPadding, hudY + 8, position);
    }

    private void DrawPopulationWindow()
    {
        _populationLinks.Clear();
        if (_spriteBatch is null || _pixel is null || _hudFont is null)
        {
            return;
        }

        if (_populationWindowMode == 3)
        {
            DrawVillagePopulationWindow();
            return;
        }

        var barbarians = _world.GetBarbarianPopulationBySpecies();
        var chiefs = barbarians[(int)CritterSpecies.ApeChieftain];
        var warriors = PopulationCounts.BarbarianApeTotal(barbarians) - chiefs;
        var populations = Enum.GetValues<CritterSpecies>()
            .Where(species => _populationWindowMode == 2 || !PopulationCounts.IsCondensedApe(species))
            .Select(species => (Name: GetCritterDisplayName(species),
                Species: species, Count: PopulationCounts.DetailedSpeciesTotal(_world, species, barbarians), Color: GetCritterColor(species),
                History: _populationHistory[species], Icon: (Texture2D?)null))
            .Where(entry => entry.Count > 0)
            .ToList();
        if (_populationWindowMode == 1)
        {
            var apes = PopulationCounts.CondensedApeTotal(_world);
            if (apes > 0)
                populations.Add(("Apes", CritterSpecies.Ape, apes, GetCritterColor(CritterSpecies.Ape), _combinedApeHistory, null));
        }
        var barons = PopulationCounts.BaronTotal(_world);
        if (_populationWindowMode == 2 && barons > 0)
            populations.Add(("Ape Baron", CritterSpecies.ApeChieftain, barons, GetCritterColor(CritterSpecies.ApeChieftain), _baronHistory, _apeBaronSprite));
        if (_populationWindowMode == 2 && warriors > 0)
            populations.Add(("Ape Barbarian", CritterSpecies.ApeWarrior, warriors, new Color(190, 95, 60), _barbarianHistory, _apeBarbarianSprite));
        if (_populationWindowMode == 2 && chiefs > 0)
            populations.Add(("Ape Barbarian Chief", CritterSpecies.ApeChieftain, chiefs, new Color(210, 75, 55), _barbarianChiefHistory, _apeBarbarianChiefSprite));
        if (_populationWindowMode == 2 && _world.ApeColonistCount > 0)
            populations.Add(("Ape Settler", CritterSpecies.Ape, _world.ApeColonistCount,
                GetCritterColor(CritterSpecies.Ape), _apeColonistHistory, _apeColonistSprite));
        if (_populationWindowMode == 2 && _world.SickApeCount > 0)
        {
            populations.Add(("Sick Apes", CritterSpecies.Ape, _world.SickApeCount,
                new Color(205, 195, 55), _sickApeHistory, null));
        }
        populations.Sort(static (left, right) =>
            StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name));
        const int padding = 16;
        const int headerHeight = 74;
        const int rowHeight = 20;
        const int preferredColumnWidth = 300;
        var maximumRows = Math.Max(1, (MapViewportHeight - 24 - headerHeight - padding) / rowHeight);
        var columns = Math.Max(1, (populations.Count + maximumRows - 1) / maximumRows);
        var rows = populations.Count == 0
            ? 1
            : Math.Min(maximumRows, (populations.Count + columns - 1) / columns);
        var windowWidth = Math.Min(
            GraphicsDevice.Viewport.Width - 24,
            padding * 2 + columns * preferredColumnWidth);
        var windowHeight = headerHeight + rows * rowHeight + padding;
        var windowX = 12;
        var windowY = 12;
        var bounds = PositionViewPanel(ViewPanel.Population, new Rectangle(windowX, windowY, windowWidth, windowHeight));
        _populationUiBounds = bounds;
        DrawUiPanel(bounds);

        DrawPopulationTitle(bounds,
            _populationWindowMode == 1 ? "CRITTER POPULATION" : "CRITTER POPULATION +", padding);
        _spriteBatch.DrawString(
            _hudFont,
            $"Total {_world.CritterCount:N0}",
            new Vector2(bounds.X + padding, bounds.Y + 30),
            UiMuted);

        if (populations.Count == 0)
        {
            _spriteBatch.DrawString(
                _hudFont,
                "No critters exist.",
                new Vector2(bounds.X + padding, bounds.Y + headerHeight),
                UiText);
            return;
        }

        var columnWidth = (bounds.Width - padding * 2) / columns;
        for (var index = 0; index < populations.Count; index++)
        {
            var column = index / rows;
            var row = index % rows;
            var x = bounds.X + padding + column * columnWidth;
            var y = bounds.Y + headerHeight + row * rowHeight;
            var entry = populations[index];
            var selection = entry.Name switch
            {
                "Apes" => PopulationCounts.Selection.CondensedApes,
                "Ape Barbarian" => PopulationCounts.Selection.Barbarians,
                "Ape Baron" => PopulationCounts.Selection.Barons,
                "Ape Barbarian Chief" => PopulationCounts.Selection.BarbarianChiefs,
                "Sick Apes" => PopulationCounts.Selection.SickApes,
                "Ape Settler" => PopulationCounts.Selection.Colonists,
                _ => PopulationCounts.Selection.Species,
            };
            var linkBounds = new Rectangle(x, y, columnWidth, rowHeight);
            _populationLinks.Add((linkBounds, entry.Species, selection));
            if (!IsPointerOverToolMenu(Mouse.GetState()) && linkBounds.Contains(Mouse.GetState().Position))
                _spriteBatch.Draw(_pixel, linkBounds, UiSelected);
            DrawCritterIcon(entry.Species, new Rectangle(x, y, 18, 18), entry.Icon);
            _spriteBatch.DrawString(
                _hudFont,
                entry.Name,
                new Vector2(x + 24, y),
                UiText);
            var countText = entry.Count.ToString("N0");
            var countWidth = _hudFont.MeasureString(countText).X;
            var graphWidth = Math.Clamp(columnWidth / 3, 48, 96);
            var graphBounds = new Rectangle(
                x + columnWidth - graphWidth - 8,
                y + 2,
                graphWidth,
                15);
            _spriteBatch.DrawString(
                _hudFont,
                countText,
                new Vector2(graphBounds.X - countWidth - 8, y),
                UiText);
            DrawPopulationSparkline(entry.History, entry.Color, entry.Count, graphBounds);
        }
    }

    private Point? _controlsWindowPosition;
    private Point _controlsWindowDragOffset;
    private bool _draggingControlsWindow;
    private Rectangle ControlsCloseBounds => new(_controlsUiBounds.Right - 32, _controlsUiBounds.Y + 8, 24, 24);

    private bool HandleControlsWindowInput(MouseState mouse)
    {
        if (!_controlsWindowOpen) { _draggingControlsWindow = false; return false; }
        if (_draggingControlsWindow)
        {
            _controlsWindowPosition = ConstrainControlsPosition(mouse.Position - _controlsWindowDragOffset,
                _controlsUiBounds.Width, _controlsUiBounds.Height);
            _controlsUiBounds.Location = _controlsWindowPosition.Value;
            if (mouse.LeftButton is ButtonState.Released) _draggingControlsWindow = false;
            _uiMouseCaptured = true;
            return true;
        }
        if (!_controlsUiBounds.Contains(mouse.Position)) return false;
        if (mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released)
        {
            if (ControlsCloseBounds.Contains(mouse.Position)) _controlsWindowOpen = false;
            else if (mouse.Y < _controlsUiBounds.Y + 48)
            {
                _draggingControlsWindow = true;
                _controlsWindowDragOffset = mouse.Position - _controlsUiBounds.Location;
            }
            _uiMouseCaptured = true;
        }
        return true;
    }

    private Point ConstrainControlsPosition(Point position, int width, int height) => new(
        Math.Clamp(position.X, 0, Math.Max(0, GraphicsDevice.Viewport.Width - width)),
        Math.Clamp(position.Y, 0, Math.Max(0, MapViewportHeight - height)));

    private void DrawControlsWindow()
    {
        if (_spriteBatch is null || _pixel is null || _hudFont is null)
        {
            return;
        }

        const int padding = 16;
        const int headerHeight = 54;
        const int rowHeight = 18;
        const int sectionsPerColumn = 3;
        var rows = Math.Max(
            ControlSections.Take(sectionsPerColumn).Sum(section => section.Lines.Length + 2),
            ControlSections.Skip(sectionsPerColumn).Sum(section => section.Lines.Length + 2)) - 1;
        var windowWidth = Math.Min(GraphicsDevice.Viewport.Width - 24, 860);
        var windowHeight = headerHeight + rows * rowHeight + padding;
        var windowX = Math.Max(0, (GraphicsDevice.Viewport.Width - windowWidth) / 2);
        var windowY = Math.Max(0, (MapViewportHeight - windowHeight) / 2);
        var position = ConstrainControlsPosition(_controlsWindowPosition ?? new Point(windowX, windowY), windowWidth, windowHeight);
        var bounds = new Rectangle(position.X, position.Y, windowWidth, windowHeight);
        _controlsUiBounds = bounds;
        DrawUiPanel(bounds);
        DrawUiCloseButton(ControlsCloseBounds);
        _spriteBatch.DrawString(_hudFont, "Welcome to Newt!",
            new Vector2(bounds.X + padding, bounds.Y + 11), UiAccent);
        _spriteBatch.DrawString(_hudFont, "Controls",
            new Vector2(bounds.X + padding, bounds.Y + 29), UiMuted);

        var columnWidth = (bounds.Width - padding * 2) / 2;
        var row = 0;
        for (var index = 0; index < ControlSections.Length; index++)
        {
            if (index == sectionsPerColumn) row = 0;
            var column = index / sectionsPerColumn;
            var x = bounds.X + padding + column * columnWidth;
            var section = ControlSections[index];
            DrawLine(section.Title, UiAccent);
            foreach (var line in section.Lines) DrawLine(line, UiText);
            row++;

            void DrawLine(string text, Color color)
            {
                var scale = Math.Min(1f, (columnWidth - padding) / Math.Max(1f, _hudFont.MeasureString(text).X));
                _spriteBatch.DrawString(_hudFont, text,
                    new Vector2(x, bounds.Y + headerHeight + row++ * rowHeight), color,
                    0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
        }
    }

    private void RecordPopulationSample()
    {
        var barbarians = _world.GetBarbarianPopulationBySpecies();
        foreach (var species in Enum.GetValues<CritterSpecies>())
        {
            AppendPopulationSample(_populationHistory[species], PopulationCounts.DetailedSpeciesTotal(_world, species, barbarians));
        }
        var chiefs = barbarians[(int)CritterSpecies.ApeChieftain];
        AppendPopulationSample(_barbarianHistory, PopulationCounts.BarbarianApeTotal(barbarians) - chiefs);
        AppendPopulationSample(_barbarianChiefHistory, chiefs);
        AppendPopulationSample(_baronHistory, PopulationCounts.BaronTotal(_world));
        AppendPopulationSample(_sickApeHistory, _world.SickApeCount);
        AppendPopulationSample(_apeColonistHistory, _world.ApeColonistCount);
        AppendPopulationSample(_combinedApeHistory, PopulationCounts.CondensedApeTotal(_world));
        RecordVillagePopulationSamples();
        _nextPopulationSampleTick = _world.Tick + PopulationSampleIntervalTicks;
    }

    private static void AppendPopulationSample(List<int> history, int count)
    {
        history.Add(count);
        if (history.Count > PopulationHistoryLength)
        {
            history.RemoveAt(0);
        }
    }

    private void DrawPopulationSparkline(
        IReadOnlyList<int> history,
        Color color,
        int currentCount,
        Rectangle bounds)
    {
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        _spriteBatch.Draw(_pixel, bounds, UiInset);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1),
            new Color(65, 76, 84));

        var pointCount = history.Count + 1;
        var maximum = Math.Max(1, Math.Max(currentCount, history.Count == 0 ? 0 : history.Max()));
        var previous = GetPoint(0);
        for (var index = 1; index < pointCount; index++)
        {
            var current = GetPoint(index);
            DrawPixelLine(previous, current, color);
            previous = current;
        }

        Point GetPoint(int index)
        {
            var value = index < history.Count ? history[index] : currentCount;
            var x = pointCount <= 1
                ? bounds.Right - 1
                : bounds.X + index * (bounds.Width - 1) / (pointCount - 1);
            var y = bounds.Bottom - 2 -
                (int)MathF.Round(value / (float)maximum * (bounds.Height - 3));
            return new Point(x, y);
        }
    }

    private void DrawPixelLine(Point start, Point end, Color color)
    {
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        var steps = Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
        if (steps == 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(start.X, start.Y, 1, 1), color);
            return;
        }
        for (var step = 0; step <= steps; step++)
        {
            var x = start.X + (end.X - start.X) * step / steps;
            var y = start.Y + (end.Y - start.Y) * step / steps;
            _spriteBatch.Draw(_pixel, new Rectangle(x, y, 1, 1), color);
        }
    }

    private static string GetCritterDisplayName(CritterSpecies species) => species switch
    {
        CritterSpecies.Worm => "Sea Worm",
        CritterSpecies.EarthWorm => "Earth Worm",
        CritterSpecies.SeaScorpion => "Sea Scorpion",
        CritterSpecies.Sandworm => "Sandworm",
        CritterSpecies.MegaSpider => "Mega Spider",
        CritterSpecies.SquidEgg => "Squid Egg",
        CritterSpecies.MegaToad => "Mega Toad",
        CritterSpecies.MegaSlug => "Mega Slug",
        CritterSpecies.ApeTrader => "Ape Trader",
        CritterSpecies.ApeTraderSailor => "Ape Trader Sailor",
        CritterSpecies.ApeSailor => "Ape Sailor",
        CritterSpecies.ApeWarrior => "Ape Warrior",
        CritterSpecies.ApeScholar => "Ape Scholar",
        CritterSpecies.ApeFarmer => "Ape Farmer",
        CritterSpecies.ApeLumberjack => "Ape Lumberjack",
        CritterSpecies.Dog => "Dog",
        CritterSpecies.Vampire => "Ape Vampire",
        CritterSpecies.ApeChieftain => "Ape Chieftain",
        CritterSpecies.ApeKing => "Ape King",
        CritterSpecies.ApeQueen => "Ape Queen",
        CritterSpecies.ApeBishop => "Ape Bishop",
        CritterSpecies.ApeRoyalGuard => "Ape Royal Guard",
        CritterSpecies.UndeadApe => "Undead Ape",
        CritterSpecies.Lich => "Lich",
        CritterSpecies.UndeadWarrior => "Undead Warrior",
        CritterSpecies.UndeadDog => "Undead Dog",
        CritterSpecies.UndeadWolfDog => "Undead Wolf Dog",
        CritterSpecies.UndeadWolf => "Undead Wolf",
        CritterSpecies.UndeadBeast => "Undead Beast",
        CritterSpecies.ApeLudditePriest => "Ape Luddite",
        CritterSpecies.ApeBomber => "Ape Bomber",
        CritterSpecies.ToothedWhale => "Toothed Whale",
        CritterSpecies.BaleenWhale => "Baleen Whale",
        _ => species.ToString(),
    };

    private void DrawHudDivider(int x, int hudY)
    {
        if (_spriteBatch is not null && _pixel is not null && x > 0 && x < GraphicsDevice.Viewport.Width)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(x, hudY + 8, 1, HudHeight - 16), new Color(54, 63, 70));
        }
    }

    private static TemperatureBand ConfiguredWorldTemperature(SimulationWorld world)=>world.EffectiveTemperature;

    private static string WorldDescription(SimulationWorld world, WorldMapShape shape, WorldPreset preset, WorldMapType type) =>
        $"{GetMapShapeName(shape)} / {GetWorldSizeName(preset)} / {GetMapTypeName(type)} / {ConfiguredWorldTemperature(world)} / {world.Atmosphere} atmosphere / {world.LifeLevel} life";

    private string GetWorldSeasonLine() => _world.IsRingHabitat || _world.Body is WorldBody.Nexus
        ? _world.UniformClimateTemperature is not null ? "Uniform climate" : "Engineered climate zones"
        : _world.SeasonsEnabled
        ? $"Seasons N {SeasonSystem.GetSeason(_world, new GridPosition(0, 0))} / S {SeasonSystem.GetSeason(_world, new GridPosition(0, _world.Height - 1))}"
        : "Seasonless";

    private string GetSimulationRateText() => _paused
        ? $"Paused ({SimulationRates[_simulationRateIndex]:0.###}x)"
        : $"{SimulationRates[_simulationRateIndex]:0.###}x{(_simulationSpeedGuard.Enabled ? " (auto)" : "")}";

    private void ResetSpeedGuard()
    {
        _simulationSpeedGuard.Reset();
        _lastPerformanceUpdateTimestamp = 0;
    }

    private void DrawHudLines(int x, int y, params string[] lines)
    {
        if (_spriteBatch is null || _hudFont is null)
        {
            return;
        }

        for (var index = 0; index < lines.Length; index++)
        {
            var position = new Vector2(x, y + index * 17);
            if (index == 0)
            {
                var availableWidth = Math.Max(1, GraphicsDevice.Viewport.Width / 5 - HudPadding * 2);
                var scale = Math.Min(1f, availableWidth / Math.Max(1f, _hudFont.MeasureString(lines[index]).X));
                _spriteBatch.DrawString(_hudFont, lines[index], position, UiAccent,
                    0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            else
                _spriteBatch.DrawString(_hudFont, lines[index], position,
                    lines[index] == "Click to choose a tool" ? UiAccent : UiText);
        }
    }

    private string[] GetTileInspectionLines(GridPosition position)
    {
        if(IsGasNavigationTile(position))return [$"X {position.X}, Y {position.Y}","Atmosphere"];
        var elevation = _world.GetElevation(position);
        var terrain = _world.GetTerrain(position);
        var radiation=_world.GetRadiation(position);
        var penalty=_world.GetBiome(position) is not Biome.Desert && radiation is >=10 and <40?$" (-{RadiationSystem.NutritionPenalty(radiation)})":"";
        return
        [
            $"X {position.X}, Y {position.Y}",
            GetTileIdentity(position, terrain),
            $"Elevation {elevation:+0.000;-0.000;0.000}",
            $"Temp {_world.GetTemperature(position):0.00} ({SeasonSystem.GetTemperatureChange(_world, position) + _world.GlobalTemperatureOffset+_world.GetTerraformLocalTemperatureOffset(position):+0.00;-0.00;0.00})   {_world.GetTemperatureBand(position)}",
            $"Moist {_world.GetMoisture(position):0.00} ({SeasonSystem.GetMoistureChange(_world, position) + _world.GlobalMoistureOffset:+0.00;-0.00;0.00})   {_world.GetMoistureBand(position)}",
            $"Nutrition {_world.GetTileNutrition(position)} / {_world.GetTileNutritionCapacity(position)}{penalty}",
            $"Radiation {_world.GetRadiation(position)}",
        ];
    }

    private string GetTileIdentity(GridPosition position, Terrain terrain)
    {
        var biome = _world.GetBiome(position);
        var temperature = _world.GetTemperatureBand(position);
        var cover = _world.GetSurfaceCover(position);
        if (cover is SurfaceCover.Lava)
        {
            return "Lava";
        }
        if (_world.GetSurfaceWater(position) is SurfaceWaterKind.River) return "River";
        if (_world.GetSurfaceWater(position) is SurfaceWaterKind.FreshwaterLake)
            return temperature is TemperatureBand.Freezing ? "Frozen Lake" : "Lake";
        if (LifeSystem.IsStoneBiome(_world, position))
        {
            return $"Stone {GetTerrainDisplayName(terrain)}";
        }
        if (biome is Biome.Lake) return "Lake";
        if (biome is Biome.FrozenLake) return "Frozen Lake";
        if (biome is Biome.River) return "River";
        return terrain switch
        {
            Terrain.Ice => "Ice Sheet",
            Terrain.Glacier => _world.IsGlacierMelting(position)?"Melting Glacier":"Glacier",
            Terrain.MegaWall => "Mega Wall",
            Terrain.Mountain => biome is Biome.Arctic ? "Snowy Mountain" : "Mountain",
            Terrain.DeepOcean => $"{temperature} Deep Ocean",
            Terrain.Ocean => $"{temperature} Ocean",
            Terrain.Shallows => $"{temperature} Shallows",
            Terrain.Beach => $"{temperature} Beach",
            _ when biome is Biome.IrradiatedWasteland => "Irradiated Wasteland",
            _ when biome is not (Biome.None or Biome.Desert) && RadiationSystem.NutritionPenalty(_world.GetRadiation(position))>0 =>
                $"Irradiated {biome} {GetTerrainDisplayName(terrain)}",
            _ when biome is not Biome.None => $"{biome} {GetTerrainDisplayName(terrain)}",
            _ => GetTerrainDisplayName(terrain),
        };
    }

    private static string GetTerrainDisplayName(Terrain terrain) => terrain switch
    {
        Terrain.DeepOcean => "Deep Ocean",
        Terrain.Ice => "Ice Sheet",
        _ => terrain.ToString(),
    };

    private CritterSnapshot? GetInspectedCritter(GridPosition position)
    {
        if (_heldCritterId.IsValid && HeldCritterWorld.TryGetCritter(_heldCritterId, out var held) && held.IsHeld) return held;
        if (_inspectedCritterId.IsValid &&
            _world.TryGetCritter(_inspectedCritterId, out var followedCritter))
        {
            return followedCritter;
        }

        return _world.TryGetCritterAt(position, out var critter) ? critter : null;
    }

    private void DrawCritterInspection(int x, int y, GridPosition? position)
    {
        var current = _world;
        if (_heldCritterId.IsValid) _world = HeldCritterWorld;
        try { DrawCritterInspectionInWorld(x, y, position); }
        finally { _world = current; }
    }

    private void DrawCritterInspectionInWorld(int x, int y, GridPosition? position)
    {
        var critter = position is { } tile ? GetInspectedCritter(tile) : null;
        if (critter is not { } inspected)
        {
            DrawHudLines(x, y, "CRITTER", "None");
            return;
        }
        var lines = GetCritterInspectionLines(inspected, _inspectedCritterId == inspected.Id);
        DrawCritterIcon(inspected.Species, new Rectangle(x, y + 17, 16, 16),
            GetCritterDrawSprites(inspected).Sprite);
        DrawHudLines(x, y, lines[0]);
        var row = 1;
        var availableWidth = Math.Max(1, GraphicsDevice.Viewport.Width * 4 / 5 - HudPadding - x);
        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("Behavior ", StringComparison.Ordinal))
            {
                var text = lines[i];
                var split = text.Length;
                while (split > 0 && _hudFont!.MeasureString(text[..split]).X > availableWidth) split--;
                if (split < text.Length)
                {
                    var space = text.LastIndexOf(' ', Math.Max(0, split - 1));
                    if (space > 0) split = space;
                    DrawBehaviorLine(text[..Math.Max(1, split)].TrimEnd());
                    DrawBehaviorLine(text[Math.Max(1, split)..].TrimStart());
                }
                else DrawBehaviorLine(text);
            }
            else
                _spriteBatch!.DrawString(_hudFont!, lines[i], new Vector2(x + (i == 1 ? 22 : 0), y + row++ * 17), UiText);
        }

        void DrawBehaviorLine(string text)
        {
            var scale = Math.Min(1f, availableWidth / Math.Max(1f, _hudFont!.MeasureString(text).X));
            _spriteBatch!.DrawString(_hudFont, text, new Vector2(x, y + row++ * 17), UiText,
                0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
    }

    private GridPosition GetBuildingInspectionPosition(GridPosition pointerPosition) =>
        _inspectedCritterId.IsValid &&
        _world.TryGetCritter(_inspectedCritterId, out var followedCritter)
            ? followedCritter.Position
            : pointerPosition;

    private string[] GetBuildingInspectionLines(GridPosition position)
    {
        if(_world.GetTerraformBuilding(position) is {} terraforming)
            return ["BUILDING",SimulationWorld.TerraformBuildingName(terraforming),TerraformBuildingEffect(terraforming),"Player placed / no upkeep"];
        if (_world.GetApeConstructionSite(position) is { } construction)
            return ["BUILDING", $"{construction.Structure} construction",
                construction.Lumberjack is { } lumberjack ? $"Lumberjack #{lumberjack.Value}" : "Lumberjack unassigned",
                $"Progress {construction.Progress:P0}"];
        if (_world.GetRoadTunnelEntrances(position) is { Count: > 0 } mouths)
            return ["BUILDING", "Mountain Tunnel", $"Length {mouths[0].Length} / 7 mountains",
                $"Road {mouths[0].Road}", $"Exit {mouths[0].Exit}", "Behavior Instant road passage"];
        if (_world.GetCarcassNutrition(position) is > 0 and var nutrition)
            return ["BUILDING", "Carcass", $"Stored nutrition {nutrition}", "Behavior Feeds scavengers"];
        if (_world.GetShipwreck(position) is { } wreck)
            return ["BUILDING", wreck is ShipwreckKind.Pirate ? "Pirate Shipwreck" : "Shipwreck",
                "Behavior Ruins", "Decay Two simulated years"];
        if (_world.GetNecropolis(position) is { } necropolis)
            return ["BUILDING", $"Necropolis - Lich #{necropolis.Lich.Value}",
                $"Food {_world.GetApeVillageFood(position)}/50   Wood {_world.GetApeVillageWood(position)}/50   Wealth {_world.GetApeVillageWealth(position)}/50",
                $"Kills {necropolis.Kills}   Stored kills {necropolis.StoredKills}",
                $"Undead warriors {_world.GetLichUndeadWarriorCount(necropolis.Lich)}/{SimulationWorld.LichUndeadWarriorLimit}",
                $"Guards {necropolis.Guards}/4   Escorts {necropolis.Escorts}/4",
                necropolis.Retreating ? "Behavior Lich retreating / recovering" :
                    necropolis.AtWar ? "Behavior At war" : "Behavior Guarding and gathering kills"];
        if (_world.IsCustodianFabricator(position))
            return ["BUILDING", "Custodian Fabricator",
                $"Active drones {_world.GetCritterCount(CritterSpecies.Custodian)} / {_world.CustodianCapacity}",
                "Behavior Replacing losses (one drone per minute)"];
        if (_world.HasVampireLair(position))
            return ["BUILDING", "Vampire Lair", $"Residents {_world.GetVampireLairPopulation(position)}/{SimulationWorld.VampireLairCapacity}",
                $"Blood {_world.GetVampireLairBlood(position)}/{SimulationWorld.VampireLairBloodCapacity}", "Behavior Vampire nursery"];
        if (_world.GetVolcanoState(position) is { } volcanoState)
        {
            return ["BUILDING", "Volcano", $"Behavior {volcanoState}", "Energy None"];
        }

        if (_world.GetWolfDenCharges(position) is { } charges)
        {
            return ["BUILDING", "Wolf Den", $"Wolves {_world.GetWolfDenAssociatedWolfCount(position)}",
                $"Charges {charges}", "Behavior Ambush nursery"];
        }

        if (_world.GetMegaSpiderWebFood(position) is { } webFood)
        {
            return ["BUILDING", "Mega Spider Web", $"Stored food {webFood}", "Behavior Traps passing critters"];
        }

        if (_world.HasTeleporter(position))
        {
            var behavior = _world.TeleporterCount switch
            {
                1 => "Random valid destination",
                2 => "Linked portal pair",
                _ => "Random linked portal",
            };
            return ["BUILDING", "Teleporter", $"Network {_world.TeleporterCount}", $"Behavior {behavior}"];
        }

        if (_world.GetApeStructure(position) is { } apeStructure)
        {
            if (apeStructure is ApeStructureKind.BlightedFarm)
                return ["BUILDING", "Blighted Farm",
                    .. _world.GetApeStructureVillage(position) is { } blightedOwner
                        ? new[] { _world.GetApeSettlementName(blightedOwner) } : Array.Empty<string>(),
                    "No food production or workers",
                    $"Clears in {Math.Max(0, (_world.GetFarmBlightRecoveryTick(position).GetValueOrDefault() - _world.Tick) / SimulationWorld.TicksPerSecond)} seconds",
                    "Spreads to adjacent crop farms; blocks construction"];
            var village = _world.GetApeStructureVillage(position);
            var villageId = _world.GetApeVillageId(position);
            if (apeStructure is ApeStructureKind.Village)
            {
                var isBarbarian = _world.IsBarbarianVillage(position);
                return [
                    "BUILDING",
                    _world.GetApeSettlementName(position),
                    $"Residents {_world.GetApeVillageResidentCount(position)} / {_world.GetApeVillagePopulationCapacity(position)}",
                    $"Culture {_world.GetApeVillageCulture(position)?.ToString() ?? "None"}",
                    isBarbarian
                        ? $"Food {_world.GetApeVillageFood(position)}/{_world.GetApeVillageFoodCapacity(position)}   Wood {_world.GetApeVillageWood(position)}/{_world.GetApeVillageWoodCapacity(position)}"
                        : $"Food {_world.GetApeVillageFood(position)}/{_world.GetApeVillageFoodCapacity(position)}   Wood {_world.GetApeVillageWood(position)}/{_world.GetApeVillageWoodCapacity(position)}   {_world.GetApeVillageFarmCount(position)} farms, {_world.GetApeVillageFoodPerMinute(position):0.#} food/min",
                    $"Dogs {_world.GetApeVillageDogCount(position)} / {_world.GetApeVillageDogCapacity(position)}",
                    $"Wealth {_world.GetApeVillageWealth(position)}/{_world.GetApeVillageWealthCapacity(position)}   Income {_world.GetApeVillageWealthIncome(position)}/min   Upkeep {_world.GetApeVillageWealthUpkeep(position)}/min",
                    isBarbarian ? "Behavior Raiding camp" :
                        "Behavior Settlement",
                ];
            }

            return village is { } owner
                ? [
                    "BUILDING",
                    _world.GetApeMilitaryDistrictNumber(position) is { } districtNumber
                        ? $"Military District #{districtNumber}" : GetApeStructureDisplayName(apeStructure),
                    _world.GetApeSettlementName(owner),
                    $"Residents {_world.GetApeVillageResidentCount(owner)} / {_world.GetApeVillagePopulationCapacity(owner)}",
                    .. GetApeStructureProductionLines(position, apeStructure),
                    _world.IsApeStructureOperational(position)
                        ? "Behavior Village district"
                        : !_world.IsApeStructureStaffed(position)
                            ? apeStructure switch
                            {
                                ApeStructureKind.LumberCamp => "Behavior Inactive (no lumberjack)",
                                ApeStructureKind.Library => "Behavior Inactive (no scholars)",
                                ApeStructureKind.Farm or ApeStructureKind.RicePaddy or
                                    ApeStructureKind.Orchard or ApeStructureKind.Aquaculture =>
                                    "Behavior Inactive (no farmer)",
                                _ => "Behavior Inactive",
                            }
                            : "Behavior Inactive (out of season)",
                ]
                : ["BUILDING", GetApeStructureDisplayName(apeStructure)];
        }

        return ["BUILDING", "None"];
    }

    private string[] GetApeStructureProductionLines(
        GridPosition position,
        ApeStructureKind structure)
    {
        if (structure is ApeStructureKind.MilitaryDistrict)
            return ["Recruitment: 1 wealth per warrior", "Upkeep: 1 wealth/min; veterans 2"];
        if (structure is ApeStructureKind.LumberCamp)
        {
            var lumberRate = _world.GetApeStructureProductionPerMinute(position) ?? 0;
            return ["Recruitment: free",
                "Upkeep: 1 wealth/min; veterans 2",
                _world.IsApeStructureOperational(position) ? $"Production {lumberRate:0.#} wood/simulated min" : "Production inactive"];
        }
        if (structure is ApeStructureKind.Market)
            return [$"Traders {_world.GetApeMarketTraderCount(position)} / 1"];
        if (structure is ApeStructureKind.Library && _world.GetApeStructureVillage(position) is { } village)
        {
            var technologies = _world.GetApeVillageTechnologies(village);
            return [
                $"Scholars {_world.GetApeVillageScholarCount(village)} / 2",
                "Cost: 10 wood + 10 wealth; upkeep 4 wealth/min",
                "No researchable technologies",
                "Researched technologies:",
                .. technologies.Count == 0 ? new[] { "None yet" } : technologies.Select(technology =>
                    ApeTechnologies.All.SingleOrDefault(definition => definition.Technology == technology)?.Name ?? technology.ToString()),
            ];
        }
        if (_world.GetApeStructureProductionPerMinute(position) is not { } rate)
        {
            return [];
        }

        var resource = structure is ApeStructureKind.LumberCamp ? "wood" : "food";
        var production = $"{rate:0.#} {resource}/simulated min";
        if (structure is ApeStructureKind.Orchard)
            production = $"{rate:0.#} food + {_world.GetApeStructureWoodProductionPerMinute(position):0.#} wood/min";
        return _world.IsApeStructureOperational(position)
            ? [$"Production {production}"]
            : [$"Production inactive ({production} when active)"];
    }

    private static string GetCritterBirthsInspection(CritterSnapshot critter) =>
        critter.BirthLimit is > 0 && critter.BirthsRemaining is { } remaining
            ? $"   Fertility {remaining}/{critter.BirthLimit}" : "";

    private string[] GetCritterInspectionLines(CritterSnapshot critter, bool following) =>
    [
        following ? "CRITTER (FOLLOWING)" : "CRITTER",
        $"{GetCritterDisplayName(critter)} #{critter.Id.Value}",
        critter.Species is CritterSpecies.Sandworm ? $"Energy {critter.Energy} / {critter.MaximumEnergy} (no upkeep){GetCritterBirthsInspection(critter)}" :
        critter.MaximumEnergy > 0
            ? $"Energy {critter.Energy} / {critter.MaximumEnergy}{GetCritterBirthsInspection(critter)}   Dmg {_world.GetCritterCombatDamage(critter.Id)}"
            : $"Energy None{GetCritterBirthsInspection(critter)}   Dmg {_world.GetCritterCombatDamage(critter.Id)}",
        $"Behavior {GetCritterBehavior(critter)}",
        .. critter.Species is CritterSpecies.Lich
            ? new[] { $"Kills {_world.GetLichKills(critter.Id)}" }
            : Array.Empty<string>(),
        .. _world.GetLichNecropolis(critter.Id) is { } necropolis
            ? new[] { $"Necropolis {necropolis.Position}   Stored kills {necropolis.StoredKills}",
                $"Guards {necropolis.Guards}/4   Escorts {necropolis.Escorts}/4" + (necropolis.Retreating ? "   Retreating" : "") }
            : Array.Empty<string>(),
        .. _world.TryGetSandwormSegment(critter.Position, out var segment) && segment.Worm == critter.Id
            ? new[] { $"Length {segment.Length} segments" }
            : Array.Empty<string>(),
        .. _world.IsCritterCaughtInMegaSpiderWeb(critter.Id)
            ? new[] { "Web status Trapped" }
            : Array.Empty<string>(),
        .. critter.Species is CritterSpecies.MegaSpider &&
            _world.GetMegaSpiderWeb(critter.Id) is { } web
                ? new[]
                {
                    $"Web X {web.X}, Y {web.Y}   Stored food {_world.GetMegaSpiderWebFood(web)}",
                }
                : Array.Empty<string>(),
        .. _world.GetApeLumberjackConstruction(critter.Id) is { } construction
            ? new[] { $"Building {construction.Structure} at {construction.Site}",
                $"Crew {construction.Workers}   Progress {construction.Progress:P0}" }
            : Array.Empty<string>(),
        .. _world.GetApeTraderDestination(critter.Id) is { } destination
            ? new[] { $"Destination X {destination.X}, Y {destination.Y}",
                $"Wealth {_world.GetApeTraderCarriedWealth(critter.Id)} carried | {_world.GetApeTraderDeliveredWealth(critter.Id)} delivered" }
            : Array.Empty<string>(),
        .. _world.GetApeHomeVillage(critter.Id) is { } village
            ? new[]
            {
                $"Home {_world.GetApeSettlementName(village)}" +
                    (_world.GetApeWarriorSquadNumber(critter.Id) is { } squadNumber ? $"   Squad #{squadNumber}" : ""),
            }
            : Array.Empty<string>(),
    ];

    private string GetCritterDisplayName(CritterSnapshot critter) =>
        critter.IsNuclearBomber ? "Barbarian Nuker" :
        _world.IsApeBaron(critter.Id) ? "Baron" :
        _world.IsTraderWarrior(critter.Id)
            ? $"{(critter.IsVeteranWarrior ? "Veteran " : "")}Trader Warrior{(IsWaterTile(critter.Position) ? " Sailor" : "")}" :
        critter.IsColonist ? (critter.Species is CritterSpecies.Vampire ? "Ape Vampire Settler" : "Ape Settler") :
        _world.IsBarbarianApe(critter.Id) ? critter.Species switch
        {
            CritterSpecies.Dog => "Barbarian Dog",
            CritterSpecies.ApeChieftain when _world.IsApePirate(critter.Id) => "Pirate Chieftain",
            _ when _world.IsApePirate(critter.Id) => "Ape Pirate",
            CritterSpecies.ApeChieftain => "Ape Barbarian Chief",
            _ => "Barbarian Warrior",
        } : GetCritterDisplayName(critter.Species);

    private static string GetPlagueDescription(CritterSnapshot critter) =>
        critter.Species is CritterSpecies.Vampire ? "Ape Vampire: immune to ape plagues, feeds through damage" :
        critter.Species is CritterSpecies.Lich ? "Raises killed apes; army collapses on lich death" :
        critter.Species is CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast ? "Undead: gains energy on kills; no metabolism" :
        critter.Species is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf
            ? "Undead: contagious; lich-raised lineages rise as warriors or beasts" :
        critter.IsPlagueImmune ? "Immune to ape plagues" :
        critter.Plague switch
        {
            PlagueKind.Mega => "Mega Plague: -1 energy / 10s; no immunity",
            PlagueKind.Plague => "Plague: -1 energy / 10 seconds",
            PlagueKind.Zombie => "Zombie plague: -1 energy / 10s, rises on death",
            PlagueKind.Vampire => "Vampire plague: non-contagious, rises on death",
            _ => "Plague: immunity varies by outbreak",
        };

    private static string GetCritterDiet(CritterSpecies species) => species switch
    {
        CritterSpecies.Custodian => "no food required; attacks sick apes and undead",
        CritterSpecies.Vampire => "living ape damage (1 energy per damage)",
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf => "living apes, dogs, and wolves, including traders and barbarians",
        CritterSpecies.Lich or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast => "living apes, dogs, and wolves; gains energy on kills",
        CritterSpecies.Plankton => "ambient nutrients",
        CritterSpecies.Worm => "ocean and shallow-water detritus, and plankton",
        CritterSpecies.EarthWorm => "swamp, bog, jungle, and forest forage",
        CritterSpecies.Sandworm => "swallows critters on contact, grows after five meals",
        CritterSpecies.Trilobite => "deep-sea detritus",
        CritterSpecies.SeaScorpion => "broad aquatic and shoreline prey; adjacent worms, trilobites, and nautiluses",
        CritterSpecies.MegaSpider => "all other critters; web-caught prey is stored for later",
        CritterSpecies.Nautilus => "plankton, adjacent earth worms, and ocean forage",
        CritterSpecies.Squid => "aquatic prey and grazers entering shallows; adjacent worms and nautiluses",
        CritterSpecies.SquidEgg => "hatches when squid prey approaches",
        CritterSpecies.Jellyfish => "plankton and adjacent earth worms",
        CritterSpecies.Fish => "shallow/freshwater forage, plankton, and adjacent earth worms",
        CritterSpecies.Newt => "freshwater food, swamp and jungle forage",
        CritterSpecies.Snail => "swamp, jungle, bog, and forest foliage",
        CritterSpecies.MegaSlug => "swamp, jungle, bog, forest, and grassland foliage",
        CritterSpecies.MegaToad => "broad prey; adjacent worms/cannibalism; fights sea scorpions and squid",
        CritterSpecies.Therapsid => "adjacent crabs and earth worms; swamp, jungle, and bog forage",
        CritterSpecies.Monkey => "wetland and forest foliage; adjacent harmless prey, except plankton and jellyfish",
        CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => "prey except plankton, sea worms, whales, and its civilization; plus wetland foliage",
        CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor => "stocks up on food at each village visited",
        CritterSpecies.ApeSailor => "sea life and adjacent earth worms; no plankton or sea worms",
        CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.Dog => "predators that hunt apes, except whales; adjacent earth worms",
        CritterSpecies.ApeScholar or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop => "village food stores",
        CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeChieftain => "ape prey when village food is low; predators of apes",
        CritterSpecies.Deer => "grassland, forest, and savannah foliage",
        CritterSpecies.Goat => "grassland and bare mountain foliage",
        CritterSpecies.Elk => "grassland, tundra, and taiga foliage",
        CritterSpecies.Gazelle => "grassland, savannah, and arid foliage",
        CritterSpecies.Wolf => "broad terrestrial prey; therapsids last; never toads",
        CritterSpecies.Crab => "beach and shallow detritus",
        CritterSpecies.ToothedWhale => "fish and marine predators; apes at sea; land prey in shallows; adjacent crabs",
        CritterSpecies.BaleenWhale => "plankton only",
        _ => "not implemented",
    };

    private string GetCritterBehavior(CritterSnapshot critter)
    {
        if (critter.IsFrozen) return "Frozen";
        if (critter.IsAfraid) return "Fleeing in fear";
        if (critter.IsRaging) return "Enraged";
        if (_world.GetLichNecropolis(critter.Id) is { Retreating: true }) return "Retreating to necropolis for healing";
        if (_world.GetLichNecropolis(critter.Id) is { AtWar: false } home)
            return critter.Position == home.Position ? "Resting on necropolis" : "Returning to necropolis";
        if (_world.GetApeWarBehavior(critter.Id) is { } warBehavior)
            return warBehavior;
        if (critter.Species is CritterSpecies.Vampire && !critter.IsColonist)
            return critter.CanReproduce ? "Seeking space for a two-vampire lair" : "Hunting living apes for energy";
        if (critter.IsColonist)
        {
            return critter.ColonistDestination is { } destination
                ? $"Traveling to X {destination.X}, Y {destination.Y} to found a {(critter.Species is CritterSpecies.Vampire ? "lair" : "village")}"
                : critter.Species is CritterSpecies.Vampire ? "Seeking another village" : "Traveling to found a village";
        }
        if (critter.Species is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf)
        {
            return "Hunting living apes, dogs, and wolves, spreading zombie plague";
        }
        if (critter.CanReproduce)
        {
            return critter.Species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or
                CritterSpecies.ApeWarrior or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain
                ? "Returning to found or reproduce at a village"
                : "Seeking reproductive space";
        }
        if (critter.IsHungry)
        {
            return critter.Species switch
            {
                CritterSpecies.Plankton => "Absorbing nutrients",
                CritterSpecies.Worm => "Seeking detritus or fleeing predators",
                CritterSpecies.EarthWorm => "Burrowing toward remains or damp soil",
                CritterSpecies.Trilobite => "Seeking detritus or fleeing predators",
                CritterSpecies.SeaScorpion => "Hunting aquatic prey",
                CritterSpecies.MegaSpider => "Hunting or checking its web",
                CritterSpecies.Nautilus => "Roaming deep water, hunting plankton, or fleeing",
                CritterSpecies.Squid => "Hunting aquatic prey",
                CritterSpecies.SquidEgg => "Waiting for nearby prey",
                CritterSpecies.Jellyfish => "Seeking plankton",
                CritterSpecies.Fish => "Seeking shallow or freshwater forage, hunting, or fleeing",
                CritterSpecies.Newt => "Seeking freshwater or wetland foliage",
                CritterSpecies.Snail => "Seeking wetland foliage",
                CritterSpecies.MegaToad => "Ambushing aquatic prey",
                CritterSpecies.Therapsid => "Foraging in wetlands and jungles",
                CritterSpecies.Monkey => "Foraging, grabbing adjacent noncombatants, or fleeing predators",
                CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => "Hunting below 10 village food, wetland foraging, or returning",
                CritterSpecies.ApeSailor => "Hunting at sea or returning food to harbor",
                CritterSpecies.ApeWarrior => "Hunting predators of apes",
                CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeChieftain => "Defending, hunting for village food, or returning food",
                CritterSpecies.Deer or CritterSpecies.Goat => "Grazing or fleeing predators",
                CritterSpecies.MegaSlug => "Seeking swamp, jungle, bog, or forest foliage",
                CritterSpecies.Elk => "Grazing or fleeing predators",
                CritterSpecies.Gazelle => "Grazing or fleeing predators",
                CritterSpecies.Wolf => "Hunting broad terrestrial prey",
                CritterSpecies.Crab => "Seeking coastal detritus",
                CritterSpecies.ToothedWhale => "Hunting fish and ocean predators",
                CritterSpecies.BaleenWhale => "Filtering plankton",
                _ => "Seeking food",
            };
        }

        return critter.Species switch
        {
            CritterSpecies.Plankton => "Drifting and feeding",
            CritterSpecies.Worm => "Scavenging while watching for predators",
            CritterSpecies.EarthWorm => "Burrowing between soil tiles; rare desert transformation",
            CritterSpecies.Sandworm => "Hunting across connected desert tiles",
            CritterSpecies.Trilobite => "Scavenging while watching for predators",
            CritterSpecies.SeaScorpion => "Patrolling coastal waters",
            CritterSpecies.MegaSpider => "Hunting from its web territory",
            CritterSpecies.Nautilus => "Roaming deep water for forage and plankton",
            CritterSpecies.Squid => "Patrolling for aquatic prey",
            CritterSpecies.SquidEgg => "Drifting with the currents",
            CritterSpecies.Jellyfish => "Drifting and hunting",
            CritterSpecies.Fish => "Foraging in freshwater and shallows",
            CritterSpecies.Newt => "Foraging in wetlands and freshwater",
            CritterSpecies.Snail => "Slowly foraging in wetlands",
            CritterSpecies.MegaToad => "Patrolling the water's edge",
            CritterSpecies.Therapsid => "Foraging in swamps, jungles, and bogs",
            CritterSpecies.Monkey => "Foraging while watching for predators",
            CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => "Hunting below 10 village food or wetland foraging",
            CritterSpecies.ApeTrader => "Traveling between villages on roads (no trading yet)",
            CritterSpecies.ApeTraderSailor => "Traveling between village harbors (no trading yet)",
            CritterSpecies.ApeSailor => "Patrolling village waters",
            CritterSpecies.ApeRoyalGuard => "Following and protecting its king or queen",
            CritterSpecies.ApeBishop => "Wandering without a work assignment",
            CritterSpecies.ApeKing or CritterSpecies.ApeQueen => "Leading its monarchy",
            CritterSpecies.ApeWarrior => "Defending its village from predators",
            CritterSpecies.ApeChieftain => "Leading the defense of its village",
            CritterSpecies.Deer or CritterSpecies.Goat => "Roaming while watching for predators",
            CritterSpecies.MegaSlug => "Slowly grazing or fleeing predators",
            CritterSpecies.Custodian => "Flying ring patrols, suppressing infections, and visiting teleporters",
            CritterSpecies.Elk => "Slowly roaming while watching for predators",
            CritterSpecies.Gazelle => "Roaming while watching for predators",
            CritterSpecies.Wolf => "Quickly patrolling its hunting grounds",
            CritterSpecies.Crab => "Foraging along the coast",
            CritterSpecies.ToothedWhale => "Searching for fish and ocean predators",
            CritterSpecies.BaleenWhale => "Searching for plankton",
            _ => "Wandering",
        };
    }

    private GridPosition? ScreenToWorld(int screenX, int screenY)
    {
        if (screenX < 0 || screenY < 0 || screenY >= MapViewportHeight)
        {
            return null;
        }

        if (_view3D) return PickTile3D(screenX, screenY);

        var mapX = screenX - MapOffsetX;
        var mapY = screenY - MapOffsetY;
        if (!IsPlanetoid3D && (mapY < 0 || mapY >= MapHeight2D * TileSize ||
            (MapOffsetX > 0 && (mapX < 0 || mapX >= MapWidth2D * TileSize))))
        {
            return null;
        }

        var y = _cameraY + mapY / TileSize;
        if (y < 0 || y >= MapHeight2D)
        {
            return null;
        }

        var x = _cameraX + FloorDiv(mapX, TileSize);
        if (!WrapsMapX && (x < 0 || x >= MapWidth2D))
            return null;
        if (MapTile2D(x, y) is not { } position) return null;
        return _world.Body is WorldBody.Nexus && !NexusLayout.Contains(_world, position) ? null : position;
    }

    private void GenerateWorld(SimulationWorld? existing = null)
    {
        ResetPrecipitation3D();
        _distantCameraTracking = false;
        _shellCameraTurnRemaining=0;
        _systemSkyFrameValid = false;
        _skyBoundaryFade = new SkyBoundaryFade();
        _systemSunAligned = false;
        _playerTunnelRoute = [];
        CancelChartCameraPan();
        ResetRoadToolSelection();
        ResetSpeedGuard();
        _warAttacker = null; _warAttackerLich = null;
        _warToolStatus = "L select attacker / settlement at war: stop";
        ReleaseTerrainChunks3D();
        _megaCylinderRenderDistanceLevel3D = 0;
        _megaCylinderFirstPersonDistanceLevel3D = 1;
        _world = existing ?? WorldGenerator.Generate(SetupGenerationOptions());
        _generationGasPlatforms=_world.FloatingPlatforms is not null;
        _generationPlatformMapType=_world.FloatingPlatforms?.MapType??WorldMapType.Continents;
        _generationPlatformSettings=_world.FloatingPlatforms?.Settings.ToArray();
        if(_world.IsGasGiant || _world.FloatingPlatforms is not null)_view3D=true;
        if(existing is null)_world.WarmUpGeneration();
        var spellWorld = _world;
        spellWorld.MagicBanishHandler = id => BanishCritterToOtherWorlds(spellWorld, id);
        _populationClickCycle.Clear();
        _itemDrops.Clear();
        _world.CritterEquipmentDropped -= DropCritterItems;
        _world.BomberDetonated -= ShowBomberDetonation;
        _world.NuclearWarMissileLaunched -= ShowNuclearWarMissile;
        _world.NuclearWarDetonated -= ShowNuclearWarDetonation;
        _world.CritterTeleported -= ShowTeleportArrival;
        _world.UndeadRaisedFromRuin -= ShowNecromancyArrival;
        _world.MarketTradeCompleted -= ShowMarketTrade;
        _world.CritterEquipmentDropped += DropCritterItems;
        _world.BomberDetonated += ShowBomberDetonation;
        _world.NuclearWarMissileLaunched += ShowNuclearWarMissile;
        _world.NuclearWarDetonated += ShowNuclearWarDetonation;
        _world.CritterTeleported += ShowTeleportArrival;
        _world.EarthWormBurrowed-=ShowEarthWormBurrow;
        _world.EarthWormBurrowed+=ShowEarthWormBurrow;
        _earthWormBurrows.Clear();
        _world.UndeadRaisedFromRuin += ShowNecromancyArrival;
        _marketNotices.Clear();
        _world.MarketTradeCompleted += ShowMarketTrade;
        _marketHistoryScroll = 0;
        _marketHistoryLastSequence = 0;
        _warHistoryScroll = 0;
        _warHistoryLastId = 0;
        _warHistoryLinks.Clear();
        _marketHistoryLinks.Clear();
        _planetoidFoldAge = PlanetoidFoldSeconds;
        _world.NaturalMeteorLauncher = LaunchMeteor;
        _world.ImpactFragmentLauncher = (source, tile, radius, magnitude) => LaunchMeteorFragment(source, tile, radius, magnitude);
        _world.VolcanicShotLauncher = (source, tile, ticks) => LaunchMeteorFragment(source, tile, 0, 0.2f, lava: true, flightTicks: ticks);
        _warCharts.Clear();
        _dismissedWarCharts.Clear();
        _visibleWarCharts = [];
        _warChartCloseButtons.Clear();
        _warChartPositions.Clear();
        _warChartBounds.Clear();
        _draggingWarChart = null;
        _activeWars = [];
        _warChartScroll = 0;
        ResetClouds3D();
        _rifleShots.Clear();
        _teleportArrivals.Clear();
        _teleportEffectSeconds = 0;
        _rifleCooldownRemaining = 0;
        _missileCooldownRemaining = 0;
        _rocketPodCooldownRemaining = 0;
        _laserCooldownRemaining = 0;
        _missileLaunchSequence = 0;
        _focus3D = new Vector2(_world.Width / 2f, _world.Height / 2f);
        if (IsWalkingCamera) PlacePlayerOnMap3D();
        _cameraX = 0;
        _cameraY = 0;
        _inspectedCritterId = default;
        _accumulator = TimeSpan.Zero;
        if (existing is null)
        {
            _generationLifeLevel=_world.LifeLevel;
            _generationStoneColor=_world.StoneColor;
            _generationAtmosphereColor=_world.AtmosphereColor;
            _generationMixedStoneSeed=_world.MixedStoneSeed;
            _generationMoisture=_world.MoistureLevel;
            LifeSystem.SetLevel(_world,_generationLifeLevel);
            _lifeEnabled=_world.LifeEnabled;
            _world.SentienceEnabled = _sentienceEnabled;
        }
        else
        {
            _lifeEnabled = _world.LifeEnabled;
            _generationLifeLevel=_world.LifeLevel;
            _generationStoneColor=_world.StoneColor;
            _generationAtmosphereColor=_world.AtmosphereColor;
            _generationMixedStoneSeed=_world.MixedStoneSeed;
            _generationMoisture=_world.MoistureLevel;
            _sentienceEnabled = _world.SentienceEnabled;
        }
        foreach (var history in _populationHistory.Values)
        {
            history.Clear();
        }
        _villagePopulationHistory.Clear();
        _villagePopulationScroll = 0;
        _sickApeHistory.Clear();
        _apeColonistHistory.Clear();
        _combinedApeHistory.Clear();
        _barbarianHistory.Clear();
        _barbarianChiefHistory.Clear();
        _baronHistory.Clear();
        RecordPopulationSample();
    }

    private const int SetupGenerateRow = 13;
    private const int SetupRandomizeRow = 14;
    private bool _menuSeasonsEnabled = true, _generationSeasonsEnabled = true;
    private bool _menuUniformClimate, _generationUniformClimate;
    private StonePalette _menuAtmosphereColor=StonePalette.Cream,_setupAtmosphereOriginal;
    private StonePalette? _generationAtmosphereColor;
    private StonePalette _menuStoneColor=StonePalette.Slate;
    private SimulationWorld? _setupStonePreviewWorld;
    private StonePalette _setupStoneOriginal;
    private ulong _setupMixedStoneOriginal,_menuMixedStoneSeed;
    private ulong? _generationMixedStoneSeed;
    private void PreviewMenuStoneColor()
    {
        _setupStonePreviewWorld?.SetStoneColor(_menuStoneColor);
        _setupStonePreviewWorld?.SetAtmosphereColor(_menuAtmosphereColor);
    }
    private void EndStoneColorPreview(bool apply)
    {
        if(!apply)
        {
            _setupStonePreviewWorld?.SetMixedStoneSeed(_setupMixedStoneOriginal);
            _setupStonePreviewWorld?.SetStoneColor(_setupStoneOriginal);
            _setupStonePreviewWorld?.SetAtmosphereColor(_setupAtmosphereOriginal);
        }
        _setupStonePreviewWorld=null;
    }
    private StonePalette? _generationStoneColor;
    private LifeLevel _menuLifeLevel=LifeLevel.Complex,_generationLifeLevel=LifeLevel.Complex;
    private MagneticShielding _menuShielding=MagneticShielding.Strong, _generationShielding=MagneticShielding.Strong;
    private WorldMoisture _menuMoisture=WorldMoisture.Normal, _generationMoisture=WorldMoisture.Normal;
    private AtmosphereKind _menuAtmosphere = AtmosphereKind.Normal, _generationAtmosphere = AtmosphereKind.Normal;
    private TemperatureBand _menuTemperature = TemperatureBand.Temperate, _generationTemperature = TemperatureBand.Temperate;
    private static readonly TemperatureBand[] WorldTemperatures = WorldTemperatureSettings.Levels;
    private static TemperatureBand CycleWorldTemperature(TemperatureBand current, int direction) =>
        WorldTemperatures[Mod(Array.IndexOf(WorldTemperatures, current) + direction, WorldTemperatures.Length)];
    private bool SetupHasSeasons => !SetupGasPlatforms && MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.Board or WorldMapShape.Planetoid;
    private bool SetupIsGasGiant=>WorldGenerator.IsGiantType(_menuMapType);
    private void LockGasGiantSetup()
    {
        if(!SetupIsGasGiant || SetupGasPlatforms)return;
        _menuAtmosphere=AtmosphereKind.Thick;_menuShielding=MagneticShielding.Strong;
        _menuLifeLevel=LifeLevel.Sterile;_menuMoisture=WorldMoisture.None;
        _menuRingSizeIndex=Math.Clamp(_menuRingSizeIndex,3,4);
    }
    private int SetupOrbitSlot=>_systemCreatingSlot>=0?_systemCreatingSlot:_systemEditingSlot>=0?_systemEditingSlot:Math.Max(0,_systemActiveSlot);
    private int SetupOrbitalColdLevels=>MenuMapShapes[_menuMapShapeIndex] is WorldMapShape.ShellWorld?0:SystemStarSettings.ColdLevels(_systemStarType,RootOrbit(SetupOrbitSlot),_systemBinary,_systemCompanionType);
    private WorldMoisture SetupMoistureLevel=>SetupEffectiveTemperature is TemperatureBand.Infernal?WorldMoisture.None:SetupEffectiveTemperature is TemperatureBand.Scorching && _menuMoisture is WorldMoisture.Normal or WorldMoisture.High?WorldMoisture.Low:_menuMoisture;
    private int SetupLifeLevelCount=>!AtmosphereSettings.HasLiquidWater(_menuAtmosphere)?1:_menuAtmosphere is AtmosphereKind.Thick || SetupMoistureLevel is WorldMoisture.None?2:3;
    private TemperatureBand SetupEffectiveTemperature=>AtmosphereSettings.WarmedTemperature(_menuTemperature,_menuAtmosphere,SetupOrbitalColdLevels,SetupArtificialStar?_menuArtificialStarHeat:0);
    private WorldGenerationOptions SetupGenerationOptions() => new(_preset, _seed, MapType: _mapType, Shape: _mapShape,
        SeasonsEnabled: _generationSeasonsEnabled, Temperature: _generationTemperature, UniformClimate: _generationUniformClimate, Atmosphere: _generationAtmosphere,
        OrbitalColdLevels:SetupOrbitalColdLevels, Moisture:_generationMoisture, MixedStoneSeed:_generationMixedStoneSeed, StoneColor: _generationStoneColor, AtmosphereColor:_generationAtmosphereColor, LifeLevel: _generationLifeLevel, Shielding: _generationShielding, StellarExposure: SystemStellarSpectrum(SetupOrbitSlot).Total,
        StellarSpectrum: SystemStellarSpectrum(SetupOrbitSlot), ArtificialStar:_generationArtificialStar,ArtificialStarHeat:_generationArtificialStarHeat,
        GasGiantPlatforms:_generationGasPlatforms && WorldGenerator.IsGiantType(_mapType),PlatformMapType:_generationPlatformMapType,
        PlatformSettings:_generationPlatformSettings,
        ExternalShielding:MoonParent(SetupOrbitSlot) is var parent && parent>=0?(_systemWorlds[parent]!.World.GasGiantHost??_systemWorlds[parent]!.World).Shielding:MagneticShielding.None);
    private const int SetupRowHeight = 34;
    private const int SetupRowsTop = 62;
    private (ulong Seed, WorldMapType Type, int Shape, int Size, int SpecialSize) _setupOriginalSettings;
    private Point? _setupWindowPosition;
    private bool _draggingSetupWindow;
    private Point _setupDragOffset;

    private void OpenMapSelector()
    {
        EndStoneColorPreview(false);
        _menuPlanetRings=SetupOrbitSlot<_systemWorlds.Length && _systemWorlds[SetupOrbitSlot]?.HasRings is true;
        _menuArtificialStar=SetupOrbitSlot<_systemWorlds.Length && _systemWorlds[SetupOrbitSlot]?.World.HasArtificialStar is true;
        _menuArtificialStarHeat=_world.ArtificialStarHeat;
        _menuGasPlatforms=_world.FloatingPlatforms is not null;
        _menuPlatformMapType=_world.FloatingPlatforms?.MapType??WorldMapType.Continents;
        _menuPlatformSettings=_world.FloatingPlatforms?.Settings.ToArray();_platformEditorOpen=false;
        _setupStonePreviewWorld=_systemEditingSlot>=0?_world:null;
        _setupStoneOriginal=_world.StoneColor;
        _setupAtmosphereOriginal=_menuAtmosphereColor=_world.AtmosphereColor;
        _setupMixedStoneOriginal=_menuMixedStoneSeed=_world.MixedStoneSeed;
        _menuStoneColor=_systemCreatingSlot>=0?StonePalettes.Pick(Random.Shared):_world.StoneColor;
        _menuLifeLevel=_systemCreatingSlot>=0?LifeLevel.Complex:_world.LifeLevel;
        _menuShielding=_systemCreatingSlot>=0?MagneticShielding.Strong:_world.Shielding;
        _menuMoisture=_systemCreatingSlot>=0?WorldMoisture.Normal:_world.MoistureLevel;
        _menuAtmosphere = _systemCreatingSlot >= 0 ? AtmosphereKind.Normal : _world.Atmosphere;
        _menuMapType = WorldGenerator.IsGiantType(_mapType)?WorldMapType.GasGiant:_mapType;
        _menuMapShapeIndex = Array.IndexOf(MenuMapShapes, _mapShape);
        _menuSeasonsEnabled = _systemCreatingSlot >= 0 || _world.SeasonsEnabled;
        _menuUniformClimate = _systemCreatingSlot < 0 && _world.UniformClimateTemperature is not null;
        _menuTemperature = SystemOrbitTemperature(_systemCreatingSlot >= 0 ? _systemCreatingSlot : _systemActiveSlot);
        var currentSize = _preset == WorldPreset.Earth ? WorldPreset.Huge : _preset;
        if (GetSpecialMenuSizes(_mapShape) is { } sizes)
        {
            var ringSizeIndex = Array.IndexOf(sizes, _preset);
            _menuRingSizeIndex = ringSizeIndex >= 0 ? ringSizeIndex : Math.Max(0, Array.FindIndex(sizes, size => size.Width >= _preset.Width));
        }
        var sizeIndex = Array.IndexOf(MenuSizes, currentSize);
        if (sizeIndex >= 0) _menuSizeIndex = sizeIndex;
        _setupOriginalSettings = (_seed, _menuMapType, _menuMapShapeIndex, _menuSizeIndex, _menuRingSizeIndex);
        _setupMenuOpen = true;
        IsMouseVisible = true;
        _firstPersonMouseReady = false;
        _setupRow = 0;
        _seedTypingActive = false;
        _seedText = _seed.ToString(CultureInfo.InvariantCulture);
    }

    private void CancelMapSelector()
    {
        _platformEditorOpen=false;
        EndStoneColorPreview(false);
        _draggingSetupWindow = false;
        (_seed, _menuMapType, _menuMapShapeIndex, _menuSizeIndex, _menuRingSizeIndex) = _setupOriginalSettings;
        FinishSeedTyping();
        _setupMenuOpen = false;
        _systemCreatingSlot = -1;
        _systemEditingSlot = -1;
        _uiMouseCaptured = true;
    }

    private void HandleSetupMenu(KeyboardState keyboard, MouseState mouse)
    {
        if(_platformEditorOpen){HandlePlatformEditor(keyboard,mouse);return;}
        if(SetupGasPlatforms && mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released &&
            PlatformEditorButtonBounds.Contains(mouse.Position))
        {_platformEditorOpen=true;_uiMouseCaptured=true;return;}
        if (_draggingSetupWindow)
        {
            _setupWindowPosition = mouse.Position - _setupDragOffset;
            if (mouse.LeftButton == ButtonState.Released) _draggingSetupWindow = false;
            _uiMouseCaptured = true;
            return;
        }
        if (!_systemViewOpen && HandleViewMenuInput(mouse)) return;
        var clicked = mouse.LeftButton is ButtonState.Pressed && _previousMouse.LeftButton is ButtonState.Released;
        if (clicked && GetSetupCloseBounds(GetSetupMenuBounds()).Contains(mouse.Position) ||
            WasPressed(keyboard, Keys.M) || WasPressed(keyboard, Keys.Escape) ||
            (!_systemViewOpen && !_hudHidden && WorldNameHudBounds.Contains(mouse.Position) &&
                mouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Released))
        {
            CancelMapSelector();
            return;
        }
        var dragPanel = GetSetupMenuBounds();
        if (clicked && new Rectangle(dragPanel.X, dragPanel.Y, dragPanel.Width - 44, 48).Contains(mouse.Position))
        {
            _draggingSetupWindow = true;
            _setupDragOffset = mouse.Position - dragPanel.Location;
            _uiMouseCaptured = true;
            return;
        }
        if (WasPressed(keyboard, Keys.Up) || WasPressed(keyboard, Keys.W))
        {
            _setupRow = Mod(_setupRow - 1, SetupRandomizeRow + 1);
            FinishSeedTyping();
        }
        else if (WasPressed(keyboard, Keys.Down) || WasPressed(keyboard, Keys.S))
        {
            _setupRow = Mod(_setupRow + 1, SetupRandomizeRow + 1);
            FinishSeedTyping();
        }

        var panel = GetSetupMenuBounds();
        var mouseDirection = 0;
        var generateClicked = false;
        var randomizeClicked = false;
        if (clicked)
            for (var row = 0; row <= SetupRandomizeRow; row++)
                if (GetSetupRowBounds(panel, row).Contains(mouse.Position))
                {
                    if (_setupRow != row) FinishSeedTyping();
                    _setupRow = row;
                    if (row < SetupGenerateRow)
                    {
                        if (GetSetupArrowBounds(panel, row, false).Contains(mouse.Position)) mouseDirection = -1;
                        else if (GetSetupArrowBounds(panel, row, true).Contains(mouse.Position) || row != 3) mouseDirection = 1;
                    }
                    generateClicked = row == SetupGenerateRow;
                    randomizeClicked = row == SetupRandomizeRow;
                    break;
                }

        var direction = mouseDirection != 0 ? mouseDirection :
            WasPressed(keyboard, Keys.Left) || WasPressed(keyboard, Keys.A) ? -1 :
            WasPressed(keyboard, Keys.Right) || WasPressed(keyboard, Keys.D) ? 1 : 0;
        if (direction != 0)
        {
            if (_setupRow == 0 && !SetupIsMoon && MoonCount(SetupOrbitSlot)==0)
            {
                _menuMapShapeIndex = Mod(_menuMapShapeIndex + direction, MenuMapShapes.Length);
                var shape = MenuMapShapes[_menuMapShapeIndex];
                if (!GetMenuMapTypes(shape).Contains(_menuMapType))
                    _menuMapType = WorldMapType.Continents;
                SetDefaultMenuSize(shape);
            }
            else if (_setupRow == 1)
            {
                var types = SetupMapTypes(MenuMapShapes[_menuMapShapeIndex]);
                if(SetupGasPlatforms)_platformEditorOpen=true;
                else _menuMapType = types[Mod(Array.IndexOf(types, _menuMapType) + direction, types.Length)];
                if(SetupIsGasGiant){LockGasGiantSetup();_menuTemperature=SystemOrbitTemperature(SetupOrbitSlot);_menuAtmosphereColor=WorldGenerator.GasGiantPalette(_seed,SetupEffectiveTemperature);}
                LockGasGiantSetup();
            }
            else if (_setupRow == 2)
            {
                if(SetupIsGasGiant)_menuRingSizeIndex=_menuRingSizeIndex==4?3:4;
                else if (GetSpecialMenuSizes(MenuMapShapes[_menuMapShapeIndex]) is { } sizes)
                    _menuRingSizeIndex = Mod(_menuRingSizeIndex + direction, sizes.Length);
                else
                    _menuSizeIndex = Mod(_menuSizeIndex + direction, MenuSizes.Length);
            }
            else if (_setupRow == 3)
            {
                _seed = direction > 0 ? _seed + 1 : _seed == 0 ? ulong.MaxValue : _seed - 1;
                FinishSeedTyping();
            }
            else if (_setupRow == 4)
            {
                if (SetupHasSeasons) _menuSeasonsEnabled = !_menuSeasonsEnabled;
                else _menuUniformClimate = !_menuUniformClimate;
            }
            else if (_setupRow == 5)
                _menuTemperature = CycleWorldTemperature(_menuTemperature, direction);
            else if (_setupRow == 6)
                _menuAtmosphere = (AtmosphereKind)Mod((int)_menuAtmosphere + direction, Enum.GetValues<AtmosphereKind>().Length);
            else if (_setupRow == 7)
                _menuShielding=(MagneticShielding)Mod((int)_menuShielding+direction,3);
            else if(_setupRow==8)_menuLifeLevel=(LifeLevel)Mod((int)AtmosphereSettings.AllowedLife(_menuAtmosphere,_menuLifeLevel,SetupMoistureLevel)+direction,SetupLifeLevelCount);
            else if(_setupRow==10)
            {if(SetupGasPlatforms)_platformEditorOpen=true;else _menuMoisture=WorldMoistureSettings.Step(_menuMoisture,direction,wrap:true);}
            else if(_setupRow==12)ToggleMenuPlanetRings(direction);
            else if(_setupRow==11){_menuAtmosphereColor=StonePalettes.Cycle(_menuAtmosphereColor,direction);PreviewMenuStoneColor();}
            else if(_setupRow==9){_menuStoneColor=StonePalettes.Cycle(_menuStoneColor,direction);PreviewMenuStoneColor();}
        }

        LockMoonSetup();
        LockGasGiantSetup();
        if (_setupRow == 3)
        {
            HandleSeedTyping(keyboard);
        }

        var enterPressed = WasPressed(keyboard, Keys.Enter);
        var spacePressed = WasPressed(keyboard, Keys.Space);
        if ((_setupRow is 4 or 5 or 6 or 7 or 8 or 9 or 10 or 11 or 12) && (enterPressed || spacePressed))
        {
            if (_setupRow == 12)ToggleMenuPlanetRings();
            if (_setupRow == 4 && SetupHasSeasons) _menuSeasonsEnabled = !_menuSeasonsEnabled;
            else if (_setupRow == 4) _menuUniformClimate = !_menuUniformClimate;
            if (_setupRow == 5) _menuTemperature = CycleWorldTemperature(_menuTemperature, 1);
            if (_setupRow == 6) _menuAtmosphere = (AtmosphereKind)Mod((int)_menuAtmosphere + 1, Enum.GetValues<AtmosphereKind>().Length);
            if (_setupRow == 7) _menuShielding=(MagneticShielding)Mod((int)_menuShielding+1,3);
            if (_setupRow == 8) _menuLifeLevel=(LifeLevel)Mod((int)AtmosphereSettings.AllowedLife(_menuAtmosphere,_menuLifeLevel,SetupMoistureLevel)+1,SetupLifeLevelCount);
            if (_setupRow == 10)
            {if(SetupGasPlatforms)_platformEditorOpen=true;else _menuMoisture=WorldMoistureSettings.Step(_menuMoisture,1,wrap:true);}
            if(_setupRow==11){_menuAtmosphereColor=StonePalettes.Cycle(_menuAtmosphereColor,1);PreviewMenuStoneColor();}
            if (_setupRow == 9){_menuStoneColor=StonePalettes.Cycle(_menuStoneColor,1);PreviewMenuStoneColor();}
            LockGasGiantSetup();
            return;
        }
        if ((_setupRow == SetupRandomizeRow && (enterPressed || spacePressed)) ||
            randomizeClicked)
        {
            RandomizeSetup();
            _setupRow = SetupRandomizeRow;
            return;
        }

        if (enterPressed || (_setupRow == SetupGenerateRow && spacePressed) || generateClicked)
        {
            if(_systemEditingSlot>=0 && _systemWorlds[_systemEditingSlot] is {} starterEdit &&
                (_seed!=starterEdit.Seed || _menuMapType!=starterEdit.Type ||
                 MenuMapShapes[_menuMapShapeIndex]!=starterEdit.Shape ||
                 GetSetupPreset(MenuMapShapes[_menuMapShapeIndex]).Width!=starterEdit.World.Width ||
                 GetSetupPreset(MenuMapShapes[_menuMapShapeIndex]).Height!=starterEdit.World.Height))
                ApplyStarterSetupDefaults();
            LockMoonSetup();
            EndStoneColorPreview(true);
            var editingWorld=_systemEditingSlot>=0;
            if(_systemViewOpen && _systemEditingSlot>=0 &&
                _systemWorlds[_systemEditingSlot] is {} edited &&
                MenuMapShapes[_menuMapShapeIndex]==edited.Shape &&
                GetSetupPreset(edited.Shape).Width==edited.World.Width &&
                GetSetupPreset(edited.Shape).Height==edited.World.Height)
            {
                // Load the existing world before applying its edited settings, so
                // the same N-key transition retains residents and valid buildings.
                var selectedSeed=_seed;
                EnterSystemWorld(_systemEditingSlot);
                _seed=selectedSeed;
            }
            var editingVisitedWorld = !_systemViewOpen && _systemEditingSlot >= 0;
            if (_systemEditingSlot >= 0)
            {
                _systemCreatingSlot = _systemEditingSlot;
                _systemEditingSlot = -1;
            }
            var transform = !_systemViewOpen && CanTransitionSetupTerrain();
            var directEdit=editingVisitedWorld && (transform || (_world.IsGasGiant && !SetupGasPlatforms && SetupIsGasGiant && GetSetupPreset(_mapShape).Width==_world.Width)) && _menuMapType==_mapType && _seed==_world.Seed;
            _mapType = _menuMapType;
            _mapShape = MenuMapShapes[_menuMapShapeIndex];
            _preset = GetSetupPreset(_mapShape);
            _generationSeasonsEnabled = SetupHasSeasons && _menuSeasonsEnabled;
            _generationUniformClimate = !SetupHasSeasons && _menuUniformClimate;
            _generationTemperature = _menuTemperature;
            _generationArtificialStar=SetupArtificialStar;
            _generationArtificialStarHeat=_menuArtificialStarHeat;
            _generationGasPlatforms=SetupGasPlatforms;
            _generationPlatformMapType=_menuPlatformMapType;
            if(SetupGasPlatforms)EnsurePlatformEditorSettings();
            _generationPlatformSettings=_menuPlatformSettings?.ToArray();
            _generationMoisture=_menuMoisture;
            _generationAtmosphere = _menuAtmosphere;
            _generationShielding=_menuShielding;
            _generationStoneColor=_menuStoneColor;
            _generationAtmosphereColor=_menuAtmosphereColor;
            _generationMixedStoneSeed=_menuMixedStoneSeed;
            _generationLifeLevel=AtmosphereSettings.HasLiquidWater(_menuAtmosphere)?AtmosphereSettings.AllowedLife(_menuAtmosphere,_menuLifeLevel,SetupMoistureLevel):LifeLevel.Sterile;
            if(directEdit)
            {
                // Menu life can differ from generation defaults on a terraformed world.
                _world.ApplyEnvironmentSettings(SetupGenerationOptions() with{LifeLevel=_menuLifeLevel});
                _generationLifeLevel=_world.LifeLevel;
                _visitedEditNeedsClimateRefresh=false;
            }
            else if (transform)
            {
                BeginWorldTerrainTransition();
                while(_world.IsMapTypeTransitioning)_world.AdvanceMapTypeTransition();
                _completeVisitedEditAfterTransition=false;
            }
            else if (editingVisitedWorld)
                GenerateVisitedWorldInPlace();
            else
                GenerateWorld();
            _setupMenuOpen = false;
            if (editingVisitedWorld) CompleteVisitedWorldEdit();
            else if (_systemViewOpen && _systemCreatingSlot >= 0)
            {
                if(editingWorld)
                {
                    CompleteVisitedWorldEdit();_systemViewOpen=false;
                    _systemVisitingSlot=-1;_systemTransition=0;
                }
                else CompleteSystemWorldCreation();
            }
        }
    }

    private void BeginWorldTerrainTransition()
    {
        ResetClouds3D();
        ResetPrecipitation3D();
        _world.BeginMapTypeTransition(SetupGenerationOptions());
        _mapTypeTransitionSeconds = 0;
        _accumulator = TimeSpan.Zero;
        ResetRoadToolSelection();
        ResetSpeedGuard();
    }

    private bool CanTransitionSetupTerrain()
    {
        var shape = MenuMapShapes[_menuMapShapeIndex];
        var preset = GetSetupPreset(shape);
        return !_world.IsGasGiant && !SetupIsGasGiant && shape == _mapShape && preset.Width == _world.Width && preset.Height == _world.Height;
    }

    private void RandomizeSetup()
    {
        var shape = MenuMapShapes[_menuMapShapeIndex];
        var preset=GetSetupPreset(shape);
        var types = SetupMapTypes(shape).Where(type=>!WorldGenerator.IsGiantType(type) ||
            preset==WorldPreset.PlanetoidLarge || preset==WorldPreset.PlanetoidHuge).ToArray();
        _menuMapType = RandomWorldType(Random.Shared,types);
        _menuTemperature=SystemOrbitTemperature(SetupOrbitSlot);
        _menuAtmosphere=StartingWorldEnvironment.Atmosphere(Random.Shared,false);
        _menuShielding=StartingWorldEnvironment.Shielding(Random.Shared,false);
        _menuArtificialStar=StartingWorldEnvironment.ArtificialStar(Random.Shared,shape,_menuPlanetRings,!SetupAllowsArtificialStar);
        _menuArtificialStarHeat=Random.Shared.Next(1,5);
        _menuMoisture=StartingWorldEnvironment.Moisture(Random.Shared,false,SetupEffectiveTemperature);
        if(SetupGasPlatforms){_menuArtificialStar=false;_menuPlanetRings=false;_menuPlatformSettings=RandomPlatformSettings(Random.Shared,FloatingPlatformLayout.CountForSeed(_seed));}
        _menuLifeLevel=StartingWorldEnvironment.Life(Random.Shared,false,_menuAtmosphere,_menuMoisture);
        _menuAtmosphereColor=StonePalettes.Pick(Random.Shared);
        _menuStoneColor=StonePalettes.Pick(Random.Shared);
        PreviewMenuStoneColor();

        _seed = CreateRandomSeed();
        FinishSeedTyping();
        ApplyStarterSetupDefaults(randomizeEnvironment:true);
        LockGasGiantSetup();
    }

    private static WorldMapType[] GetMenuMapTypes(WorldMapShape shape) => shape is WorldMapShape.Planetoid
        ? PlanetaryMenuMapTypes : shape is WorldMapShape.Board
            ? PlanetaryMenuMapTypes.Where(type=>!WorldGenerator.IsGiantType(type)).ToArray():ProceduralMenuMapTypes;

    private WorldPreset[]? GetSpecialMenuSizes(WorldMapShape shape) => shape switch
    {
        WorldMapShape.RingWorld => RingMenuSizes,
        WorldMapShape.ONeillCylinder => CylinderMenuSizes,
        WorldMapShape.Nexus => NexusMenuSizes,
        WorldMapShape.Planetoid => SetupIsMoon ? PlanetoidMenuSizes[..3] : PlanetoidMenuSizes,
        WorldMapShape.ShellWorld => ShellMenuSizes,
        _ => null,
    };

    private void SetDefaultMenuSize(WorldMapShape shape)
    {
        var sizes = GetSpecialMenuSizes(shape) ?? MenuSizes;
        var standardIndex = Math.Max(0, Array.FindIndex(sizes, size => size.Name == "Standard"));
        if (GetSpecialMenuSizes(shape) is not null)
            _menuRingSizeIndex = standardIndex;
        else
            _menuSizeIndex = standardIndex;
    }

    private WorldPreset GetSetupPreset(WorldMapShape shape) => SetupIsGasGiant ? (_menuRingSizeIndex==4?WorldPreset.PlanetoidHuge:WorldPreset.PlanetoidLarge) : GetSpecialMenuSizes(shape) is { } sizes ? sizes[Math.Clamp(_menuRingSizeIndex,0,sizes.Length-1)] : MenuSizes[_menuSizeIndex];

    private Rectangle GetSetupMenuBounds()
    {
        const int width = 520;
        const int height = 586;
        var position = _setupWindowPosition ?? new Point((GraphicsDevice.Viewport.Width - width) / 2,
            (MapViewportHeight - height) / 2);
        return new Rectangle(Math.Clamp(position.X, 0, Math.Max(0, GraphicsDevice.Viewport.Width - width)),
            Math.Clamp(position.Y, 0, Math.Max(0, MapViewportHeight - height)), width, height);
    }

    private static Rectangle GetSetupRowBounds(Rectangle panel, int row) =>
        new(panel.X + 18, panel.Y + SetupRowsTop + row * SetupRowHeight - 4,
            panel.Width - 36, SetupRowHeight - 4);

    private static Rectangle GetSetupCloseBounds(Rectangle panel) =>
        new(panel.Right - 36, panel.Y + 14, 24, 24);

    private static Rectangle GetSetupArrowBounds(Rectangle panel, int row, bool next) =>
        new(next ? panel.Right - 52 : panel.X + 160,
            panel.Y + SetupRowsTop + row * SetupRowHeight - 4, 30, SetupRowHeight - 4);

    private void DrawSetupMenu()
    {
        if (_spriteBatch is null || _pixel is null || _hudFont is null)
        {
            return;
        }

        LockGasGiantSetup();
        var panel = GetSetupMenuBounds();
        var left = panel.X;
        var top = panel.Y;
        DrawUiPanel(panel);
        _spriteBatch.DrawString(_hudFont, _systemEditingSlot >= 0 ? "EDIT WORLD" : "NEW WORLD", new Vector2(left + 24, top + 20), UiAccent);
        var close = GetSetupCloseBounds(panel);
        DrawUiCloseButton(close);
        if(SetupGasPlatforms)DrawSystemButton(PlatformEditorButtonBounds,"Edit platforms");

        var type = _menuMapType;
        var shape = MenuMapShapes[_menuMapShapeIndex];
        var selectedSize = GetSetupPreset(shape);
        var sizeName = GetWorldSizeName(selectedSize);
        var sizeText = $"{sizeName}  {selectedSize.Width} x {selectedSize.Height}";
        string[] labels = ["Map Shape", SetupGasPlatforms?"Platform map":"Map Type", "Map Size", "Seed", SetupHasSeasons ? "Seasons" : "Climate", "Temperature", "Atmosphere", "Magnetic Shielding", "Life", "Stone color", "Moisture", "Atmosphere color", "Additions", _systemEditingSlot >= 0 ? "Regenerate World" : "Generate World", "Randomize"];
        string[] values =
        [
            GetMapShapeName(shape), SetupGasPlatforms?"Per platform":GetMapTypeName(type), sizeText,
            _seedText.Length == 0 ? "_" : _seedText,
            SetupHasSeasons ? (_menuSeasonsEnabled ? "On" : "Off") : _menuUniformClimate ? "Uniform" : SetupGasPlatforms?"Local variation":"Engineered zones",
            _menuAtmosphere is AtmosphereKind.Thick || SetupArtificialStar?$"{_menuTemperature} -> {SetupEffectiveTemperature}":_menuTemperature.ToString(),
            _menuAtmosphere.ToString(),
            _menuShielding.ToString(),
            (AtmosphereSettings.HasLiquidWater(_menuAtmosphere)?AtmosphereSettings.AllowedLife(_menuAtmosphere,_menuLifeLevel,SetupMoistureLevel):LifeLevel.Sterile).ToString(),
            StoneColors.Name(_menuStoneColor),
            SetupGasPlatforms?"Per platform":SetupIsGasGiant?"Not applicable":WorldMoistureSettings.Name(SetupEffectiveTemperature is TemperatureBand.Infernal?WorldMoisture.None:SetupEffectiveTemperature is TemperatureBand.Scorching && _menuMoisture is WorldMoisture.Normal or WorldMoisture.High?WorldMoisture.Low:_menuMoisture),
            StoneColors.Name(_menuAtmosphereColor),
            SetupGasPlatforms?"Floating platforms":SetupArtificialStar?$"{ArtificialStarName(_menuArtificialStarHeat)} Star (+{_menuArtificialStarHeat})":SetupAllowsPlanetRings || SetupAllowsArtificialStar?(_menuPlanetRings?"Rings":"None"):"Unavailable",
        ];
        var mouse = Mouse.GetState();
        for (var row = 0; row < labels.Length; row++)
        {
            var rowBounds = GetSetupRowBounds(panel, row);
            var hovered = rowBounds.Contains(mouse.Position);
            var color = row == _setupRow || hovered ? Color.White : UiText;
            if (hovered || row == _setupRow)
                _spriteBatch.Draw(_pixel, rowBounds, UiHover);
            var textY = top + SetupRowsTop + row * SetupRowHeight;
            _spriteBatch.DrawString(_hudFont, labels[row], new Vector2(left + 26, textY), color);
            if (row >= SetupGenerateRow) continue;
            if(!(SetupIsGasGiant && !SetupGasPlatforms && row is 6 or 7 or 8 or 10))
            foreach (var next in new[] { false, true })
            {
                var arrow = GetSetupArrowBounds(panel, row, next);
                _spriteBatch.Draw(_pixel, arrow, arrow.Contains(mouse.Position) ? UiHover : UiButton);
                _spriteBatch.DrawString(_hudFont, next ? ">" : "<", new Vector2(arrow.X + 9, textY), color);
            }
            var valueWidth = panel.Width - 254;
            var scale = Math.Min(1f, valueWidth / Math.Max(1f, _hudFont.MeasureString(values[row]).X));
            var valueColor = row == 5 && (_systemEditingSlot >= 0 || _systemCreatingSlot >= 0) &&
                _menuTemperature == SystemOrbitTemperature(SetupOrbitSlot) ? UiAccent : color;
            _spriteBatch.DrawString(_hudFont, values[row], new Vector2(left + 198, textY), valueColor,
                0, Vector2.Zero, scale, SpriteEffects.None, 0);
        }
        if(_platformEditorOpen)DrawPlatformEditor();
    }

    private void HandleSeedTyping(KeyboardState keyboard)
    {
        var digit = GetPressedDigit(keyboard);
        if (digit >= 0)
        {
            var digitText = digit.ToString(CultureInfo.InvariantCulture);
            var candidate = _seedTypingActive ? _seedText + digitText : digitText;
            if (ulong.TryParse(candidate, NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
            {
                _seedTypingActive = true;
                _seedText = candidate;
                _seed = seed;
            }
        }
        else if (WasPressed(keyboard, Keys.Back))
        {
            _seedTypingActive = true;
            _seedText = _seedText.Length > 0 ? _seedText[..^1] : string.Empty;
            _seed = _seedText.Length == 0
                ? 0
                : ulong.Parse(_seedText, CultureInfo.InvariantCulture);
        }
    }

    private void FinishSeedTyping()
    {
        _seedTypingActive = false;
        _seedText = _seed.ToString(CultureInfo.InvariantCulture);
    }

    private int GetPressedDigit(KeyboardState keyboard)
    {
        ReadOnlySpan<Keys> digitKeys =
        [
            Keys.D0, Keys.D1, Keys.D2, Keys.D3, Keys.D4,
            Keys.D5, Keys.D6, Keys.D7, Keys.D8, Keys.D9,
        ];
        ReadOnlySpan<Keys> numberPadKeys =
        [
            Keys.NumPad0, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4,
            Keys.NumPad5, Keys.NumPad6, Keys.NumPad7, Keys.NumPad8, Keys.NumPad9,
        ];
        for (var digit = 0; digit <= 9; digit++)
        {
            if (WasPressed(keyboard, digitKeys[digit]) || WasPressed(keyboard, numberPadKeys[digit]))
            {
                return digit;
            }
        }

        return -1;
    }

    private static ulong CreateRandomSeed()
    {
        ulong seed;
        do
        {
            seed = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(sizeof(ulong)));
        }
        while (seed == 0);

        return seed;
    }

    private static string GetWorldSizeName(WorldPreset preset)
    {
        if (preset == WorldPreset.Ring || preset == WorldPreset.Nexus)
            return WorldPreset.Standard.Name;
        return preset == WorldPreset.Earth ? WorldPreset.Huge.Name : preset.Name;
    }

    private static string GetMapShapeName(WorldMapShape shape) => shape switch
    {
        WorldMapShape.RingWorld => "Ring World",
        WorldMapShape.ONeillCylinder => "O'Neill Cylinder",
        WorldMapShape.ShellWorld => "Shell World",
        _ => shape.ToString(),
    };

    private static string GetMapTypeName(WorldMapType type) => type switch
    {
        WorldMapType.Pangaea => "Pangea",
        WorldMapType.AllOcean => "Marble",
        WorldMapType.DryWorld => "Continents",
        WorldMapType.Marble => "Marble",
        WorldMapType.GasGiant or WorldMapType.IceGiant => "Gas Giant",
        _ => type.ToString(),
    };

    private bool WasPressed(KeyboardState current, Keys key) => current.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);

    private int WrappedScreenX(int worldX)
    {
        var difference = !WrapsMapX
            ? worldX - _cameraX : Mod(worldX - _cameraX, MapWidth2D);
        return difference;
    }

    private Color GetRoadColor(GridPosition position) =>
        _world.GetSurfaceWater(position) is SurfaceWaterKind.River || _world.HasRoadBridge(position)
            ? new Color(145, 145, 145) : new Color(170, 125, 78);

    private void DrawVillageRoad(int screenX, int screenY, GridPosition position)
    {
        var connections = VisibleRoadConnections(position);
        if (_spriteBatch is null || _pixel is null || connections is RiverConnection.None)
            return;
        if ((_world.HasRoadBridge(position) || _world.GetSurfaceWater(position) is SurfaceWaterKind.River) &&
            TryDrawBridgeSprite(screenX, screenY, connections)) return;
        var color = GetRoadColor(position);
        var originX = MapOffsetX + screenX * TileSize;
        var originY = MapOffsetY + screenY * TileSize;
        var centerX = originX + TileSize / 2;
        var centerY = originY + TileSize / 2;
        var width = Math.Max(1, TileSize / 3);
        _spriteBatch.Draw(_pixel, new Rectangle(centerX - width / 2, centerY - width / 2, width, width), color);
        DrawRiverConnections(connections, originX, originY, centerX, centerY, width, color);
    }

    private void DrawSurfaceWater(
        int screenX,
        int screenY,
        GridPosition worldPosition,
        SurfaceWaterKind water,
        double elapsedSeconds)
    {
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        if (water is SurfaceWaterKind.River && _world.GetSurfaceCover(worldPosition) is SurfaceCover.Lava)
            return;

        var color = water is SurfaceWaterKind.FreshwaterLake && _world.GetBiome(worldPosition) is Biome.FrozenLake
            ? new Color(165, 220, 235)
            : GetSurfaceWaterColor(water);
        var originX = MapOffsetX + screenX * TileSize;
        var originY = MapOffsetY + screenY * TileSize;
        if (water is SurfaceWaterKind.FreshwaterLake)
        {
            color *= WaterSurfaceTintAlpha3D / 255f;
            _spriteBatch.Draw(_pixel, new Rectangle(originX, originY, TileSize, TileSize), color);
            if (ShowEffect(WorldEffect.Rivers))
                DrawSpringSpray2D(worldPosition, originX, originY, GetSurfaceWaterColor(water), elapsedSeconds);
            return;
        }

        var width = Math.Max(1, TileSize / 3);
        var centerX = originX + TileSize / 2;
        var centerY = originY + TileSize / 2;
        _spriteBatch.Draw(_pixel, new Rectangle(centerX - width / 2, centerY - width / 2, width, width), color);

        var connections = _world.GetRiverConnections(worldPosition);
        DrawRiverConnections(connections, originX, originY, centerX, centerY, width, color);
        if (ShowEffect(WorldEffect.Rivers) && !IsIce3D(worldPosition))
        {
            DrawRiverFlow(worldPosition, connections, originX, originY, width, elapsedSeconds);
            DrawSpringSpray2D(worldPosition, originX, originY, color, elapsedSeconds);
        }
    }

    private void DrawRiverFlow(
        GridPosition tile, RiverConnection connections, int originX, int originY, int width, double elapsedSeconds)
    {
        var tileSize = TileSize;
        if (_spriteBatch is null || _pixel is null || connections is RiverConnection.None || tileSize < 4)
            return;

        var tileBounds = new Rectangle(originX, originY, tileSize, tileSize);
        var center = new Vector2(tileSize / 2f);
        var elevation = WaterElevation3D(tile) ?? _world.GetElevation(tile);
        var tileIndex = tile.Y * _world.Width + tile.X;
        var outflows = _world.GetRiverOutflows(tile);
        var glint = Color.Lerp(GetSurfaceWaterColor(SurfaceWaterKind.River), new Color(210, 236, 248), 0.75f);
        foreach (var (flag, dx, dy) in ThreeDGeometry.ConnectionDirections)
        {
            if ((connections & flag) == 0)
                continue;

            var neighbor = RiverNeighbor(tile, dx, dy);
            if (!_world.Contains(neighbor))
                continue;

            var neighborIndex = neighbor.Y * _world.Width + neighbor.X;
            var neighborElevation = WaterElevation3D(neighbor) ?? _world.GetElevation(neighbor);
            var outgoing = (outflows & flag) != 0;

            // Both halves share the downstream direction, speed, and phase.
            var edgeSeed = unchecked((uint)Math.Min(tileIndex, neighborIndex) * 73856093u ^
                (uint)Math.Max(tileIndex, neighborIndex) * 19349663u);
            var slope = MathF.Abs(elevation - neighborElevation);
            var speed = MathHelper.Lerp(0.22f, 0.58f, MathHelper.Clamp(slope / 0.01f, 0f, 1f));
            var edge = center + new Vector2(dx, dy) * (tileSize / 2f);
            var diagonal = dx != 0 && dy != 0;
            var elbow = new Vector2(edge.X - dx * width / 2f, center.Y);
            var downstreamNormal = new Vector2(-dy, dx) * (outgoing ? 1f : -1f);
            var laneCount = diagonal || width < 4 ? 1 : 2;
            for (var lane = 0; lane < laneCount; lane++)
            {
                var phase = edgeSeed % 1009 / 673.0 + lane * 0.65;
                var progress = (float)((elapsedSeconds * speed + phase) % 1.5);
                var offset = laneCount == 1 ? Vector2.Zero : downstreamNormal * ((lane * 2 - 1) * width / 4f);

                // Paint from the faint end of the trail toward its bright head.
                for (var sample = 3; sample >= 0; sample--)
                {
                    var travel = progress - sample * 0.04f;
                    var fade = MathHelper.Clamp(Math.Min(travel, 1f - travel) * 8f, 0f, 1f);
                    var distance = (outgoing ? travel : 1f - travel) * 2f;
                    if (fade <= 0f || distance < 0f || distance > 1f)
                        continue;

                    // Diagonal channels follow the elbow in the tile art.
                    var position = !diagonal ? Vector2.Lerp(center, edge, distance)
                        : distance < 0.5f ? Vector2.Lerp(center, elbow, distance * 2f)
                        : Vector2.Lerp(elbow, edge, distance * 2f - 1f);
                    position += offset;
                    var strength = 1f - sample * 0.22f;
                    var size = Math.Max(1, (int)(width * 0.45f * strength));
                    var patch = Rectangle.Intersect(tileBounds, new Rectangle(
                        originX + (int)MathF.Floor(position.X - size / 2f),
                        originY + (int)MathF.Floor(position.Y - size / 2f), size, size));
                    if (patch.Width > 0 && patch.Height > 0)
                        _spriteBatch.Draw(_pixel, patch, glint * (strength * fade * 0.85f));
                }
            }
        }
    }

    private GridPosition RiverNeighbor(GridPosition tile, int dx, int dy) =>
        _world.Body == WorldBody.Planetoid
            ? PlanetoidLayout.Offset(tile, dx, dy, PlanetoidLayout.FaceSize(_world.Width))
            : new GridPosition(Mod(tile.X + dx, _world.Width), tile.Y + dy);

    private Vector2 BeachwardDirection(GridPosition tile)
    {
        if (!_world.HasOceans || _world.GetTerrain(tile) is not Terrain.Shallows ||
            _world.GetSurfaceWater(tile) is not SurfaceWaterKind.None ||
            _world.GetRiverOutflows(tile) != RiverConnection.None)
        {
            return Vector2.Zero;
        }

        var beaches = RiverConnection.None;
        var ocean = RiverConnection.None;
        var shallows = RiverConnection.None;
        var bordersOcean = false;
        foreach (var (flag, dx, dy) in ThreeDGeometry.ConnectionDirections)
        {
            var neighbor = RiverNeighbor(tile, dx, dy);
            if (!_world.Contains(neighbor))
                continue;

            var terrain = _world.GetTerrain(neighbor);
            if (terrain is Terrain.Ocean or Terrain.DeepOcean)
            {
                ocean |= flag;
                bordersOcean |= dx == 0 || dy == 0;
            }
            if (terrain is Terrain.Beach)
                beaches |= flag;
            if (terrain is Terrain.Shallows)
                shallows |= flag;
        }

        if (!bordersOcean)
            return Vector2.Zero;

        var direction = ThreeDGeometry.BeachwardWaveDirection(beaches, ocean, shallows);
        return new Vector2(direction.X, direction.Y);
    }

    private void DrawWaterSurfaceArt(int screenX, int screenY, GridPosition tile, double elapsedSeconds)
    {
        if (_world.GetSurfaceCover(tile) is SurfaceCover.Lava) return;
        if (!ShowEffect(WorldEffect.Rivers) && !ShowEffect(WorldEffect.Waves)) return;
        var mouths = GetRiverMouths(tile);
        if (mouths != RiverConnection.None)
        {
            if (ShowEffect(WorldEffect.Rivers))
                DrawRiverMouthSpray(screenX, screenY, tile, mouths, elapsedSeconds);
        }
        else if (ShowEffect(WorldEffect.Waves))
            DrawShallowWaves(screenX, screenY, tile, BeachwardDirection(tile), elapsedSeconds);
    }

    private void DrawShallowWaves(
        int screenX, int screenY, GridPosition tile, Vector2 beachward, double elapsedSeconds)
    {
        var spriteBatch = _spriteBatch;
        var pixel = _pixel;
        if (spriteBatch is null || pixel is null || beachward == Vector2.Zero)
            return;

        const double waveSeconds = 3.4;
        const double intervalSeconds = 5.2;
        // Repeat the stagger over stretches of coast, with a whole number of cycles across the wrap seam.
        var phase = (tile.X + 0.5) * Math.Max(1, _world.Width / 28) / _world.Width + tile.Y / 36.0;
        if (_world.Body is WorldBody.Planetoid)
        {
            var faceSize = PlanetoidLayout.FaceSize(_world.Width);
            var face = PlanetoidLayout.FaceAt(tile.X, tile.Y, faceSize);
            var direction = PlanetoidLayout.Direction(tile.X + 0.5f, tile.Y + 0.5f, faceSize, face);
            phase = ((direction.X + 1f) + (direction.Y + 1f) * 0.65f) * Math.Max(1, faceSize / 18);
        }

        var clock = elapsedSeconds / intervalSeconds - phase;
        var age = (clock - Math.Floor(clock)) * intervalSeconds;
        if (age >= waveSeconds)
            return;

        var progress = (float)(age / waveSeconds);
        var envelope = (float)Math.Min(age / 1.05, (waveSeconds - age) / 0.8);
        var strength = MathHelper.SmoothStep(0f, 1f, envelope);
        var size = TileSize;
        var origin = new Point(MapOffsetX + screenX * size, MapOffsetY + screenY * size);
        var bounds = new Rectangle(origin.X, origin.Y, size, size);
        var towardBeach = Vector2.Normalize(beachward);
        var alongBeach = new Vector2(-towardBeach.Y, towardBeach.X);
        var foam = new Color(185, 223, 242);
        ReadOnlySpan<int> sections = [0, -1, 1, -2, 2];
        Span<Rectangle> coverage = stackalloc Rectangle[2 * sections.Length];
        var coveredCount = 0;
        var length = Math.Max(1, (int)MathF.Ceiling(size * 0.13f));
        // Draw the strongest sections first. Each later patch fills only uncovered pixels.
        for (var wake = 0; wake <= 1; wake++)
        {
            var crest = (progress - 0.5f) * 0.9f - wake * 0.12f;
            var thickness = Math.Max(1, size / (wake == 0 ? 13 : 21));
            var width = beachward.Y != 0 ? length : thickness;
            var height = beachward.X != 0 ? length : thickness;
            if (beachward.X != 0 && beachward.Y != 0)
                width = height = Math.Max(thickness, length * 2 / 3);
            foreach (var section in sections)
            {
                var span = section * 0.11f;
                var point = new Vector2(0.5f) + alongBeach * span +
                    towardBeach * (crest - 0.014f * section * section);
                var patch = Rectangle.Intersect(bounds, new Rectangle(
                    origin.X + (int)MathF.Floor(point.X * size - width / 2f),
                    origin.Y + (int)MathF.Floor(point.Y * size - height / 2f), width, height));
                var brightness = strength * (1f - Math.Abs(section) * 0.17f) * (wake == 0 ? 0.68f : 0.27f);
                if (patch.Width <= 0 || patch.Height <= 0)
                    continue;
                DrawUncovered(patch, foam * brightness, coverage[..coveredCount]);
                coverage[coveredCount++] = patch;
            }
        }

        void DrawUncovered(Rectangle patch, Color color, ReadOnlySpan<Rectangle> stronger)
        {
            if (patch.Width <= 0 || patch.Height <= 0)
                return;

            for (var i = 0; i < stronger.Length; i++)
            {
                var overlap = Rectangle.Intersect(patch, stronger[i]);
                if (overlap.Width <= 0 || overlap.Height <= 0)
                    continue;

                var remaining = stronger[(i + 1)..];
                DrawUncovered(new Rectangle(patch.Left, patch.Top, patch.Width, overlap.Top - patch.Top), color, remaining);
                DrawUncovered(new Rectangle(patch.Left, overlap.Bottom, patch.Width, patch.Bottom - overlap.Bottom), color, remaining);
                DrawUncovered(new Rectangle(patch.Left, overlap.Top, overlap.Left - patch.Left, overlap.Height), color, remaining);
                DrawUncovered(new Rectangle(overlap.Right, overlap.Top, patch.Right - overlap.Right, overlap.Height), color, remaining);
                return;
            }

            spriteBatch.Draw(pixel, patch, color);
        }
    }

    private RiverConnection GetRiverMouths(GridPosition tile)
    {
        var connections = _world.GetRiverConnections(tile) & ~_world.GetRiverOutflows(tile);
        if (connections == RiverConnection.None || _world.GetSurfaceWater(tile) is SurfaceWaterKind.River ||
            WaterElevation3D(tile) is null || IsIce3D(tile))
        {
            return RiverConnection.None;
        }

        var mouths = RiverConnection.None;
        foreach (var (flag, dx, dy) in ThreeDGeometry.ConnectionDirections)
        {
            if ((connections & flag) == 0)
                continue;

            var neighbor = RiverNeighbor(tile, dx, dy);
            if (_world.Contains(neighbor) && _world.GetSurfaceWater(neighbor) is SurfaceWaterKind.River &&
                !IsIce3D(neighbor))
            {
                mouths |= flag;
            }
        }

        return mouths;
    }

    private void DrawRiverMouthSpray(
        int screenX, int screenY, GridPosition tile, RiverConnection mouths, double elapsedSeconds)
    {
        if (_spriteBatch is null || _pixel is null || mouths == RiverConnection.None)
            return;

        var size = TileSize;
        var origin = new Point(MapOffsetX + screenX * size, MapOffsetY + screenY * size);
        var bounds = new Rectangle(origin.X, origin.Y, size, size);
        var center = new Vector2(size / 2f);
        var spray = Color.White;
        foreach (var (flag, dx, dy) in ThreeDGeometry.ConnectionDirections)
        {
            if ((mouths & flag) == 0)
                continue;

            var edge = center + new Vector2(dx, dy) * (size / 2f);
            var inward = Vector2.Normalize(new Vector2(-dx, -dy));
            var sideways = new Vector2(-inward.Y, inward.X);
            const double burstInterval = 1.45;
            var phase = (tile.X * 0.73 + tile.Y * 0.37 + (int)flag * 0.19) % (2 * burstInterval);
            for (var drop = 0; drop < 5; drop++)
            {
                // Each droplet keeps the side of its burst for its whole lifetime.
                var clock = elapsedSeconds + phase - drop * 0.08;
                var burst = Math.Floor(clock / burstInterval);
                var age = (float)(clock - burst * burstInterval);
                if (burst < 0 || age >= 1f)
                    continue;

                var side = burst % 2 == 0 ? -1f : 1f;
                var spread = side * (0.14f + drop * 0.12f);
                var position = edge + size * (inward * (0.07f + age * 0.52f) +
                    sideways * (spread * (0.12f + age * 0.47f)));
                var fade = MathHelper.Clamp(age * 8f, 0f, 1f) * (1f - age);
                var diameter = Math.Max(1, (int)(size * (0.12f - age * 0.07f)));
                var patch = Rectangle.Intersect(bounds, new Rectangle(
                    origin.X + (int)MathF.Floor(position.X - diameter / 2f),
                    origin.Y + (int)MathF.Floor(position.Y - diameter / 2f), diameter, diameter));
                if (patch.Width > 0 && patch.Height > 0)
                    _spriteBatch.Draw(_pixel, patch, spray * fade);
            }
        }
    }

    private void DrawVolcanoVent(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null ||
            _world.GetVolcanoState(position) is not { } state ||
            state is VolcanoState.Extinct)
        {
            return;
        }

        var size = Math.Max(1, TileSize / 2);
        var inset = (TileSize - size) / 2;
        var color = state is VolcanoState.Active
            ? new Color(255, 208, 45)
            : new Color(92, 70, 66);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(
                MapOffsetX + screenX * TileSize + inset,
                MapOffsetY + screenY * TileSize + inset,
                size,
                size),
            color);
    }

    private void DrawNecropolis(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null || !_world.HasNecropolis(position)) return;
        var originX = MapOffsetX + screenX * TileSize;
        var originY = MapOffsetY + screenY * TileSize;
        DrawNecropolisSprite(originX, originY, TileSize);
    }

    private void DrawNecropolisSprite(int originX, int originY, int size)
    {
        if (TryDrawBuildingSprite("necropolis", new Rectangle(originX, originY, size, size))) return;
        if (_spriteBatch is null || _pixel is null) return;
        void Block(int x, int y, int width, int height, Color color) =>
            _spriteBatch.Draw(_pixel, new Rectangle(originX + x * size / 16, originY + y * size / 16,
                Math.Max(1, width * size / 16), Math.Max(1, height * size / 16)), color);
        var stone = new Color(77, 57, 96);
        var shadow = new Color(33, 27, 44);
        var bone = new Color(190, 196, 174);
        var glow = new Color(125, 222, 160);
        Block(1, 12, 14, 3, shadow);
        Block(2, 7, 12, 6, stone);
        Block(1, 3, 4, 10, stone);
        Block(11, 3, 4, 10, stone);
        Block(2, 1, 2, 3, bone);
        Block(12, 1, 2, 3, bone);
        Block(5, 5, 6, 3, shadow);
        Block(6, 4, 4, 2, bone);
        Block(6, 10, 4, 4, shadow);
        Block(7, 10, 2, 3, glow);
        Block(2, 5, 2, 2, glow);
        Block(12, 5, 2, 2, glow);
    }

    private void DrawWolfDen(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null ||
            _world.GetWolfDenCharges(position) is not { } charges)
        {
            return;
        }

        if (TryDrawBuildingSprite(charges > 0 ? "den-full" : "den-empty",
            new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize))) return;
        var size = Math.Max(2, TileSize * 2 / 3);
        var inset = (TileSize - size) / 2;
        var originX = MapOffsetX + screenX * TileSize + inset;
        var originY = MapOffsetY + (screenY + 1) * TileSize - size;
        DrawWolfDenSprite(originX, originY, size, charges);
    }

    private void DrawWolfDenSprite(int originX, int originY, int size, int charges)
    {
        if (_spriteBatch is null || _pixel is null) return;
        if (TryDrawBuildingSprite(charges > 0 ? "den-full" : "den-empty", new(originX, originY, size, size))) return;
        _spriteBatch.Draw(_pixel, new Rectangle(originX, originY, size, size), new Color(68, 45, 30));
        var opening = Math.Max(1, size / 2);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(originX + (size - opening) / 2, originY + size - opening, opening, opening),
            new Color(25, 20, 18));
        if (charges > 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(originX, originY, Math.Max(1, size / 4), Math.Max(1, size / 4)), new Color(210, 190, 145));
        }
    }

    private void DrawMegaSpiderWeb(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null ||
            _world.GetMegaSpiderWebFood(position) is not { } storedFood)
        {
            return;
        }

        var x = MapOffsetX + screenX * TileSize;
        var y = MapOffsetY + screenY * TileSize;
        if (TryDrawBuildingSprite(storedFood > 0 ? "web-full" : "web", new(x, y, TileSize, TileSize))) return;
        var center = new Point(x + TileSize / 2, y + TileSize / 2);
        var inset = Math.Max(1, TileSize / 8);
        var silk = storedFood > 0 ? new Color(245, 225, 175) : new Color(220, 220, 210);
        DrawPixelLine(center, new Point(x + inset, y + inset), silk);
        DrawPixelLine(center, new Point(x + TileSize - inset - 1, y + inset), silk);
        DrawPixelLine(center, new Point(x + inset, y + TileSize - inset - 1), silk);
        DrawPixelLine(center, new Point(x + TileSize - inset - 1, y + TileSize - inset - 1), silk);
        DrawPixelLine(new Point(x + inset, center.Y), new Point(x + TileSize - inset - 1, center.Y), silk);
        DrawPixelLine(new Point(center.X, y + inset), new Point(center.X, y + TileSize - inset - 1), silk);
        if (storedFood > 0)
        {
            var cacheSize = Math.Max(1, TileSize / 5);
            _spriteBatch.Draw(
                _pixel,
                new Rectangle(center.X - cacheSize / 2, center.Y - cacheSize / 2, cacheSize, cacheSize),
                new Color(170, 85, 65));
        }
    }

    private void DrawCustodianFabricator(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null || !_world.IsCustodianFabricator(position))
            return;
        var size = Math.Max(3, TileSize);
        var x = MapOffsetX + screenX * TileSize;
        var y = MapOffsetY + screenY * TileSize;
        if (TryDrawBuildingSprite("custodian-fabricator", new(x, y, size, size))) return;
        var edge = Math.Max(1, size / 4);
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, size, size), new Color(65, 82, 94));
        _spriteBatch.Draw(_pixel, new Rectangle(x + edge, y + edge,
            Math.Max(1, size - edge * 2), Math.Max(1, size - edge * 2)), new Color(170, 200, 210));
        _spriteBatch.Draw(_pixel, new Rectangle(x + edge, y + size - edge,
            Math.Max(1, size - edge * 2), edge), new Color(100, 245, 240));
    }

    private void DrawTeleporter(int screenX, int screenY, GridPosition position)
    {
        if (_spriteBatch is null || _pixel is null || !_world.HasTeleporter(position))
        {
            return;
        }

        if (TryDrawBuildingSprite("teleporter",
            new Rectangle(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize))) return;
        var size = Math.Max(3, TileSize * 3 / 4);
        var inset = (TileSize - size) / 2;
        var x = MapOffsetX + screenX * TileSize + inset;
        var y = MapOffsetY + screenY * TileSize + inset;
        DrawTeleporterSprite(x, y, size);
    }

    private void DrawTeleporterSprite(int x, int y, int size)
    {
        if (_spriteBatch is null || _pixel is null) return;
        if (TryDrawBuildingSprite("teleporter", new(x, y, size, size))) return;
        var capHeight = Math.Max(1, size / 4);
        var beamWidth = Math.Max(1, size / 3);
        var wallGray = new Color(112, 126, 136);
        var portalGreen = new Color(145, 255, 115);
        _spriteBatch.Draw(_pixel, new Rectangle(x, y, size, capHeight), wallGray);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(
                x + (size - beamWidth) / 2,
                y + capHeight,
                beamWidth,
                Math.Max(1, size - capHeight * 2)),
            portalGreen);
        _spriteBatch.Draw(
            _pixel,
            new Rectangle(x, y + size - capHeight, size, capHeight),
            wallGray);
    }

    private void DrawApeStructure(int screenX, int screenY, GridPosition position)
    {
        if (_world.GetApeConstructionSite(position) is { } construction)
        {
            var constructionSize = _buildingSprites.ContainsKey("construction-site") ? TileSize : Math.Max(2, TileSize * 3 / 4);
            var constructionInset = (TileSize - constructionSize) / 2;
            DrawConstructionSprite(MapOffsetX + screenX * TileSize + constructionInset,
                MapOffsetY + screenY * TileSize + constructionInset, constructionSize, construction.Progress);
            return;
        }
        if (_spriteBatch is not null && _pixel is not null && _world.HasVampireLair(position))
        {
            var lairSize = _buildingSprites.ContainsKey("vampire-den") ? TileSize : Math.Max(2, TileSize * 3 / 4);
            var lairInset = (TileSize - lairSize) / 2;
            var lairX = MapOffsetX + screenX * TileSize + lairInset;
            var lairY = MapOffsetY + screenY * TileSize + lairInset;
            DrawVampireDenSprite(new Rectangle(lairX, lairY, lairSize, lairSize));
        }
        if (_spriteBatch is null || _pixel is null ||
            _world.GetApeStructure(position) is not { } structure)
        {
            return;
        }

        if (TryDrawApeBuildingSprite(structure,
            new(MapOffsetX + screenX * TileSize, MapOffsetY + screenY * TileSize, TileSize, TileSize),
            _world.IsBarbarianVillage(position), _world.GetBiome(position) is Biome.Savannah, position))
        {
            DrawRoadOverFarm(screenX,screenY,position,structure);
            return;
        }
        var size = Math.Max(2, TileSize * 3 / 4);
        var inset = (TileSize - size) / 2;
        var x = MapOffsetX + screenX * TileSize + inset;
        var y = MapOffsetY + screenY * TileSize + inset;
        DrawApeStructureSprite(structure, x, y, size, _world.IsBarbarianVillage(position),
            _world.GetBiome(position) is Biome.Savannah);
        DrawRoadOverFarm(screenX,screenY,position,structure);
    }

    private void DrawRoadOverFarm(int screenX,int screenY,GridPosition tile,ApeStructureKind structure)
    {
        if(structure is not (ApeStructureKind.Farm or ApeStructureKind.BlightedFarm or
            ApeStructureKind.RicePaddy or ApeStructureKind.Aquaculture))return;
        // Also baked into the flat farm's 3D atlas artwork, above the crop pixels.
        if(EconomyMapView)DrawInfrastructureConnections2D(screenX,screenY,tile);
        else if(!RadiationMapView)DrawVillageRoad(screenX,screenY,tile);
    }

    private void DrawApeStructureSprite(ApeStructureKind structure, int x, int y, int size,
        bool barbarianCamp = false, bool aridFarm = false)
    {
        if (_spriteBatch is null || _pixel is null) return;
        if (TryDrawApeBuildingSprite(structure, new(x, y, size, size), barbarianCamp, aridFarm)) return;
        switch (structure)
        {
            case ApeStructureKind.Village:

                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x, y + size / 3, size, Math.Max(1, size * 2 / 3)),
                    barbarianCamp ? new Color(174, 102, 78) : new Color(181, 139, 88));
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x + size / 4, y, Math.Max(1, size / 2), Math.Max(1, size / 2)),
                    barbarianCamp ? new Color(132, 58, 48) : new Color(112, 69, 45));
                break;
            case ApeStructureKind.Farm:
            case ApeStructureKind.BlightedFarm:
                var blighted = structure is ApeStructureKind.BlightedFarm;

                var fieldColor = blighted ? new Color(105, 73, 46) : aridFarm
                    ? new Color(178, 126, 52)
                    : new Color(173, 151, 66);
                var cropColor = blighted ? new Color(66, 46, 30) : aridFarm
                    ? new Color(128, 88, 38)
                    : new Color(71, 112, 48);
                _spriteBatch.Draw(_pixel, new Rectangle(x, y, size, size), fieldColor);
                var rowWidth = Math.Max(1, size / 5);
                for (var row = 1; row < size; row += Math.Max(2, rowWidth * 2))
                {
                    _spriteBatch.Draw(
                        _pixel,
                        new Rectangle(x, y + row, size, rowWidth),
                        cropColor);
                }
                break;
            case ApeStructureKind.RicePaddy:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y, size, size), new Color(80, 139, 112));
                var paddyRowWidth = Math.Max(1, size / 6);
                for (var row = 1; row < size; row += Math.Max(2, paddyRowWidth * 2))
                {
                    _spriteBatch.Draw(_pixel, new Rectangle(x, y + row, size, paddyRowWidth), new Color(170, 190, 91));
                }
                break;
            case ApeStructureKind.Orchard:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y, size, size), new Color(103, 75, 45));
                var treeSize = Math.Max(1, size / 3);
                _spriteBatch.Draw(_pixel, new Rectangle(x, y, treeSize, treeSize), new Color(61, 125, 55));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size - treeSize, y, treeSize, treeSize), new Color(61, 125, 55));
                _spriteBatch.Draw(_pixel, new Rectangle(x + (size - treeSize) / 2, y + size - treeSize, treeSize, treeSize), new Color(61, 125, 55));
                break;
            case ApeStructureKind.Aquaculture:
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x, y, size, size),
                    new Color(48, 128, 145));
                var penWidth = Math.Max(1, size / 6);
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x + size / 4, y, penWidth, size),
                    new Color(142, 205, 177));
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x + size * 3 / 4, y, penWidth, size),
                    new Color(142, 205, 177));
                break;
            case ApeStructureKind.LumberCamp:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 2, size, Math.Max(1, size / 2)), new Color(111, 72, 42));
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 4, size, Math.Max(1, size / 5)), new Color(177, 126, 70));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 5, y, Math.Max(1, size / 6), size), new Color(78, 53, 35));
                break;
            case ApeStructureKind.Market:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 2, size, Math.Max(1, size / 2)), new Color(139, 91, 46));
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 5, size, Math.Max(1, size / 3)), new Color(216, 170, 65));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 3, y + size / 5, Math.Max(1, size / 3), Math.Max(1, size / 3)), new Color(179, 65, 52));
                break;
            case ApeStructureKind.NavalDistrict:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 3, size, Math.Max(1, size / 3)), new Color(117, 77, 46));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 4, y, Math.Max(1, size / 5), size), new Color(190, 155, 98));
                break;
            case ApeStructureKind.Castle:
                var castleGray = new Color(150, 153, 158);
                var battlementHeight = Math.Max(1, size / 4);
                var battlementWidth = Math.Max(1, size / 5);
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + battlementHeight, size, Math.Max(1, size - battlementHeight)), castleGray);
                for (var battlement = 0; battlement < 3; battlement++)
                {
                    var battlementX = x + battlement * (size - battlementWidth) / 2;
                    _spriteBatch.Draw(_pixel, new Rectangle(battlementX, y, battlementWidth, battlementHeight), castleGray);
                }
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 3, y + size / 2, Math.Max(1, size / 3), Math.Max(1, size - size / 2)), new Color(65, 68, 73));
                break;
            case ApeStructureKind.Library:
            case ApeStructureKind.MilitaryDistrict:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 4, size, Math.Max(1, size * 3 / 4)), new Color(105, 94, 82));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 3, y, Math.Max(1, size / 3), size), structure is ApeStructureKind.Library ? new Color(145, 65, 175) : new Color(154, 55, 45));
                break;
            case ApeStructureKind.LudditeTemple:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 3, size, Math.Max(1, size * 2 / 3)), new Color(130, 112, 74));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 6, y, Math.Max(1, size * 2 / 3), Math.Max(1, size / 3)), new Color(55, 137, 65));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 3, y + size / 2, Math.Max(1, size / 3), Math.Max(1, size / 2)), new Color(58, 62, 42));
                break;
            case ApeStructureKind.Shanty:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 2, size, Math.Max(1, size / 2)), new Color(112, 98, 72));
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 3, Math.Max(1, size * 3 / 4), Math.Max(1, size / 4)), new Color(76, 75, 63));
                break;
            case ApeStructureKind.ResidentialDistrict:
                _spriteBatch.Draw(_pixel, new Rectangle(x, y + size / 3, size, Math.Max(1, size * 2 / 3)), new Color(151, 105, 72));
                _spriteBatch.Draw(_pixel, new Rectangle(x + size / 5, y, Math.Max(1, size * 3 / 5), Math.Max(1, size / 2)), new Color(92, 61, 45));
                break;
            case ApeStructureKind.Ruin:
                var rubbleColor = new Color(91, 84, 78);
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x, y + size * 2 / 3, Math.Max(1, size / 2), Math.Max(1, size / 3)),
                    rubbleColor);
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x + size * 2 / 3, y + size / 2, Math.Max(1, size / 3), Math.Max(1, size / 2)),
                    rubbleColor);
                _spriteBatch.Draw(
                    _pixel,
                    new Rectangle(x + size / 3, y + size * 3 / 4, Math.Max(1, size / 3), Math.Max(1, size / 4)),
                    new Color(126, 112, 98));
                break;
        }
    }

    private static string GetApeStructureDisplayName(ApeStructureKind structure) => structure switch
    {
        ApeStructureKind.Village => "Ape Village",
        ApeStructureKind.Farm => "Farm",
        ApeStructureKind.BlightedFarm => "Blighted Farm",
        ApeStructureKind.RicePaddy => "Rice Paddy",
        ApeStructureKind.Orchard => "Orchard",
        ApeStructureKind.Aquaculture => "Aquaculture",
        ApeStructureKind.LumberCamp => "Lumber Camp",
        ApeStructureKind.NavalDistrict => "Harbor",
        ApeStructureKind.Market => "Market",
        ApeStructureKind.MilitaryDistrict => "Military District",
        ApeStructureKind.Library => "Library",
        ApeStructureKind.LudditeTemple => "Luddite Temple",
        ApeStructureKind.Castle => "Castle",
        ApeStructureKind.ResidentialDistrict => "Residential District",
        ApeStructureKind.Shanty => "Shanty",
        ApeStructureKind.Ruin => "Ruins",
        _ => structure.ToString(),
    };

    private void DrawImpactWave(int screenX, int screenY, GridPosition position)
    {
        if (_drawing3DAtlas) return;
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        if (TryGetVisibleImpactWave(position, out var wave))
        {
            var size = TileSize;
            _spriteBatch.Draw(
                _pixel,
                new Rectangle(
                    MapOffsetX + screenX * TileSize,
                    MapOffsetY + screenY * TileSize,
                    size,
                    size),
                ShockwaveCellColor(position, wave));
            return;
        }
    }

    private void DrawRiverConnections(
        RiverConnection connections,
        int originX,
        int originY,
        int centerX,
        int centerY,
        int width,
        Color color, int? spriteSize = null)
    {
        if (_spriteBatch is null || _pixel is null)
        {
            return;
        }

        var size = spriteSize ?? TileSize;

        if ((connections & RiverConnection.North) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(centerX - width / 2, originY, width, centerY - originY + 1), color);
        }
        if ((connections & RiverConnection.East) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(centerX, centerY - width / 2, originX + size - centerX, width), color);
        }
        if ((connections & RiverConnection.South) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(centerX - width / 2, centerY, width, originY + size - centerY), color);
        }
        if ((connections & RiverConnection.West) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(originX, centerY - width / 2, centerX - originX + 1, width), color);
        }
        if ((connections & RiverConnection.NorthEast) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(centerX, centerY - width / 2, originX + size - centerX, width), color);
            _spriteBatch.Draw(_pixel, new Rectangle(originX + size - width, originY, width, centerY - originY + 1), color);
        }
        if ((connections & RiverConnection.SouthEast) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(centerX, centerY - width / 2, originX + size - centerX, width), color);
            _spriteBatch.Draw(_pixel, new Rectangle(originX + size - width, centerY, width, originY + size - centerY), color);
        }
        if ((connections & RiverConnection.SouthWest) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(originX, centerY - width / 2, centerX - originX + 1, width), color);
            _spriteBatch.Draw(_pixel, new Rectangle(originX, centerY, width, originY + size - centerY), color);
        }
        if ((connections & RiverConnection.NorthWest) != 0)
        {
            _spriteBatch.Draw(_pixel, new Rectangle(originX, centerY - width / 2, centerX - originX + 1, width), color);
            _spriteBatch.Draw(_pixel, new Rectangle(originX, originY, width, centerY - originY + 1), color);
        }
    }

    private static int Mod(int value, int modulus)
    {
        var result = value % modulus;
        return result < 0 ? result + modulus : result;
    }

    private static int FloorDiv(int value, int divisor) =>
        value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

    private Color GetTileColor(
        GridPosition position,
        Terrain terrain,
        Biome biome,
        TemperatureBand temperatureBand, bool useMapView = true) =>
        useMapView && MapViewActive ? MapViewColor(position) :
        IsGasNavigationTile(position)?GiantSurfaceColor(position):
        terrain is not Terrain.MegaWall && _world.GetSurfaceCover(position) is SurfaceCover.Lava
            ? GetLavaColor(position, useMapView)
            : GetBedColor(position, terrain, biome, temperatureBand, useMapView);

    private Color GetLavaColor(GridPosition position, bool useMapView = true)
    {
        if (useMapView && MapViewActive) return MapViewColor(position);
        var phase = (_world.Tick % 40) * (MathHelper.TwoPi / 40) + position.X * 0.9f + position.Y * 1.4f;
        return Color.Lerp(new Color(232, 52, 14), new Color(255, 158, 42), 0.5f + 0.5f * MathF.Sin(phase));
    }

    private Color GetBedColor(GridPosition position, Terrain terrain, Biome biome, TemperatureBand temperatureBand, bool useMapView = true)
    {
        if (useMapView && MapViewActive) return MapViewColor(position);
        if (terrain is Terrain.MegaWall)
        {
            return MegaWallColor;
        }

        if(_world.IsMoltenTile(position) && terrain is not Terrain.MegaWall)return GetLavaColor(position,useMapView);
        var elevation = _world.GetElevation(position);
        if(_world.GetSurfaceWater(position) is SurfaceWaterKind.River || biome is Biome.River ||
            terrain is Terrain.Beach && temperatureBand is TemperatureBand.Cold or TemperatureBand.Freezing)
            return ScaleColor(StonePaletteColor(position),TerrainShading.GetBrightness(terrain,elevation,_world.SeaLevel));
        if (_world.GetSurfaceWater(position) is SurfaceWaterKind.FreshwaterLake)
        {
            return ShadeLakeBed(_world.GetWaterDepth(position));
        }

        if (_world.HasOceans && terrain is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows)
        {
            return ShadeOceanBed(_world.SeaLevel - elevation, temperatureBand);
        }

        if (terrain is Terrain.Beach)
        {
            var rock = StonePaletteColor(position);
            var (r, g, b) = StoneColors.BeachTint((rock.R, rock.G, rock.B));
            return ScaleColor(new Color(r, g, b), TerrainShading.GetBrightness(terrain, elevation, _world.SeaLevel));
        }

        if (terrain is Terrain.Mountain)
        {
            var snowy = temperatureBand is TemperatureBand.Freezing;
            var rock = snowy ? Color.Lerp(StonePaletteColor(position),new Color(179,192,201),0.65f) : StonePaletteColor(position)*0.85f;
            var baseColor = BlendLandBiomeColor(position, rock, mountain: true);
            var summit = snowy ? new Color(238, 245, 248) : new Color(154, 146, 139);
            var height = (elevation - TerrainClassifier.MountainElevationThreshold) / 0.60f;
            return Color.Lerp(baseColor, summit, MathHelper.SmoothStep(0f, 1f, height));
        }

        var stone = LifeSystem.IsStoneBiome(_world, position);
        var color = IsBiomeLandTerrain(terrain)
            ? ShadeLandElevation(stone ? StonePaletteColor(position) : BlendLandBiomeColor(position, GetBiomeLandColor(biome)),
                elevation, biome is Biome.Arctic)
            : stone ? StonePaletteColor(position) : GetTerrainColor(terrain, temperatureBand);
        if(!stone && IsBiomeLandTerrain(terrain) && biome is not (Biome.None or Biome.Arctic or Biome.Desert or Biome.IrradiatedWasteland))
            color=IrradiatedBiomeColor(color,_world.GetRadiation(position));
        return ScaleColor(color, TerrainShading.GetBrightness(terrain, elevation, _world.SeaLevel));
    }

    private static Color IrradiatedBiomeColor(Color color,int radiation) => RadiationSystem.NutritionPenalty(radiation) switch
    {
        1=>Color.Lerp(color,new Color(176,167,86),0.30f),
        2=>Color.Lerp(color,new Color(143,126,72),0.58f),
        _=>color,
    };

    private static bool IsBiomeLandTerrain(Terrain terrain) => terrain is
        Terrain.Plains or Terrain.Lowlands or Terrain.Canyon or Terrain.Trench or Terrain.Hills or Terrain.Highlands;

    private Color BlendLandBiomeColor(GridPosition tile, Color center, bool mountain = false)
    {
        var centerWeight = mountain ? 12 : 4;
        var color = center.ToVector3() * centerWeight;
        var weight = centerWeight;

        foreach (var (_, dx, dy) in ThreeDGeometry.ConnectionDirections)
        {
            if (dx != 0 && dy != 0) continue;
            var neighbor = _world.Body is WorldBody.Nexus
                ? new GridPosition(tile.X + dx, tile.Y + dy)
                : RiverNeighbor(tile, dx, dy);
            if (!ContainsTile3D(neighbor.X, neighbor.Y) ||
                _world.GetSurfaceWater(neighbor) is SurfaceWaterKind.FreshwaterLake)
                continue;

            var neighborTerrain = _world.GetTerrain(neighbor);
            if (mountain ? neighborTerrain is not (Terrain.Hills or Terrain.Highlands or Terrain.Plains) : !IsBiomeLandTerrain(neighborTerrain))
                continue;

            var neighborBiome = _world.GetBiome(neighbor);
            if (neighborBiome is Biome.None) continue;
            color += (neighborBiome is Biome.River?StonePaletteColor(neighbor):GetBiomeLandColor(neighborBiome)).ToVector3();
            weight++;
        }

        return weight == centerWeight ? center : new Color(color / weight);
    }

    private static Color ShadeLandElevation(Color biomeColor, float elevation, bool snowy)
    {
        const float mountainLine = TerrainClassifier.MountainElevationThreshold;
        var lowland = Color.Lerp(biomeColor, snowy ? new Color(143, 173, 189) : new Color(89, 75, 55), 0.40f);
        var foothill = Color.Lerp(biomeColor, snowy ? new Color(218, 229, 234) : new Color(152, 132, 108), 0.35f);
        if (elevation <= 0f)
            return Color.Lerp(biomeColor, lowland, MathHelper.SmoothStep(0f, 1f, -elevation / 0.50f));
        return Color.Lerp(biomeColor, foothill, MathHelper.SmoothStep(0f, 1f, elevation / mountainLine));
    }

    // Depth is measured in elevation units below the water line.
    private static readonly (float Depth, Color Color)[] OceanBedRamp =
    [
        (0.00f, new Color(150, 220, 218)),
        (0.03f, new Color(96, 194, 222)),
        (0.10f, new Color(56, 146, 204)),
        (0.22f, new Color(34, 102, 176)),
        (0.38f, new Color(22, 68, 136)),
        (0.58f, new Color(13, 40, 92)),
    ];

    private static readonly (float Depth, Color Color)[] LakeBedRamp =
    [
        (0.00f, new Color(128, 214, 190)),
        (0.02f, new Color(80, 190, 190)),
        (0.07f, new Color(48, 150, 180)),
        (0.14f, new Color(32, 112, 160)),
        (0.24f, new Color(22, 78, 128)),
    ];

    private static Color SampleDepthRamp((float Depth, Color Color)[] ramp, float depth)
    {
        if (depth <= ramp[0].Depth) return ramp[0].Color;
        for (var i = 1; i < ramp.Length; i++)
        {
            if (depth > ramp[i].Depth) continue;
            var (startDepth, start) = ramp[i - 1];
            var (endDepth, end) = ramp[i];
            var t = MathHelper.SmoothStep(0f, 1f, (depth - startDepth) / (endDepth - startDepth));
            return Color.Lerp(start, end, t);
        }
        return ramp[^1].Color;
    }

    private static Color ShadeOceanBed(float depth, TemperatureBand band)
    {
        var color = SampleDepthRamp(OceanBedRamp, depth);
        var (tint, amount) = band switch
        {
            TemperatureBand.Freezing => (new Color(150, 190, 205), 0.22f),
            TemperatureBand.Cold => (new Color(120, 185, 205), 0.12f),
            TemperatureBand.Hot => (new Color(70, 215, 210), 0.14f),
            _ => (color, 0f),
        };
        // Temperature has the strongest effect near the surface.
        var shallow = 1f - MathHelper.SmoothStep(0f, 1f, Math.Clamp(depth / 0.4f, 0f, 1f));
        return Color.Lerp(color, tint, amount * (0.4f + 0.6f * shallow));
    }

    private static Color ShadeLakeBed(float depth) => SampleDepthRamp(LakeBedRamp, depth);

    private static Color GetTerrainColor(Terrain terrain, TemperatureBand temperatureBand) => terrain switch
    {
        Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows => GetOceanColor(temperatureBand),
        Terrain.Beach => GetBeachColor(temperatureBand),
        Terrain.Ice or Terrain.Glacier => new Color(165, 220, 235),
        Terrain.MegaWall => MegaWallColor,
        _ => Color.Magenta,
    };

    private SimulationWorld? _stoneColorCacheWorld;
    private StonePalette _stoneColorCachePalette;
    private ulong _stoneColorCacheSeed,_stoneColorCacheMixedSeed;
    private Color[] _stoneColorCache=[];
    private Color StonePaletteColor(GridPosition tile)
    {
        if(!ReferenceEquals(_stoneColorCacheWorld,_world) || _stoneColorCachePalette!=_world.StoneColor ||
            _stoneColorCacheSeed!=_world.Seed ||
            _world.StoneColor is StonePalette.Mixed && _stoneColorCacheMixedSeed!=_world.MixedStoneSeed)
        {
            _stoneColorCacheWorld=_world;_stoneColorCachePalette=_world.StoneColor;_stoneColorCacheSeed=_world.Seed;
            _stoneColorCacheMixedSeed=_world.MixedStoneSeed;
            var count=checked(_world.Width*_world.Height);
            if(_stoneColorCache.Length!=count)_stoneColorCache=new Color[count];
            else Array.Clear(_stoneColorCache);
        }
        var index=tile.Y*_world.Width+tile.X;
        if(_stoneColorCache[index].A==0)
        {
            var color=StoneColors.Sample(_world,tile);
            _stoneColorCache[index]=new Color(color.R,color.G,color.B);
        }
        return _stoneColorCache[index];
    }

    private static Color GetStoneColor(Terrain terrain) => terrain switch
    {
        Terrain.Beach => new Color(132, 129, 122),
        _ => new Color(104, 101, 96),
    };

    private static Color GetOceanColor(TemperatureBand temperatureBand)
    {
        var brightness = temperatureBand switch
        {
            TemperatureBand.Freezing => 0.90f,
            TemperatureBand.Cold => 0.95f,
            TemperatureBand.Hot => 1.06f,
            _ => 1f,
        };
        return ScaleColor(OceanWaterColor, brightness);
    }

    private static Color GetBeachColor(TemperatureBand temperatureBand) => temperatureBand switch
    {
        TemperatureBand.Freezing => new Color(220, 224, 214),
        TemperatureBand.Cold => new Color(204, 198, 169),
        TemperatureBand.Hot => new Color(226, 181, 103),
        _ => new Color(215, 195, 135),
    };

    private static Color GetBiomeLandColor(Biome biome) => biome switch
    {
        Biome.IrradiatedWasteland => new Color(123,125,73),
        Biome.Arctic => new Color(224, 233, 232),
        Biome.Tundra => new Color(137, 147, 124),
        Biome.Taiga => new Color(51, 92, 68),
        Biome.Bog => new Color(65, 82, 70),
        Biome.Grassland => new Color(112, 145, 68),
        Biome.Forest => new Color(42, 112, 62),
        Biome.Swamp => new Color(35, 91, 67),
        Biome.Desert => new Color(205, 181, 136),
        Biome.Savannah => new Color(164, 153, 76),
        Biome.Arid => new Color(193, 161, 109),
        Biome.Jungle => new Color(25, 105, 53),
        Biome.Lake => new Color(44, 150, 176),
        Biome.FrozenLake => new Color(224, 233, 232),
        _ => new Color(110, 110, 100),
    };

    private static Color ScaleColor(Color color, float brightness) => new(
        Math.Clamp((int)MathF.Round(color.R * brightness), 0, 255),
        Math.Clamp((int)MathF.Round(color.G * brightness), 0, 255),
        Math.Clamp((int)MathF.Round(color.B * brightness), 0, 255));

    private static Color GetDamageFlashColor(CritterSnapshot critter) =>
        critter.IsRadiationDamageFlashing || critter.IsAtmosphereDamageFlashing ? new Color(70,255,30) :
        critter.IsSicknessDamageFlashing ? Color.LightGreen : Color.Red;

    private static Color GetCritterColor(CritterSnapshot critter) =>
        critter.IsDamageFlashing ? GetDamageFlashColor(critter) :
        critter.Species is CritterSpecies.UndeadApe ? GetCritterColor(critter.Species) :
        critter.Plague switch
        {
            PlagueKind.Plague or PlagueKind.Mega => new Color(205, 195, 55),
            PlagueKind.Zombie => new Color(170, 85, 190),
            PlagueKind.Vampire => new Color(160, 75, 85),
            _ when critter.IsColonist => new Color(215, 180, 65),
            _ => GetCritterColor(critter.Species),
        };

    private static Color GetCritterColor(CritterSpecies species) => species switch
    {
        CritterSpecies.Custodian => new Color(190, 220, 235),
        CritterSpecies.Plankton => new Color(160, 255, 180),
        CritterSpecies.Jellyfish => new Color(180, 160, 240),
        CritterSpecies.Worm => new Color(210, 105, 145),
        CritterSpecies.EarthWorm => new Color(160, 105, 88),
        CritterSpecies.Sandworm => new Color(182, 137, 88),
        CritterSpecies.Trilobite => new Color(135, 92, 55),
        CritterSpecies.SeaScorpion => new Color(190, 145, 105),
        CritterSpecies.MegaSpider => new Color(80, 55, 45),
        CritterSpecies.Nautilus => new Color(205, 185, 140),
        CritterSpecies.Squid => new Color(165, 70, 145),
        CritterSpecies.SquidEgg => new Color(225, 185, 230),
        CritterSpecies.Fish => new Color(80, 220, 235),
        CritterSpecies.Newt => new Color(245, 145, 55),
        CritterSpecies.Snail => new Color(170, 150, 105),
        CritterSpecies.MegaSlug => new Color(145, 160, 95),
        CritterSpecies.MegaToad => new Color(90, 155, 65),
        CritterSpecies.Therapsid => new Color(214, 242, 162),
        CritterSpecies.Monkey => new Color(190, 135, 85),
        CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack => new Color(125, 95, 70),
        CritterSpecies.ApeTrader => new Color(180, 140, 75),
        CritterSpecies.ApeTraderSailor => new Color(75, 155, 180),
        CritterSpecies.ApeSailor => new Color(75, 115, 155),
        CritterSpecies.ApeWarrior => new Color(155, 65, 55),
        CritterSpecies.ApeScholar => new Color(150, 85, 185),
        CritterSpecies.ApeKing or CritterSpecies.ApeQueen => new Color(230, 195, 65),
        CritterSpecies.ApeBishop => new Color(190, 150, 215),
        CritterSpecies.ApeRoyalGuard => new Color(130, 90, 200),
        CritterSpecies.ApeChieftain => new Color(195, 105, 45),
        CritterSpecies.UndeadApe => new Color(95, 190, 100),
        CritterSpecies.Lich => new Color(160, 100, 210),
        CritterSpecies.UndeadWarrior => new Color(110, 165, 100),
        CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadBeast => new Color(110, 165, 100),
        CritterSpecies.ApeLudditePriest => new Color(80, 165, 65),
        CritterSpecies.ApeBomber => new Color(130, 165, 50),
        CritterSpecies.Vampire => new Color(170, 90, 105),
        CritterSpecies.Deer => new Color(181, 133, 82),
        CritterSpecies.Goat => new Color(191, 181, 156),
        CritterSpecies.Elk => new Color(112, 78, 48),
        CritterSpecies.Gazelle => new Color(220, 175, 95),
        CritterSpecies.Wolf or CritterSpecies.Dog => new Color(125, 130, 135),
        CritterSpecies.Crab => new Color(255, 80, 80),
        CritterSpecies.ToothedWhale => new Color(58, 92, 120),
        CritterSpecies.BaleenWhale => new Color(105, 135, 155),
        _ => Color.Magenta,
    };

    private static readonly Color OceanWaterColor = new(34, 104, 176);

    private Color WaterSurfaceColor(GridPosition tile) =>
        _world.GetSurfaceWater(tile) is SurfaceWaterKind.FreshwaterLake
            ? GetSurfaceWaterColor(SurfaceWaterKind.FreshwaterLake)
            : OceanWaterColor;

    private static Color GetSurfaceWaterColor(SurfaceWaterKind water) => water switch
    {
        SurfaceWaterKind.River => new Color(44, 158, 180),
        SurfaceWaterKind.FreshwaterLake => new Color(44, 150, 176),
        _ => Color.Magenta,
    };

    private string GetToolHint(WorldTool tool) => tool switch
    {
        WorldTool.ScreenShot => ScreenShotHint,
        WorldTool.WorldSettings => "Click to open world settings; drag title to move",
        WorldTool.MarketHistory => "Select to open/close market history; click village names to focus",
        WorldTool.PopulationChart => "Select to open population; [ / click title: cycle",
        WorldTool.SpecialView or WorldTool.NormalView or WorldTool.TemperatureView or WorldTool.ElevationView or WorldTool.MoistureView or WorldTool.NutrientView or WorldTool.EconomyView =>
            "F / L: next view; R: previous",
        WorldTool.Elevation => $"L raise; R lower; -/= {_terrainMagnitudeIndex / 10f:0.0}",
        WorldTool.Smoothing => $"L smooth; -/= {_terrainMagnitudeIndex / 10f:0.0}",
        WorldTool.SeaLevel => _world.HasOceans
            ? $"L raise; R lower   {_world.SeaLevel:+0.00;-0.00;0.00}"
            : $"No oceans   {_world.SeaLevel:+0.00;-0.00;0.00}",
        WorldTool.OceanSeed => "L move seed; R add seed",
        WorldTool.Temperature => $"L warmer; R cooler   {_world.GlobalTemperatureOffset:+0.00;-0.00;0.00}",
        WorldTool.Moisture => $"L wetter; R drier   {_world.MoistureLevel}",
        WorldTool.EvolutionChance =>
            $"L +0.5%; R -0.5%   {_world.EvolutionChancePercent:0.0}%",
        WorldTool.Sentience => $"L on; R off   {(_world.SentienceEnabled ? "On" : "Off")}",
        WorldTool.Atmosphere => $"L thicker / R thinner   {_world.Atmosphere}",
        WorldTool.DayNightCycle => $"L on; R off   {(_dayNightCycleEnabled ? "On" : "Off")} (3D, " +
            $"{DayNightCycleSeconds3D / 60} sim min)",
        WorldTool.Seasons => _world.IsRingHabitat || _world.Body is WorldBody.Nexus
            ? "Fixed climate"
            : "L on; R off",
        WorldTool.Life => $"L/R life level   {_world.LifeLevel}",
        WorldTool.Volcano => $"L spawn vent   {_world.VolcanoCount}",
        WorldTool.Comet => $"L launch comet; -/= {_cometMagnitudeIndex / 10f:0.0}",
        WorldTool.Meteor => $"L launch meteor; -/= {_meteorMagnitudeIndex / 10f:0.0}",
        WorldTool.Tsunami => $"L ocean; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.WatershedShift => "L reroute river",
        WorldTool.Evolve => "L evolve; R devolve",
        WorldTool.Plague => "L infect ape",
        WorldTool.Blight => "L blight crop farm (spreads; lasts one year)",
        WorldTool.MegaPlague => "L infect living ape (no immunity)",
        WorldTool.ZombiePlague => "L infect ape",
        WorldTool.VampirePlague => "L infect ape (non-contagious; vampire on death)",
        WorldTool.NaturalEvents => "L on; R off",
        WorldTool.Anarchy => _anarchyToolStatus,
        WorldTool.River => $"L add; R remove   {_world.RiverCount}",
        WorldTool.Plankton => "L spawn: ocean",
        WorldTool.Jellyfish => "L spawn: water",
        WorldTool.Fish => "L spawn: water",
        WorldTool.Worm => "L spawn: ocean / shallows",
        WorldTool.EarthWorm => "L spawn: soil; feeds in swamp / bog / jungle",
        WorldTool.Sandworm => "L spawn: two adjacent empty desert tiles",
        WorldTool.Trilobite => "L spawn: ocean / shallows",
        WorldTool.SeaScorpion => "L spawn: water / beach",
        WorldTool.MegaSpider => "L spawn: land / shallows",
        WorldTool.Nautilus => "L spawn: water",
        WorldTool.Squid => "L spawn: water",
        WorldTool.SquidEgg => "L spawn egg",
        WorldTool.Newt => "L spawn: amphibious",
        WorldTool.Snail => "L spawn: wetlands / freshwater",
        WorldTool.MegaSlug => "L spawn: swamp / jungle / bog / forest",
        WorldTool.MegaToad => "L spawn: land / shallows",
        WorldTool.Therapsid => "L spawn: land",
        WorldTool.Monkey => "L spawn: land / jungle",
        WorldTool.Ape => "L spawn: land",
        WorldTool.Deer => "L spawn: grass / forest / savannah",
        WorldTool.Goat => "L spawn: grass / mountains",
        WorldTool.Elk => "L spawn: grass / tundra / taiga",
        WorldTool.Gazelle => "L spawn: grass / savannah / arid / desert",
        WorldTool.Wolf => "L spawn: land",
        WorldTool.Dog => "L spawn: joins nearest village; otherwise wolf",
        WorldTool.Lich => "L spawn: raises apes; crosses water slowly",
        WorldTool.UndeadWarrior => "L spawn: hunts all apes; no metabolism",
        WorldTool.Crab => "L spawn: coast / land",
        WorldTool.ToothedWhale => "L spawn: ocean",
        WorldTool.BaleenWhale => "L spawn: ocean",
        WorldTool.WolfDen => "L place; R remove",
        WorldTool.Necropolis => "L spawn necropolis, lich + 4 guards; R remove building",
        WorldTool.Teleporter => "L place; R remove",
        WorldTool.Stone => "L place; R clear",
        WorldTool.Lava => "L add; R clear",
        WorldTool.JumpStart => "L seed plankton",
        WorldTool.Laser => $"{LaserModes[_laserPowerIndex].Name} | Hold L: melt | R: cycle mode",
        WorldTool.Nuke => $"L: {(_nukeBombMode?"drop bomb":"launch locked missile")} / R: mode / +/-: {_nukeMegatons} Mt",
        WorldTool.RocketPod => "Hold L: rapid unguided rockets (10/sec)",
        WorldTool.GuidedMissiles => _guidedMissileFollowsCursor
            ? "Cursor follow | Hold L: fire | R: tile lock"
            : "Clicked tile lock | Hold L: fire | R: cursor follow",
        WorldTool.AntiMaterielRifle => _rifleCooldownRemaining > 0
            ? $"Reloading {_rifleCooldownRemaining:0.0}s" : "L fire: single-tile hit, no shockwave",
        WorldTool.Teleport => IsWalkingCamera ? "L teleport to crosshair tile" : "L teleport to tile",
        WorldTool.PickUp => _pickUpToolStatus,
        WorldTool.AltSprite => _altSpriteToolStatus,
        WorldTool.CommandSettlement => "L command a village or critter / End to leave",
        WorldTool.MassTeleport => $"L expanding teleport pulse; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.RaiseUndead => $"L raise ruins; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Banish => $"L send to other worlds; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Fear => $"L fear for 1 min; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Rage => $"L rage for 2 min; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Resurrect => $"L restore life and biome; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Cure => $"L cure sickness and restore undead; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.VanquishUndead => $"L destroy undead; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.FlashFreeze => $"L freeze for 1 min; thaw kills; -/= {_eventMagnitudeIndex / 10f:0.0}",
        WorldTool.Lightning => "L strike lightning anywhere; leaves cooling lava",
        WorldTool.Colonist => _colonistToolStatus,
        WorldTool.LudditeCulture => $"10W; {_cultureToolStatus}",
        WorldTool.MonarchyCulture => $"10W; {_monarchyToolStatus}",
        WorldTool.War or WorldTool.BloodWar or WorldTool.NuclearWar => _warToolStatus,
        WorldTool.CivilWar => "L village: start civil war / village at war: stop",
        WorldTool.ApeVillage => "L place village with 2 apes",
        WorldTool.Road => _roadToolStatus,
        WorldTool.Farm => "L place biome farm beside village buildings",
        WorldTool.Market => "L place: one per village; needs road or harbor route",
        WorldTool.LumberCamp or WorldTool.Harbor or WorldTool.ResidentialDistrict or
            WorldTool.MilitaryDistrict or WorldTool.Library => "L place beside village buildings",
        WorldTool.BarbarianApeVillage => "L place barbarian village with 2 apes",
        WorldTool.Inspect => _inspectedCritterId.IsValid
            ? "Following; R clear"
            : "L follow; R clear",
        _ => string.Empty,
    };

    private static string GetToolName(WorldTool tool) => tool switch
    {
        WorldTool.Worm => "Sea Worm",
        WorldTool.EarthWorm => "Earth Worm",
        WorldTool.ScreenShot => "Screen Shot",
        WorldTool.WorldSettings => "World Tools",
        WorldTool.SeaLevel => "Sea Level",
        WorldTool.OceanSeed => "Ocean Seed",
        WorldTool.EvolutionChance => "Evolution Chance",
        WorldTool.SpecialView => "Special View",
        WorldTool.MarketHistory => "Market History",
        WorldTool.PopulationChart => "Population Chart",
        WorldTool.NormalView => "Normal View",
        WorldTool.TemperatureView => "Temperature View",
        WorldTool.ElevationView => "Elevation View",
        WorldTool.MoistureView => "Moisture View",
        WorldTool.NutrientView => "Nutrient View",
        WorldTool.EconomyView => "Economy View",
        WorldTool.DayNightCycle => "Day/night cycle",
        WorldTool.War => "War",
        WorldTool.BloodWar => "Blood War",
        WorldTool.NuclearWar => "Nuclear War",
        WorldTool.CivilWar => "Civil War",
        WorldTool.Anarchy => "Anarchy",
        WorldTool.Colonist => "Settler",
        WorldTool.ApeVillage => "Ape Village",
        WorldTool.LumberCamp => "Lumber Camp",
        WorldTool.ResidentialDistrict => "Residential District",
        WorldTool.MilitaryDistrict => "Military District",
        WorldTool.BarbarianApeVillage => "Barbarian Ape Village",
        WorldTool.JumpStart => "Jump Start",
        WorldTool.PickUp => "Pick Up",
        WorldTool.AltSprite => "Alt Sprite",
        WorldTool.CommandSettlement => "Command",
        WorldTool.MassTeleport => "Mass Teleport",
        WorldTool.RaiseUndead => "Raise Undead",
        WorldTool.Banish => "Banish",
        WorldTool.Rage => "Rage",
        WorldTool.Fear => "Fear",
        WorldTool.Resurrect => "Resurrect",
        WorldTool.Cure => "Cure",
        WorldTool.VanquishUndead => "Vanquish Undead",
        WorldTool.FlashFreeze => "Flash Freeze",
        WorldTool.Laser => "Laser",
        WorldTool.Atmosphere => "Atmosphere",
        WorldTool.GeothermalHeater => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.GeothermalHeater),
        WorldTool.HeatExtractor => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.HeatExtractor),
        WorldTool.FieldGenerator => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.FieldGenerator),
        WorldTool.FieldDampener => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.FieldDampener),
        WorldTool.AtmosphereGenerator => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.AtmosphereGenerator),
        WorldTool.AtmosphericScrubber => SimulationWorld.TerraformBuildingName(TerraformBuildingKind.AtmosphericScrubber),
        WorldTool.Terraformer => "Terraformer",
        WorldTool.Nuke => "Nuke",
        WorldTool.RocketPod => "Rocket Pod",
        WorldTool.GuidedMissiles => "Guided Missiles",
        WorldTool.AntiMaterielRifle => "Anti-Materiel Rifle",
        WorldTool.MegaPlague => "Mega Plague",
        WorldTool.ZombiePlague => "Zombie Plague",
        WorldTool.VampirePlague => "Vampire Plague",
        WorldTool.LudditeCulture => "Luddite Culture",
        WorldTool.MonarchyCulture => "Monarchy Culture",
        _ => tool.ToString(),
    };

    private static string GetToolCategoryName(ToolCategory category) => category switch
    {
        ToolCategory.WorldTools => "WORLD TOOLS",
        ToolCategory.TerrainTools => "TERRAIN TOOLS",
        ToolCategory.CritterTools => "CRITTER TOOLS",
        ToolCategory.BuildingTools => "BUILDING TOOLS",
        ToolCategory.Culture => "CULTURE",
        ToolCategory.Plagues => "PLAGUES",
        ToolCategory.Events => "EVENTS",
        ToolCategory.Weapons => "WEAPONS",
        ToolCategory.Other => "OTHER",
        _ => category.ToString().ToUpperInvariant(),
    };

    private enum ToolCategory
    {
        WorldTools,
        TerrainTools,
        CritterTools,
        BuildingTools,
        Events,
        Other,
        Culture,
        Plagues,
        Weapons,
        Magic,
    }

    private enum WorldTool
    {
        WorldSettings,
        SpecialView,
        MarketHistory,
        PopulationChart,
        NormalView,
        TemperatureView,
        ElevationView,
        MoistureView,
        NutrientView,
        EconomyView,
        Elevation,
        Smoothing,
        SeaLevel,
        OceanSeed,
        Temperature,
        Moisture,
        EvolutionChance,
        Sentience,
        Seasons,
        DayNightCycle,
        Life,
        Volcano,
        Meteor,
        Tsunami,
        WatershedShift,
        Evolve,
        NaturalEvents,
        River,
        Plankton,
        Jellyfish,
        Worm,
        Trilobite,
        SeaScorpion,
        MegaSpider,
        Nautilus,
        Squid,
        SquidEgg,
        Fish,
        Newt,
        Snail,
        MegaSlug,
        MegaToad,
        Therapsid,
        Monkey,
        Ape,
        Deer,
        Goat,
        Elk,
        Gazelle,
        Wolf,
        Dog,
        Lich,
        UndeadWarrior,
        Crab,
        ToothedWhale,
        BaleenWhale,
        WolfDen,
        Necropolis,
        Teleporter,
        Stone,
        Lava,
        JumpStart,
        Colonist,
        ApeVillage,
        BarbarianApeVillage,
        Farm,
        LumberCamp,
        Market,
        Harbor,
        ResidentialDistrict,
        MilitaryDistrict,
        Library,
        Road,
        Inspect,
        PickUp,
        Teleport,
        MassTeleport,
        RaiseUndead,
        Banish,
        Rage,
        Fear,
        Resurrect,
        Cure,
        VanquishUndead,
        FlashFreeze,
        Lightning,
        AntiMaterielRifle,
        Atmosphere,
        GeothermalHeater, HeatExtractor, FieldGenerator, FieldDampener, AtmosphereGenerator, AtmosphericScrubber, Terraformer,
        GuidedMissiles,
        Nuke,
        RocketPod,
        Laser,
        Plague,
        ZombiePlague,
        VampirePlague,
        Blight,
        War,
        BloodWar,
        NuclearWar,
        CivilWar,
        Anarchy,
        LudditeCulture,
        MonarchyCulture,
        Sandworm,
        ScreenShot,
        MegaPlague,
        Custodian,
        AltSprite,
        Comet,
        CommandSettlement,
        EarthWorm,
    }
}



