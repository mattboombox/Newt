namespace Newt.Simulation;

/// <summary>Unshielded game radiation points, separated by how protection acts.</summary>
public readonly record struct RadiationSpectrum(double Particles, double Photons, double Hard)
{
    public int Total => (int)Math.Min(int.MaxValue, Math.Round(Particles + Photons + Hard, MidpointRounding.AwayFromZero));
    public static RadiationSpectrum Solar(int exposure)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exposure);
        return new(exposure * 0.35, exposure * 0.55, exposure * 0.10);
    }
    public static RadiationSpectrum operator +(RadiationSpectrum a, RadiationSpectrum b) =>
        new(a.Particles + b.Particles, a.Photons + b.Photons, a.Hard + b.Hard);
    internal void Validate()
    {
        if (!double.IsFinite(Particles) || !double.IsFinite(Photons) || !double.IsFinite(Hard) ||
            Particles < 0 || Photons < 0 || Hard < 0)
            throw new ArgumentOutOfRangeException(nameof(RadiationSpectrum));
    }
}
