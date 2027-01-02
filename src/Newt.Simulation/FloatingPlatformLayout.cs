using System.Numerics;

namespace Newt.Simulation;

public readonly record struct FloatingPlatformSettings(WorldMapType MapType,WorldMoisture Moisture,TemperatureBand? Temperature=null);

/// <summary>Geodesic habitats and bridges following a gas giant's spherical surface.</summary>
public sealed class FloatingPlatformLayout
{
    public const float HeightOffset=SimulationWorld.GasGiantNavigationHeight+.6f;
    internal const float BridgeDeckElevation=.15f;
    private const float DiskAngle=.30f;
    private readonly byte[] _tiles,_owners;
    private readonly int _width,_height;
    private readonly Vector3[] _directions;
    public IReadOnlyList<GridPosition> Centers { get; }
    public IReadOnlyList<Vector3> Directions { get; }
    public IReadOnlyList<(int From,int To)> Bridges { get; }
    public float PlatformRadius { get; }
    public WorldMapType MapType { get; }
    public IReadOnlyList<FloatingPlatformSettings> Settings { get; }
    public static int CountForSeed(ulong seed)=>new Random(unchecked((int)(seed^(seed>>32)^0x50C0B17UL))).Next(1,6);
    public static float GasNavigationHeight=>SimulationWorld.GasGiantNavigationHeight-HeightOffset;

