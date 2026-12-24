namespace Newt.Simulation;

public enum MagneticShielding : byte { None, Weak, Strong }

public static class RadiationSystem
{
    public const int Maximum=100;
    public const int WastelandThreshold=10;
    public const int BarrenThreshold=40;
    public static int NutritionPenalty(int radiation) => radiation>=25?2:radiation>=10?1:0;
    public const int GalacticBackground=6;
    public static RadiationSpectrum FieldTransmission(MagneticShielding shielding) => shielding switch
    {
        MagneticShielding.None => new(1,1,1),
        MagneticShielding.Weak => new(0.4,1,0.95),
        MagneticShielding.Strong => new(0.1,1,0.65),
        _ => throw new ArgumentOutOfRangeException(nameof(shielding)),
    };
    public static RadiationSpectrum AirTransmission(AtmosphereKind atmosphere) => atmosphere switch
    {
        AtmosphereKind.None => new(1,1,1),
        AtmosphereKind.Trace => new(0.2,0.4,0.8),
        AtmosphereKind.Thin => new(0.02,0.1,0.8),
        AtmosphereKind.Normal => new(0,0.01,0.01),
        AtmosphereKind.Thick => new(0,0,0.0005),
        _ => throw new ArgumentOutOfRangeException(nameof(atmosphere)),
    };
    public static double Transmitted(RadiationSpectrum exposure,MagneticShielding shielding,AtmosphereKind atmosphere)
    {
        exposure.Validate();
        var field=FieldTransmission(shielding);var air=AirTransmission(atmosphere);
        return exposure.Particles*field.Particles*air.Particles + exposure.Photons*field.Photons*air.Photons +
            exposure.Hard*field.Hard*air.Hard;
    }
    public static double TransmittedBackground(MagneticShielding shielding,AtmosphereKind atmosphere) =>
        GalacticBackground*FieldTransmission(shielding).Hard*AirTransmission(atmosphere).Hard;
    public static int Background(int exposure,MagneticShielding shielding,AtmosphereKind atmosphere) =>
        Background(RadiationSpectrum.Solar(exposure),shielding,atmosphere);
    public static int Background(RadiationSpectrum exposure,MagneticShielding shielding,AtmosphereKind atmosphere) =>
        (int)Math.Clamp(Math.Round(Transmitted(exposure,shielding,atmosphere)+TransmittedBackground(shielding,atmosphere),
            MidpointRounding.AwayFromZero),0,Maximum);
    internal static Biome FilterBiome(SimulationWorld world,GridPosition tile,Biome biome)
    {
        // Bare desert has no vegetation or natural food for radiation to destroy.
        if (biome is Biome.Desert) return biome;
        var terrain=world.GetTerrain(tile);
        if(terrain is Terrain.Glacier or Terrain.MegaWall or Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice ||
            world.GetSurfaceWater(tile) is not SurfaceWaterKind.None || world.GetSurfaceCover(tile) is not SurfaceCover.None)return biome;
        var radiation=world.GetRadiation(tile);
        if(radiation>=BarrenThreshold)return Biome.None;
        var capacity=SimulationWorld.GetBiomeNutritionCapacity(biome);
        if(radiation>=WastelandThreshold && capacity>0 && capacity<=NutritionPenalty(radiation) &&
            AtmosphereSettings.HasLiquidWater(world.Atmosphere))return world.LifeEnabled?Biome.IrradiatedWasteland:Biome.None;
        return biome;
    }
}

