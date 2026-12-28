namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private CritterId _commandCritter;
    private bool _commandReproductionRequested;
    public CritterId? CommandedCritter
    {
        get
        {
            if(!_commandCritter.IsValid)return null;
            if(!_critterIndicesById.ContainsKey(_commandCritter.Value))
            {EndSettlementCommand();return null;}
            return _commandCritter;
        }
    }
    public bool TryBeginCritterCommand(CritterId id)
    {
        if(!TryGetCritter(id,out _) || IsCritterHeld(id) || IsCritterFrozen(id))return false;
        EndSettlementCommand();_commandCritter=id;return true;
    }
    public bool TryCommandReproduction(out string reason)
    {
        reason="This critter cannot reproduce";
        if(CommandedCritter is not {} id || !_critterIndicesById.TryGetValue(id.Value,out var index) ||
            !CanSpeciesReproduce(_species[index]) || !HasCritterBirthsRemaining(index))return false;
        reason="Needs more energy to reproduce";
        if(_energy[index]<CritterNutritions.Get(_species[index]).ReproductionThreshold)return false;
        if(IsCritterHeld(id) || IsCritterFrozen(id))return false;
        _commandReproductionRequested=true;
        reason="Reproduction requested; normal space and habitat rules apply";return true;
    }
    public string? CommandCritterBuilding=>CommandedCritter is {} id && TryGetCritter(id,out var critter)
        ? critter.Species switch {CritterSpecies.Wolf=>"Den",CritterSpecies.MegaSpider=>"Web",
            CritterSpecies.Ape=>"Village",CritterSpecies.Vampire=>"Lair",CritterSpecies.Lich=>"Necropolis",_=>null}:null;
    public bool TryBuildCommandCritterHome(out string reason)
    {
        reason="No building available";
        if(CommandedCritter is not {} id || !_critterIndicesById.TryGetValue(id.Value,out var index))return false;
        if(IsCritterHeld(id) || IsCritterFrozen(id)){reason="This critter cannot act right now";return false;}
        var nutrition=CritterNutritions.Get(_species[index]);
        if(_species[index] is not CritterSpecies.Lich && _energy[index]<nutrition.ReproductionThreshold)
        {reason="Needs more energy to build";return false;}
        var built=false;
        if(_species[index] is CritterSpecies.MegaSpider)
            built=TryCreateMegaSpiderWeb(id,_positions[index]);
        else if(_species[index] is CritterSpecies.Wolf && !_wolfDenHomes.ContainsKey(id.Value))
        {
            var tile=GetIndex(_positions[index]);
            if(IsValidWolfDenSite(index,tile) && TryCreateWolfDen(_positions[index],initialCharges:0))
            {CompleteWolfDenAssignment(id.Value,tile);built=true;}
        }
        else if(_species[index] is CritterSpecies.Vampire && !_vampireHomes.ContainsKey(id.Value))
            built=PrepareVampireLair(index)>=0;
        else if(_species[index] is CritterSpecies.Ape && !_apeVillageHomes.ContainsKey(id.Value))
        {
            var site=GetIndex(_positions[index]);
            if(TryGetApeVillageAuxiliarySite(index,site,out _,out _))_apeVillageTargets[id.Value]=site;
            TryPrepareApeReproduction(index,nutrition);
            built=_apeVillageHomes.ContainsKey(id.Value);
            // Village founding already pays its normal reproduction-energy cost.
            if(built){reason="Village ready";return true;}
        }
        else if(_species[index] is CritterSpecies.Lich)
        {
            if(!_lichCampaigns.TryGetValue(id.Value,out var state) || state.Kills<NecropolisFoundingKills)
            {reason=$"Needs {NecropolisFoundingKills} kills to found a necropolis";return false;}
            if(!state.Founded){FoundNecropolis(id.Value,state,index);built=state.Founded;}
        }
        if(built && _species[index] is CritterSpecies.Wolf or CritterSpecies.MegaSpider)
            _energy[index]-=nutrition.ReproductionCost;
        reason=built?"Home built":"Needs a valid site and no existing home";return built;
    }
    public bool TryCommandLichSpell(WaveKind spell,GridPosition target)
        =>CommandedCritter is {} id && TryGetCritter(id,out var critter) &&
            critter.Species is CritterSpecies.Lich && !IsCritterFrozen(id) && !IsCritterHeld(id) &&
            CastMagicSpell(target,spell,.2f);
}