    internal FloatingPlatformLayout(int width,int height,ulong seed,WorldMapType mapType,
        IReadOnlyList<FloatingPlatformSettings>? settings=null,WorldMoisture moisture=WorldMoisture.Normal)
    {
        if(width%3!=0 || height!=width/3*2)throw new ArgumentException("Platforms require the gas giant's six-face atlas.");
        if(settings is {Count:<1 or >5})throw new ArgumentException("One to five platform settings are supported.",nameof(settings));
        var count=settings?.Count??CountForSeed(seed);
        var choices=Enumerable.Range(0,count).Select(i=>settings is not null && i<settings.Count?settings[i]:new FloatingPlatformSettings(mapType,moisture)).ToArray();
        if(choices.Any(choice=>choice.MapType is not (WorldMapType.Continents or WorldMapType.Archipelago or WorldMapType.Pangaea or WorldMapType.Marble) || !Enum.IsDefined(choice.Moisture) || choice.Temperature is {} temperature && !Enum.IsDefined(temperature)))
            throw new ArgumentException("Each platform needs a procedural map and valid moisture.",nameof(settings));
        Settings=Array.AsReadOnly(choices);_width=width;_height=height;MapType=mapType;
        _tiles=new byte[width*height];_owners=new byte[width*height];
        var radius=PlanetoidRadius(width);PlatformRadius=radius*DiskAngle;
        var random=new Random(unchecked((int)(seed^(seed>>32)^0x46504C54UL)));
        var centers=new GridPosition[count];_directions=new Vector3[count];
        for(var i=0;i<count;i++)
        {
            for(var attempt=0;;attempt++)
            {
                if(attempt>1024)throw new InvalidOperationException("Could not separate platform centers.");
                var y=(float)(random.NextDouble()*2-1);var angle=(float)(random.NextDouble()*Math.Tau);
                var band=MathF.Sqrt(1-y*y);var direction=new Vector3(band*MathF.Cos(angle),y,band*MathF.Sin(angle));
                var separated=true;
                for(var previous=0;previous<i;previous++)
                {
                    var dot=Vector3.Dot(direction,_directions[previous]);
                    if(dot>MathF.Cos(.85f) || dot<-.97f){separated=false;break;}
                }
                if(!separated)continue;
                var atlas=PlanetoidLayout.AtlasPosition(direction,width/3);
                centers[i]=new((int)atlas.X,(int)atlas.Y);
                _directions[i]=DirectionAt(centers[i]);break;
            }
        }
        Centers=Array.AsReadOnly(centers);Directions=Array.AsReadOnly(_directions);
        var candidates=new List<(int From,int To,double Weight)>();
        for(var a=0;a<count;a++)for(var b=a+1;b<count;b++)
            candidates.Add((a,b,Math.Acos(Math.Clamp(Vector3.Dot(_directions[a],_directions[b]),-1,1))*(.65+random.NextDouble()*.7)));
        var groups=Enumerable.Range(0,count).ToArray();
        int Root(int i){while(groups[i]!=i)i=groups[i];return i;}
        var bridges=new List<(int From,int To)>();
        foreach(var edge in candidates.OrderBy(edge=>edge.Weight))
        {
            var a=Root(edge.From);var b=Root(edge.To);if(a==b)continue;
            groups[a]=b;bridges.Add((edge.From,edge.To));
        }
        var extras=candidates.Where(edge=>!bridges.Contains((edge.From,edge.To))).ToArray();
        if(extras.Length>0 && random.Next(2)==0)
        {var extra=extras[random.Next(extras.Length)];bridges.Add((extra.From,extra.To));}
        Bridges=bridges.AsReadOnly();
        var normals=bridges.Select(edge=>Vector3.Normalize(Vector3.Cross(_directions[edge.From],_directions[edge.To]))).ToArray();
        var bridgeSine=MathF.Sin(Math.Max(.025f,3.5f/radius));var diskCosine=MathF.Cos(DiskAngle);
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
        {
            var point=new GridPosition(x,y);var index=y*width+x;var direction=DirectionAt(point);
            var closest=-2f;
            for(var i=0;i<count;i++)
            {
                var dot=Vector3.Dot(direction,_directions[i]);
                if(dot>closest){closest=dot;_owners[index]=(byte)i;}
                if(dot>=diskCosine)_tiles[index]=1;
            }
            if(_tiles[index]!=0)continue;
            for(var edge=0;edge<bridges.Count;edge++)
            {
                var normal=normals[edge];if(Math.Abs(Vector3.Dot(direction,normal))>bridgeSine)continue;
                var (from,to)=bridges[edge];
                if(Vector3.Dot(Vector3.Cross(_directions[from],direction),normal)>=0 &&
                    Vector3.Dot(Vector3.Cross(direction,_directions[to]),normal)>=0)
                {_tiles[index]=2;break;}
            }
        }
    }
    private static float PlanetoidRadius(int width)=>width/3f*2/MathF.PI;
    public Vector3 DirectionAt(GridPosition tile)=>PlanetoidLayout.Direction(tile.X+.5f,tile.Y+.5f,_width/3,PlanetoidLayout.FaceAt(tile.X,tile.Y,_width/3));
    public bool Contains(GridPosition tile)=>tile.X>=0 && tile.X<_width && tile.Y>=0 && tile.Y<_height && _tiles[tile.Y*_width+tile.X]!=0;
    public bool IsBridge(GridPosition tile)=>Contains(tile) && _tiles[tile.Y*_width+tile.X]==2;
    public int PlatformIndex(GridPosition tile)=>tile.X>=0 && tile.X<_width && tile.Y>=0 && tile.Y<_height?_owners[tile.Y*_width+tile.X]:0;
    internal GridPosition SourcePosition(GridPosition tile,int platform,int span)
    {
        var center=_directions[platform];var direction=DirectionAt(tile);
        var axis=Math.Abs(center.Y)>.9f?Vector3.UnitX:Vector3.UnitY;
        var east=Vector3.Normalize(Vector3.Cross(axis,center));var north=Vector3.Cross(center,east);
        var scale=PlanetoidRadius(_width)/Math.Max(.1f,Vector3.Dot(direction,center));
        return new(Math.Clamp((int)(span/2f+Vector3.Dot(direction,east)*scale),0,span-1),
            Math.Clamp((int)(span/2f+Vector3.Dot(direction,north)*scale),0,span-1));
    }
    internal bool IsWall(SimulationWorld world,GridPosition tile)
    {
        if(!Contains(tile))return false;
        for(var dy=-1;dy<=1;dy++)for(var dx=-1;dx<=1;dx++)
            if(!Contains(PlanetoidLayout.Offset(tile,dx,dy,_width/3)))return true;
        return false;
    }
    /// <summary>Grade the habitat approaches once during generation, preserving terrain beyond the ramps.</summary>
    internal void BlendBridgeApproaches(SimulationWorld world)
    {
        if(Bridges.Count==0)return;
        var reach=Math.Clamp((int)MathF.Ceiling(PlatformRadius*.55f),4,12);
        var distance=new int[_tiles.Length];Array.Fill(distance,-1);
        var queue=new Queue<GridPosition>();
        for(var y=0;y<_height;y++)for(var x=0;x<_width;x++)
        {
            var tile=new GridPosition(x,y);
            if(!IsBridge(tile) || IsWall(world,tile))continue;
            distance[y*_width+x]=0;queue.Enqueue(tile);
        }
        while(queue.TryDequeue(out var tile))
        {
            var nextDistance=distance[tile.Y*_width+tile.X]+1;
            if(nextDistance>=reach)continue;
            for(var dy=-1;dy<=1;dy++)for(var dx=-1;dx<=1;dx++)
            {
                if(dx==0 && dy==0)continue;
                var next=PlanetoidLayout.Offset(tile,dx,dy,_width/3);var index=next.Y*_width+next.X;
                if(distance[index]>=0 || !Contains(next) || IsWall(world,next))continue;
                distance[index]=nextDistance;queue.Enqueue(next);
                if(IsBridge(next))continue;
                var amount=nextDistance/(float)reach;
                amount=amount*amount*(3-2*amount);
                world.SetElevation(next,BridgeDeckElevation+(world.GetElevation(next)-BridgeDeckElevation)*amount);
            }
        }
    }
    internal void ApplyWalls(SimulationWorld world)
    {
        for(var y=0;y<_height;y++)for(var x=0;x<_width;x++)
        {
            var tile=new GridPosition(x,y);
            if(!Contains(tile))
            {world.SetStructuralTerrain(tile,Terrain.Atmosphere,SimulationWorld.MaximumGroundElevation);world.SetBiome(tile,Biome.None);}
            else if(IsWall(world,tile))world.SetStructuralTerrain(tile,Terrain.MegaWall,SimulationWorld.MegaWallElevation);
            else if(IsBridge(tile))
            {world.ClearFreshwaterForTerrainRebuild(tile);world.SetStructuralTerrain(tile,Terrain.Plains,BridgeDeckElevation);world.SetSurfaceCover(tile,SurfaceCover.None,0);world.SetBiome(tile,Biome.None);}
        }
    }
    internal float AdjustMoisture(GridPosition tile,float moisture)=>!Contains(tile)?0:Settings[PlatformIndex(tile)].Moisture switch
    {
        WorldMoisture.None=>0,WorldMoisture.VeryLow=>Math.Min(.14f,moisture*.35f),
        WorldMoisture.Low=>moisture*.65f,WorldMoisture.High=>Math.Min(1,moisture+.2f),_=>moisture,
    };
}
