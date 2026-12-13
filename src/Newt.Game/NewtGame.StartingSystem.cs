using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static WorldMapType RandomWorldType(Random random,IReadOnlyList<WorldMapType> types)
    {
        // Earth and Mars each have one fifth the weight of other world types.
        static int Weight(WorldMapType type)=>type is WorldMapType.Earth or WorldMapType.Mars?1:5;
        var roll=random.Next(types.Sum(Weight));
        foreach(var type in types){roll-=Weight(type);if(roll<0)return type;}
        return types[^1];
    }

    private static readonly WorldMapShape[] NaturalMegastructures=
        [WorldMapShape.RingWorld,WorldMapShape.ONeillCylinder,WorldMapShape.Nexus];

    private static (WorldMapShape Shape, WorldMapType Type)[] StartingWorldChoices(
        Random random, WorldMapShape startingShape, WorldMapType startingType)
    {
        var choices = new (WorldMapShape Shape, WorldMapType Type)[StartingWorldCount];
        choices[1] = (startingShape, startingType);
        // Half of natural systems have one megastructure, equally likely in each
        // of the five world positions. The starter has already taken its 10% roll.
        var otherSlots=Enumerable.Range(0,StartingWorldCount).Where(slot=>slot!=1).ToArray();
        var megaSlot=startingShape is not WorldMapShape.Planetoid?1:
            random.Next(9)<4?otherSlots[random.Next(otherSlots.Length)]:-1;
        var megaShape=megaSlot==1?startingShape:NaturalMegastructures[random.Next(NaturalMegastructures.Length)];
        var used = new List<(WorldMapShape Shape, WorldMapType Type)> { choices[1] };
        foreach (var slot in otherSlots)
        {
            var shape=slot==megaSlot?megaShape:WorldMapShape.Planetoid;
            var types = GetMenuMapTypes(shape)
                .Where(type => type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon))
                .Where(type => type is not (WorldMapType.Earth or WorldMapType.Mars) || used.All(world => world.Type != type))
                .ToArray();
            // Procedural types may repeat, rather than forcing Earth and Mars
            // into every five-planetoid system merely to keep all layouts unique.
            choices[slot] = (shape, RandomWorldType(random,types));
            used.Add(choices[slot]);
        }
        return choices;
    }

    private static WorldMapShape RandomStartingShape(Random random)=>random.Next(10)==0
        ?NaturalMegastructures[random.Next(NaturalMegastructures.Length)]:WorldMapShape.Planetoid;
    private static int[] StartingWorldSlots(Random random)
    {
        var slots=Enumerable.Range(0,SystemOrbitCount).Where(slot=>slot!=SystemStarterSlot)
            .OrderBy(_=>random.Next()).Take(StartingWorldCount-1).ToList();
        slots.Insert(1,SystemStarterSlot);return slots.ToArray();
    }

    private static WorldPreset StandardSystemPreset(WorldMapShape shape) => SystemSceneGeometry.StandardPreset(shape);

    private static WorldPreset StartingSystemPreset(Random random, WorldMapShape shape) =>
        shape is WorldMapShape.Board or WorldMapShape.Planetoid && random.Next(2) == 0
            ? shape is WorldMapShape.Planetoid ? WorldPreset.PlanetoidSmall : WorldPreset.Small
            : StandardSystemPreset(shape);

    private static (bool Seasons, bool Uniform) StartingClimate(Random random, WorldMapShape shape)
    {
        var choice = random.Next(2) == 0;
        return shape is WorldMapShape.Board or WorldMapShape.Planetoid ? (choice, false) : (false, false);
    }

    private static AtmosphereKind StartingAtmosphere(Random random, bool starter) =>
        starter ? AtmosphereKind.Normal : (AtmosphereKind)random.Next(Enum.GetValues<AtmosphereKind>().Length);

    private static LifeLevel StartingLife(Random random,bool starter)=>starter?LifeLevel.Complex:(LifeLevel)random.Next(3);

    private static MagneticShielding StartingShielding(Random random,bool starter) =>
        starter?MagneticShielding.Strong:(MagneticShielding)random.Next(Enum.GetValues<MagneticShielding>().Length);

    private static TemperatureBand GeneratedWorldTemperature(Random random,WorldMapShape shape,TemperatureBand orbit) =>
        shape is WorldMapShape.ONeillCylinder
            ? new[]{TemperatureBand.Cold,TemperatureBand.Temperate,TemperatureBand.Hot}[random.Next(3)]
            : orbit;

    private void RandomizeStartingClimate(bool starter = true)
    {
        _generationMoisture=starter?WorldMoisture.Normal:(WorldMoisture)Random.Shared.Next(4);
        _generationStoneColor=null;_generationMixedStoneSeed=null;
        (_generationSeasonsEnabled, _generationUniformClimate) = StartingClimate(Random.Shared, _mapShape);
        _generationAtmosphere = !starter && _mapType is WorldMapType.Mars ? AtmosphereKind.Trace : StartingAtmosphere(Random.Shared,starter);
        _generationLifeLevel=AtmosphereSettings.HasLiquidWater(_generationAtmosphere)?StartingLife(Random.Shared,starter):LifeLevel.Sterile;
        _generationShielding=StartingShielding(Random.Shared,starter);
        _generationTemperature=GeneratedWorldTemperature(Random.Shared,_mapShape,_generationTemperature);
    }

    private void RegenerateSystem()
    {
        _systemStarType=SystemStarType.Normal;
        _systemStarSelected=false;
        foreach (var saved in _systemWorlds) saved?.Preview?.Dispose();
        Array.Clear(_systemWorlds);
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _heldCritterId = default;
        _heldCritterWorld = null;
        _heldCritterSprite?.Dispose();
        _heldCritterSprite = null;
        _pickUpToolStatus = "L pick up a critter; click again to place";
        _skyWorldTargets.Clear();
        _skyWorldLastClickedSlot = _skyWorldTravelSlot = -1;
        _systemDepthOrder.Clear();
        _systemRenameSlot = _systemEditingSlot = _systemCreatingSlot = -1;
        _systemRenameText = "";
        _systemLastClickedSlot = -1;
        _systemLastClickSeconds = -1;
        _systemNextWorldNumber = 1;
        _systemOrbitSeconds = 0;
        for (var slot = 0; slot < _systemOrbitAngles.Length; slot++)
            _systemOrbitAngles[slot] = Random.Shared.NextSingle() * MathHelper.TwoPi;
        _setupMenuOpen = false;
        _systemVisitingSlot = -1;
        _systemVisitProgress = 0;
        _systemViewOpen = false;
        _systemActiveSlot = SystemStarterSlot;
        _playerView = PlayerView.FreeCamera;
        _mapShape = RandomStartingShape(Random.Shared);
        var types = GetMenuMapTypes(_mapShape)
            .Where(type => type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon)).ToArray();
        _mapType = RandomWorldType(Random.Shared,types);
        _preset = StartingSystemPreset(Random.Shared, _mapShape);
        _seed = CreateRandomSeed();
        _generationTemperature = TemperatureBand.Temperate;
        RandomizeStartingClimate();
        GenerateWorld();
        PopulateStartingSystem();
        ResetSystemWorldCamera();
        _systemViewOpen = true;
        _systemSelectedSlot = -1;
        _systemTransition = 1;
        _systemOrbitLineFade = 0;
        _systemCameraYaw = 0;
        _systemCameraPitch = 1.05f;
        _waitingForInputRelease = true;
        IsMouseVisible = true;
    }

    private void PopulateStartingSystem()
    {
        var choices = StartingWorldChoices(Random.Shared, _mapShape, _mapType);
        var orbitSlots=StartingWorldSlots(Random.Shared);
        var hasSmallPlanetoid = _mapShape is WorldMapShape.Planetoid && _preset == WorldPreset.PlanetoidSmall;
        StoreSystemWorld();
        CaptureSystemDeparture(new GameTime());
        foreach (var choice in Enumerable.Range(0,StartingWorldCount).Where(index => index != 1))
        {
            var slot=orbitSlots[choice];
            (_mapShape, _mapType) = choices[choice];
            _preset = _mapShape is WorldMapShape.Planetoid && hasSmallPlanetoid
                ? WorldPreset.PlanetoidStandard : StartingSystemPreset(Random.Shared, _mapShape);
            if (_mapShape is WorldMapShape.Planetoid && _preset == WorldPreset.PlanetoidSmall)
                hasSmallPlanetoid = true;
            _seed = CreateRandomSeed();
            RandomizeStartingClimate(starter: false);
            _generationTemperature = GeneratedWorldTemperature(Random.Shared,_mapShape,SystemOrbitTemperature(slot));
            _systemActiveSlot = slot;
            GenerateWorld();
            StoreSystemWorld();
            CaptureSystemDeparture(new GameTime());
        }
        EnterSystemWorld(SystemStarterSlot);
        _generationSeasonsEnabled = _world.SeasonsEnabled;
        _generationUniformClimate = _world.UniformClimateTemperature is not null;
        _generationTemperature = ConfiguredWorldTemperature(_world);
        _generationMoisture=_world.MoistureLevel;
        _generationAtmosphere = _world.Atmosphere;
        _generationShielding=_world.Shielding;
        _generationStoneColor=_world.StoneColor;
        _generationMixedStoneSeed=_world.MixedStoneSeed;
        _generationLifeLevel=_world.LifeLevel;
        _systemTransition = 1;
        _systemCapturePending = false;
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _seedText = _seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}

