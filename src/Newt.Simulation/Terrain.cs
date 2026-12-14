namespace Newt.Simulation;

/// <summary>Terrain values understood by the simulation core.</summary>
public enum Terrain : byte
{
    DeepOcean,
    Ocean,
    Shallows,
    Beach,
    Plains,
    Hills,
    Mountain,
    Ice,
    Lowlands,
    Canyon,
    Trench,
    MegaWall,
    // Append to preserve the numeric values used by existing terrain data.
    Highlands,
    Glacier,
    Atmosphere, // Virtual coordinate layer; no ground data.
}
