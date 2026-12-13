namespace Newt.Simulation;

public enum StonePalette : byte
{
    Mixed, Charcoal, Slate, WarmGray, Cream, DustyPink,
    RustRed, OchreGold, MossGreen, BlueGreen, BlueGray, LavenderGray,
    Burgundy, BuffSandstone, ChalkWhite, BlackGlass, SilverGneiss, OliveAsh,
}

public static class StonePalettes
{
    public static IReadOnlyList<StonePalette> All { get; }=Array.AsReadOnly(Enum.GetValues<StonePalette>());
    public static int Count=>All.Count;
    public static StonePalette Pick(Random random)=>random.Next(2)==0?StonePalette.Mixed:All[1+random.Next(Count-1)];
    public static StonePalette FromSeed(ulong seed)
    {
        var hash=unchecked(seed+0x9E3779B97F4A7C15UL);
        hash=unchecked((hash^(hash>>30))*0xBF58476D1CE4E5B9UL);
        hash=unchecked((hash^(hash>>27))*0x94D049BB133111EBUL);hash^=hash>>31;
        return (hash&1)==0?StonePalette.Mixed:All[1+(int)((hash>>1)%(ulong)(Count-1))];
    }
}

public sealed partial class SimulationWorld
{
    public StonePalette StoneColor { get; internal set; } = StonePalette.Mixed;
    public const int MixedStonePaletteCount=4;
    public ulong MixedStoneSeed {get;private set;}
    private ulong _mixedStoneSource;
    private IReadOnlyList<StonePalette>? _mixedStoneColors;
    public IReadOnlyList<StonePalette> MixedStoneColors
    {
        get
        {
            var source=Seed^MixedStoneSeed;
            if(_mixedStoneColors is null || _mixedStoneSource!=source)
            {
                _mixedStoneSource=source;
                var colors=StonePalettes.All.Where(p=>p is not StonePalette.Mixed).ToArray();
                var state=source;
                for(var i=0;i<MixedStonePaletteCount;i++)
                {
                    state=unchecked(state+0x9E3779B97F4A7C15UL);
                    var hash=unchecked((state^(state>>30))*0xBF58476D1CE4E5B9UL);
                    hash=unchecked((hash^(hash>>27))*0x94D049BB133111EBUL);hash^=hash>>31;
                    var other=i+(int)(hash%(ulong)(colors.Length-i));
                    (colors[i],colors[other])=(colors[other],colors[i]);
                }
                _mixedStoneColors=Array.AsReadOnly(colors.Take(MixedStonePaletteCount).ToArray());
            }
            return _mixedStoneColors;
        }
    }
    public void SetMixedStoneSeed(ulong seed)
    {
        if(MixedStoneSeed==seed)return;
        MixedStoneSeed=seed;_mixedStoneColors=null;
        if(StoneColor is StonePalette.Mixed)TerrainGeometryChanged?.Invoke(null);
    }
}
