using Newt.Simulation;

namespace Newt.Game;

internal enum SystemStarType { Normal, RedGiant, RedDwarf, BlueSupergiant, WhiteDwarf, NeutronStar, BlackHole, BrownDwarf }

internal static class SystemStarSettings
{
    internal static int EngulfedOrbits(SystemStarType type) => type switch
    { SystemStarType.RedGiant => 1, SystemStarType.BlueSupergiant => 2, _ => 0 };
    internal const int OrbitCount=10;
    internal const int StarterSlot=3;
    internal static bool AllowsBinary(SystemStarType type)=>type is not (SystemStarType.RedGiant or SystemStarType.BlueSupergiant) && Enum.IsDefined(type);
    internal static readonly SystemStarType[] SmallStars=[SystemStarType.Normal,SystemStarType.RedDwarf,SystemStarType.WhiteDwarf,SystemStarType.NeutronStar,SystemStarType.BlackHole,SystemStarType.BrownDwarf];
    // Naturally generated systems must retain an orbit for the temperate starter.
    internal static readonly SystemStarType[] StartingStars=[SystemStarType.Normal,SystemStarType.RedGiant,SystemStarType.RedDwarf,SystemStarType.BlueSupergiant,SystemStarType.WhiteDwarf,SystemStarType.NeutronStar];
    private static int HeatShift(SystemStarType type)=>type switch
    {SystemStarType.RedGiant=>1,SystemStarType.RedDwarf=>-1,SystemStarType.WhiteDwarf=>-2,SystemStarType.NeutronStar=>-3,SystemStarType.BrownDwarf=>-4,SystemStarType.BlueSupergiant=>3,_=>0};
    internal static int TemperatureLevel(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        var heat=HeatPower(type);
        if(binary && AllowsBinary(type) && AllowsBinary(companion))heat+=HeatPower(companion);
        // Zero incoming heat must stay below the entire temperature ladder, including thick-air warming.
        var shift=heat>0?(int)Math.Floor(Math.Log2(heat)):-WorldTemperatureSettings.Levels.Length-1;
        return WorldTemperatureSettings.Levels.Length-1-slot+shift;
    }
    internal static double HeatPower(SystemStarType type)=>type is SystemStarType.BlackHole?0:Math.Pow(2,HeatShift(type));
    internal static float VisibleLight(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        static float Single(SystemStarType star)=>star switch {SystemStarType.BlackHole=>0,SystemStarType.BrownDwarf=>0.15f,_=>1};
        return Math.Min(1,Single(type)+(binary && AllowsBinary(type) && AllowsBinary(companion)?Single(companion):0));
    }
    internal static int ColdLevels(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>Math.Max(0,-TemperatureLevel(type,slot,binary,companion));
    internal static TemperatureBand Temperature(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>
        WorldTemperatureSettings.Levels[Math.Clamp(TemperatureLevel(type,slot,binary,companion),0,WorldTemperatureSettings.Levels.Length-1)];
    internal static int TemperateSlot(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) => Enumerable.Range(EngulfedOrbits(type),OrbitCount-EngulfedOrbits(type))
        .FirstOrDefault(slot=>Temperature(type,slot,binary,companion) is TemperatureBand.Temperate,-1);
    internal static SystemStarType RandomType(Random random) => StartingStars[random.Next(StartingStars.Length)];
    internal static (SystemStarType Primary,bool Binary,SystemStarType Companion) RandomConfiguration(Random random)
    {
        var primary=RandomType(random);
        var binary=AllowsBinary(primary) && random.Next(3)==0;
        return (primary,binary,binary?SmallStars[random.Next(SmallStars.Length)]:SystemStarType.RedDwarf);
    }
    internal static int RadiationPower(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) => SingleRadiationPower(type)+(binary && AllowsBinary(type) && AllowsBinary(companion)?SingleRadiationPower(companion):0);
    private static int SingleRadiationPower(SystemStarType type) => type switch
    {SystemStarType.RedDwarf=>8,SystemStarType.WhiteDwarf=>80,SystemStarType.NeutronStar=>320,SystemStarType.BlackHole or SystemStarType.BrownDwarf=>0,SystemStarType.RedGiant=>160,SystemStarType.BlueSupergiant=>640,_=>40};
    internal static float Size(SystemStarType type) => type switch
    { SystemStarType.NeutronStar=>0.28f,SystemStarType.BlackHole=>0.3f,SystemStarType.BrownDwarf=>0.3f,SystemStarType.RedGiant=>1.75f,SystemStarType.RedDwarf or SystemStarType.WhiteDwarf=>0.35f,SystemStarType.BlueSupergiant=>2.6f,_=>1 };
    internal static float SpritePixelScale(float imageDiameter,SystemStarType type)=>
        Math.Clamp(imageDiameter*Size(type)/15f,0.05f,64*Math.Max(1,Size(type)));
    internal static string Name(SystemStarType type) => type switch
    { SystemStarType.RedGiant=>"Red Giant",SystemStarType.RedDwarf=>"Red Dwarf",SystemStarType.WhiteDwarf=>"White Dwarf",SystemStarType.NeutronStar=>"Neutron Star",SystemStarType.BlackHole=>"Black Hole",SystemStarType.BrownDwarf=>"Brown Dwarf",SystemStarType.BlueSupergiant=>"Blue Supergiant",_=>"Yellow Star" };
    internal static float ClimateOffset(TemperatureBand temperature)=>WorldTemperatureSettings.Offset(temperature);
    internal static float UniformTemperature(TemperatureBand temperature)=>WorldTemperatureSettings.Uniform(temperature);
}
