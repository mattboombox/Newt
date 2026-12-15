using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static WorldMapType RandomWorldType(Random random,IReadOnlyList<WorldMapType> types)
    {
        // Earth and Mars are uncommon compared with procedural world types.
        static int Weight(WorldMapType type)=>type is WorldMapType.Earth or WorldMapType.Mars?1:5;
        var roll=random.Next(types.Sum(Weight));
        foreach(var type in types){roll-=Weight(type);if(roll<0)return type;}
        return types[^1];
    }

    private static readonly WorldMapShape[] NaturalMegastructures=
        [WorldMapShape.RingWorld,WorldMapShape.ONeillCylinder,WorldMapShape.Nexus];

    private static (WorldMapShape Shape, WorldMapType Type)[] StartingWorldChoices(
        Random random, WorldMapShape startingShape, WorldMapType startingType, int[]? orbitSlots=null)
    {
        var count=orbitSlots?.Length ?? 5;
        var choices = new (WorldMapShape Shape, WorldMapType Type)[count];
        choices[1] = (startingShape, startingType);
        // Preserve the single-megastructure roll independently of the world count.
        var otherSlots=Enumerable.Range(0,count).Where(slot=>slot!=1).ToArray();
        var megaSlot=NaturalMegastructures.Contains(startingShape)?1:
            random.Next(9)<4?otherSlots[random.Next(otherSlots.Length)]:-1;
        var megaShape=megaSlot==1?startingShape:NaturalMegastructures[random.Next(NaturalMegastructures.Length)];
        var boardSlots=otherSlots.Where(slot=>slot!=megaSlot).ToArray();
        var boardSlot=startingShape is WorldMapShape.Board?1:
            boardSlots.Length>0 && random.Next(10)==0?boardSlots[random.Next(boardSlots.Length)]:-1;
        var allowGiants=random.Next(20)!=0; // Rare systems have no giants.
        var used = new List<(WorldMapShape Shape, WorldMapType Type)> { choices[1] };
        foreach (var slot in otherSlots)
        {
            var shape=slot==megaSlot?megaShape:slot==boardSlot?WorldMapShape.Board:WorldMapShape.Planetoid;
            var types = GetMenuMapTypes(shape)
                .Where(type => !WorldGenerator.IsGiantType(type) && type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon))
                .Where(type => type is not (WorldMapType.Earth or WorldMapType.Mars) || used.All(world => world.Type != type))
                .ToArray();
            // Procedural types may repeat, rather than forcing Earth and Mars
            // into every system merely to keep all layouts unique.
            choices[slot] = (shape, allowGiants && shape is WorldMapShape.Planetoid && (orbitSlots?[slot]??slot)>=2 && random.Next(4)==0 ? WorldMapType.GasGiant : RandomWorldType(random,types));
            used.Add(choices[slot]);
        }
        if(allowGiants && !choices.Any(world=>WorldGenerator.IsGiantType(world.Type)))
        {
            var eligible=otherSlots.Where(slot=>(orbitSlots?[slot]??slot)>=2).ToArray();
            var planets=eligible.Where(slot=>choices[slot].Shape is WorldMapShape.Planetoid).ToArray();
            var candidates=planets.Length>0?planets:eligible;
            if(candidates.Length>0)
                choices[candidates[random.Next(candidates.Length)]]=(WorldMapShape.Planetoid,WorldMapType.GasGiant);
        }
        return choices;
    }

    private bool NeedsEngineeredStarter=>SystemStarSettings.RequiresEngineeredStarter(_systemStarType,_systemBinary,_systemCompanionType);
    private static WorldMapShape RandomStartingShape(Random random,bool forceMegastructure=false)=>forceMegastructure || random.Next(10)==0
        ?NaturalMegastructures[random.Next(NaturalMegastructures.Length)]:WorldMapShape.Planetoid;
    private int[] StartingWorldSlots(Random random)
    {
        var slots=Enumerable.Range(0,SystemOrbitCount).Where(slot=>slot!=SystemStarterSlot && SystemOrbitAvailable(slot))
            .OrderBy(_=>random.Next()).Take(StartingWorldCount-1).ToList();
        slots.Insert(1,SystemStarterSlot);return slots.ToArray();
    }

    private void SelectStartingWorld()
    {
        StartingWorldCount=Random.Shared.Next(4,8);
        _systemActiveSlot=SystemStarterSlot;
        _mapShape=NeedsEngineeredStarter?WorldMapShape.ONeillCylinder:RandomStartingShape(Random.Shared);
        var types=GetMenuMapTypes(_mapShape)
            .Where(type=>type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon or WorldMapType.Marble or WorldMapType.GasGiant or WorldMapType.IceGiant)).ToArray();
        _mapType=RandomWorldType(Random.Shared,types);
        _preset=StandardSystemPreset(_mapShape);
        _generationTemperature=NeedsEngineeredStarter?TemperatureBand.Temperate:SystemOrbitTemperature(SystemStarterSlot);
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
        StartingWorldEnvironment.Atmosphere(random, starter);

    private static MagneticShielding StartingShielding(Random random,bool starter) =>
        StartingWorldEnvironment.Shielding(random, starter);

    private static TemperatureBand GeneratedWorldTemperature(Random random,WorldMapShape shape,TemperatureBand orbit) =>
        shape is WorldMapShape.ONeillCylinder
            ? new[]{TemperatureBand.Cold,TemperatureBand.Temperate,TemperatureBand.Hot}[random.Next(3)]
            : orbit;

    private void RandomizeStartingClimate(bool starter = true)
    {
        _generationTemperature=starter?NeedsEngineeredStarter?TemperatureBand.Temperate:SystemOrbitTemperature(SystemStarterSlot):GeneratedWorldTemperature(Random.Shared,_mapShape,_generationTemperature);
        _generationStoneColor=null;_generationAtmosphereColor=null;_generationMixedStoneSeed=null;
        (_generationSeasonsEnabled, _generationUniformClimate) = StartingClimate(Random.Shared, _mapShape);
        _generationAtmosphere = StartingAtmosphere(Random.Shared,starter);
        var effectiveTemperature = AtmosphereSettings.WarmedTemperature(
            _generationTemperature, _generationAtmosphere, SetupOrbitalColdLevels);
        _generationMoisture = StartingWorldEnvironment.Moisture(Random.Shared, starter, effectiveTemperature);
        _generationLifeLevel=StartingWorldEnvironment.Life(Random.Shared,starter,_generationAtmosphere);
        _generationShielding=StartingShielding(Random.Shared,starter);
    }

    private void RegenerateSystem()
    {
        if(_systemGenerationSteps is not null)return;
        _systemGenerationSteps=RegenerateSystemStages().GetEnumerator();
        _systemGenerationStep=0;
        _systemGenerationLabel="Preparing system";
        _systemGenerationNeedsDraw=true;
        _systemGenerationFinished=false;
        _accumulator=TimeSpan.Zero;
        IsMouseVisible=true;
    }

    private IEnumerable<string> RegenerateSystemStages()
    {
        (_systemStarType,_systemBinary,_systemCompanionType)=SystemStarSettings.RandomConfiguration(Random.Shared);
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
        _playerView = PlayerView.FreeCamera;
        SelectStartingWorld();
        _seed = CreateRandomSeed();
        RandomizeStartingClimate();
        yield return $"Generating world 1 / {StartingWorldCount} - {GetMapShapeName(_mapShape)}";
        GenerateWorld();
        foreach(var stage in PopulateStartingSystemStages())yield return stage;
        ResetSystemWorldCamera();
        _systemViewOpen = true;
        _systemSelectedSlot = -1;
        _systemTransition = 1;
        _systemOrbitLineFade = 1;
        _systemCameraZoom = 1f;
        _systemCameraYaw = 0;
        _systemCameraPitch = 1.05f;
        _waitingForInputRelease = true;
        IsMouseVisible = true;
    }

    private void PopulateStartingSystem()
    {
        foreach(var stage in PopulateStartingSystemStages()) { }
    }

    private IEnumerable<string> PopulateStartingSystemStages()
    {
        var orbitSlots=StartingWorldSlots(Random.Shared);
        var choices = StartingWorldChoices(Random.Shared, _mapShape, _mapType,orbitSlots);
        var hasSmallPlanetoid = _mapShape is WorldMapShape.Planetoid && _preset == WorldPreset.PlanetoidSmall;
        StoreSystemWorld();
        yield return $"Capturing world 1 / {StartingWorldCount}";
        CaptureSystemDeparture(new GameTime());
        var completedWorlds=1;
        foreach (var choice in Enumerable.Range(0,StartingWorldCount).Where(index => index != 1))
        {
            var slot=orbitSlots[choice];
            (_mapShape, _mapType) = choices[choice];
            _preset = WorldGenerator.IsGiantType(_mapType)?(Random.Shared.Next(2)==0?WorldPreset.PlanetoidLarge:WorldPreset.PlanetoidHuge):_mapShape is WorldMapShape.Planetoid && hasSmallPlanetoid
                ? WorldPreset.PlanetoidStandard : StartingSystemPreset(Random.Shared, _mapShape);
            if (_mapShape is WorldMapShape.Planetoid && _preset == WorldPreset.PlanetoidSmall)
                hasSmallPlanetoid = true;
            _seed = CreateRandomSeed();
            _systemActiveSlot = slot;
            _generationTemperature = SystemOrbitTemperature(slot);
            RandomizeStartingClimate(starter: false);
            if(WorldGenerator.IsGiantType(_mapType))
            {
                _generationAtmosphere=AtmosphereKind.Thick;_generationShielding=MagneticShielding.Strong;
                _generationLifeLevel=LifeLevel.Sterile;_generationMoisture=WorldMoisture.None;
            }
            yield return $"Generating world {completedWorlds+1} / {StartingWorldCount} - {GetMapShapeName(_mapShape)}";
            GenerateWorld();
            StoreSystemWorld();
            yield return $"Capturing world {completedWorlds+1} / {StartingWorldCount}";
            CaptureSystemDeparture(new GameTime());
            completedWorlds++;
        }
        yield return "Finishing system";
        EnterSystemWorld(SystemStarterSlot);
        _generationSeasonsEnabled = _world.SeasonsEnabled;
        _generationUniformClimate = _world.UniformClimateTemperature is not null;
        _generationTemperature = _world.ConfiguredTemperature;
        _generationMoisture=_world.MoistureLevel;
        _generationAtmosphere = _world.Atmosphere;
        _generationShielding=_world.Shielding;
        _generationStoneColor=_world.StoneColor;
        _generationAtmosphereColor=_world.AtmosphereColor;
        _generationMixedStoneSeed=_world.MixedStoneSeed;
        _generationLifeLevel=_world.LifeLevel;
        _systemTransition = 1;
        _systemCapturePending = false;
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _seedText = _seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}

