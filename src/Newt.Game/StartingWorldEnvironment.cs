using Newt.Simulation;

namespace Newt.Game;

internal static class StartingWorldEnvironment
{
    private static readonly MagneticShielding[] ShieldingLevels = Enum.GetValues<MagneticShielding>();
    private static readonly WorldMoisture[] MoistureLevels = WorldMoistureSettings.Levels;
    private static readonly WorldMoisture[] ScorchingMoistureLevels = [WorldMoisture.None, WorldMoisture.VeryLow, WorldMoisture.Low];
    private static readonly LifeLevel[] LifeLevels = Enum.GetValues<LifeLevel>();
    private static readonly LifeLevel[] ThickLifeLevels = [LifeLevel.Sterile, LifeLevel.Simple];

    internal static AtmosphereKind Atmosphere(Random random, bool starter) => starter
        ? AtmosphereKind.Normal : AtmosphereSettings.Levels[random.Next(AtmosphereSettings.Levels.Length)];

    internal static MagneticShielding Shielding(Random random, bool starter) => starter
        ? MagneticShielding.Strong : ShieldingLevels[random.Next(ShieldingLevels.Length)];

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
        if (starter) return WorldMoisture.Normal;
        if (effectiveTemperature is TemperatureBand.Infernal) return WorldMoisture.None;
        var levels = effectiveTemperature is TemperatureBand.Scorching ? ScorchingMoistureLevels : MoistureLevels;
        return levels[random.Next(levels.Length)];
    }
}
