namespace Newt.Simulation;

public enum SettlementRecruitKind { Ape, Warrior, Sailor, Scholar, Trader, TraderGuard, Chief, Conscript }

public readonly record struct SettlementRecruitmentOption(SettlementRecruitKind Kind,int Count,int Capacity,
    int Food,int Wood,int Wealth,bool Available,string Reason);

public sealed partial class SimulationWorld
{
    private bool _settlementAutoReproduction=true;
    private SettlementRecruitKind? _settlementManualRecruitment;
    public bool SettlementAutoReproduction=>CommandedSettlement is null || _settlementAutoReproduction;
    public void SetSettlementAutoReproduction(bool enabled)
    { if(CommandedSettlement is not null)_settlementAutoReproduction=enabled; }
    private bool SettlementBirthsEnabled(int village)=>village!=_commandVillage || _settlementAutoReproduction;
    public int RecruitSettlementConscripts(GridPosition site,int count,out string reason)
    {
        reason="No conscripts requested";
        var recruited=0;
        for(var i=0;i<Math.Clamp(count,0,5);i++)
        {
            if(!TryQueueSettlementTraining(SettlementRecruitKind.Conscript,site,out reason))break;
            recruited++;
        }
        if(recruited>0)reason=$"{recruited} conscripts recruited";
        return recruited;
    }
    private bool SettlementRecruitmentEnabled(int village,SettlementRecruitKind kind)=>
        village!=_commandVillage || _settlementManualRecruitment==kind;

    private IEnumerable<int> SettlementFertileParents()=>_apeVillageHomes.Where(pair=>pair.Value==_commandVillage &&
        _critterIndicesById.TryGetValue(pair.Key,out var index) && IsLivingApe(_species[index]) &&
        CanRecruitApe(index) && !IsCritterFrozen(_critterIds[index]) && CanSpeciesReproduce(_species[index]) && HasCritterBirthsRemaining(index))
        .Select(pair=>_critterIndicesById[pair.Key])
        .Where(index=>_settlementCompletingJob is not {Parent:>0} job || _critterIds[index].Value==job.Parent)
        .OrderBy(index=>_critterIds[index].Value);

    public int GetSettlementAvailableFertility()=>CommandedSettlement is null?0:
        SettlementFertileParents().Sum(index=>Math.Max(0,(GetCritterBirthsRemaining(index)??0)-ReservedSettlementBirths(_critterIds[index].Value)));

    private bool IsSettlementTrainingSite(GridPosition site)=>CommandedSettlement is not null && Contains(site) &&
        (GetIndex(site)==_commandVillage || _apeAuxiliaryVillages.GetValueOrDefault(GetIndex(site),-1)==_commandVillage &&
            _apeStructures.GetValueOrDefault(GetIndex(site)) is ApeStructureKind.ResidentialDistrict);

    private GridPosition? SettlementBirthSite(GridPosition site)
    {
        if(!IsSettlementTrainingSite(site))return null;
        foreach(var tile in new[]{site}.Concat(MovementDirections.Select(direction=>OffsetTile(site,direction))))
            if(Contains(tile) && _occupancy[GetIndex(tile)]<0 && CanLiveOn(CritterSpecies.Ape,GetIndex(tile)))return tile;
        return null;
    }

    private int[] SettlementTraders()=>_traderJourneys.Where(pair=>_critterIndicesById.ContainsKey(pair.Key) &&
        _apeAuxiliaryVillages.GetValueOrDefault(pair.Value.Market,-1)==_commandVillage).Select(pair=>pair.Key).ToArray();

