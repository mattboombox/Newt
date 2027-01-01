using System.Numerics;

namespace Newt.Game;

internal static class SystemFlightGeometry
{
    internal const float FlightAcceleration=.45f;
    internal const float BoostFlightAcceleration=3.6f;
    internal const float MaximumBoostFlightSpeed=15;
    internal const float FlightBrakingRate=2;
    internal static float FadeFlame(float current,float active,float seconds)=>active>0?active:Math.Max(0,current-Math.Max(0,seconds)*6);
    internal static float InterceptTime(Vector3 offset,Vector3 targetVelocity,float speed)
    {
        speed=Math.Max(.1f,speed);
        var a=targetVelocity.LengthSquared()-speed*speed;var b=2*Vector3.Dot(offset,targetVelocity);var c=offset.LengthSquared();
        var time=offset.Length()/speed;
        if(Math.Abs(a)<.000001f){if(b<-.000001f)time=-c/b;}
        else
        {
            var discriminant=b*b-4*a*c;
            if(discriminant>=0)
            {
                var root=MathF.Sqrt(discriminant);var t1=(-b-root)/(2*a);var t2=(-b+root)/(2*a);
                if(t1>0 && t2>0)time=Math.Min(t1,t2);else if(t1>0)time=t1;else if(t2>0)time=t2;
            }
        }
        return Math.Clamp(time,0,30);
    }
    internal static Vector3 LockGuidanceThrust(Vector3 offset,Vector3 velocity,Vector3 targetVelocity,float acceleration,float maximumSpeed)
    {
        var distance=offset.Length();if(distance<.00001f)return Vector3.Zero;
        // Match orbital motion and shed sideways momentum before closing the final gap.
        var closing=Math.Min(maximumSpeed,MathF.Sqrt(2*acceleration*distance));
        var correction=targetVelocity+offset/distance*closing-velocity;
        return correction.LengthSquared()>1?Vector3.Normalize(correction):correction;
    }
    internal static Vector3 LockLateralThrust(Vector3 offset,Vector3 velocity,Vector3 targetVelocity)
    {
        if(offset.LengthSquared()<1e-12f)return Vector3.Zero;
        var direction=Vector3.Normalize(offset);var relative=velocity-targetVelocity;
        var correction=direction*Vector3.Dot(relative,direction)-relative;
        return correction.LengthSquared()>1?Vector3.Normalize(correction):correction;
    }
    internal static Vector3 BrakeLockedApproach(Vector3 offset,Vector3 velocity,Vector3 targetVelocity,float entryRadius,float acceleration,float seconds)
    {
        var distance=offset.Length();if(distance<.00001f)return velocity;
        var direction=offset/distance;var relative=velocity-targetVelocity;
        var closing=Vector3.Dot(relative,direction);var lateral=relative-direction*closing;
        var gap=Math.Max(0,distance-entryRadius);
        // Brake relative to the moving world, retaining a gentle inward speed
        // so guidance enters the image instead of stopping at its boundary.
        var safeClosing=Math.Max(.15f,MathF.Sqrt(2*acceleration*gap));
        var decay=MathF.Exp(-FlightBrakingRate*Math.Clamp(seconds,0,.1f));
        if(closing>safeClosing)closing=safeClosing+(closing-safeClosing)*decay;
        if(lateral.LengthSquared()>2*acceleration*gap)lateral*=decay;
        return targetVelocity+direction*closing+lateral;
    }
    internal static float DepartureSpeedLimit(float seconds)
    {
        var t=Math.Clamp((seconds-3)/8,0,1);
        return .5f+(MaximumBoostFlightSpeed-.5f)*t*t*(3-2*t);
    }
    internal static float SystemExitDistance(ReadOnlySpan<float> orbits)=>Math.Max(24,orbits.Length>0?orbits[^1]+12:24);
    internal static Vector3 GalaxyDeparture(Vector3 center,Vector3 systemPosition,float entryRadius)=>
        center+(systemPosition.LengthSquared()>1e-12f?Vector3.Normalize(systemPosition):Vector3.UnitZ)*(entryRadius*3);
    internal static bool DepartureWorldCleared(Vector3 offset,float radius)=>offset.LengthSquared()>radius*radius*4;
    internal static (Vector3 Position,Vector3 Velocity) Departure(Vector3 center,Vector3 position,
        Vector3 velocity,float radius,float cameraClearance)
    {
        var outward=position-center;
        if(outward.LengthSquared()<1e-12f)outward=Vector3.UnitY;
        outward=Vector3.Normalize(outward);
        // Leave a little more image-scaled space so the thumbnail does not loom
        // suddenly larger when the full world gives way to the system scene.
        position=center+outward*(radius*1.35f+Math.Max(radius*.02f,cameraClearance));
        velocity*=.00002f;
        var maximum=radius*.00001f;
        if(velocity.LengthSquared()>maximum*maximum)velocity=Vector3.Normalize(velocity)*maximum;
        velocity=outward*velocity.Length();
        return (position,velocity);
    }
    internal static Vector3 RollUp(Vector3 forward,Vector3 up,float radians)=>
        Vector3.Normalize(Vector3.Transform(up,Quaternion.CreateFromAxisAngle(Vector3.Normalize(forward),radians)));
    internal static (Vector3 Forward,Vector3 Up) AimAt(Vector3 forward,Vector3 up,Vector3 direction,float seconds)
    {
        if(direction.LengthSquared()<1e-12f)return(forward,up);
        direction=Vector3.Normalize(direction);forward=Vector3.Normalize(forward);
        var angle=MathF.Acos(Math.Clamp(Vector3.Dot(forward,direction),-1,1));
        if(angle<.00001f)return(direction,up);
        var axis=Vector3.Cross(forward,direction);
        if(axis.LengthSquared()<1e-10f)axis=up;
        var turn=Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis),Math.Min(angle,Math.Max(0,seconds)*2.5f));
        return(Vector3.Normalize(Vector3.Transform(forward,turn)),Vector3.Normalize(Vector3.Transform(up,turn)));
    }

    internal static Vector3 OrbitDrift(Vector3 position,Vector3 velocity,Vector3 center,Vector3 up,float seconds)
    {
        var radial=position-center;var radius=radial.Length();
        if(radius<.001f)return velocity*MathF.Exp(-seconds/30);
        radial/=radius;
        var tangent=velocity-radial*Vector3.Dot(velocity,radial);
        if(tangent.LengthSquared()<.000001f)tangent=Vector3.Cross(up,radial);
        if(tangent.LengthSquared()<.000001f)tangent=Vector3.Cross(Vector3.UnitX,radial);
        var speed=Math.Clamp(MathF.Sqrt(.5f/radius),.03f,.3f);
        var target=Vector3.Normalize(tangent)*speed;
        // A long coast becomes a gentle circular orbit rather than stopping.
        var next=Vector3.Lerp(velocity,target,1-MathF.Exp(-seconds/30));
        return next-radial*(speed*speed/radius)*seconds;
    }

    internal static (Vector3 Position,Vector3 Velocity) Advance(Vector3 position,Vector3 velocity,
        Vector3 thrust,float seconds,bool boosted,bool braking,float maximumSpeed=float.PositiveInfinity)
    {
        seconds=Math.Clamp(seconds,0,.1f);
        if(thrust.LengthSquared()>1)thrust=Vector3.Normalize(thrust);
        if(float.IsFinite(maximumSpeed) && velocity.LengthSquared()>maximumSpeed*maximumSpeed)
            velocity=Vector3.Normalize(velocity)*maximumSpeed;
        var next=velocity+thrust*(boosted?BoostFlightAcceleration:FlightAcceleration)*seconds;
        // Releasing boost changes acceleration, not the momentum already earned.
        var cruiseLimit=boosted?MaximumBoostFlightSpeed:Math.Max(6,Math.Min(MaximumBoostFlightSpeed,velocity.Length()));
        var limit=Math.Min(maximumSpeed,cruiseLimit);
        if((thrust.LengthSquared()>0 || float.IsFinite(maximumSpeed)) && next.LengthSquared()>limit*limit)
            next=Vector3.Normalize(next)*limit;
        if(next.LengthSquared()>MaximumBoostFlightSpeed*MaximumBoostFlightSpeed)
            next=Vector3.Normalize(next)*MaximumBoostFlightSpeed;
        if(braking)next*=MathF.Exp(-FlightBrakingRate*seconds);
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
