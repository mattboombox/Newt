namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private int _commandVillage=-1,_commandVillageIdentity;
    private bool _issuingSettlementWar;
    private bool _settlementAutoBuild;
    public bool SettlementAutoBuild=>CommandedSettlement is null || _settlementAutoBuild;
    public void SetSettlementAutoBuild(bool enabled)
    {if(CommandedSettlement is not null)_settlementAutoBuild=enabled;}
    private bool SettlementAutomaticBuildingEnabled(int village)=>village!=_commandVillage || _settlementAutoBuild;
    private readonly Dictionary<int,(int Destination,CritterId Target)> _settlementOrders=[];
    private readonly Dictionary<int,long> _settlementIdleSince=[];
    private const int SettlementCivilianIdleSeconds=10;
    public bool TryBeginCommandAt(GridPosition position)
    {
        if(!TryGetCritterAt(position,out var critter))return TryBeginSettlementCommand(position);
        if((IsLivingApe(critter.Species) || critter.Species is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) &&
            GetApeHomeVillage(critter.Id) is {} home)return TryBeginSettlementCommand(home);
        return TryBeginCritterCommand(critter.Id);
    }
    public GridPosition? CommandedSettlement
    {
        get
        {
            if(_commandVillage<0)return null;
            if(_apeStructures.GetValueOrDefault(_commandVillage)!=ApeStructureKind.Village ||
                !_apeVillageIds.TryGetValue(_commandVillage,out var identity) || identity!=_commandVillageIdentity)
            { EndSettlementCommand();return null; }
            return GetPosition(_commandVillage);
        }
    }
    public bool TryBeginSettlementCommand(GridPosition building)
    {
        if(!Contains(building) || GetApeStructureVillage(building) is not {} home)return false;
        var village=GetIndex(home);
        if(_barbarianVillageTiles.Contains(village) || !_apeVillageIds.TryGetValue(village,out var identity))return false;
        EndSettlementCommand();_commandVillage=village;_commandVillageIdentity=identity;_settlementAutoReproduction=false;_settlementAutoBuild=false;return true;
    }
    public void EndSettlementCommand()
    {
        foreach(var id in _settlementOrders.Keys)ClearSettlementRoute(id);
        _settlementOrders.Clear();_settlementIdleSince.Clear();_commandVillage=-1;
        _commandCritter=default;_commandReproductionRequested=false;
        _commandMovement=null;
        _commandAttack=default;
        _commandFeedingRequested=false;_commandFeedingCritter=default;CommandFeedingStatus="";
    }
    private void ClearSettlementRoute(int id)
    { _apeWorkerPaths.Remove(id);_apeWorkerSearches.Remove(id);_apeWorkerPathFailures.Remove(id);_surfacePaths.Remove(id);_settlementIdleSince.Remove(id); }
    private int SettlementUnitHome(CritterId id)
    {
        var home=GetApeHomeVillage(id);
        if(home is null && GetWarriorTrader(id) is {} trader)home=GetApeHomeVillage(trader);
        return home is {} tile?GetIndex(tile):-1;
    }
    public bool CanCommandSettlementUnit(CritterId id)=>
        (CommandedCritter is {} individual ? IsIndividualCommandUnit(individual,id) : CommandedSettlement is not null &&
        _critterIndicesById.TryGetValue(id.Value,out var index) &&
        SettlementUnitHome(id)==_commandVillage &&
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)) &&
        !IsCritterHeld(id) && !IsCritterFrozen(id);
    public static bool IsSettlementMilitary(CritterSpecies species)=>IsApeMilitary(species) ||
        species is CritterSpecies.Dog or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen;
    public CritterId[] PrioritizeSettlementSelection(IEnumerable<CritterId> ids)
    {
        var units=ids.Distinct().Where(CanCommandSettlementUnit).ToArray();
        if(CommandedCritter is not null)return units;
        var army=units.Where(id=>IsSettlementMilitary(_species[_critterIndicesById[id.Value]])).ToArray();
        return army.Length>0?army:units;
    }
    public void StopSettlementUnits(IEnumerable<CritterId> units)
        =>ReleaseSettlementOrders(units);
    public int DismissSettlementConscripts(IEnumerable<CritterId> units)
    {
        if(CommandedSettlement is null || CommandedCritter is not null)return 0;
        var count=0;
        foreach(var id in units.Distinct().Where(CanCommandSettlementUnit).ToArray())
        {
            if(!IsApeConscript(id))continue;
            ReleaseSettlementOrders([id]);
            foreach(var war in _apeWars.Values.Distinct())
            {
                war.AttackingWarriors.Remove(id.Value);war.DefendingWarriors.Remove(id.Value);
                war.CommandedCombatants.Remove(id.Value);war.Levies.Remove(id.Value);
                war.OriginalRoles.Remove(id.Value);war.AttackingParticipants?.Remove(id.Value);
                war.RecruitedAttackers.Remove(id.Value);war.PaidRecruits.Remove(id.Value);
                war.PlannedBombers.Remove(id.Value);war.Bombers.Remove(id.Value);
            }
            _settlementConscripts.Remove(id.Value);
            _returningWarSailors.Remove(id.Value);_postwarReturningApes.Remove(id.Value);
            _warArmyDetours.Remove(id.Value);_warriorPatrolTargets.Remove(id.Value);
            ChangeWarCritterSpecies(_critterIndicesById[id.Value],CritterSpecies.Ape,true,true);
            count++;
        }
        return count;
    }
    public void ReleaseSettlementOrders(IEnumerable<CritterId> units)
    {
        foreach(var id in units.Where(CanCommandSettlementUnit))
        {
            _settlementOrders.Remove(id.Value);ClearSettlementRoute(id.Value);
            if(id==_commandCritter)_commandAttack=default;
        }
    }
    public int OrderSettlementUnits(IEnumerable<CritterId> units,GridPosition destination,CritterId target=default)
    {
        if(CommandedSettlement is null && CommandedCritter is null || !Contains(destination))return 0;
        var selected=units.Distinct().Where(CanCommandSettlementUnit).ToArray();
        if(selected.Length==0)return 0;
        if(CommandedSettlement is {} commandedVillage)
        {
            var destinationTile=GetIndex(destination);
            var predator=target.IsValid && _critterIndicesById.TryGetValue(target.Value,out var predatorIndex) &&
                _species[predatorIndex] is CritterSpecies.Wolf or CritterSpecies.MegaSpider or CritterSpecies.ToothedWhale;
            var cullSite=_wolfDenCharges.ContainsKey(destinationTile)||_megaSpiderWebFood.ContainsKey(destinationTile);
            var otherVillage=GetApeStructureVillage(destination);
            if(predator||cullSite||!target.IsValid && otherVillage is {} enemyVillage && enemyVillage!=commandedVillage)
            {
                if(!_apeWars.TryGetValue(_commandVillage,out var conflict))
                {
                    _issuingSettlementWar=true;
                    try
                    {
                        var started=predator||cullSite?TryStartPredatorCull(commandedVillage,destination):TryStartApeWar(commandedVillage,destination);
                        // A distant predator need not qualify for a local cull
                        // for the player's explicit attack order to be valid.
                        if(!started && !predator)return 0;
                    }
                    finally{_issuingSettlementWar=false;}
                    _apeWars.TryGetValue(_commandVillage,out conflict);
                }
                if(conflict is not null)
                {
                    conflict.CommandedCombatants.UnionWith(selected.Select(id=>id.Value));
                    if(WarAttackingVillage(conflict,_commandVillage))conflict.AttackingParticipants?.UnionWith(selected.Select(id=>id.Value));
                    (WarAttackingVillage(conflict,_commandVillage)?conflict.AttackingWarriors:conflict.DefendingWarriors).UnionWith(selected.Select(id=>id.Value));
                }
            }
        }
        if(target.IsValid)
        {
            if(!_critterIndicesById.TryGetValue(target.Value,out var victim) ||
                CanCommandSettlementUnit(target) || CommandedSettlement is not null && SettlementUnitHome(target)==_commandVillage || IsCritterHeld(target))return 0;
            var enemy=SettlementUnitHome(target);
            if(CommandedSettlement is not null && enemy>=0 && enemy!=_commandVillage)
            {
                var blood=!IsSettlementMilitary(_species[victim]);
                _issuingSettlementWar=true;
                try
                {
                    if(!_apeWars.TryGetValue(_commandVillage,out var war))
                    {
                        if(!TryStartApeWar(GetPosition(_commandVillage),GetPosition(enemy),blood))return 0;
                        war=_apeWars.Values.Distinct().FirstOrDefault(w=>WarIncludesVillage(w,_commandVillage) && WarIncludesVillage(w,enemy));
                    }
                    if(war is null || !WarIncludesVillage(war,enemy))return 0;
                    war.CommandedCombatants.UnionWith(selected.Select(id=>id.Value));
                    (WarAttackingVillage(war,_commandVillage)?war.AttackingWarriors:war.DefendingWarriors).UnionWith(selected.Select(id=>id.Value));
                    if(blood && !war.BloodWar)
                    { war.BloodWar=true;war.Distances=BuildWarDistances(GetBloodWarTargets(war));war.StartingTargetPopulation=GetBloodWarTargets(war).Count(); }
                }
                finally { _issuingSettlementWar=false; }
            }
        }
        var used=new HashSet<int>();var count=0;
        foreach(var id in selected)
        {
            var index=_critterIndicesById[id.Value];var goal=GetIndex(destination);
            if(!target.IsValid)
            {
                var found=false;var radius=(int)Math.Ceiling(Math.Sqrt(selected.Length))+2;
                for(var r=0;r<=radius && !found;r++)
                for(var dy=-r;dy<=r && !found;dy++)
                for(var dx=-r;dx<=r && !found;dx++)
                {
                    if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=r)continue;
                    var tile=OffsetTile(destination,new(dx,dy));
                    if(!Contains(tile))continue;var candidate=GetIndex(tile);
                    if(used.Contains(candidate) || !CanCritterLiveOn(index,candidate) ||
                        _occupancy[candidate]>=0 && _occupancy[candidate]!=index)continue;
                    goal=candidate;used.Add(goal);found=true;
                }
                if(!found)continue;
            }
            ClearSettlementRoute(id.Value);
            _settlementOrders[id.Value]=(goal,target);
            var slowIdleSchedule=_slowApeMovementScheduled[index];
            _slowApeMovementScheduled[index]=false;
            var normalDue=Tick+GetCritterMovementIntervalTicks(index);
            if(_nextMovementTicks[index]<=Tick || slowIdleSchedule && _nextMovementTicks[index]>normalDue)
                _nextMovementTicks[index]=normalDue;
            count++;
        }
        return count;
    }
    private bool TryMoveSettlementUnit(int index,IReadOnlySet<GridPosition>? reserved)
    {
        if(!CanCommandSettlementUnit(_critterIds[index]))
        { _settlementOrders.Remove(_critterIds[index].Value);return false; }
        if(TryMoveDirectCommandCritter(index,reserved))return true;
        var id=_critterIds[index].Value;
        if(!_settlementOrders.TryGetValue(id,out var order))return false;
        var idle=order.Destination<0 || !order.Target.IsValid && GetIndex(_positions[index])==order.Destination;
        if(idle && CommandedCritter is null && !IsSettlementMilitary(_species[index]))
        {
            if(!_settlementIdleSince.TryGetValue(id,out var since))_settlementIdleSince[id]=since=Tick;
            if(Tick-since>=SettlementCivilianIdleSeconds*TicksPerSecond)
            { _settlementOrders.Remove(id);ClearSettlementRoute(id);return false; }
        }
        else _settlementIdleSince.Remove(id);
        if(order.Destination<0)return true;
        var goal=order.Destination;
        if(order.Target.IsValid)
        {
            if(!_critterIndicesById.TryGetValue(order.Target.Value,out var victim) || IsCritterHeld(order.Target))
            {
                if(IsApeMilitary(_species[index]) && _apeWars.TryGetValue(_commandVillage,out var campaign) && campaign.WolfDen)
                {_settlementOrders.Remove(id);ClearSettlementRoute(id);return false;}
                _settlementOrders[id]=(-1,default);return true;
            }
            goal=GetIndex(_positions[victim]);
            if(ArePathNeighbors(GetIndex(_positions[index]),goal))
            { SettlementCommandCombat(index,victim);return true; }
            var adjacent=MovementDirections.Select(d=>OffsetTile(_positions[victim],d)).Where(Contains)
                .Select(GetIndex).Where(tile=>CanCritterLiveOn(index,tile) &&
                    (_occupancy[tile]<0 || _occupancy[tile]==index))
                .OrderBy(tile=>WrappedManhattanDistance(_positions[index],GetPosition(tile))).FirstOrDefault(-1);
            if(adjacent<0)return true;goal=adjacent;
        }
        // Explicit orders must not catch up an old idle movement schedule or
        // use long transport hops when the player asked a unit to walk.
        _nextMovementTicks[index]=Tick+GetCritterMovementIntervalTicks(index);
        if(_species[index] is CritterSpecies.EarthWorm && IsEarthWormWaterTile(GetIndex(_positions[index])))
        {TryBurrowEarthWorm(index,reserved,goal);return true;}
        if(IsGasGiant)
        {
            var next=MovementDirections.Select(direction=>OffsetTile(_positions[index],direction)).Where(Contains)
                .Where(tile=>_occupancy[GetIndex(tile)]<0)
                .OrderBy(tile=>WrappedManhattanDistance(tile,GetPosition(goal))).FirstOrDefault(_positions[index]);
            if(WrappedManhattanDistance(next,GetPosition(goal))<WrappedManhattanDistance(_positions[index],GetPosition(goal)))
                MoveCritter(index,GetIndex(next),next);
            return true;
        }
        if(GetIndex(_positions[index])!=goal)TryMoveApeWorkerToward(index,goal,reserved);
        return true;
    }
    private void SettlementCommandCombat(int attacker,int defender)
    {
        var strike=attacker;var victim=defender;
        if(CanCritterFight(_species[defender]) && NextInt(2)==0){strike=defender;victim=attacker;}
        var striker=_critterIds[strike];var food=_species[victim];
        ApplyCombatDamage(strike,victim);SetDamageFlash(victim);BlockApeFeedingAfterDamage(victim);
        if(_energy[victim]>0)return;
        var commandMeal=RewardIndividualCommandKill(strike,victim);
        if(TryLichConversion(strike,victim))return;
        RecordLichKill(strike,victim);
        if(TryReanimateApe(victim))return;
        RecordWarriorCombatKill(strike);
        var consumed=commandMeal || CanEat(_species[strike],food) && PredatorConsumesVictim(_species[strike],food);
        if(!consumed)DepositCritterDeathNutrition(victim);
        RemovePredationVictimAt(_positions[victim],consumed);
        if(consumed && !commandMeal && _critterIndicesById.TryGetValue(striker.Value,out var survivor))FeedPredatorAt(_positions[survivor],food);
    }

    public bool CanPlaceSettlementConstruction(GridPosition site,ApeStructureKind requested,out string reason)
    {
        reason="Choose a connected, empty building site";
        if(CommandedSettlement is null || !Contains(site))return false;
        var tile=GetIndex(site);var kind=SettlementBuildingKind(tile,requested);
        if(kind is ApeStructureKind.Village or ApeStructureKind.Ruin or ApeStructureKind.BlightedFarm)return false;
        var culture=SettlementBuildingCulture(kind);
        if(culture is {} choice && (_apeVillageCultures.ContainsKey(_commandVillage) || _apeOverlords.ContainsKey(_commandVillage) ||
            _apeWars.ContainsKey(_commandVillage) || !CultureAvailable(choice) || GetApeVillageResidentCountByTile(_commandVillage)<ApeCulturePopulationThreshold))
        {reason=$"Culture buildings require {ApeCulturePopulationThreshold} residents, independence and peace";return false;}
        if(!IsApeBuildingTechnologyUnlocked(_commandVillage,kind)){reason="Required technology has not been researched";return false;}
        if(kind is ApeStructureKind.Market or ApeStructureKind.Library or ApeStructureKind.NavalDistrict &&
            (HasApeStructure(_commandVillage,kind)||HasPendingApeConstruction(_commandVillage,kind)))
        {reason="This settlement already has that building";return false;}
        if(!GetApeConstructionCandidates(_commandVillage,kind).Contains(tile))return false;
        if(kind is ApeStructureKind.MilitaryDistrict && GetApeStructureCount(_commandVillage,kind)+
            _apeConstructionJobs.Values.Count(job=>job.Village==_commandVillage && job.Kind==kind)>=
            GetApeMilitaryDistrictLimitForPopulation(GetApeVillageResidentCountByTile(_commandVillage)))
        {reason="More residents needed for another military district";return false;}
        if(kind is ApeStructureKind.Library && GetApeVillageResidentCountByTile(_commandVillage)<ApeLibraryPopulationThreshold)
        {reason=$"Library requires {ApeLibraryPopulationThreshold} residents";return false;}
        if(kind is ApeStructureKind.Market && !CanBuildApeMarket(GetPosition(_commandVillage)))
        {reason="Settlement is not ready for a market";return false;}
        if(!CanStaffNewApeBuilding(_commandVillage,kind)){reason="Not enough available workers";return false;}
        if(_apeVillageFood.GetValueOrDefault(_commandVillage)<GetApeStructureFoodCost(kind) ||
            _apeVillageWood.GetValueOrDefault(_commandVillage)<GetApeStructureWoodCost(kind) ||
            _apeVillageWealth.GetValueOrDefault(_commandVillage)<GetApeStructureWealthCost(kind))
        {reason="Not enough resources";return false;}
        reason="Click to place construction site";return true;
    }
    private ApeStructureKind SettlementBuildingKind(int tile,ApeStructureKind kind)=>kind is ApeStructureKind.Farm
        ? IsApeAquacultureTile(tile)?ApeStructureKind.Aquaculture:_biomes[tile] switch
          {Biome.Forest=>ApeStructureKind.Orchard,Biome.Jungle or Biome.Swamp=>ApeStructureKind.RicePaddy,_=>kind}:kind;
    private static ApeCulture? SettlementBuildingCulture(ApeStructureKind kind)=>kind switch
    {ApeStructureKind.Castle=>ApeCulture.Monarchy,ApeStructureKind.LudditeTemple=>ApeCulture.Luddite,_=>null};
    public bool TryPlaceSettlementConstruction(GridPosition site,ApeStructureKind requested,out string reason)
    {
        if(!CanPlaceSettlementConstruction(site,requested,out reason))return false;
        var kind=SettlementBuildingKind(GetIndex(site),requested);
        var culture=SettlementBuildingCulture(kind);
        if(culture is {} choice)_apeVillageCultureChoices[_commandVillage]=choice;
        if(!TryStartApeConstruction(_commandVillage,GetIndex(site),kind,culture))
        {reason="No builder available; wait for current construction";return false;}
        var job=_apeConstructionJobs[GetIndex(site)];
        job.Food=GetApeStructureFoodCost(kind);job.Wood=GetApeStructureWoodCost(kind);job.Wealth=GetApeStructureWealthCost(kind);
        _apeVillageFood[_commandVillage]-=job.Food;_apeVillageWood[_commandVillage]-=job.Wood;AddApeVillageWealth(_commandVillage,-job.Wealth);
        reason="Construction started";return true;
    }
}
