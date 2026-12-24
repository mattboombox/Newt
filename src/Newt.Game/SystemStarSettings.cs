using Newt.Simulation;

namespace Newt.Game;

internal enum SystemStarType { Normal, RedGiant, RedDwarf, BlueSupergiant, WhiteDwarf, NeutronStar, BlackHole, BrownDwarf, OrangeStar, Nebula, SupermassiveBlackHole }

internal static class SystemStarSettings
{
    internal static int EngulfedOrbits(SystemStarType type) => type switch
    { SystemStarType.RedGiant => 1, SystemStarType.BlueSupergiant or SystemStarType.SupermassiveBlackHole => 2, SystemStarType.Nebula => 5, _ => 0 };
    internal const int OrbitCount=10;
    internal const int StarterSlot=3;
    internal static bool AllowsBinary(SystemStarType type)=>type is not (SystemStarType.RedGiant or SystemStarType.BlueSupergiant or SystemStarType.Nebula or SystemStarType.SupermassiveBlackHole) && Enum.IsDefined(type);
    internal static readonly SystemStarType[] CommonStars=[SystemStarType.RedDwarf,SystemStarType.Normal,SystemStarType.OrangeStar,SystemStarType.RedGiant];
    internal static readonly SystemStarType[] ExoticStars=[SystemStarType.BlueSupergiant,SystemStarType.BlackHole,SystemStarType.WhiteDwarf,SystemStarType.NeutronStar];
    internal static readonly SystemStarType[] RareStars=[SystemStarType.BrownDwarf,SystemStarType.Nebula];
    internal static readonly SystemStarType[] StartingStars=[..CommonStars,..RareStars,..ExoticStars];
    internal static readonly SystemStarType[] SmallStars=StartingStars.Where(AllowsBinary).ToArray();
    internal static bool IsCommon(SystemStarType type)=>CommonStars.Contains(type);
    internal static string GroupName(SystemStarType type)=>IsCommon(type)?"Common":RareStars.Contains(type)?"Rare":"Exotic";
    private static readonly SystemStarType[] NebulaSystems=[SystemStarType.Nebula];
    private static SystemStarType[] RandomGroup(Random random)
    {
        var roll=random.Next(100);
        return roll==0?RareStars:roll<4?NebulaSystems:roll<18?ExoticStars:CommonStars;
    }
    internal static int GenerationWeight(SystemStarType type)=>type switch
    {SystemStarType.Normal or SystemStarType.RedDwarf or SystemStarType.OrangeStar=>24,SystemStarType.BrownDwarf or SystemStarType.Nebula=>1,SystemStarType.WhiteDwarf=>12,
        SystemStarType.RedGiant=>10,SystemStarType.NeutronStar=>6,SystemStarType.BlueSupergiant or SystemStarType.BlackHole=>4,_=>0};
    internal static int CompanionWeight(SystemStarType type)=>type switch
    {SystemStarType.Normal or SystemStarType.RedDwarf or SystemStarType.OrangeStar=>30,SystemStarType.BrownDwarf or SystemStarType.Nebula=>1,SystemStarType.WhiteDwarf=>12,
        SystemStarType.NeutronStar=>7,SystemStarType.BlackHole=>5,_=>0};
    private static SystemStarType PickWeighted(Random random,IReadOnlyList<SystemStarType> choices,Func<SystemStarType,int> weight)
    {
        var roll=random.Next(choices.Sum(weight));
        foreach(var type in choices){roll-=weight(type);if(roll<0)return type;}
        return choices[^1];
    }
    private static int HeatShift(SystemStarType type)=>type switch
    {SystemStarType.RedGiant=>1,SystemStarType.RedDwarf or SystemStarType.OrangeStar=>-1,SystemStarType.WhiteDwarf=>-2,SystemStarType.NeutronStar=>-3,SystemStarType.BrownDwarf=>-5,SystemStarType.BlueSupergiant=>3,_=>0};
    internal static int TemperatureLevel(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        var heat=HeatPower(type);
        if(binary && AllowsBinary(type) && AllowsBinary(companion))heat+=HeatPower(companion);
        // Zero incoming heat must stay below the entire temperature ladder, including thick-air warming.
        var shift=heat>0?(int)Math.Floor(Math.Log2(heat)):-WorldTemperatureSettings.Levels.Length-1;
        return WorldTemperatureSettings.Levels.Length-1-slot+shift;
    }
    internal static double HeatPower(SystemStarType type)=>type is SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole or SystemStarType.Nebula?0:type is SystemStarType.OrangeStar?0.75:Math.Pow(2,HeatShift(type));
    internal static float VisibleLight(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        static float Single(SystemStarType star)=>star switch {SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole or SystemStarType.Nebula=>0,SystemStarType.BrownDwarf=>0.15f,_=>1};
        return Math.Min(1,Single(type)+(binary && AllowsBinary(type) && AllowsBinary(companion)?Single(companion):0));
    }
    internal static int ColdLevels(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>Math.Max(0,-TemperatureLevel(type,slot,binary,companion));
    internal static TemperatureBand Temperature(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>
        WorldTemperatureSettings.Levels[Math.Clamp(TemperatureLevel(type,slot,binary,companion),0,WorldTemperatureSettings.Levels.Length-1)];
    internal static int TemperateSlot(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) => Enumerable.Range(EngulfedOrbits(type),OrbitCount-EngulfedOrbits(type))
        .FirstOrDefault(slot=>Temperature(type,slot,binary,companion) is TemperatureBand.Temperate,-1);
    internal static int[] StarterSlots(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) =>
        ProtectedStarterSlots(type,binary,companion)
            .Where(slot=>Temperature(type,slot,binary,companion) is TemperatureBand.Hot or TemperatureBand.Temperate or TemperatureBand.Cold or TemperatureBand.Freezing)
            .ToArray();
    internal static int SafeStarterSlot(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) =>
        StarterSlots(type,binary,companion).FirstOrDefault(-1);
    internal static int[] ProtectedStarterSlots(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) =>
        Enumerable.Range(EngulfedOrbits(type),OrbitCount-EngulfedOrbits(type))
            .Where(slot=>Temperature(type,slot,binary,companion) is not (TemperatureBand.Scorching or TemperatureBand.Infernal))
            .Where(slot=>
            {
                var radiation=RadiationSystem.Background(Exposure(type,slot,binary,companion),MagneticShielding.Strong,AtmosphereKind.Normal);
                return (radiation*132+50)/100<=RadiationSystem.BarrenThreshold;
            }).ToArray();
    internal static bool RequiresEngineeredStarter(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>SafeStarterSlot(type,binary,companion)<0;
    internal static int StartingOrbit(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)=>
        SafeStarterSlot(type,binary,companion) is var safe && safe>=0?safe:
            ProtectedStarterSlots(type,binary,companion)[0];
    internal static SystemStarType RandomType(Random random) => PickWeighted(random,RandomGroup(random),GenerationWeight);
    internal static (SystemStarType Primary,bool Binary,SystemStarType Companion) RandomConfiguration(Random random)
    {
        var group=RandomGroup(random);
        // Independent rolls: choose the group, then single/binary. Giants are
        // omitted from binary candidates rather than reducing the binary odds.
        var binary=random.Next(3)==0 && group.Any(AllowsBinary);
        var choices=binary?group.Where(AllowsBinary).ToArray():group;
        var primary=PickWeighted(random,choices,GenerationWeight);
        return (primary,binary,binary?PickWeighted(random,SmallStars,CompanionWeight):SystemStarType.RedDwarf);
    }
    internal static bool IsDarkHost(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        static bool Dark(SystemStarType star)=>star is SystemStarType.Nebula or SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole or SystemStarType.BrownDwarf;
        return Dark(type) && (!binary || !AllowsBinary(type) || !AllowsBinary(companion) || Dark(companion));
    }
    internal static int RadiationPower(SystemStarType type,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf) => SingleRadiationPower(type)+(binary && AllowsBinary(type) && AllowsBinary(companion)?SingleRadiationPower(companion):0);
    // Workbook channel mixes, with hostile-star ratings raised to leave
    // ecological penalties (or damage) at their Temperate orbit.
    private static double RadiationHardness(SystemStarType type)=>type switch
    {
        SystemStarType.OrangeStar=>0.85,SystemStarType.RedDwarf=>36,SystemStarType.WhiteDwarf=>20,SystemStarType.RedGiant=>0.7,
        SystemStarType.BlueSupergiant=>80,SystemStarType.NeutronStar=>125,
        SystemStarType.BlackHole or SystemStarType.SupermassiveBlackHole or SystemStarType.BrownDwarf or SystemStarType.Nebula=>0,_=>1,
    };
    private static int SingleRadiationPower(SystemStarType type)=>(int)Math.Round(65*RadiationHardness(type),MidpointRounding.AwayFromZero);
    internal static RadiationSpectrum Exposure(SystemStarType type,int slot,bool binary=false,SystemStarType companion=SystemStarType.RedDwarf)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        var referenceOrbit=4+HeatShift(type);
        var exposure=Math.Round(65*RadiationHardness(type)*Math.Pow((referenceOrbit+1)/(slot+2.0),2),MidpointRounding.AwayFromZero);
        var (particles,photons)=type switch
        {
            SystemStarType.RedDwarf=>(0.55,0.40),SystemStarType.WhiteDwarf=>(0.0,0.95),
            SystemStarType.RedGiant=>(0.45,0.50),SystemStarType.BlueSupergiant=>(0.40,0.55),
            SystemStarType.NeutronStar=>(0.10,0.40),_=>(0.35,0.55),
        };
        var spectrum=new RadiationSpectrum(exposure*particles,exposure*photons,exposure*(1-particles-photons));
        if(binary && AllowsBinary(type) && AllowsBinary(companion))spectrum+=Exposure(companion,slot);
        return spectrum;
    }
    internal static float Size(SystemStarType type) => type switch
    { SystemStarType.SupermassiveBlackHole=>2.6f,SystemStarType.Nebula=>1.4f,SystemStarType.OrangeStar=>0.75f,SystemStarType.NeutronStar=>0.28f,SystemStarType.BlackHole=>0.3f,SystemStarType.BrownDwarf=>0.3f,SystemStarType.RedGiant=>1.75f,SystemStarType.RedDwarf or SystemStarType.WhiteDwarf=>0.35f,SystemStarType.BlueSupergiant=>2.6f,_=>1 };
    internal static float SpritePixelScale(float imageDiameter,SystemStarType type)=>
        Math.Clamp(imageDiameter*Size(type)/15f,0.05f,64*Math.Max(1,Size(type)));
    internal static float GalaxySize(SystemStarType type)=>type switch
    {
        SystemStarType.SupermassiveBlackHole=>3f,SystemStarType.RedGiant=>1.25f,
        SystemStarType.BlueSupergiant=>1.5f,
        SystemStarType.WhiteDwarf or SystemStarType.RedDwarf or SystemStarType.NeutronStar or SystemStarType.BrownDwarf=>0.7f,
        _=>1f,
    };
    internal static string Name(SystemStarType type) => type switch
    { SystemStarType.SupermassiveBlackHole=>"Supermassive Black Hole",SystemStarType.Nebula=>"Nebula",SystemStarType.OrangeStar=>"Orange Star",SystemStarType.RedGiant=>"Red Giant",SystemStarType.RedDwarf=>"Red Dwarf",SystemStarType.WhiteDwarf=>"White Dwarf",SystemStarType.NeutronStar=>"Neutron Star",SystemStarType.BlackHole=>"Black Hole",SystemStarType.BrownDwarf=>"Brown Dwarf",SystemStarType.BlueSupergiant=>"Blue Supergiant",_=>"Yellow Star" };
    internal static float ClimateOffset(TemperatureBand temperature)=>WorldTemperatureSettings.Offset(temperature);
    internal static float UniformTemperature(TemperatureBand temperature)=>WorldTemperatureSettings.Uniform(temperature);
}