    public IReadOnlyList<SettlementRecruitmentOption> GetSettlementRecruitmentOptions(GridPosition trainingSite)
    {
        if(CommandedSettlement is null)return [];
        var residents=_apeVillageHomes.Where(pair=>pair.Value==_commandVillage && _critterIndicesById.ContainsKey(pair.Key))
            .Select(pair=>_critterIndicesById[pair.Key]).ToArray();
        var civilians=residents.Count(index=>IsHealthyUnemployedBuildingRecruit(_critterIds[index].Value,_commandVillage) && CanRecruitApe(index));
        var districts=GetApeStructureCount(_commandVillage,ApeStructureKind.MilitaryDistrict);
        var harbors=GetApeStructureCount(_commandVillage,ApeStructureKind.NavalDistrict);
        var libraries=GetApeStructureCount(_commandVillage,ApeStructureKind.Library);
        var markets=GetApeStructureCount(_commandVillage,ApeStructureKind.Market);
        var warriors=residents.Count(index=>IsApeMilitary(_species[index]) && _species[index] is not CritterSpecies.ApeRoyalGuard && !IsApeConscript(_critterIds[index]));
        var levies=residents.Count(index=>IsApeConscript(_critterIds[index]));
        var sailors=residents.Count(index=>_species[index] is CritterSpecies.ApeSailor);
        var scholars=residents.Count(index=>_species[index] is CritterSpecies.ApeScholar);
        var traders=SettlementTraders();
        var fertility=GetSettlementAvailableFertility();
        var options=new List<SettlementRecruitmentOption>();
        Add(SettlementRecruitKind.Ape,GetApeVillageResidentCountByTile(_commandVillage),GetApeVillagePopulationCapacityByTile(_commandVillage),
            CritterNutritions.Get(CritterSpecies.Ape).ReproductionCost,0,0,
            !IsSettlementTrainingSite(trainingSite)?"Choose village or housing":fertility==0?"No fertility available":
                SettlementBirthSite(trainingSite) is null?"No free tile near training site":null);
        Add(SettlementRecruitKind.Warrior,warriors,GetApeWarriorLimitForMilitaryDistricts(districts),0,
            ProfessionalRecruitmentWoodCost,ProfessionalRecruitmentWealthCost,civilians<=1?"Need two available civilian apes":null);
        Add(SettlementRecruitKind.Conscript,levies,levies+Math.Max(0,civilians-1),0,WarRecruitmentWoodCost,WarRecruitmentWealthCost,
            civilians<=1?"Need two available civilian apes":null);
        Add(SettlementRecruitKind.Sailor,sailors,GetApeSailorLimitForPopulation(GetApeVillageResidentCountByTile(_commandVillage),harbors),0,
            sailors+QueuedSettlementTraining(_commandVillage,SettlementRecruitKind.Sailor)==0?0:ApeSailorWoodCost,0,civilians<=1?"Need two available civilian apes":null);
        Add(SettlementRecruitKind.Scholar,scholars,ApeCultureBlocksTechnology(_commandVillage)?0:2*libraries,0,0,0,
            civilians<=1?"Need two available civilian apes":null);
        Add(SettlementRecruitKind.Trader,traders.Length,markets,ApeTraderRecruitmentFoodCost,
            ApeTraderRecruitmentWoodCost,ApeTraderRecruitmentWealthCost,null);
        Add(SettlementRecruitKind.TraderGuard,traders.Count(id=>GetTraderWarrior(new(id)) is not null),traders.Length,0,
            ApeTraderRecruitmentWoodCost,ApeTraderRecruitmentWealthCost,null);
        Add(SettlementRecruitKind.Chief,residents.Count(index=>_species[index] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen),1,0,0,0,
            GetApeCultureDefinition(_commandVillage)?.ReplacesChieftain is true?"This culture uses a royal leader":
            GetApeVillageResidentCountByTile(_commandVillage)<5?"Chief requires five residents":
            civilians<=1?"Need two available civilian apes":null);
        return options;

        void Add(SettlementRecruitKind kind,int count,int capacity,int food,int wood,int wealth,string? restriction)
        {
            if(_settlementCompletingJob is {} payment && payment.Kind==kind)
            {
                food=payment.Food;wood=payment.Wood;wealth=payment.Wealth;
                if(payment.Recruit>0 && restriction=="Need two available civilian apes")restriction=null;
            }
            var reason=!LifeEnabled?"Life is disabled":capacity<=0?"Required building or capacity unavailable":
                count+QueuedSettlementTraining(_commandVillage,kind)>=capacity?"Capacity reached":restriction;
            if(reason is null && (_apeVillageFood.GetValueOrDefault(_commandVillage)<food ||
                _apeVillageWood.GetValueOrDefault(_commandVillage)<wood || _apeVillageWealth.GetValueOrDefault(_commandVillage)<wealth))
                reason="Not enough resources";
            options.Add(new(kind,count,capacity,food,wood,wealth,reason is null,reason??"Ready"));
        }
    }

