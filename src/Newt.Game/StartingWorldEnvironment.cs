using Newt.Simulation;

namespace Newt.Game;

internal static class StartingWorldEnvironment
{
    internal static bool StarterPlatforms(Random random,WorldMapShape shape)=>
        shape is WorldMapShape.Planetoid && random.Next(10)==0;

    internal static FloatingPlatformSettings[] RandomPlatforms(Random random,int count,bool starter)
    {
        WorldMapType[] maps=starter?[WorldMapType.Continents,WorldMapType.Archipelago,WorldMapType.Pangaea]:
            [WorldMapType.Continents,WorldMapType.Archipelago,WorldMapType.Pangaea,WorldMapType.Marble];
        return Enumerable.Range(0,count).Select(_=>new FloatingPlatformSettings(maps[random.Next(maps.Length)],
            Moisture(random,starter,TemperatureBand.Temperate),starter
                ?EngineeredStarterTemperatures[random.Next(EngineeredStarterTemperatures.Length)]
                :WorldTemperatureSettings.Levels[random.Next(WorldTemperatureSettings.Levels.Length)])).ToArray();
    }

    internal static FloatingPlatformSettings ConstrainStarterPlatform(Random random,FloatingPlatformSettings choice)=>
        choice with{MapType=choice.MapType is WorldMapType.Marble?WorldMapType.Continents:choice.MapType,
            Moisture=MinimumStarterMoisture(choice.Moisture),
            Temperature=choice.Temperature is {} temperature && IsEngineeredStarterTemperature(temperature)?temperature:
                EngineeredStarterTemperatures[random.Next(EngineeredStarterTemperatures.Length)]};

    internal static bool GasGiantPlatforms(Random random,bool giant,bool rings,bool artificialStar)=>
        giant && !rings && !artificialStar && random.Next(30)==0;
    internal static bool ArtificialStar(Random random,WorldMapShape shape,bool rings,bool moon=false)=>
        !moon && !rings && shape is WorldMapShape.Planetoid or WorldMapShape.Board && random.Next(20)==0;
    internal static int WorldCount(Random random, bool starterSystem, int capacity) =>
        starterSystem ? Math.Min(random.Next(4, 8), capacity) : random.Next(1, capacity + 1);

    internal static int PrimaryWorldIndex(int count) => Math.Min(1, count - 1);

    internal static readonly WorldMapShape[] Megastructures =
        [WorldMapShape.RingWorld, WorldMapShape.ONeillCylinder, WorldMapShape.Nexus, WorldMapShape.ShellWorld];

    internal static WorldMapShape Shape(Random random, bool forceMegastructure = false) =>
        forceMegastructure || random.Next(5) == 0
            ? Megastructures[random.Next(Megastructures.Length)] : WorldMapShape.Planetoid;

    internal static WorldPreset MegastructurePreset(Random random, WorldMapShape shape)
    {
        var roll=random.Next(100);
        return shape switch
        {
            WorldMapShape.RingWorld=>roll<2?WorldPreset.RingMega:roll<10?WorldPreset.RingLarge:WorldPreset.Ring,
            WorldMapShape.ONeillCylinder=>roll<2?WorldPreset.ONeillCylinderMega:roll<10?WorldPreset.ONeillCylinderLarge:WorldPreset.ONeillCylinder,
            WorldMapShape.Nexus=>roll<2?WorldPreset.NexusMega:WorldPreset.Nexus,
            WorldMapShape.ShellWorld=>roll<2?WorldPreset.ShellMega:WorldPreset.ShellStandard,
            _=>throw new ArgumentOutOfRangeException(nameof(shape)),
        };
    }

    internal static TemperatureBand Temperature(WorldMapShape shape, TemperatureBand orbit) =>
        Megastructures.Contains(shape) && orbit is TemperatureBand.Subzero or TemperatureBand.Infernal
            ? TemperatureBand.Temperate : orbit;

