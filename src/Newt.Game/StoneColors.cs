using System.Numerics;
using Newt.Simulation;

namespace Newt.Game;

internal static class StoneColors
{
    internal static string Name(StonePalette palette)=>palette switch
    {
        StonePalette.WarmGray=>"Warm gray",StonePalette.DustyPink=>"Dusty pink",
        StonePalette.RustRed=>"Rust red",StonePalette.OchreGold=>"Ochre gold",
        StonePalette.MossGreen=>"Moss green",StonePalette.BlueGreen=>"Blue green",
        StonePalette.BlueGray=>"Blue gray",StonePalette.LavenderGray=>"Lavender gray",
        StonePalette.BuffSandstone=>"Buff sandstone",StonePalette.ChalkWhite=>"Chalk white",
        StonePalette.BlackGlass=>"Black glass",StonePalette.SilverGneiss=>"Silver gneiss",
        StonePalette.OliveAsh=>"Olive ash",_=>palette.ToString(),
    };
    private static readonly Vector3[] Dark=[new(48,51,53),new(48,51,53),new(68,80,94),new(113,105,94),new(166,153,126),new(130,100,96)];
    private static readonly Vector3[] Light=[new(205,193,162),new(87,86,82),new(125,140,151),new(170,156,137),new(219,209,180),new(190,149,137)];
    private enum Fabric { Beds, Veins, Mottled, Flow, Folded }
    private readonly record struct Rock(Vector3 Ground,Vector3 Secondary,Vector3 Deposit,Vector3 Vein,Fabric Fabric);
    // Base rock, contrasting lithology, mineral deposits and veins. Values remain
    // deliberately muted: green/blue/purple come from mineralogy, never emission.
    private static readonly Rock[] Additional=
    [
        new(new(133,68,51),new(181,111,76),new(93,65,60),new(207,170,126),Fabric.Beds), // Hematite sandstone
        new(new(159,121,56),new(191,157,88),new(108,79,53),new(213,188,137),Fabric.Mottled), // Goethite ironstone
        new(new(67,91,68),new(111,131,84),new(42,62,58),new(183,181,143),Fabric.Veins), // Serpentinite / calcite
        new(new(66,103,96),new(112,137,119),new(51,77,79),new(181,189,169),Fabric.Folded), // Chlorite greenschist
        new(new(72,85,117),new(119,133,155),new(64,65,88),new(187,187,194),Fabric.Folded), // Glaucophane blueschist
        new(new(126,111,139),new(164,143,155),new(90,87,105),new(202,184,178),Fabric.Flow), // Flow-banded rhyolite
        new(new(112,57,67),new(153,83,80),new(65,57,68),new(187,155,129),Fabric.Veins), // Jasper / quartz
        new(new(177,145,105),new(207,180,133),new(132,104,81),new(226,207,166),Fabric.Beds), // Cemented sandstone
        new(new(200,199,187),new(224,215,198),new(143,151,155),new(177,146,134),Fabric.Veins), // Quartzite / iron stains
        new(new(34,33,40),new(62,52,57),new(99,67,53),new(136,132,126),Fabric.Flow), // Obsidian / devitrified bands
        new(new(133,139,141),new(185,181,169),new(67,74,79),new(205,198,181),Fabric.Folded), // Quartz-feldspar / mica gneiss
        new(new(123,127,91),new(160,153,113),new(91,103,91),new(190,179,145),Fabric.Mottled), // Altered volcanic tuff
    ];
    private static float Smooth(float low,float high,float value)
    {
        var t=Math.Clamp((value-low)/(high-low),0,1);return t*t*(3-2*t);
    }
    private static float Noise(Vector3 p,uint seed)
    {
        var x=(int)MathF.Floor(p.X);var y=(int)MathF.Floor(p.Y);var z=(int)MathF.Floor(p.Z);
        var t=p-new Vector3(x,y,z);t=t*t*(new Vector3(3)-2*t);
        float Hash(int dx,int dy,int dz)
        {
            var h=unchecked(seed^(uint)(x+dx)*0x9E3779B9u^(uint)(y+dy)*0x85EBCA6Bu^(uint)(z+dz)*0xC2B2AE35u);
            h=unchecked((h^(h>>16))*0x7FEB352Du);h=unchecked((h^(h>>15))*0x846CA68Bu);
            return ((h^(h>>16))>>8)*(1f/16777216);
        }
        static float Mix(float a,float b,float f)=>a+(b-a)*f;
        return Mix(Mix(Mix(Hash(0,0,0),Hash(1,0,0),t.X),Mix(Hash(0,1,0),Hash(1,1,0),t.X),t.Y),
            Mix(Mix(Hash(0,0,1),Hash(1,0,1),t.X),Mix(Hash(0,1,1),Hash(1,1,1),t.X),t.Y),t.Z);
    }
    private static float Fractal(Vector3 p,uint seed)=>0.62f*Noise(p,seed)+
        0.27f*Noise(p*2.07f+new Vector3(13.7f,-8.1f,4.3f),seed^0x85EBCA6Bu)+
        0.11f*Noise(p*4.11f+new Vector3(-5.3f,17.9f,9.7f),seed^0xC2B2AE35u);
    private static Vector3 GeologicalColor(Rock rock,Vector3 point,uint seed,float broad,int variant)
    {
        point=(variant%3) switch {0=>point,1=>new(point.Z,point.X,point.Y),_=>new(point.Y,point.Z,point.X)};
        seed=unchecked(seed+(uint)variant*0x9E3779B9u);
        var warp=new Vector3(Noise(point*0.7f,seed),Noise(point*0.7f,seed^0xA24BAED5u),Noise(point*0.7f,seed^0x9FB21C65u))-new Vector3(0.5f);
        var p=point+warp*1.8f;
        var lithology=Fractal(p*0.65f,seed^0xD1B54A35u);
        var deposits=Fractal(p*(rock.Fabric is Fabric.Beds?new Vector3(1.1f,0.55f,0.8f):new Vector3(0.9f,1.15f,0.75f)),seed^0x94D049BBu);
        var color=Vector3.Lerp(rock.Ground,rock.Secondary,Smooth(0.25f,0.75f,lithology));
        color=Vector3.Lerp(color,rock.Deposit,Smooth(0.38f,0.72f,deposits)*(rock.Fabric is Fabric.Mottled?0.85f:0.65f));
        // Independent warped fracture fields intersect and branch; variable widths
        // and patch masks keep seams from becoming equally spaced contour bands.
        var width=0.025f+Noise(p*0.8f,seed^0xDB4F0B91u)*0.045f;
        var main=1-Smooth(width,width+0.075f,MathF.Abs(Noise(p*1.45f,seed^0xBBE05633u)-0.5f));
        var branch=(1-Smooth(width*0.55f,width+0.045f,MathF.Abs(Noise(p*2.1f,seed^0xA0F2EC75u)-0.5f)))*
            Smooth(0.48f,0.75f,deposits);
        var vein=Math.Max(main,branch)*Smooth(0.29f,0.62f,Fractal(p*0.95f,seed^0x89E18285u));
        var strength=rock.Fabric switch {Fabric.Mottled=>0.22f,Fabric.Beds=>0.25f,Fabric.Flow=>0.3f,_=>0.62f};
        return Vector3.Lerp(color,rock.Vein,vein*strength);
    }

