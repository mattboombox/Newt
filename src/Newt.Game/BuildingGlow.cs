namespace Newt.Game;

internal static class BuildingGlow
{
    internal static bool IsEmissive(string sprite, byte r, byte g, byte b, byte a) => a > 0 && sprite switch
    {
        "necropolis" or "vampire-den" or "den-full" => r > 100 && r > g + 45 && r > b + 35,
        "teleporter" => g > 140 && g > r + 25 && g > b + 25,
        "custodian-fabricator" => (b > r + 25 && g > r + 20 && b >= g) ||
            (r > 140 && r > g + 60 && r > b + 50),
        "geothermal-generator" => r > 200 && g > 70 && g < 190 && b < 90,
        _ => false,
    };
}
