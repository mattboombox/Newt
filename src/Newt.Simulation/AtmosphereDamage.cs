namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly int[] _atmosphereExposureTicks;
    private readonly bool[] _atmosphereDamageFlashes;
    private static bool IsEnvironmentalDamageImmune(CritterSpecies species) =>
        IsLichUndead(species) || species is CritterSpecies.Vampire or CritterSpecies.Custodian;
    internal static bool IsThinAtmosphereImmune(CritterSpecies species) =>
        IsEnvironmentalDamageImmune(species) || species is
            CritterSpecies.Plankton or CritterSpecies.Jellyfish or CritterSpecies.Worm or
            CritterSpecies.Trilobite or CritterSpecies.Nautilus or CritterSpecies.Fish or
            CritterSpecies.Squid or CritterSpecies.SquidEgg or CritterSpecies.SeaScorpion or CritterSpecies.Crab;
    private void DrainAtmosphereEnergy(int index)
    {
        var species=_species[index];
        var interval=Atmosphere switch
        {
            AtmosphereKind.None or AtmosphereKind.Trace when !IsEnvironmentalDamageImmune(species)=>5*TicksPerSecond,
            AtmosphereKind.Thin when !IsThinAtmosphereImmune(species)=>5*TicksPerSecond,
            _=>0,
        };
        if(interval==0) { _atmosphereExposureTicks[index]=0;return; }
        if(++_atmosphereExposureTicks[index]<interval)return;
        _atmosphereExposureTicks[index]=0;
        _energy[index]=Math.Max(0,_energy[index]-1);
        SetDamageFlash(index,atmosphere:true);
    }
}
