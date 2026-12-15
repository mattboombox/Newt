using System.Numerics;
using Newt.Simulation;
namespace Newt.Game;
internal static class ShellGeometry
{
    internal static Vector3 Position(Vector3 tile,int width,GridPosition? owner=null)
    {
        var size=PlanetoidLayout.FaceSize(width);var face=PlanetoidLayout.FaceAt(owner?.X??tile.X,owner?.Y??tile.Z,size);
        return PlanetoidLayout.Direction(tile.X,tile.Z,size,face)*Math.Max(0.1f,PlanetoidGeometry.Radius(width)-tile.Y);
    }
    internal static Vector3 TilePosition(Vector3 point,int width)
    {
        if(point.LengthSquared()<0.000001f)point=Vector3.UnitZ*0.1f;
        var atlas=PlanetoidLayout.AtlasPosition(point,PlanetoidLayout.FaceSize(width));
        return new(atlas.X,PlanetoidGeometry.Radius(width)-point.Length(),atlas.Y);
    }
    internal static (Vector3 East,Vector3 Up,Vector3 South) Frame(float x,float y,int width)
    {
        var (east,up,south)=PlanetoidGeometry.Frame(x,y,width);return(east,-up,-south);
    }
    internal static (Vector2 Position,float Yaw) Move(Vector2 position,Vector2 step,float yaw,int width)
    {
        var result=PlanetoidGeometry.Move(position,new(step.X,-step.Y),MathF.PI-yaw,width);
        return(result.Position,MathF.PI-result.Yaw);
    }
}
