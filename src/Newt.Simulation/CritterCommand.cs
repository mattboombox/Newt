namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private CritterId _commandCritter;
    private GridPosition? _commandMovement;
    private CritterId _commandAttack;
    /// <summary>Buffers one aimed attack for the next normal action turn; never moves toward the target.</summary>
    public bool RequestCommandCritterAttack(CritterId target)
    {
        if(_commandMovement is null || CommandedCritter is not {} leader ||
            !CanCommandSettlementUnit(leader) || !_critterIndicesById.ContainsKey(target.Value) ||
            CanCommandSettlementUnit(target) || IsCritterHeld(target))return false;
        _commandAttack=target;return true;
    }
    /// <summary>Null restores free-camera orders; zero holds position. Steps use normal movement turns.</summary>
    public bool SetCommandCritterMovement(GridPosition? direction)
    {
        if(CommandedCritter is not {} id || !_critterIndicesById.TryGetValue(id.Value,out var index))return false;
        if(direction is {} step && (Math.Abs(step.X)>1 || Math.Abs(step.Y)>1))return false;
        var changed=_commandMovement is null && direction is not null ||
            direction is {} moving && moving!=default && moving!=_commandMovement;
        _commandMovement=direction;
        if(direction is null)_commandAttack=default;
        if(changed)
        {
            _settlementOrders.Remove(id.Value);ClearSettlementRoute(id.Value);
            WakeCommandMovement(index);
        }
        return true;
    }
    private void WakeCommandMovement(int index)
    {
        var slow=_slowApeMovementScheduled[index];
        _slowApeMovementScheduled[index]=false;
        var due=Tick+GetCritterMovementIntervalTicks(index);
        if(_nextMovementTicks[index]<=Tick || slow && _nextMovementTicks[index]>due)_nextMovementTicks[index]=due;
    }
    private bool TryMoveDirectCommandCritter(int index,IReadOnlySet<GridPosition>? reserved)
    {
        if(_critterIds[index]!=_commandCritter || _commandMovement is not {} direction)return false;
        if(_commandAttack.IsValid)
        {
            var target=_commandAttack;_commandAttack=default;
            if(_critterIndicesById.TryGetValue(target.Value,out var victim) && !IsCritterHeld(target) &&
                !CanCommandSettlementUnit(target) && ArePathNeighbors(GetIndex(_positions[index]),GetIndex(_positions[victim])))
            {
                _nextMovementTicks[index]=Tick+GetCritterMovementIntervalTicks(index);
                SettlementCommandCombat(index,victim);return true;
            }
        }
        if(direction==default)return !_settlementOrders.ContainsKey(_commandCritter.Value);
        _nextMovementTicks[index]=Tick+GetCritterMovementIntervalTicks(index);
        var from=_positions[index];
        if(!TryGetPathNeighbor(from,direction,out var tile))return true;
        var next=GetPosition(tile);
        if(reserved?.Contains(next) is true || !CanCritterLiveOn(index,tile))return true;
        if(_occupancy[tile]>=0 && !TryShoveMovementBlocker(index,tile,reserved) &&
            !TrySwapPastMovementBlocker(index,tile,reserved) && !TryShoveWorm(index,tile,reserved))return true;
        if(_positions[index]!=next)MoveCritter(index,tile,next);
        return true;
    }
    private bool RewardIndividualCommandKill(int killer,int victim)
    {
        if(_energy[killer]<=0 || !_commandCritter.IsValid || !IsIndividualCommandUnit(_commandCritter,_critterIds[killer]))return false;
        var maximum=CritterNutritions.Get(_species[killer]).MaximumEnergy;
        _energy[killer]=(int)Math.Min(maximum,(long)_energy[killer]+CritterNutritions.Get(_species[victim]).FoodEnergy);
        return true;
    }
    private bool IsIndividualCommandUnit(CritterId leader,CritterId unit)
        =>_critterIndicesById.TryGetValue(unit.Value,out var index) &&
            (leader==unit || _critterIndicesById.TryGetValue(leader.Value,out var owner) &&
                _species[owner] is CritterSpecies.Lich && _lichArmy.GetValueOrDefault(unit.Value,-1)==leader.Value &&
                IsLichUndead(_species[index]));
    private bool _commandReproductionRequested;
    private bool _commandRaiseRuins=true;
    public bool CommandRaiseRuins=>_commandRaiseRuins;
    public void SetCommandRaiseRuins(bool enabled)=>_commandRaiseRuins=enabled;
    public bool TryCommandSummonUndead(out string reason)
    {
        reason="No undead available or summon is cooling down";
        if(CommandedCritter is not {} id || !_critterIndicesById.TryGetValue(id.Value,out var leader) ||
            _species[leader] is not CritterSpecies.Lich || !TryRecallLichEscort(leader,requireDistant:false))return false;
        reason="Undead summoned";return true;
    }
    public bool TryCommandHealLich(out string reason)
    {
        reason="Stand on your own necropolis to heal";
        if(CommandedCritter is not {} id || !_critterIndicesById.TryGetValue(id.Value,out var leader) ||
            _species[leader] is not CritterSpecies.Lich || !_lichCampaigns.TryGetValue(id.Value,out var state) ||
            state.Tile!=GetIndex(_positions[leader]) || IsCritterHeld(id) || IsCritterFrozen(id))return false;
        reason="Already at full energy";
        var maximum=CritterNutritions.Get(CritterSpecies.Lich).MaximumEnergy;
        if(_energy[leader]>=maximum)return false;
        reason=$"Needs {NecropolisHealCost} stored kills";
        if(state.Reserve<NecropolisHealCost)return false;
        state.Reserve-=NecropolisHealCost;_energy[leader]=maximum;state.Retreating=false;
        reason="Healed";return true;
    }
    private bool _commandFeedingRequested;
    private CritterId _commandFeedingCritter;
    public static bool SupportsCommandFeeding(CritterSpecies species)=>CritterNutritions.Get(species).HasMetabolism;
    public string CommandFeedingStatus {get;private set;}="";
    public bool TryCommandFeed(out string reason)
    {
        if(CommandedCritter is {} id)return TryFeedCommandUnit(id,out reason);
        reason="Choose a critter first";return false;
    }
    public bool TryFeedCommandUnit(CritterId id,out string reason)
    {
        reason="Choose a critter first";
        if(CommandedCritter is null || !CanCommandSettlementUnit(id) || !_critterIndicesById.TryGetValue(id.Value,out var index))return false;
        reason="This critter does not use feeding";
        if(!SupportsCommandFeeding(_species[index]))return false;
        reason="This critter cannot feed right now";
        if(IsGasGiant || IsCritterHeld(id) || IsCritterFrozen(id) || IsCritterAfraid(id) || IsApeFeedingBlocked(index))return false;
        reason="Already at full energy";
        if(_energy[index]>=CritterNutritions.Get(_species[index]).MaximumEnergy)return false;
        _commandFeedingRequested=true;_commandFeedingCritter=id;
        reason=CommandFeedingStatus="Feeding requested";return true;
    }
    // Run on the normal movement turn. Encounters are deferred by the caller so
    // removing prey cannot invalidate the dense critter loop's current index.
    private bool TryPerformCommandFeeding(int index,IReadOnlySet<GridPosition>? reserved,out GridPosition? prey)
    {
        prey=null;
        if(_critterIds[index]!=_commandFeedingCritter || !_commandFeedingRequested)return false;
        _commandFeedingRequested=false;CommandFeedingStatus="No suitable food nearby";
        if(!CanCommandSettlementUnit(_critterIds[index]))return true;
        var species=_species[index];var nutrition=CritterNutritions.Get(species);
        if(!SupportsCommandFeeding(species)){CommandFeedingStatus="This critter does not use feeding";return true;}
        if(IsApeFeedingBlocked(index) || !CanCritterRemainOnTile(index,GetIndex(_positions[index])) ||
            _energy[index]>=nutrition.MaximumEnergy)return true;
        if(TryFeedFromWhaleFall(index) || TryFeedFromTerrain(index) ||
            species is CritterSpecies.MegaSpider && TryFeedMegaSpiderFromWeb(index,nutrition) ||
            (IsLivingApe(species) || species is CritterSpecies.Dog or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) &&
                TryFeedApeFromVillage(index,nutrition))
        {CommandFeedingStatus="Fed";return true;}
        if(IsLivingApe(species) && IsApeFoliageTile(GetIndex(_positions[index])) &&
            TryConsumeNaturalTileNutrition(GetIndex(_positions[index])))
        {_energy[index]++;CommandFeedingStatus="Fed";return true;}
        foreach(var direction in MovementDirections)
        {
            var tile=OffsetTile(_positions[index],direction);
            if(!Contains(tile) || !IsMovementDiagonalClear(_positions[index],direction) || reserved?.Contains(tile) is true)continue;
            var victim=_occupancy[GetIndex(tile)];
            if(victim<0 || !CanEat(species,_species[victim]) || !CanPursuePreyCore(index,victim,true))continue;
            prey=tile;CommandFeedingStatus="Feeding encounter";return true;
        }
        return true;
    }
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
        EndSettlementCommand();_commandCritter=id;_commandRaiseRuins=true;return true;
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
}
