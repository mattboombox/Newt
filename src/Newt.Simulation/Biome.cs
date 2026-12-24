namespace Newt.Simulation;

/// <summary>
/// Ecological interpretation of a tile's climate or freshwater surface. Terrain
/// remains the physical surface beneath the biome.
/// </summary>
public enum Biome : byte
{
    None,
    Arctic,
    Tundra,
    Taiga,
    Bog,
    Grassland,
    Forest,
    Swamp,
    Desert,
    Savannah,
    Jungle,
    Lake,
    FrozenLake,
    River,
    IrradiatedWasteland,
    Arid,
}
