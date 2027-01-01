using System.Numerics;
using Newt.Simulation;
namespace Newt.Game;
internal static class ShellGeometry
{
    internal static (Vector3 Position,Vector3 Direction) FlightEntry(int width,bool north,float azimuth,float surfaceHeight)
    {
        var radius=PlanetoidGeometry.Radius(width);
        var pole=Vector3.UnitY*(north?1:-1);
        var across=new Vector3(MathF.Cos(azimuth),0,MathF.Sin(azimuth));
        var position=pole*(radius+4);
        // Aim well beyond the opening, so the path clears the inward mega-wall
        // collar before approaching the far inner surface at an angle.
        var target=(across*.8f-pole*.6f)*Math.Max(radius*.4f,radius-surfaceHeight);
        return(position,Vector3.Normalize(target-position));
    }
    // Leave room for the tile-wide rim, cloud-cell corners and rotating cube seams.
    internal static float CloudOpeningCosine(int width) =>
        MathF.Cos(MathF.Acos(ShellWorldLayout.OpeningCosine) + 3f / PlanetoidGeometry.Radius(width));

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
    internal static float FlightCeiling(int width)=>PlanetoidGeometry.Radius(width)-0.1f;
    internal static (Vector2 Position,float Yaw) CrossCenter(Vector2 position,float yaw,int width)
    {
        var (east,up,south)=Frame(position.X,position.Y,width);
        var opposite=PlanetoidLayout.AtlasPosition(up,PlanetoidLayout.FaceSize(width));
        var (nextEast,_,nextSouth)=Frame(opposite.X,opposite.Y,width);
        var heading=Vector3.Transform(-east*MathF.Sin(yaw)-south*MathF.Cos(yaw),Quaternion.CreateFromAxisAngle(east,MathF.PI));
        return(opposite,MathF.Atan2(-Vector3.Dot(heading,nextEast),-Vector3.Dot(heading,nextSouth)));
    }
    internal static (Vector2 Position,float Yaw) Move(Vector2 position,Vector2 step,float yaw,int width)
    {
        var result=PlanetoidGeometry.Move(position,new(step.X,-step.Y),MathF.PI-yaw,width);
        return(result.Position,MathF.PI-result.Yaw);
    }
}
