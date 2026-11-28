namespace Newt.Game;

/// <summary>Cosmetic flight, sinking, and fade timing, independent of simulation time.</summary>
internal readonly record struct ItemDropMotion(float FlightSeconds, float ArcHeight, float Spin,
    float StartHeight, float SurfaceHeight, float BedHeight)
{
    public float SinkSeconds => SurfaceHeight > BedHeight + 0.001f
        ? Math.Clamp((SurfaceHeight - BedHeight) / 3, 0.3f, 1.5f) : 0;
    public float LandingTime => FlightSeconds + SinkSeconds;
    public float Lifetime => LandingTime + 3.3f;
    public float Flight(float age) => Math.Clamp(age / FlightSeconds, 0, 1);
    public float Arc(float age)
    {
        var flight = Flight(age);
        return (1 - flight) * 0.3f + MathF.Sin(flight * MathF.PI) * ArcHeight;
    }
    public float Height(float age)
    {
        var flight = Flight(age);
        if (age < FlightSeconds) return StartHeight + (SurfaceHeight - StartHeight) * flight + Arc(age);
        var sink = SinkSeconds > 0 ? Math.Clamp((age - FlightSeconds) / SinkSeconds, 0, 1) : 1;
        return SurfaceHeight + (BedHeight - SurfaceHeight) * sink;
    }
    public float Opacity(float age) => Math.Clamp((Lifetime - age) / 1.2f, 0, 1);
    public float Rotation(float age, float landingAngle) => landingAngle + (1 - Flight(age)) * Spin;
}