public sealed partial class SimulationWorld
{
    private bool[] _radiationDamageFlashes;
    private int[] _radiationExposureTicks;
    internal static int RadiationDamageIntervalTicks(int radiation) => radiation<=40?0:
        5*TicksPerSecond-(Math.Clamp(radiation,41,100)-41)*3*TicksPerSecond/59;
    private void DrainRadiationEnergy(int index)
    {
        var species=_species[index];
        var immune=IsEnvironmentalDamageImmune(species);
        var interval=immune?0:RadiationDamageIntervalTicks(GetRadiation(_positions[index]));
        if(interval==0) { _radiationExposureTicks[index]=0;return; }
        if(++_radiationExposureTicks[index]<interval)return;
        _radiationExposureTicks[index]=0;
        _energy[index]=Math.Max(0,_energy[index]-1);
        SetDamageFlash(index,radiation:true);
    }
    private readonly Dictionary<int,int> _radiationContamination=[];
    private MagneticShielding _shielding=MagneticShielding.Strong;
    public MagneticShielding Shielding {get=>_shielding;internal set=>_shielding=value;}
    private RadiationSpectrum _stellarRadiation=RadiationSpectrum.Solar(40);
    public RadiationSpectrum StellarRadiation {get=>_stellarRadiation;internal set{value.Validate();_stellarRadiation=value;}}
    public int StellarRadiationExposure {get=>StellarRadiation.Total;internal set=>StellarRadiation=RadiationSpectrum.Solar(value);}
    public MagneticShielding ExternalMagneticShielding {get;internal set;}
    public MagneticShielding EffectiveMagneticShielding=>(MagneticShielding)Math.Max((int)Shielding,(int)ExternalMagneticShielding);
    public void SetExternalMagneticShielding(MagneticShielding shielding)
    {
        if(!Enum.IsDefined(shielding))throw new ArgumentOutOfRangeException(nameof(shielding));
        if(ExternalMagneticShielding==shielding)return;
        var before=BackgroundRadiation;ExternalMagneticShielding=shielding;
        RadiationRevision++;
        if(!IsGasGiant && before!=BackgroundRadiation){ClimateSystem.RebuildBiomesFromCurrentMoisture(this);TerrainGeometryChanged?.Invoke(null);}
    }
    public int BackgroundRadiation=>IsShellWorld || Body is WorldBody.ONeillCylinder?0:
        RadiationSystem.Background(StellarRadiation,EffectiveMagneticShielding,Atmosphere);
    public long RadiationRevision {get;private set;}
    public int GetRadiation(GridPosition tile)=>Math.Min(RadiationSystem.Maximum,GetSurfaceRadiation(tile)+GetNuclearContamination(tile));
    /// <summary>Stellar radiation after local terrain shielding; nuclear contamination is added separately.</summary>
    public int GetSurfaceRadiation(GridPosition tile)
    {
        var baseline=BackgroundRadiation;
        if(IsGasGiant)return baseline;
        if(baseline==0)return 0;
        var height=Math.Clamp(GetElevation(tile)-SeaLevel,-1f,1f);
        // Coordinate noise is stable across ticks, loads and unrelated simulation randomness.
        var hash=unchecked(Seed ^ (ulong)(uint)tile.X*0x9E3779B185EBCA87UL ^ (ulong)(uint)tile.Y*0xC2B2AE3D27D4EB4FUL);
        hash=unchecked((hash^(hash>>30))*0xBF58476D1CE4E5B9UL);
        hash=unchecked((hash^(hash>>27))*0x94D049BB133111EBUL);
        var noise=(int)((hash^(hash>>31))%25)-12;
        var percent=100+(int)MathF.Round(height*20)+noise;
        var terrain=GetTerrain(tile);
        var water=terrain is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows or Terrain.Ice ||
            GetSurfaceWater(tile) is not SurfaceWaterKind.None;
        if(water)percent=percent*(75-(int)MathF.Round(Math.Clamp(GetWaterDepth(tile),0,1)*25))/100;
        if(terrain is Terrain.Ice or Terrain.Glacier || GetBiome(tile) is Biome.FrozenLake)percent=percent*60/100;
        return Math.Clamp((baseline*percent+50)/100,0,RadiationSystem.Maximum);
    }
    public int GetNuclearContamination(GridPosition tile)=>_radiationContamination.GetValueOrDefault(GetIndex(tile));
    public void ConfigureRadiation(int stellarExposure,MagneticShielding shielding)
        =>ConfigureRadiation(RadiationSpectrum.Solar(stellarExposure),shielding);
    public void ConfigureRadiation(RadiationSpectrum spectrum,MagneticShielding shielding)
    {
        spectrum.Validate();
        if(!Enum.IsDefined(shielding))throw new ArgumentOutOfRangeException(nameof(shielding));
        var before=BackgroundRadiation;
        StellarRadiation=spectrum;Shielding=shielding;
        if(IsGasGiant){RadiationRevision++;return;}
        if(before==BackgroundRadiation)return;
        RadiationRevision++;
        ClimateSystem.RebuildBiomesFromCurrentMoisture(this);
        TerrainGeometryChanged?.Invoke(null);
    }
    /// <summary>Persistent local contamination for future nuclear weapons and reactor disasters.</summary>
    public void AddNuclearContamination(GridPosition tile,int amount)
    {
        if(IsGasGiant)return;
        if(amount<0)throw new ArgumentOutOfRangeException(nameof(amount));
        if(amount==0)return;
        var index=GetIndex(tile);
        _radiationContamination[index]=(int)Math.Min(RadiationSystem.Maximum,(long)_radiationContamination.GetValueOrDefault(index)+amount);
        RadiationRevision++;
        ClimateSystem.RebuildBiomeAt(this,tile);
        TerrainGeometryChanged?.Invoke(tile);
    }
}