    private static readonly TemperatureBand[] EngineeredStarterTemperatures =
        [TemperatureBand.Freezing, TemperatureBand.Cold, TemperatureBand.Temperate, TemperatureBand.Hot, TemperatureBand.Scorching];

    internal static bool IsEngineeredStarterTemperature(TemperatureBand temperature) =>
        EngineeredStarterTemperatures.Contains(temperature);

    internal static TemperatureBand StarterTemperature(Random random, WorldMapShape shape, TemperatureBand orbit) =>
        Megastructures.Contains(shape)
            ? EngineeredStarterTemperatures[random.Next(EngineeredStarterTemperatures.Length)] : orbit;

    private static readonly MagneticShielding[] ShieldingLevels = Enum.GetValues<MagneticShielding>();
    private static readonly WorldMoisture[] MoistureLevels = WorldMoistureSettings.Levels;
    private static readonly WorldMoisture[] StarterMoistureLevels = [WorldMoisture.VeryLow, WorldMoisture.Low, WorldMoisture.Normal, WorldMoisture.High];
    private static readonly WorldMoisture[] ScorchingMoistureLevels = [WorldMoisture.None, WorldMoisture.VeryLow, WorldMoisture.Low];
    private static readonly LifeLevel[] LifeLevels = Enum.GetValues<LifeLevel>();
    private static readonly LifeLevel[] ThickLifeLevels = [LifeLevel.Sterile, LifeLevel.Simple];

    internal static AtmosphereKind Atmosphere(Random random, bool starter) => starter
        ? AtmosphereKind.Normal : AtmosphereSettings.Levels[random.Next(AtmosphereSettings.Levels.Length)];

    internal static MagneticShielding Shielding(Random random, bool starter) => starter
        ? MagneticShielding.Strong : ShieldingLevels[random.Next(ShieldingLevels.Length)];

    internal static bool IsSafeStarterShielding(MagneticShielding shielding, RadiationSpectrum exposure,
        WorldMapShape shape, MagneticShielding external = MagneticShielding.None)
    {
        if (shape is WorldMapShape.ShellWorld or WorldMapShape.ONeillCylinder) return true;
        var effective = (MagneticShielding)Math.Max((int)shielding, (int)external);
        var radiation = RadiationSystem.Background(exposure, effective, AtmosphereKind.Normal);
        return (radiation * 132 + 50) / 100 <= RadiationSystem.BarrenThreshold;
    }

    internal static MagneticShielding RegeneratedShielding(Random random, RadiationSpectrum exposure,
        WorldMapShape shape, MagneticShielding external = MagneticShielding.None)
    {
        var levels = ShieldingLevels.Where(level => IsSafeStarterShielding(level, exposure, shape, external)).ToArray();
        return levels.Length > 0 ? levels[random.Next(levels.Length)] : MagneticShielding.Strong;
    }

    internal static LifeLevel Life(Random random, bool starter, AtmosphereKind atmosphere, WorldMoisture moisture=WorldMoisture.Normal)
    {
        if (!AtmosphereSettings.HasLiquidWater(atmosphere)) return LifeLevel.Sterile;
        if (starter) return AtmosphereSettings.AllowedLife(atmosphere, LifeLevel.Complex,moisture);
        var levels = atmosphere is AtmosphereKind.Thick || moisture is WorldMoisture.None ? ThickLifeLevels : LifeLevels;
        return levels[random.Next(levels.Length)];
    }

    internal static WorldMoisture MinimumStarterMoisture(WorldMoisture value)=>value is WorldMoisture.None?WorldMoisture.VeryLow:value;

    internal static WorldMoisture Moisture(Random random, bool starter, TemperatureBand effectiveTemperature)
    {
        if (starter) return StarterMoistureLevels[random.Next(StarterMoistureLevels.Length)];
        if (effectiveTemperature is TemperatureBand.Infernal) return WorldMoisture.None;
        var levels = effectiveTemperature is TemperatureBand.Scorching ? ScorchingMoistureLevels : MoistureLevels;
        return levels[random.Next(levels.Length)];
    }
}
