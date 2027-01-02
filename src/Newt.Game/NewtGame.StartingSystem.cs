using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static WorldMapType RandomWorldType(Random random,IReadOnlyList<WorldMapType> types)
    {
        // Earth and Mars are uncommon compared with procedural world types.
        static int Weight(WorldMapType type)=>type is WorldMapType.Earth or WorldMapType.Mars?1:20;
        var roll=random.Next(types.Sum(Weight));
        foreach(var type in types){roll-=Weight(type);if(roll<0)return type;}
        return types[^1];
    }

    private static readonly WorldMapShape[] NaturalMegastructures=StartingWorldEnvironment.Megastructures;

    private static (WorldMapShape Shape, WorldMapType Type)[] StartingWorldChoices(
        Random random, WorldMapShape startingShape, WorldMapType startingType, int[]? orbitSlots=null, int temperateSlot=-1)
    {
        var count=orbitSlots?.Length ?? 5;
        var primaryIndex=StartingWorldEnvironment.PrimaryWorldIndex(count);
        var choices = new (WorldMapShape Shape, WorldMapType Type)[count];
        choices[primaryIndex] = (startingShape, startingType);
        // Preserve the single-megastructure roll independently of the world count.
        var otherSlots=Enumerable.Range(0,count).Where(slot=>slot!=primaryIndex).ToArray();
        var megaSlot=NaturalMegastructures.Contains(startingShape)?primaryIndex:
            otherSlots.Length>0 && random.Next(9)<4?otherSlots[random.Next(otherSlots.Length)]:-1;
        var megaShape=megaSlot==primaryIndex?startingShape:NaturalMegastructures[random.Next(NaturalMegastructures.Length)];
        var boardSlots=otherSlots.Where(slot=>slot!=megaSlot).ToArray();
        var boardSlot=startingShape is WorldMapShape.Board?primaryIndex:
            boardSlots.Length>0 && random.Next(10)==0?boardSlots[random.Next(boardSlots.Length)]:-1;
        var allowGiants=random.Next(20)!=0; // Rare systems have no giants.
        var used = new List<(WorldMapShape Shape, WorldMapType Type)> { choices[primaryIndex] };
        foreach (var slot in otherSlots)
        {
            var shape=slot==megaSlot?megaShape:slot==boardSlot?WorldMapShape.Board:WorldMapShape.Planetoid;
            var types = GetMenuMapTypes(shape)
                .Where(type => !WorldGenerator.IsGiantType(type) && type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon))
                .Where(type => type is not (WorldMapType.Earth or WorldMapType.Mars) || used.All(world => world.Type != type))
                .ToArray();
            // Procedural types may repeat, rather than forcing Earth and Mars
            // into every system merely to keep all layouts unique.
            choices[slot] = (shape, allowGiants && shape is WorldMapShape.Planetoid && ((orbitSlots?[slot]??slot)>=2 || (orbitSlots?[slot]??slot)==temperateSlot) && random.Next(4)==0 ? WorldMapType.GasGiant : RandomWorldType(random,types));
            used.Add(choices[slot]);
        }
        if(allowGiants && !choices.Any(world=>WorldGenerator.IsGiantType(world.Type)))
        {
            var eligible=otherSlots.Where(slot=>(orbitSlots?[slot]??slot)>=2 || (orbitSlots?[slot]??slot)==temperateSlot).ToArray();
            var planets=eligible.Where(slot=>choices[slot].Shape is WorldMapShape.Planetoid).ToArray();
            var candidates=planets.Length>0?planets:eligible;
            if(candidates.Length>0)
                choices[candidates[random.Next(candidates.Length)]]=(WorldMapShape.Planetoid,WorldMapType.GasGiant);
        }
        return choices;
    }

    private bool NeedsEngineeredStarter=>SystemStarSettings.RequiresEngineeredStarter(_systemStarType,_systemBinary,_systemCompanionType);
    private static WorldMapShape RandomStartingShape(Random random,bool forceMegastructure=false)=>
        StartingWorldEnvironment.Shape(random,forceMegastructure);
    private int[] StartingWorldSlots(Random random)
    {
        var slots=Enumerable.Range(0,SystemOrbitCount).Where(slot=>slot!=SystemStarterSlot && SystemOrbitAvailable(slot))
            .OrderBy(_=>random.Next()).Take(StartingWorldCount-1).ToList();
        var temperate=SystemStarSettings.TemperateSlot(_systemStarType,_systemBinary,_systemCompanionType);
        if(SystemHasStarter && temperate>=0 && temperate!=SystemStarterSlot && !slots.Contains(temperate))slots[^1]=temperate;
        slots.Insert(StartingWorldEnvironment.PrimaryWorldIndex(slots.Count+1),SystemStarterSlot);
        StartingWorldCount=slots.Count;
        return slots.ToArray();
    }

    private void SelectStartingWorld()
    {
        StartingWorldCount=StartingWorldEnvironment.WorldCount(Random.Shared,SystemHasStarter,
            SystemOrbitCount-SystemStarSettings.EngulfedOrbits(_systemStarType));
        if (!SystemHasStarter)
        {
            SelectUnprotectedSystemWorld();
            return;
        }
        var darkHost=SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType);
        _mapShape=RandomStartingShape(Random.Shared,NeedsEngineeredStarter && !darkHost);
        var platforms=StartingWorldEnvironment.StarterPlatforms(Random.Shared,_mapShape);
        if(NaturalMegastructures.Contains(_mapShape) || darkHost || platforms)
        {
            var slots=SystemStarSettings.ProtectedStarterSlots(_systemStarType,_systemBinary,_systemCompanionType);
            _systemStarterSlot=slots[Random.Shared.Next(slots.Length)];
        }
        else
        {
            var slots=SystemStarSettings.StarterSlots(_systemStarType,_systemBinary,_systemCompanionType);
            _systemStarterSlot=slots[Random.Shared.Next(slots.Length)];
        }
        _systemActiveSlot=SystemStarterSlot;
        var types=GetMenuMapTypes(_mapShape)
            .Where(type=>type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon or WorldMapType.Marble or WorldMapType.GasGiant or WorldMapType.IceGiant or WorldMapType.Earth or WorldMapType.Mars)).ToArray();
        _mapType=platforms?WorldMapType.GasGiant:RandomWorldType(Random.Shared,types);
        _preset=platforms?WorldPreset.PlanetoidLarge:StandardSystemPreset(_mapShape);
        _generationTemperature=StartingWorldEnvironment.StarterTemperature(Random.Shared,_mapShape,SystemOrbitTemperature(SystemStarterSlot));
    }

    private static WorldPreset StandardSystemPreset(WorldMapShape shape) => SystemSceneGeometry.StandardPreset(shape);

    private static WorldPreset StartingSystemPreset(Random random, WorldMapShape shape) =>
        NaturalMegastructures.Contains(shape)?StartingWorldEnvironment.MegastructurePreset(random,shape):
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

    private void RandomizeStartingClimate(bool starter = true)
    {
        _generationGasPlatforms=false;_generationPlatformMapType=WorldMapType.Continents;_generationPlatformSettings=null;
        _generationArtificialStarHeat=1;
        _generationArtificialStar=starter && SystemHasStarter && !WorldGenerator.IsGiantType(_mapType) && _mapShape is WorldMapShape.Planetoid &&
            SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType);
        starter &= SystemHasStarter;
        _generationTemperature=starter
            ? StartingWorldEnvironment.StarterTemperature(Random.Shared,_mapShape,SystemOrbitTemperature(SystemStarterSlot))
            : StartingWorldEnvironment.Temperature(_mapShape,_generationTemperature);
        _generationStoneColor=null;_generationAtmosphereColor=null;_generationMixedStoneSeed=null;
        (_generationSeasonsEnabled, _generationUniformClimate) = StartingClimate(Random.Shared, _mapShape);
        _generationAtmosphere = StartingAtmosphere(Random.Shared,starter);
        var effectiveTemperature = AtmosphereSettings.WarmedTemperature(
            _generationTemperature, _generationAtmosphere, SetupOrbitalColdLevels);
        _generationMoisture = StartingWorldEnvironment.Moisture(Random.Shared, starter, effectiveTemperature);
        _generationLifeLevel=StartingWorldEnvironment.Life(Random.Shared,starter,_generationAtmosphere,_generationMoisture);
        _generationShielding=StartingShielding(Random.Shared,starter);
        if(starter && WorldGenerator.IsGiantType(_mapType))PrepareStarterPlatforms(Random.Shared);
    }

    private void RegenerateSystem()=>BeginSystemRegeneration(visitStarter:false);
    private void BeginSystemRegeneration(bool visitStarter)
    {
        if(SettlementCommandActive)return;
        if(_systemGenerationSteps is not null)return;
        _systemGenerationVisitStarter=visitStarter;
        _systemGenerationPlayerView=_playerView;
        _systemGenerationCursorFree=_playerCursorFree;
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
        if(_galaxySystems is {} systems && _currentGalaxySystem==_galaxyHomeSystem)
            systems[_currentGalaxySystem].HasStarter=true;
        if(IsCentralGalaxySystem)
            (_systemStarType,_systemBinary,_systemCompanionType)=(SystemStarType.SupermassiveBlackHole,false,SystemStarType.RedDwarf);
        else if (!_galaxyGeneratingSystem)
            (_systemStarType,_systemBinary,_systemCompanionType)=SystemStarSettings.RandomConfiguration(Random.Shared);
        _systemStarSelected=false;
        // Moon slots disappear when the saved-world array returns to solar slots.
        // Clear references before the next loading-screen frame can draw them.
        _systemSelectedSlot=_systemFocusSlot=-1;
        _systemTransferCenter=null;_systemArrivalOverviewView=null;_systemOverviewRoll=0;
        _systemZoomInWheelUnits=0;
        _planetRingMeshes.Clear();
        _systemFocusCenter=Vector3.Zero;
        foreach (var saved in _systemWorlds) saved?.Preview?.Dispose();
        _systemWorlds=new SystemWorld?[SystemOrbitCount];
        RefreshSystemOrbitSpacing();
        _startingMoonCount=0;_creatingMoonParent=-1;
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        if (!_galaxyGeneratingSystem)
        {
            _heldCritterId = default;
            _heldCritterWorld = null;
            _heldCritterSprite?.Dispose();
            _heldCritterSprite = null;
        }
        _pickUpToolStatus = _heldCritterId.IsValid
            ? "Holding: energy protected; L place on an empty tile"
            : "L pick up a critter; click again to place";
        _skyWorldTargets.Clear();
        _skyStarTargets.Clear();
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
        yield return $"Generating world 1 / {GenerationWorldCount} - {GetMapShapeName(_mapShape)}";
        GenerateWorld();
        foreach(var stage in PopulateStartingSystemStages())yield return stage;
        ResetSystemWorldCamera();
        _systemViewOpen = true;
        _systemSelectedSlot = -1;
        _systemTransition = 1;
        _systemOrbitLineFade = 1;
        _systemCameraZoom = 1f;
        _systemFocusSlot=-1;_systemFocusCenter=Vector3.Zero;
        _systemCameraYaw = 0;
        _systemCameraPitch = 1.05f;
        if(_systemGenerationVisitStarter)
        {
            _playerView=_systemGenerationPlayerView;
            _playerCursorFree=_systemGenerationCursorFree;
            ResetSystemWorldCamera();
            if(IsWalkingCamera)
            {
                PlacePlayerOnMap3D();
                _firstPersonFlying=false;
            }
            _systemViewOpen=false;
            StoreSystemWorld();
        }
        _waitingForInputRelease = true;
        IsMouseVisible = _systemViewOpen || !IsWalkingCamera || _playerCursorFree;
    }

    private void PopulateStartingSystem()
    {
        foreach(var stage in PopulateStartingSystemStages()) { }
    }

    private IEnumerable<string> PopulateStartingSystemStages()=>PopulateStartingSystemStagesWithRandom(Random.Shared);

    private IEnumerable<string> PopulateStartingSystemStagesWithRandom(Random random)
    {
        var orbitSlots=StartingWorldSlots(random);
        var choices = StartingWorldChoices(random, _mapShape, _mapType,orbitSlots,SystemStarSettings.TemperateSlot(_systemStarType,_systemBinary,_systemCompanionType));
        var primaryIndex=StartingWorldEnvironment.PrimaryWorldIndex(choices.Length);
        var starterRoot=SystemStarterSlot;
        var starterOnPlatforms=SystemHasStarter && _world.FloatingPlatforms is not null;
        var starterOnTemperateGiant=SystemHasStarter && !starterOnPlatforms && _mapShape is WorldMapShape.Planetoid &&
            SystemOrbitTemperature(starterRoot) is TemperatureBand.Temperate && random.Next(4)==0;
        if(starterOnTemperateGiant)choices[primaryIndex]=(WorldMapShape.Planetoid,WorldMapType.GasGiant);
        var presets=new WorldPreset[choices.Length];presets[primaryIndex]=starterOnTemperateGiant?
            (random.Next(2)==0?WorldPreset.PlanetoidLarge:WorldPreset.PlanetoidHuge):_preset;
        var hasSmallPlanetoid=_mapShape is WorldMapShape.Planetoid && _preset==WorldPreset.PlanetoidSmall;
        foreach(var index in Enumerable.Range(0,choices.Length).Where(index=>index!=primaryIndex))
        {
            var choice=choices[index];
            presets[index]=WorldGenerator.IsGiantType(choice.Type)?(random.Next(2)==0?WorldPreset.PlanetoidLarge:WorldPreset.PlanetoidHuge):
                choice.Shape is WorldMapShape.Planetoid && hasSmallPlanetoid?WorldPreset.PlanetoidStandard:StartingSystemPreset(random,choice.Shape);
            if(choice.Shape is WorldMapShape.Planetoid && presets[index]==WorldPreset.PlanetoidSmall)hasSmallPlanetoid=true;
        }
        var standardSatellites=Enumerable.Range(0,choices.Length).Select(_=>MoonOrbitGeometry.StandardSatellites(random)).ToArray();
        var ringWorlds=Enumerable.Range(0,choices.Length).Select(index=>choices[index].Shape is WorldMapShape.Planetoid &&
            (presets[index]==WorldPreset.PlanetoidStandard?standardSatellites[index].Rings:
            MoonOrbitGeometry.GenerateRings(random,WorldGenerator.IsGiantType(choices[index].Type)))).ToArray();
        if(starterOnPlatforms)ringWorlds[primaryIndex]=false;
        var darkStarterStar=SystemHasStarter && !starterOnPlatforms && !starterOnTemperateGiant && choices[primaryIndex].Shape is WorldMapShape.Planetoid &&
            SystemStarSettings.IsDarkHost(_systemStarType,_systemBinary,_systemCompanionType);
        if(darkStarterStar)ringWorlds[primaryIndex]=false;
        var artificialStars=Enumerable.Range(0,choices.Length).Select(index=>index==primaryIndex && darkStarterStar ||
            StartingWorldEnvironment.ArtificialStar(random,choices[index].Shape,ringWorlds[index])).ToArray();
        if(starterOnPlatforms)artificialStars[primaryIndex]=false;
        var artificialStarHeat=artificialStars.Select(star=>star?random.Next(1,5):1).ToArray();
        var platformWorlds=Enumerable.Range(0,choices.Length).Select(index=>
            StartingWorldEnvironment.GasGiantPlatforms(random,WorldGenerator.IsGiantType(choices[index].Type),ringWorlds[index],artificialStars[index])).ToArray();
        if(starterOnPlatforms)platformWorlds[primaryIndex]=true;
        if(darkStarterStar)artificialStarHeat[primaryIndex]=1;
        var moonParents=Enumerable.Range(0,choices.Length).SelectMany(index=>
        {
            var capacity=MoonOrbitGeometry.Capacity(choices[index].Shape,presets[index]);
            if(capacity==0 || ringWorlds[index] && presets[index]==WorldPreset.PlanetoidStandard)return Enumerable.Empty<int>();
            var count=WorldGenerator.IsGiantType(choices[index].Type)?MoonOrbitGeometry.GiantMoonCount(random,capacity):
                presets[index]==WorldPreset.PlanetoidStandard?(standardSatellites[index].Moon?1:0):MoonOrbitGeometry.GenerateRockyMoon(random)?1:0;
            if(starterOnTemperateGiant && index==primaryIndex)count=Math.Max(1,count)-1;
            return Enumerable.Repeat(orbitSlots[index],count);
        }).ToArray();
        _startingMoonCount=moonParents.Length+(starterOnTemperateGiant?1:0);
        var safeMoonOrbits=SystemStarSettings.StarterSlots(_systemStarType,_systemBinary,_systemCompanionType);
        var starterMoonParent=!SystemHasStarter || starterOnPlatforms || starterOnTemperateGiant || NaturalMegastructures.Contains(choices[primaryIndex].Shape)?-1:MoonOrbitGeometry.ChooseStarterMoonParent(random,moonParents,safeMoonOrbits);
        StoreSystemWorld();
        if(starterOnTemperateGiant)
        {
            var moonSlot=ReserveMoonSlot();
            var starter=_systemWorlds[starterRoot]!;
            _systemWorlds[starterRoot]=null;_systemWorlds[moonSlot]=starter;
            starter.ParentSlot=starterRoot;starter.MoonOrder=0;starter.HasRings=false;
            _systemStarterSlot=_systemActiveSlot=moonSlot;
        }
        else
        {
            _systemWorlds[_systemActiveSlot]!.HasRings=ringWorlds[primaryIndex];
            _generationArtificialStar=artificialStars[primaryIndex];
            _generationArtificialStarHeat=artificialStarHeat[primaryIndex];
            if(_generationArtificialStar!=_world.HasArtificialStar || _generationArtificialStarHeat!=_world.ArtificialStarHeat)_world.ApplyEnvironmentSettings(SetupGenerationOptions());
        }
        if(platformWorlds[primaryIndex] && !starterOnTemperateGiant && !starterOnPlatforms)
        {PrepareNaturalPlatforms(random);GenerateWorld();StoreSystemWorld();}
        yield return $"Capturing world 1 / {GenerationWorldCount}";
        CaptureSystemDeparture(new GameTime());
        var completedWorlds=1;
        foreach (var choice in Enumerable.Range(0,choices.Length).Where(index => index != primaryIndex || starterOnTemperateGiant))
        {
            var slot=orbitSlots[choice];
            (_mapShape, _mapType) = choices[choice];
            _preset = presets[choice];
            _seed = CreateRandomSeed();
            _systemActiveSlot = slot;
            _generationTemperature = SystemOrbitTemperature(slot);
            RandomizeStartingClimate(starter: false);
            _generationArtificialStar=artificialStars[choice];
            _generationArtificialStarHeat=artificialStarHeat[choice];
            if(WorldGenerator.IsGiantType(_mapType))
            {
                _generationAtmosphere=AtmosphereKind.Thick;_generationShielding=MagneticShielding.Strong;
                _generationLifeLevel=LifeLevel.Sterile;_generationMoisture=WorldMoisture.None;
            }
            if(platformWorlds[choice])PrepareNaturalPlatforms(random);
            yield return $"Generating world {completedWorlds+1} / {GenerationWorldCount} - {GetMapShapeName(_mapShape)}";
            GenerateWorld();
            StoreSystemWorld();
            _systemWorlds[_systemActiveSlot]!.HasRings=ringWorlds[choice];
            yield return $"Capturing world {completedWorlds+1} / {GenerationWorldCount}";
            CaptureSystemDeparture(new GameTime());
            completedWorlds++;
        }
        var starterMoonCreated=starterOnTemperateGiant;
        foreach(var parent in moonParents)
        {
            _creatingMoonParent=parent;_systemCreatingSlot=ReserveMoonSlot();_systemActiveSlot=_systemCreatingSlot;
            var starterMoon=parent==starterMoonParent && !starterMoonCreated;
            if(starterMoon)starterMoonCreated=true;
            _mapShape=WorldMapShape.Planetoid;_preset=starterMoon?WorldPreset.PlanetoidStandard:WorldPreset.PlanetoidSmall;
            _mapType=RandomWorldType(random,GetMenuMapTypes(_mapShape).Where(type=>!WorldGenerator.IsGiantType(type) && type is not (WorldMapType.Moon or WorldMapType.DryWorld or WorldMapType.AllOcean) && (!starterMoon || type is not (WorldMapType.Marble or WorldMapType.Earth or WorldMapType.Mars))).Where(type=>type is not (WorldMapType.Earth or WorldMapType.Mars) || _systemWorlds.All(saved=>saved?.Type!=type)).ToArray());
            _seed=CreateRandomSeed();_generationTemperature=SystemOrbitTemperature(parent);
            if(starterMoon)_systemStarterSlot=_systemActiveSlot;
            RandomizeStartingClimate(starter:starterMoon);
            yield return $"Generating world {completedWorlds+1} / {GenerationWorldCount} - Moon";
            GenerateWorld();StoreSystemWorld();
            yield return $"Capturing world {completedWorlds+1} / {GenerationWorldCount}";
            CaptureSystemDeparture(new GameTime());completedWorlds++;
            _systemCreatingSlot=-1;_creatingMoonParent=-1;
        }
        yield return "Finishing system";
        EnterSystemWorld(SystemStarterSlot);
        if (SystemHasStarter) _world.SetMoistureLevel(StartingWorldEnvironment.MinimumStarterMoisture(_world.MoistureLevel));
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

