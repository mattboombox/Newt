using System.Numerics;

namespace Newt.Game;

internal static class SkyVisuals
{
    internal static float OrbitingArtificialSunBrightness(float solarElevation,bool darkHost,bool cycling)=>
        darkHost || !cycling?1:.05f+.95f*SmoothDaylight(solarElevation);
    private static float SmoothDaylight(float elevation)
    {
        var daylight=Math.Clamp((elevation+.15f)/.3f,0,1);
        return daylight*daylight*(3-2*daylight);
    }
    internal static float ArtificialSunBrightness(float phase)
    {
        var light=Math.Clamp((MathF.Cos(phase*MathF.Tau)+.15f)/.3f,0,1);
        return light*light*(3-2*light);
    }
    internal static float InternalLightBrightness(float phase) =>
        0.34f + 0.66f * (0.5f + 0.5f * MathF.Cos(phase * MathF.Tau));

    internal static float CylinderRodBrightness(float phase)=>0.05f+0.95f*(0.5f+0.5f*MathF.Cos(phase*MathF.Tau));

    internal static Vector3 SkyWorldTint(Vector3 sky)
    {
        var brightness = Math.Max(sky.X, Math.Max(sky.Y, sky.Z));
        var daylight = Math.Clamp((brightness - 0.25f) / 0.4f, 0, 1);
        daylight = daylight * daylight * (3 - 2 * daylight);
        return Vector3.Lerp(Vector3.One, sky, daylight * 0.75f);
    }

    internal static float TravelDaylight(float progress, bool visiting)
    {
        var amount = visiting ? (progress - 0.55f) / 0.45f : 1 - progress / 0.2f;
        amount = Math.Clamp(amount, 0, 1);
        return amount * amount * (3 - 2 * amount);
    }

    internal static Vector3 StarTint(int index, bool large)
    {
        var tint = large ? (index % 4) switch
        {
            0 => new Vector3(183, 213, 255),
            1 => new Vector3(255, 190, 181),
            2 => new Vector3(255, 240, 174),
            _ => new Vector3(255, 207, 166),
        } : (index % 4) switch
        {
            0 => new Vector3(236, 244, 255),
            1 => new Vector3(255, 238, 237),
            2 => new Vector3(255, 252, 235),
            _ => new Vector3(255, 245, 233),
        };
        return Vector3.Lerp(Vector3.One, tint / 255, large ? 0.9f : 0.35f);
    }
}
