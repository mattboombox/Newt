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
    public static bool IsRim(SimulationWorld world,GridPosition tile)
    {
        if(!world.IsShellWorld || IsOpening(world,tile))return false;
        var size=PlanetoidLayout.FaceSize(world.Width);
        for(var dy=-1;dy<=1;dy++)for(var dx=-1;dx<=1;dx++)
            if((dx!=0 || dy!=0) && IsOpening(PlanetoidLayout.Offset(tile,dx,dy,size),world.Width))return true;
        return false;
    }
    internal static void ApplyOpenings(SimulationWorld world)
    {
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(IsOpening(world,tile) || IsRim(world,tile))world.SetStructuralTerrain(tile,Terrain.MegaWall,SimulationWorld.MegaWallElevation);
        }
    }
}
