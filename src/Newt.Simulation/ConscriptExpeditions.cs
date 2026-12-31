namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int ConscriptPeaceTimeoutTicks=3*60*TicksPerSecond;
    internal const int ConscriptCampSearchRadius=32;
    private const int ConscriptExpeditionCheckTicks=10*TicksPerSecond;
    private readonly Dictionary<int,(int Identity,long Since)> _conscriptPeaceSince=[];
    private readonly HashSet<int> _demobilizingConscripts=[];
    private int _conscriptExpeditionVillage=-1;
    private readonly Queue<(int Tile,int Distance)> _conscriptTargetSearch=[];
    private readonly HashSet<int> _conscriptTargetVisited=[];

    private List<int> NearbyConscriptExpeditionTargets(int village)
    {
        var targets=new List<int>();_conscriptTargetSearch.Clear();_conscriptTargetVisited.Clear();
        _conscriptTargetSearch.Enqueue((village,0));_conscriptTargetVisited.Add(village);
        while(_conscriptTargetSearch.TryDequeue(out var current))
        {
            var tile=current.Tile;var occupant=_occupancy[tile];
            if(_barbarianVillageTiles.Contains(tile) || current.Distance<=VillageWolfDenWarRadius &&
                (_wolfDenCharges.ContainsKey(tile) || _megaSpiderWebFood.ContainsKey(tile) || occupant>=0 &&
                    _species[occupant] is CritterSpecies.Wolf or CritterSpecies.MegaSpider or CritterSpecies.ToothedWhale))
                targets.Add(tile);
            if(current.Distance>=ConscriptCampSearchRadius)continue;
            foreach(var direction in CardinalDirections)
            {
                var next=OffsetTile(GetPosition(tile),direction);
                if(Contains(next) && _conscriptTargetVisited.Add(GetIndex(next)))
                    _conscriptTargetSearch.Enqueue((GetIndex(next),current.Distance+1));
            }
        }
        return targets;
    }

    private void AdvanceConscriptExpeditions()
    {
        if(Tick%ConscriptExpeditionCheckTicks!=0 || !LifeEnabled)return;
        var villages=new Dictionary<int,List<int>>();
        foreach(var (id,home) in _apeVillageHomes)
            if(IsApeConscript(new(id)) && !_returningWarSailors.ContainsKey(id))
            {
                if(!villages.TryGetValue(home,out var units))villages[home]=units=[];
                units.Add(id);
            }
        foreach(var village in _conscriptPeaceSince.Keys.ToArray())
            if(!villages.ContainsKey(village))_conscriptPeaceSince.Remove(village);
        foreach(var (village,units) in villages)
        {
            if(village==_commandVillage || _apeWars.ContainsKey(village) || !IsRoadVillage(village))
            {_conscriptPeaceSince.Remove(village);continue;}
            var identity=_apeVillageIds[village];
            if(!_conscriptPeaceSince.TryGetValue(village,out var peace) || peace.Identity!=identity)
            {_conscriptPeaceSince[village]=(identity,Tick);continue;}
            if(Tick-peace.Since<ConscriptPeaceTimeoutTicks)continue;
            var home=GetPosition(village);
            var targets=NearbyConscriptExpeditionTargets(village);
            _conscriptExpeditionVillage=village;
            try
            {
                foreach(var target in targets)
                {
                    if(!TryStartApeWar(home,GetPosition(target)))continue;
                    var war=_apeWars[village];war.AttackerLimit=null;
                    foreach(var id in units)
                    {
                        if(!_critterIndicesById.ContainsKey(id))continue;
                        war.AttackingWarriors.Add(id);war.AttackingParticipants?.Add(id);
                        war.Levies.Add(id);_demobilizingConscripts.Add(id);
                    }
                    break;
                }
            }
            finally{_conscriptExpeditionVillage=-1;}
            if(!_apeWars.ContainsKey(village))
            {
                // No valid campaign: return the levy to useful civilian life
                // instead of leaving an idle permanent army outside command.
                foreach(var id in units)
                    if(_critterIndicesById.TryGetValue(id,out var index))
                    {
                        if(CanLiveOn(CritterSpecies.Ape,GetIndex(_positions[index])))DemobilizeExpeditionConscript(index);
                        else{_demobilizingConscripts.Add(id);_returningWarSailors[id]=CritterSpecies.Ape;}
                    }
                _conscriptPeaceSince.Remove(village);
                continue;
            }
            // Avoid repeated searches every tick if there is no reachable target.
            _conscriptPeaceSince[village]=(identity,Tick-ConscriptPeaceTimeoutTicks+30*TicksPerSecond);
        }
    }

    private void DemobilizeExpeditionConscript(int index)
    {
        var id=_critterIds[index].Value;
        _demobilizingConscripts.Remove(id);_settlementConscripts.Remove(id);
        ChangeWarCritterSpecies(index,CritterSpecies.Ape,preserveEnergy:true,preserveApeVillage:true);
    }
}
