using System.Numerics;

namespace Newt.Game;

internal static class SystemFlightGeometry
{
    internal static float SystemExitDistance(ReadOnlySpan<float> orbits)=>Math.Max(24,orbits.Length>0?orbits[^1]+12:24);
    internal static Vector3 GalaxyDeparture(Vector3 center,Vector3 systemPosition,float entryRadius)=>
        center+(systemPosition.LengthSquared()>1e-12f?Vector3.Normalize(systemPosition):Vector3.UnitZ)*(entryRadius*3);
    internal static (Vector3 Position,Vector3 Velocity) Departure(Vector3 center,Vector3 position,
        Vector3 velocity,float radius,float cameraClearance)
    {
        var outward=position-center;
        if(outward.LengthSquared()<1e-12f)outward=Vector3.UnitY;
        outward=Vector3.Normalize(outward);
        position=center+outward*(radius*1.15f+Math.Max(radius*.02f,cameraClearance));
        velocity*=.04f;
        var maximum=radius*.02f;
        if(velocity.LengthSquared()>maximum*maximum)velocity=Vector3.Normalize(velocity)*maximum;
        return (position,velocity);
    }
    internal static Vector3 RollUp(Vector3 forward,Vector3 up,float radians)=>
        Vector3.Normalize(Vector3.Transform(up,Quaternion.CreateFromAxisAngle(Vector3.Normalize(forward),radians)));

    internal static (Vector3 Position,Vector3 Velocity) Advance(Vector3 position,Vector3 velocity,
        Vector3 thrust,float seconds,bool boosted,bool braking)
    {
        seconds=Math.Clamp(seconds,0,.1f);
        if(thrust.LengthSquared()>1)thrust=Vector3.Normalize(thrust);
        var next=velocity+thrust*(boosted?12:3)*seconds;
        if(thrust.LengthSquared()>0 && next.LengthSquared()>MathF.Pow(boosted?24:6,2))
            next=Vector3.Normalize(next)*(boosted?24:6);
        if(braking)next*=MathF.Exp(-8*seconds);
        return (position+(velocity+next)*(.5f*seconds),next);
    }

    // Swept entry prevents a fast traveller skipping a small world between frames.
    internal static float? EntryFraction(Vector3 from,Vector3 to,Vector3 center,float radius)
    {
        var offset=from-center;var movement=to-from;
        var c=offset.LengthSquared()-radius*radius;
        if(c<=0)return 0;
        var a=movement.LengthSquared();if(a<1e-12f)return null;
        var b=Vector3.Dot(offset,movement);var discriminant=b*b-a*c;
        if(discriminant<0)return null;
        var fraction=(-b-MathF.Sqrt(discriminant))/a;
        return fraction is >=0 and <=1?fraction:null;
    }
}
