namespace Newt.Simulation;

/// <summary>Polar ports of an enclosed, inward-facing spherical habitat.</summary>
public static class ShellWorldLayout
{
    public const float OpeningCosine=0.965f;
    public static bool IsOpening(SimulationWorld world,GridPosition tile)=>world.IsShellWorld && IsOpening(tile,world.Width);
    public static bool IsOpening(GridPosition tile,int width)
    {
        var size=PlanetoidLayout.FaceSize(width);
        var direction=PlanetoidLayout.Direction(tile.X+0.5f,tile.Y+0.5f,size,PlanetoidLayout.FaceAt(tile.X,tile.Y,size));
        return Math.Abs(direction.Y)>OpeningCosine;
    }
    internal static void ApplyOpenings(SimulationWorld world)
    {
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(IsOpening(world,tile))world.SetStructuralTerrain(tile,Terrain.MegaWall,SimulationWorld.MegaWallElevation);
        }
    }
}
