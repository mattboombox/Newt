using Newt.Simulation;

namespace Newt.Game;

internal enum SystemStarType { Normal, RedGiant, RedDwarf, BlueSupergiant }

internal static class SystemStarSettings
{
    internal static int EngulfedOrbits(SystemStarType type) => type switch
    { SystemStarType.RedGiant => 1, SystemStarType.BlueSupergiant => 2, _ => 0 };
    internal const int OrbitCount=8;
    internal const int StarterSlot=2;
    internal static TemperatureBand Temperature(SystemStarType type,int slot)
    {
        var shift=type switch {SystemStarType.RedGiant=>1,SystemStarType.RedDwarf=>-1,SystemStarType.BlueSupergiant=>2,_=>0};
        var levels=WorldTemperatureSettings.Levels;
        return levels[Math.Clamp(levels.Length-1-slot+shift,0,levels.Length-1)];
    }
    internal static int RadiationPower(SystemStarType type) => type switch
    {SystemStarType.RedDwarf=>8,SystemStarType.RedGiant=>160,SystemStarType.BlueSupergiant=>640,_=>40};
    internal static float Size(SystemStarType type) => type switch
    { SystemStarType.RedGiant=>1.75f,SystemStarType.RedDwarf=>0.35f,SystemStarType.BlueSupergiant=>2.6f,_=>1 };
    internal static float SpritePixelScale(float imageDiameter,SystemStarType type)=>
        Math.Clamp(imageDiameter*Size(type)/15f,0.05f,64*Math.Max(1,Size(type)));
    internal static string Name(SystemStarType type) => type switch
    { SystemStarType.RedGiant=>"Red Giant",SystemStarType.RedDwarf=>"Red Dwarf",SystemStarType.BlueSupergiant=>"Blue Supergiant",_=>"Yellow Star" };
    internal static float ClimateOffset(TemperatureBand temperature)=>WorldTemperatureSettings.Offset(temperature);
    internal static float UniformTemperature(TemperatureBand temperature)=>WorldTemperatureSettings.Uniform(temperature);
}