    // Completion primitive: player input queues training instead.
    internal bool TryTrainSettlementUnit(SettlementRecruitKind kind,GridPosition trainingSite,out string reason)
    {
        reason="Command a settlement first";
        if(CommandedSettlement is null || !Enum.IsDefined(kind))return false;
        var option=GetSettlementRecruitmentOptions(trainingSite).Single(item=>item.Kind==kind);
        reason=option.Reason;if(!option.Available)return false;
        if(kind is SettlementRecruitKind.Ape)
        {
            var parent=SettlementFertileParents().FirstOrDefault(-1);
            if(parent<0 || SettlementBirthSite(trainingSite) is not {} site)return false;
            var parentId=_critterIds[parent];var parentSpecies=_species[parent];var albino=IsAlbinoApe(parentId);
            var child=AddCritter(CritterSpecies.Ape,site);
            SetApeVillageHome(child.Value,_commandVillage);RecordCritterBirth(parentId,parentSpecies);
            if(albino){_albinoApes.Add(child.Value);_albinoAppearanceOverrides[child.Value]=true;}
            _reproductionTruces[child.Value]=(parentSpecies,Tick+ReproductionTruceTicks);
        }
        else if(kind is SettlementRecruitKind.Trader or SettlementRecruitKind.TraderGuard)
        {
            _settlementManualRecruitment=kind;
            try
            {
                if(kind is SettlementRecruitKind.Trader)
                {
                    foreach(var market in _apeAuxiliaryVillages.Where(pair=>pair.Value==_commandVillage &&
                        _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Market).Select(pair=>pair.Key).ToArray())
                        if(TryRecruitApeMarketTrader(market)){reason="Trader recruited";return true;}
                    reason="No trade route or free market exit";return false;
                }
                foreach(var trader in SettlementTraders().Where(id=>GetTraderWarrior(new(id)) is null))
                {
                    EnsureTraderWarrior(_critterIndicesById[trader]);
                    if(GetTraderWarrior(new(trader)) is not null){reason="Trader guard recruited";return true;}
                }
                reason="No free tile beside an unguarded trader";return false;
            }
            finally{_settlementManualRecruitment=null;}
        }
        else
        {
            var recruit=_apeVillageHomes.Where(pair=>pair.Value==_commandVillage && IsHealthyUnemployedBuildingRecruit(pair.Key,_commandVillage) &&
                CanRecruitApe(_critterIndicesById[pair.Key]) && (_settlementCompletingJob is not {Recruit:>0} job || pair.Key==job.Recruit))
                .OrderBy(pair=>pair.Key).First().Key;
            ReleaseSettlementOrders([new(recruit)]);
            ChangeCritterSpecies(_critterIndicesById[recruit],kind switch
            {SettlementRecruitKind.Warrior or SettlementRecruitKind.Conscript=>CritterSpecies.ApeWarrior,SettlementRecruitKind.Sailor=>CritterSpecies.ApeSailor,
                SettlementRecruitKind.Chief=>CritterSpecies.ApeChieftain,_=>CritterSpecies.ApeScholar},true,true);
            if(kind is SettlementRecruitKind.Warrior)_barracksWarriors.Add(recruit);
            if(kind is SettlementRecruitKind.Conscript)_settlementConscripts.Add(recruit);
        }
        _apeVillageFood[_commandVillage]-=option.Food;_apeVillageWood[_commandVillage]-=option.Wood;
        AddApeVillageWealth(_commandVillage,-option.Wealth);
        reason=kind is SettlementRecruitKind.Ape?"Ape trained":"Resident recruited";return true;
    }
}
