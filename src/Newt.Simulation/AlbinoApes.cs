namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int AlbinoApeRarity=1000;
    private readonly HashSet<int> _albinoApes=[];
    private readonly Dictionary<int,bool> _albinoAppearanceOverrides=[];
    private readonly Dictionary<int,bool> _custodianAppearanceOverrides=[];
    internal static bool RollsAlbinoApe(ulong seed,CritterId id)
    {
        var hash=unchecked(seed+(ulong)(uint)id.Value*0x9E3779B97F4A7C15UL);
        hash=unchecked((hash^(hash>>30))*0xBF58476D1CE4E5B9UL);
        hash=unchecked((hash^(hash>>27))*0x94D049BB133111EBUL);
        return (hash^(hash>>31))%AlbinoApeRarity==0;
    }
    private void RegisterAlbinoApe(CritterId id,CritterSpecies species)
    {
        var supported=species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeWarrior or CritterSpecies.UndeadApe ||
            species is CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior &&
            _critterIndicesById.TryGetValue(id.Value,out var index) && IsBarbarianApe(index);
        if(supported && (_albinoAppearanceOverrides.TryGetValue(id.Value,out var chosen)?chosen:RollsAlbinoApe(Seed,id)))_albinoApes.Add(id.Value);
    }
    public bool IsAlbinoApe(CritterId id)=>_albinoApes.Contains(id.Value) &&
        _critterIndicesById.TryGetValue(id.Value,out var index) &&
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.UndeadApe);
    private bool CanRecruitWarApe(int index)=>!IsCritterAfraid(_critterIds[index]) && CanRecruitApeForRole(index,CritterSpecies.Ape);
    private void ChangeWarCritterSpecies(int index,CritterSpecies targetSpecies,bool preserveEnergy,bool preserveApeVillage=false)=>
        ChangeCritterSpecies(index,targetSpecies,preserveEnergy,preserveApeVillage);

    public bool TryCycleCritterSpriteAt(GridPosition tile)
    {
        if(!TryGetCritterAt(tile,out var critter))return false;
        var id=critter.Id.Value;
        if(critter.Species is CritterSpecies.Custodian)
        {
            _custodianAppearanceOverrides[id]=!critter.IsAncientCustodian;
            return true;
        }
        if(!IsLivingApe(critter.Species) && critter.Species is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.UndeadApe))return false;
        var albino=!_albinoApes.Contains(id);
        _albinoAppearanceOverrides[id]=albino;
        if(albino)_albinoApes.Add(id);else _albinoApes.Remove(id);
        return true;
    }
}
