namespace Newt.Simulation;

public enum TerraformBuildingKind : byte
{ GeothermalHeater,HeatExtractor,FieldGenerator,FieldDampener,AtmosphereGenerator,AtmosphericScrubber,Terraformer }

public sealed partial class SimulationWorld
{
    private readonly Dictionary<GridPosition,TerraformBuildingKind> _terraformBuildings=[];
    private readonly int?[] _terraformBases=new int?[3];
    private bool _applyingTerraformTemperature;
    private bool _applyingTerraformAtmosphere;
    internal void NotifyTerraformTemperatureChange(TemperatureBand previous)
    {
        SetMoistureLevel(MoistureLevel);
        if(_applyingTerraformTemperature || _terraformBases[0] is not {} baseline)return;
        _terraformBases[0]=Math.Clamp(baseline+Array.IndexOf(TerraformTemperatures,ConfiguredTemperature)-Array.IndexOf(TerraformTemperatures,previous),0,TerraformTemperatures.Length-1);
    }
    public IReadOnlyDictionary<GridPosition,TerraformBuildingKind> TerraformBuildings=>_terraformBuildings;
    private readonly Dictionary<int,float> _terraformLocalTemperatureOffsets=[];
    public float GetTerraformLocalTemperatureOffset(GridPosition tile)=>_terraformLocalTemperatureOffsets.GetValueOrDefault(GetIndex(tile));
    private void RebuildTerraformLocalTemperatures()
    {
        _terraformLocalTemperatureOffsets.Clear();
        foreach(var (source,kind) in _terraformBuildings)
        {
            if(kind is not (TerraformBuildingKind.GeothermalHeater or TerraformBuildingKind.HeatExtractor))continue;
            var seen=new HashSet<GridPosition>();
            for(var dy=-3;dy<=3;dy++)for(var dx=-3;dx<=3;dx++)
            {
                var distance=Math.Abs(dx)+Math.Abs(dy);if(distance>=4)continue;
                var tile=OffsetTile(source,new(dx,dy));
                if(!Contains(tile)||!seen.Add(tile))continue;
                var index=GetIndex(tile);
                var heat=(kind is TerraformBuildingKind.GeothermalHeater?1:-1)*0.06f*(1-distance/4f);
                _terraformLocalTemperatureOffsets[index]=Math.Clamp(_terraformLocalTemperatureOffsets.GetValueOrDefault(index)+heat,-0.15f,0.15f);
            }
        }
    }
    public TerraformBuildingKind? GetTerraformBuilding(GridPosition tile)=>_terraformBuildings.TryGetValue(tile,out var kind)?kind:null;
    public static string TerraformBuildingName(TerraformBuildingKind kind)=>kind switch
    {
        TerraformBuildingKind.GeothermalHeater=>"Geothermal Heater",TerraformBuildingKind.HeatExtractor=>"Heat Extractor",
        TerraformBuildingKind.FieldGenerator=>"Field Generator",TerraformBuildingKind.FieldDampener=>"Field Dampener",
        TerraformBuildingKind.AtmosphereGenerator=>"Atmosphere Generator",TerraformBuildingKind.Terraformer=>"Terraformer",_=>"Atmospheric Scrubber",
    };
    private static int TerraformSetting(TerraformBuildingKind kind)=>kind is TerraformBuildingKind.Terraformer?-1:(int)kind/2;
    private static int TerraformDirection(TerraformBuildingKind kind)=>(int)kind%2==0?1:-1;
    private static readonly TemperatureBand[] TerraformTemperatures=WorldTemperatureSettings.Levels;
    private static readonly AtmosphereKind[] TerraformAtmospheres=[AtmosphereKind.None,AtmosphereKind.Trace,AtmosphereKind.Thin,AtmosphereKind.Normal,AtmosphereKind.Thick];
    public TemperatureBand ConfiguredTemperature => UniformClimateTemperature is {} uniform
        ? WorldTemperatureSettings.FromUniform(uniform+GlobalTemperatureOffset):WorldTemperatureSettings.FromOffset(GlobalTemperatureOffset);
    private int TerraformCurrentLevel(int setting)=>setting switch
    {0=>Array.IndexOf(TerraformTemperatures,ConfiguredTemperature),1=>(int)Shielding,_=>Array.IndexOf(TerraformAtmospheres,Atmosphere)};
    public int TemperatureTerraformOffset=>TerraformNet(0);
    public int ShieldingTerraformOffset=>TerraformNet(1);
    public int AtmosphereTerraformOffset=>TerraformNet(2);
    private int TerraformNet(int setting)=>_terraformBuildings.Values.Where(k=>TerraformSetting(k)==setting).Sum(TerraformDirection);
    public bool TryPlaceTerraformBuilding(GridPosition tile,TerraformBuildingKind kind)
    {
        if(IsGasGiant && kind is not (TerraformBuildingKind.FieldGenerator or TerraformBuildingKind.FieldDampener) || !Enum.IsDefined(kind)||!Contains(tile) || kind is TerraformBuildingKind.Terraformer && (Atmosphere is AtmosphereKind.Thick || MoistureLevel is WorldMoisture.None))return false;
        var setting=TerraformSetting(kind);var direction=TerraformDirection(kind);
        var opposite=setting<0?null:_terraformBuildings.Where(pair=>TerraformSetting(pair.Value)==setting && TerraformDirection(pair.Value)!=direction)
            .OrderBy(pair=>pair.Key==tile?0:1).ThenBy(pair=>GetIndex(pair.Key)).Select(pair=>(GridPosition?)pair.Key).FirstOrDefault();
        var index=GetIndex(tile);
        if(!IsGasGiant && (_terrain[index] is Terrain.MegaWall or Terrain.Mountain or Terrain.Glacier or Terrain.Ocean or Terrain.DeepOcean or Terrain.Shallows or Terrain.Ice ||
            _surfaceWater[index] is not SurfaceWaterKind.None || _surfaceCovers[index] is not SurfaceCover.None) ||
            _occupancy[index]>=0 || _apeStructures.ContainsKey(index)||_apeConstructionSites.ContainsKey(index)||
            _teleporters.Contains(index)||_wolfDenCharges.ContainsKey(index)||_necropolisOwners.ContainsKey(index)||
            _megaSpiderWebFood.ContainsKey(index)||_volcanoes.Any(v=>v.Position==tile)||
            _terraformBuildings.ContainsKey(tile) && opposite!=tile ||
            Body is WorldBody.Nexus && !NexusLayout.Contains(this,tile))return false;
        if(kind is TerraformBuildingKind.Terraformer)
        {
            _terraformBuildings[tile]=kind;StartBiomeTerraformer(tile);
            TerrainGeometryChanged?.Invoke(tile);return true;
        }
        var baseline=_terraformBases[setting]??TerraformCurrentLevel(setting);
        var target=baseline+TerraformNet(setting)+direction*(opposite is null?1:2);
        if(target<0 || target>(setting==0?TerraformTemperatures.Length-1:setting==1?2:TerraformAtmospheres.Length-1))return false;
        _terraformBases[setting]=baseline;
        if(opposite is {} removed){_terraformBuildings.Remove(removed);TerrainGeometryChanged?.Invoke(removed);}
        _terraformBuildings[tile]=kind;
        ApplyTerraformSetting(setting);
        TerrainGeometryChanged?.Invoke(tile);
        return true;
    }
    public bool RemoveTerraformBuilding(GridPosition tile)
    {
        if(!_terraformBuildings.Remove(tile,out var kind))return false;
        if(kind is TerraformBuildingKind.Terraformer){TerrainGeometryChanged?.Invoke(tile);return true;}
        var setting=TerraformSetting(kind);
        ApplyTerraformSetting(setting);
        if(!_terraformBuildings.Values.Any(k=>TerraformSetting(k)==setting))_terraformBases[setting]=null;
        TerrainGeometryChanged?.Invoke(tile);return true;
    }
    private void ApplyTerraformSetting(int setting)
    {
        if(_terraformBases[setting] is not {} baseline)return;
        var level=Math.Clamp(baseline+TerraformNet(setting),0,setting==0?TerraformTemperatures.Length-1:setting==1?2:TerraformAtmospheres.Length-1);
        if(setting==0)
        {
            RebuildTerraformLocalTemperatures();
            var target=TerraformTemperatures[level];
            var desired=UniformClimateTemperature is {} uniform
                ? WorldTemperatureSettings.Uniform(target)-uniform:WorldTemperatureSettings.Offset(target);
            _applyingTerraformTemperature=true;
            try
            {
                var adjustment=desired-GlobalTemperatureOffset;
                if(adjustment!=0)ClimateSystem.AdjustGlobalTemperature(this,adjustment);
                else
                {
                    // The global temperature can already match at the ladder's limits.
                    // Refresh retained buildings' local heat without an invalid zero edit.
                    TerrainClassifier.RebuildAll(this);
                    WorldGenerator.ReconcileNaturalSprings(this);
                    RecalculateClimateGlaciers();
                }
            }
            finally { _applyingTerraformTemperature=false; }
        }
        else if(setting==1){EnableGradualClimateBiomes();ConfigureRadiation(StellarRadiation,(MagneticShielding)level);}
        else
        {
            _applyingTerraformAtmosphere=true;
            try { SetAtmosphere(TerraformAtmospheres[level]); }
            finally { _applyingTerraformAtmosphere=false; }
        }
    }
    private void RebaseTerraforming()
    {
        for(var setting=0;setting<3;setting++)
        {
            _terraformBases[setting]=_terraformBuildings.Values.Any(k=>TerraformSetting(k)==setting)?TerraformCurrentLevel(setting):null;
            ApplyTerraformSetting(setting);
        }
    }
}
