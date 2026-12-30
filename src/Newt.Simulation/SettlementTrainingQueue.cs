namespace Newt.Simulation;

public readonly record struct SettlementTrainingProgress(int Count,float Progress);

public sealed partial class SimulationWorld
{
    public const int SettlementTrainingDurationTicks=10*TicksPerSecond;
    private sealed class SettlementTrainingJob
    {
        internal int Village,Identity,Food,Wood,Wealth,Parent,Recruit;
        internal GridPosition Site;
        internal SettlementRecruitKind Kind;
        internal long Started,Retry;
    }
    private readonly Dictionary<int,List<SettlementTrainingJob>> _settlementTrainingQueues=[];
    private readonly Dictionary<int,int> _settlementReservedBirths=[];
    private readonly HashSet<int> _settlementTrainingRecruits=[];
    private SettlementTrainingJob? _settlementCompletingJob;
    private int ReservedSettlementBirths(int id)=>_settlementReservedBirths.GetValueOrDefault(id);
    private int QueuedSettlementTraining(int village,SettlementRecruitKind kind)=>
        _settlementTrainingQueues.TryGetValue(village,out var queue)?queue.Count(job=>job.Kind==kind):0;
    public SettlementTrainingProgress GetSettlementTrainingProgress(SettlementRecruitKind kind)
    {
        if(CommandedSettlement is null || !_settlementTrainingQueues.TryGetValue(_commandVillage,out var queue) || queue.Count==0)return default;
        return new(queue.Count(job=>job.Kind==kind),queue[0].Kind==kind?Math.Clamp((Tick-queue[0].Started)/(float)SettlementTrainingDurationTicks,0,1):0);
    }
    public bool TryQueueSettlementTraining(SettlementRecruitKind kind,GridPosition site,out string reason)
    {
        reason="Command a settlement first";
        if(CommandedSettlement is null || !Enum.IsDefined(kind))return false;
        var option=GetSettlementRecruitmentOptions(site).Single(item=>item.Kind==kind);
        reason=option.Reason;if(!option.Available)return false;
        if(kind is SettlementRecruitKind.Conscript)return TryTrainSettlementUnit(kind,site,out reason);
        var job=new SettlementTrainingJob{Village=_commandVillage,Identity=_commandVillageIdentity,Kind=kind,Site=site,
            Food=option.Food,Wood=option.Wood,Wealth=option.Wealth,Started=Tick};
        if(kind is SettlementRecruitKind.Ape)
        {
            var parent=SettlementFertileParents().FirstOrDefault(-1);
            if(parent<0){reason="No fertility available";return false;}
            job.Parent=_critterIds[parent].Value;
        }
        else if(kind is SettlementRecruitKind.Warrior or SettlementRecruitKind.Sailor or SettlementRecruitKind.Scholar or SettlementRecruitKind.Chief)
            job.Recruit=_apeVillageHomes.Where(pair=>pair.Value==_commandVillage && IsHealthyUnemployedBuildingRecruit(pair.Key,_commandVillage) &&
                CanRecruitApe(_critterIndicesById[pair.Key])).OrderBy(pair=>pair.Key).First().Key;
        _apeVillageFood[_commandVillage]-=job.Food;_apeVillageWood[_commandVillage]-=job.Wood;AddApeVillageWealth(_commandVillage,-job.Wealth);
        if(!_settlementTrainingQueues.TryGetValue(_commandVillage,out var queue))_settlementTrainingQueues[_commandVillage]=queue=[];
        queue.Add(job);ReserveSettlementTraining(job);reason="Training queued";return true;
    }
    public bool TryCancelSettlementTraining(SettlementRecruitKind kind,out string reason)
    {
        reason="No queued unit to refund";
        if(CommandedSettlement is null || !_settlementTrainingQueues.TryGetValue(_commandVillage,out var queue))return false;
        var index=queue.FindLastIndex(job=>job.Kind==kind);if(index<0)return false;
        var job=queue[index];queue.RemoveAt(index);ReleaseSettlementTraining(job);RefundSettlementTraining(job);
        if(index==0 && queue.Count>0)queue[0].Started=Tick;
        if(queue.Count==0)_settlementTrainingQueues.Remove(job.Village);
        reason="Queued unit refunded";return true;
    }
    private void ReserveSettlementTraining(SettlementTrainingJob job)
    {
        if(job.Parent>0)_settlementReservedBirths[job.Parent]=ReservedSettlementBirths(job.Parent)+1;
        if(job.Recruit>0)_settlementTrainingRecruits.Add(job.Recruit);
    }
    private void ReleaseSettlementTraining(SettlementTrainingJob job)
    {
        if(job.Parent>0)
        {
            var remaining=ReservedSettlementBirths(job.Parent)-1;
            if(remaining>0)_settlementReservedBirths[job.Parent]=remaining;else _settlementReservedBirths.Remove(job.Parent);
        }
        if(job.Recruit>0)_settlementTrainingRecruits.Remove(job.Recruit);
    }
    private void RefundSettlementTraining(SettlementTrainingJob job)
    {
        if(_apeStructures.GetValueOrDefault(job.Village) is not ApeStructureKind.Village || _apeVillageIds.GetValueOrDefault(job.Village)!=job.Identity)return;
        _apeVillageFood[job.Village]=_apeVillageFood.GetValueOrDefault(job.Village)+job.Food;
        _apeVillageWood[job.Village]=_apeVillageWood.GetValueOrDefault(job.Village)+job.Wood;
        _apeVillageWealth[job.Village]=_apeVillageWealth.GetValueOrDefault(job.Village)+job.Wealth;
    }
    private bool SettlementTrainingValid(SettlementTrainingJob job)
    {
        if(_apeStructures.GetValueOrDefault(job.Village) is not ApeStructureKind.Village || _apeVillageIds.GetValueOrDefault(job.Village)!=job.Identity)return false;
        var id=job.Parent>0?job.Parent:job.Recruit;if(id==0)return true;
        if(!_critterIndicesById.TryGetValue(id,out var index) || _apeVillageHomes.GetValueOrDefault(id,-1)!=job.Village ||
            IsCritterHeld(_critterIds[index]) || IsCritterFrozen(_critterIds[index]) || _plagues.ContainsKey(id))return false;
        if(job.Parent>0)return IsLivingApe(_species[index]) && Contains(job.Site) && GetApeStructureVillage(job.Site)==GetPosition(job.Village) &&
            GetApeStructure(job.Site) is ApeStructureKind.Village or ApeStructureKind.ResidentialDistrict;
        return _species[index] is CritterSpecies.Ape && !_apeWorkplaces.ContainsKey(id);
    }
    private void AdvanceSettlementTraining()
    {
        foreach(var (village,queue) in _settlementTrainingQueues.ToArray())
        {
            var active=queue.FirstOrDefault();
            for(var i=queue.Count-1;i>=0;i--)if(!SettlementTrainingValid(queue[i]))
            {var invalid=queue[i];queue.RemoveAt(i);ReleaseSettlementTraining(invalid);RefundSettlementTraining(invalid);}
            if(queue.Count==0){_settlementTrainingQueues.Remove(village);continue;}
            if(queue[0]!=active)queue[0].Started=Tick;
            if(!LifeEnabled || Tick-queue[0].Started<SettlementTrainingDurationTicks || Tick<queue[0].Retry)continue;
            var job=queue[0];var previousVillage=_commandVillage;var previousIdentity=_commandVillageIdentity;
            _commandVillage=job.Village;_commandVillageIdentity=job.Identity;_settlementCompletingJob=job;
            var paidFood=_apeVillageFood.GetValueOrDefault(village);var paidWood=_apeVillageWood.GetValueOrDefault(village);
            var paidWealth=_apeVillageWealth.GetValueOrDefault(village);
            // Completion reuses ordinary recruitment validation. Temporarily make
            // its reserved payment available, then restore the already-paid stocks.
            queue.RemoveAt(0);ReleaseSettlementTraining(job);RefundSettlementTraining(job);
            var completed=false;
            try{completed=TryTrainSettlementUnit(job.Kind,job.Site,out _);}
            finally
            {
                _apeVillageFood[village]=paidFood;_apeVillageWood[village]=paidWood;_apeVillageWealth[village]=paidWealth;
                if(!completed){job.Retry=Tick+TicksPerSecond;queue.Insert(0,job);ReserveSettlementTraining(job);}
                _settlementCompletingJob=null;_commandVillage=previousVillage;_commandVillageIdentity=previousIdentity;
            }
            if(completed && queue.Count>0)queue[0].Started=Tick;
            if(queue.Count==0)_settlementTrainingQueues.Remove(village);
        }
    }
}
