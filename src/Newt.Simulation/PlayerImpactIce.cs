namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int PlayerImpactIceRecoveryTicks=30*TicksPerSecond;
    private readonly Dictionary<GridPosition,long> _brokenImpactIce=[];
    private readonly PriorityQueue<GridPosition,long> _brokenImpactIceQueue=new();

    public bool IsIceBroken(GridPosition tile)=>_brokenImpactIce.TryGetValue(tile,out var until) && Tick<until;
    internal float IceSurfaceTemperature(GridPosition tile)=>IsIceBroken(tile)
        ?Math.Max(ClimateSystem.FreezingThreshold,GetTemperature(tile)):GetTemperature(tile);

    internal int BreakPlayerImpactIce(GridPosition center,int radius)
    {
        if(!Contains(center) || IsAtmosphericTile(center) || !CanBreakPlayerImpactIce(center))return 0;
        var broken=0;var visited=new HashSet<GridPosition>();
        for(var dy=-radius;dy<=radius;dy++)for(var dx=-radius;dx<=radius;dx++)
        {
            if(dx*dx+dy*dy>radius*radius)continue;
            var tile=OffsetTile(center,new(dx,dy));
            if(!Contains(tile) || !visited.Add(tile) || IsAtmosphericTile(tile))continue;
            if(!CanBreakPlayerImpactIce(tile))continue;
            var until=Tick+PlayerImpactIceRecoveryTicks;
            _brokenImpactIce[tile]=until;_brokenImpactIceQueue.Enqueue(tile,until);
            RefreshPlayerImpactIce(tile);broken++;
        }
        return broken;
    }

    private bool CanBreakPlayerImpactIce(GridPosition tile)=>IsIceBroken(tile) || GetSurfaceTerrain(tile) is Terrain.Ice ||
        GetSurfaceWater(tile) is SurfaceWaterKind.FreshwaterLake && GetBiome(tile) is Biome.Arctic or Biome.FrozenLake;

    private void RefreshPlayerImpactIce(GridPosition tile)
    {
        // A floating ice cover can break above a submerged glacier without
        // excavating the permanent ice beneath the water.
        if(GetTerrain(tile) is not Terrain.Glacier)TerrainClassifier.RefreshImpactLandform(this,tile);
        ClimateSystem.RebuildBiomeAt(this,tile);
        ClimateRevision++;InvalidateTransportNetwork();TerrainGeometryChanged?.Invoke(tile);
    }

    private void AdvancePlayerImpactIce()
    {
        while(_brokenImpactIceQueue.TryPeek(out var tile,out var until) && until<=Tick)
        {
            _brokenImpactIceQueue.Dequeue();
            if(!_brokenImpactIce.TryGetValue(tile,out var current) || current!=until)continue;
            _brokenImpactIce.Remove(tile);RefreshPlayerImpactIce(tile);
        }
        if(_brokenImpactIce.Count==0)_brokenImpactIceQueue.Clear();
    }
}
