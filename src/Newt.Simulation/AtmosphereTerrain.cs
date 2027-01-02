namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly HashSet<int> _oceanCoveredGlaciers=[];

    /// <summary>The water surface above permanent ground ice, or the exposed terrain.</summary>
    public Terrain GetSurfaceTerrain(GridPosition tile)
    {
        if(IsGasGiant)return Terrain.Atmosphere;
        var index=GetIndex(tile);
        return _terrain[index] is Terrain.Glacier && _oceanCoveredGlaciers.Contains(index) &&
            HasOceans && AtmosphereSettings.HasLiquidWater(Atmosphere) && _elevation[index]<SeaLevel
            ? TerrainClassifier.ClassifyOcean(SeaLevel-_elevation[index],IceSurfaceTemperature(tile)) : _terrain[index];
    }

    // Preserve glacier appearance and nutrition; only locomotion sees a mountain.
    internal Terrain GetMovementTerrain(GridPosition tile)
    {
        var surface = GetSurfaceTerrain(tile);
        return surface is Terrain.Glacier && GetElevation(tile) > TerrainClassifier.MountainElevationThreshold
            ? Terrain.Mountain : surface;
    }

    internal void SetGlacierOceanCoverage(GridPosition tile,bool covered)
    {
        var index=GetIndex(tile);
        var changed=covered ? _oceanCoveredGlaciers.Add(index) : _oceanCoveredGlaciers.Remove(index);
        if(changed)TerrainGeometryChanged?.Invoke(tile);
    }

    public const int GlacierMeltMinimumSeconds=30,GlacierMeltMaximumSeconds=120;
    private readonly Dictionary<GridPosition,long> _glacierMeltTicks=[];
    private readonly PriorityQueue<GridPosition,long> _glacierMeltQueue=new();
    public int MeltingGlacierCount=>_glacierMeltTicks.Count;
    public bool IsGlacierMelting(GridPosition tile)=>_glacierMeltTicks.ContainsKey(tile);
    internal void RecalculateClimateGlaciers()=>RecalculateAtmosphereGlaciers();

    private void UpdateGlacierMeltForTemperature(GridPosition tile)
    {
        if(GetTerrain(tile) is not Terrain.Glacier)return;
        if(Glaciers.CanPersist(this,tile))
        {
            _glacierMeltTicks.Remove(tile);
            if(_glacierMeltTicks.Count==0)_glacierMeltQueue.Clear();
            return;
        }
        if(_glacierMeltTicks.ContainsKey(tile))return;
        var hash=unchecked(Seed^(ulong)(uint)tile.X*2654435761UL^(ulong)(uint)tile.Y*2246822519UL);
        var until=Tick+(GlacierMeltMinimumSeconds+(long)(hash%(GlacierMeltMaximumSeconds-GlacierMeltMinimumSeconds+1)))*TicksPerSecond;
        _glacierMeltTicks[tile]=until;_glacierMeltQueue.Enqueue(tile,until);
    }

    public void SetAtmosphere(AtmosphereKind atmosphere)
    {
        if(IsGasGiant)return;
        if(!Enum.IsDefined(atmosphere))throw new ArgumentOutOfRangeException(nameof(atmosphere));
        if(Atmosphere==atmosphere)return;
        EnableGradualClimateBiomes();
        var before=Array.IndexOf(TerraformAtmospheres,Atmosphere);
        var previousLife=LifeLevel;
        Atmosphere=atmosphere;
        var permittedLife=AtmosphereSettings.HasLiquidWater(atmosphere)?AtmosphereSettings.AllowedLife(atmosphere,previousLife,MoistureLevel):LifeLevel.Sterile;
        LifeLevel=permittedLife;
        if(permittedLife!=previousLife || atmosphere is AtmosphereKind.Thick)
            LifeSystem.SetLevel(this,permittedLife);
        if(!_applyingTerraformAtmosphere && _terraformBases[2] is {} baseline)
            _terraformBases[2]=Math.Clamp(baseline+Array.IndexOf(TerraformAtmospheres,atmosphere)-before,0,TerraformAtmospheres.Length-1);
        SetMoistureLevel(MoistureLevel);
        RecalculateAtmosphereTerrain();
    }
    private void RecalculateAtmosphereTerrain()
    {
        HasOceans=MoistureLevel is not WorldMoisture.None && AtmosphereSettings.HasLiquidWater(Atmosphere);
        NaturalSpringsEnabled=MoistureLevel is not WorldMoisture.None && AtmosphereSettings.HasNaturalRivers(Atmosphere);
        if(!HasOceans)DisablePlanktonRecovery();
        TerrainClassifier.RebuildAll(this);
        WorldGenerator.ReconcileNaturalSprings(this);
        RecalculateAtmosphereGlaciers();
        RadiationRevision++;TerrainGeometryChanged?.Invoke(null);
    }
    private void RecalculateAtmosphereGlaciers(bool seed=true)
    {
        for(var y=0;y<Height;y++)for(var x=0;x<Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(GetTerrain(tile) is not Terrain.Glacier)continue;
            UpdateGlacierMeltForTemperature(tile);
        }
        if(seed)Glaciers.Seed(this);
        if(_glacierMeltTicks.Count==0)_glacierMeltQueue.Clear();
    }
    private void AdvanceAtmosphereGlacierMelt()
    {
        if(Tick%TicksPerSecond!=0 || _glacierMeltTicks.Count==0)return;
        var changed=false;var budget=64;
        while(budget>0 && _glacierMeltQueue.TryPeek(out var tile,out var until) && until<=Tick)
        {
            _glacierMeltQueue.Dequeue();
            if(!_glacierMeltTicks.TryGetValue(tile,out var scheduled)||scheduled!=until)continue;
            _glacierMeltTicks.Remove(tile);budget--;
            if(GetTerrain(tile) is not Terrain.Glacier || Glaciers.CanPersist(this,tile))continue;
            var surface=GetSurfaceTerrain(tile);
            SetClimateTerrain(tile,surface is Terrain.Glacier ? Terrain.Plains : surface);
            SetGlacierOceanCoverage(tile,false);
            TerrainClassifier.RefreshImpactLandform(this,tile);
            SetClimateBiome(tile,ClimateSystem.GetClimateBiome(this,tile));changed=true;
        }
        if(!changed)
        {
            if(_glacierMeltTicks.Count==0)RecalculateAtmosphereGlaciers(seed:false);
            return;
        }
        ClimateRevision++;
        if(Tick%(10*TicksPerSecond)==0 || _glacierMeltTicks.Count==0)
        {
            TerrainClassifier.RebuildAll(this);
            WorldGenerator.ReconcileNaturalSprings(this);
            RecalculateAtmosphereGlaciers(seed:false);
        }
    }
}
