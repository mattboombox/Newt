namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private bool _gradualClimateBiomes;
    private readonly Dictionary<int,(Biome Biome,long Until)> _climateBiomeChanges=[];
    private readonly PriorityQueue<int,long> _climateBiomeQueue=new();
    internal void EnableGradualClimateBiomes()=>_gradualClimateBiomes=true;
    internal void ClearClimateBiomeChanges()
    {
        _climateBiomeChanges.Clear();_climateBiomeQueue.Clear();
    }
    internal void SetClimateBiome(GridPosition tile,Biome biome)
    {
        var index=GetIndex(tile);
        if(!_gradualClimateBiomes || Atmosphere is AtmosphereKind.None && GetBiome(tile) is Biome.Desert ||
            LifeLevel is not LifeLevel.Complex && GetBiome(tile) is Biome.Arctic && !LifeSystem.SupportsNonlivingBiome(this,Biome.Arctic) ||
            GetTerrain(tile) is Terrain.Glacier or Terrain.MegaWall or
            Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice ||
            GetSurfaceWater(tile) is not SurfaceWaterKind.None ||
            GetBiome(tile) is Biome.River or Biome.Lake or Biome.FrozenLake ||
            GetSurfaceCover(tile) is not SurfaceCover.None)
        {
            _climateBiomeChanges.Remove(index);SetBiome(tile,biome);return;
        }
        if(GetBiome(tile)==biome){_climateBiomeChanges.Remove(index);return;}
        if(_climateBiomeChanges.TryGetValue(index,out var pending))
        {
            _climateBiomeChanges[index]=(biome,pending.Until);return;
        }
        var until=Tick+LifeSystem.RecoveryDelaySeconds(Seed,tile)*TicksPerSecond;
        _climateBiomeChanges[index]=(biome,until);_climateBiomeQueue.Enqueue(index,until);
    }
    private void AdvanceClimateBiomeChanges()
    {
        var budget=256;
        while(budget-->0 && _climateBiomeQueue.TryPeek(out var index,out var until) && until<=Tick)
        {
            _climateBiomeQueue.Dequeue();
            if(!_climateBiomeChanges.TryGetValue(index,out var pending)||pending.Until!=until)continue;
            _climateBiomeChanges.Remove(index);
            // Re-evaluate after rivers, impacts or a second setting change.
            var tile=GetPosition(index);
            SetBiome(tile,ClimateSystem.GetClimateBiome(this,tile));
        }
        if(_climateBiomeChanges.Count==0)_climateBiomeQueue.Clear();
    }
}
