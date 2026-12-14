namespace Newt.Simulation;

/// <summary>Broad temperature category shared by terrestrial and marine systems.</summary>
public enum TemperatureBand : byte
{
    Freezing,
    Cold,
    Temperate,
    Hot,
    // World-generation preset; individual tiles still classify as Freezing through Hot.
    Subzero,
    Scorching,
    Infernal,
}