    private static Vector3 PaletteColor(StonePalette palette,Vector3 point,uint seed,float broad)=>
        (int)palette<Dark.Length?Vector3.Lerp(Dark[(int)palette],Light[(int)palette],broad):
        GeologicalColor(Additional[(int)palette-Dark.Length],point,seed,broad,(int)palette-Dark.Length);

    internal static (byte R,byte G,byte B) Sample(SimulationWorld world,GridPosition tile)=>SampleColor(world,tile,true);
    internal static (byte R,byte G,byte B) SampleFormation(SimulationWorld world,GridPosition tile)=>SampleColor(world,tile,false);
    private static (byte R,byte G,byte B) SampleColor(SimulationWorld world,GridPosition tile,bool grain)
    {
        Vector3 point;
        if(world.Body is WorldBody.Planetoid)
            point=PlanetoidLayout.Direction(tile.X+0.5f,tile.Y+0.5f,PlanetoidLayout.FaceSize(world.Width),
                PlanetoidLayout.FaceAt(tile.X,tile.Y,PlanetoidLayout.FaceSize(world.Width)))*(world.Width/(6*MathF.PI*18));
        else
        {
            var angle=(tile.X+0.5f)/world.Width*MathF.Tau;
            var radius=world.Width/(MathF.Tau*18);
            point=new(MathF.Cos(angle)*radius,(tile.Y+0.5f)/18,MathF.Sin(angle)*radius);
        }
        var source=world.Seed^(world.StoneColor is StonePalette.Mixed?world.MixedStoneSeed:0);
        var seed=unchecked((uint)(source^(source>>32)));
        var broad=Smooth(0.22f,0.78f,Fractal(point*0.65f,seed));
        Vector3 color;
        if(world.StoneColor is StonePalette.Mixed)
        {
            var assortment=world.MixedStoneColors;
            var first=0;var second=0;var best=float.NegativeInfinity;var next=float.NegativeInfinity;
            for(var i=0;i<assortment.Count;i++)
            {
                var score=Fractal(point*0.7f,unchecked(seed^(uint)assortment[i]*0x9E3779B9u));
                if(score>best){next=best;second=first;best=score;first=i;}
                else if(score>next){next=score;second=i;}
            }
            // Independent lithology fields form irregular territories, rather than
            // arranging the selected colors as repeated bands of one noise value.
            var a=PaletteColor(assortment[first],point,seed,broad);
            var b=PaletteColor(assortment[second],point,seed,broad);
            color=Vector3.Lerp(b,a,0.5f+0.5f*Smooth(0,0.12f,best-next));
        }
        else color=PaletteColor(world.StoneColor,point,seed,broad);
        var hash=unchecked(world.Seed^(ulong)(uint)tile.X*2654435761UL^(ulong)(uint)tile.Y*2246822519UL);
        hash=unchecked((hash^(hash>>30))*0xBF58476D1CE4E5B9UL);
        if(grain)color*=(int)world.StoneColor<Dark.Length?0.96f+(hash%101)/1250f:0.98f+(hash%101)/2500f;
        return((byte)Math.Clamp(MathF.Round(color.X),0,255),(byte)Math.Clamp(MathF.Round(color.Y),0,255),(byte)Math.Clamp(MathF.Round(color.Z),0,255));
    }
}


