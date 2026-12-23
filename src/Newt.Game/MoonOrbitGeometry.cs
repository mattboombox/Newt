using System.Numerics;

namespace Newt.Game;

internal static class MoonOrbitGeometry
{
    internal static (bool Moon,bool Rings) StandardSatellites(Random random)
    {
        var roll=random.Next(20);
        return(roll<5,roll>=5 && roll<7);
    }
    internal static bool GenerateRings(Random random,bool giant)=>random.Next(giant?3:10)==0;
    internal static float RingOuterRadius(float parentRadius)=>parentRadius*2.23f;
    internal static int Capacity(Newt.Simulation.WorldMapShape shape,Newt.Simulation.WorldPreset preset)=>
        shape is not (Newt.Simulation.WorldMapShape.Planetoid or Newt.Simulation.WorldMapShape.ShellWorld)?0:
        preset.Width>=Newt.Simulation.WorldPreset.PlanetoidHuge.Width?3:
        preset.Width>=Newt.Simulation.WorldPreset.PlanetoidLarge.Width?2:
        preset.Width>=Newt.Simulation.WorldPreset.PlanetoidStandard.Width?1:0;
    internal static int ChooseStarterMoonParent(Random random,int[] parents,int[] safeOrbits)
    {
        var candidates=parents.Where(safeOrbits.Contains).ToArray();
        return candidates.Length>0 && random.Next(4)==0?candidates[random.Next(candidates.Length)]:-1;
    }
    internal static bool GenerateRockyMoon(Random random)=>random.Next(4)==0;
    internal static int GiantMoonCount(Random random,int capacity)
    {
        var roll=random.Next(12);
        return Math.Min(capacity,roll<3?0:roll<7?1:roll<11?2:3);
    }
    internal static float Radius(float parentRadius,float moonRadius,int order)=>Math.Max(0.65f,(parentRadius+moonRadius)*2.5f)*(1+3*order);
    internal static float[] SolarRadii(float[] extents)
    {
        var radii=new float[extents.Length];
        if(radii.Length==0)return radii;
        radii[0]=Math.Max(3,extents[0]+1);
        for(var i=1;i<radii.Length;i++)radii[i]=radii[i-1]+Math.Max(5,extents[i-1]+extents[i]+0.5f);
        return radii;
    }
    internal static float? RaySphereDistance(Vector3 origin,Vector3 direction,Vector3 center,float radius)
    {
        var offset=origin-center;
        var b=Vector3.Dot(offset,direction);var c=offset.LengthSquared()-radius*radius;
        var discriminant=b*b-c;if(discriminant<0)return null;
        var root=MathF.Sqrt(discriminant);var near=-b-root;var far=-b+root;
        return near>=0?near:far>=0?far:null;
    }
    internal static Vector3 Position(Vector3 parent,float radius,float angle)=>
        parent+new Vector3(MathF.Cos(angle)*radius,MathF.Sin(angle)*radius*0.15f,MathF.Sin(angle)*radius);
}
