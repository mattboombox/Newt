namespace Newt.Simulation;

public static class CylinderShieldLayout
{
    public static float BeamHalfWidth(int circumference) => Math.Max(0.3f,circumference/MathF.Tau*0.025f);

    public static bool IsSupportTile(SimulationWorld world,GridPosition tile)
    {
        if(world.Body is not WorldBody.ONeillCylinder)return false;
        var half=BeamHalfWidth(world.Width);
        // Include a one-tile safety margin on the habitat side of each attachment.
        var depth=(int)MathF.Ceiling(half)+1;
        if(tile.Y>=depth && tile.Y<world.Height-depth)return false;
        for(var arm=0;arm<4;arm++)
        {
            var distance=Math.Abs(tile.X+0.5f-arm*world.Width/4f);
            distance=Math.Min(distance,world.Width-distance);
            if(distance<=half+1)return true;
        }
        return false;
    }
}
