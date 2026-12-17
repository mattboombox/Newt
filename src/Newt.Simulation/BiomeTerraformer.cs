using System.Collections;

namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private BitArray? _terraformBiomeVisited,_terraformBiomePending;
    private readonly Queue<int> _terraformBiomeFrontier=new();
    private long _nextTerraformBiomeTick;
    internal bool IsTerraformBiomePending(GridPosition tile)=>_terraformBiomePending?[GetIndex(tile)] is true;
    internal void ResetBiomeTerraforming()
    {
        _terraformBiomeVisited=_terraformBiomePending=null;_terraformBiomeFrontier.Clear();
    }
    private void StartBiomeTerraformer(GridPosition source)
    {
        if(Atmosphere is AtmosphereKind.Thick || MoistureLevel is WorldMoisture.None)return;
        if(LifeLevel is not LifeLevel.Complex)
        {
            // Upgrade life without triggering planet-wide stone recovery.
            LifeLevel=LifeLevel.Complex;ClearLifeRecovery();ClearClimateBiomeChanges();
            EnablePlanktonRecovery();
        }
        ClearLifeRecovery();
        if(_terraformBiomeVisited is null)
        {
            _terraformBiomeVisited=new BitArray(_terrain.Length);
            _terraformBiomePending=new BitArray(_terrain.Length);
            for(var i=0;i<_terrain.Length;i++)
                _terraformBiomePending[i]=_biomes[i] is Biome.None &&
                    _terrain[i] is not (Terrain.MegaWall or Terrain.Glacier or Terrain.Ice or Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows);
        }
        var index=GetIndex(source);
        // Multiple terraformers start additional fronts instead of replacing progress.
        _terraformBiomeVisited[index]=true;_terraformBiomeFrontier.Enqueue(index);
        _nextTerraformBiomeTick=Tick;
    }
    private void AdvanceBiomeTerraformers()
    {
        if(LifeLevel is not LifeLevel.Complex || _terraformBiomeFrontier.Count==0 || Tick<_nextTerraformBiomeTick ||
            !_terraformBuildings.Values.Contains(TerraformBuildingKind.Terraformer))return;
        _nextTerraformBiomeTick=Tick+TicksPerSecond;
        var layer=Math.Min(_terraformBiomeFrontier.Count,8192);
        while(layer-->0)
        {
            var index=_terraformBiomeFrontier.Dequeue();var tile=GetPosition(index);
            _terraformBiomePending![index]=false;
            if(GetSurfaceCover(tile) is SurfaceCover.Stone)SetSurfaceCover(tile,SurfaceCover.None,0);
            SetBiome(tile,ClimateSystem.GetClimateBiome(this,tile));
            foreach(var direction in CardinalDirections)
            {
                var neighbor=OffsetTile(tile,direction);
                if(!Contains(neighbor))continue;
                var next=GetIndex(neighbor);
                if(_terraformBiomeVisited![next])continue;
                _terraformBiomeVisited[next]=true;_terraformBiomeFrontier.Enqueue(next);
            }
        }
        if(_terraformBiomeFrontier.Count==0)
        {
            foreach(var source in _terraformBuildings.Where(pair=>pair.Value is TerraformBuildingKind.Terraformer)
                .Select(pair=>pair.Key).ToArray())
            {
                _terraformBuildings.Remove(source);
                AddApeRuin(GetIndex(source));
                TerrainGeometryChanged?.Invoke(source);
            }
            ResetBiomeTerraforming();
        }
    }
}
