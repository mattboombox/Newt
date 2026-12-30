namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int VillageWolfDenWarRadius = 16;

    public bool IsWolfDenAtWar(GridPosition position) => Contains(position) &&
        _apeWars.Values.Any(war => war.WolfDen && war.CullSpecies is CritterSpecies.Wolf && !war.RoamingCull && war.Defender == GetIndex(position));
    public string? GetPredatorCullName(GridPosition position)=>Contains(position)?
        _apeWars.Values.FirstOrDefault(war=>war.WolfDen && war.Defender==GetIndex(position)) is {} war?PredatorCullName(war):null:null;

    public GridPosition? GetWolfDenWarHome(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index))
            return null;
        foreach (var war in _apeWars.Values)
            if (war.WolfDen && _species[index]==war.CullSpecies && (war.WolfDefenders.Contains(id.Value) ||
                _wolfDenHomes.GetValueOrDefault(id.Value, -1) == war.Defender ||
                _wolfDenTargets.GetValueOrDefault(id.Value, -1) == war.Defender))
                return GetPosition(war.Defender);
        return null;
    }

    private bool TryStartWolfDenWar(GridPosition building, GridPosition denPosition)
        =>TryStartPredatorCullWar(building,denPosition,CritterSpecies.Wolf,false);

    private static string PredatorCullName(ApeWar war)=>war.CullSpecies switch
    {CritterSpecies.ToothedWhale=>"Toothed Whales",CritterSpecies.MegaSpider=>war.RoamingCull?"Mega Spiders":"Spider Web",_=>"Wolf Den"};

    public bool TryStartPredatorCull(GridPosition building,GridPosition target)
    {
        if(!Contains(target))return false;
        var tile=GetIndex(target);
        if(_wolfDenCharges.ContainsKey(tile))return TryStartWolfDenWar(building,target);
        if(_megaSpiderWebFood.ContainsKey(tile))return TryStartPredatorCullWar(building,target,CritterSpecies.MegaSpider,false);
        if(!TryGetCritterAt(target,out var critter))return false;
        if(critter.Species is CritterSpecies.Wolf &&
            (_wolfDenHomes.TryGetValue(critter.Id.Value,out var den)||_wolfDenTargets.TryGetValue(critter.Id.Value,out den)))
            return TryStartWolfDenWar(building,GetPosition(den));
        if(critter.Species is CritterSpecies.MegaSpider && _megaSpiderWebHomes.TryGetValue(critter.Id.Value,out var web))
            return TryStartPredatorCullWar(building,GetPosition(web),CritterSpecies.MegaSpider,false);
        return critter.Species is CritterSpecies.ToothedWhale or CritterSpecies.MegaSpider or CritterSpecies.Wolf &&
            TryStartPredatorCullWar(building,target,critter.Species,true);
    }

    private bool TryStartPredatorCullWar(GridPosition building,GridPosition denPosition,CritterSpecies species,bool roaming)
    {
        if (!LifeEnabled || GetApeStructureVillage(building) is not { } villagePosition) return false;
        var village = GetIndex(villagePosition);
        var den = GetIndex(denPosition);
        if(roaming && WrappedManhattanDistance(villagePosition,denPosition)>VillageWolfDenWarRadius)return false;
        if (!IsRoadVillage(village) || _apeWars.ContainsKey(village) ||
            _apeWars.Values.Any(war => war.WolfDen && war.Defender == den)) return false;
        var distances = BuildWarDistances([den], VillageWolfDenWarRadius);
        if (distances[village] < 0) return false;
        var participants = _apeVillageHomes.Where(pair => pair.Value == village &&
                !IsTraderWarrior(new CritterId(pair.Key)) &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                (IsApeMilitary(_species[index]) || _species[index] is CritterSpecies.Dog or
                    CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen ||
                    _species[index] is CritterSpecies.Ape && CanRecruitWarApe(index)))
            .Select(pair => pair.Key).ToHashSet();
        var war = new ApeWar(village, den, distances, false)
        {
            Id = _nextApeWarId++, WolfDen = true, CullSpecies=species,RoamingCull=roaming, AttackingParticipants = [],
        };
        war.StartingTargetPopulation = WolfDenWarMembers(war).Count();
        // Den charges represent wolves that emerge when the expedition reaches it.
        war.AttackerLimit = 2 * (war.StartingTargetPopulation + (species is CritterSpecies.Wolf?_wolfDenCharges.GetValueOrDefault(den):1));
        if (war.AttackerLimit == 0) return false;
        war.Distances = BuildWarDistances(WolfDenWarTargets(war));
        foreach (var id in participants.OrderBy(id => IsApeMilitary(_species[_critterIndicesById[id]]) ? 0 :
            _species[_critterIndicesById[id]] is CritterSpecies.Ape ? 2 : 1).ThenBy(id => id))
        {
            var index = _critterIndicesById[id];
            if (!TryAdmitWarAttacker(war, id, recruit: _species[index] is CritterSpecies.Ape)) continue;
            if (_species[index] is CritterSpecies.Ape)
            {
                ChangeWarCritterSpecies(index, WarRecruitSpecies(war, id), true, true);
                war.Levies.Add(id);
            }
            if (IsApeMilitary(_species[index])) war.AttackingWarriors.Add(id);
        }
        if (war.AttackingWarriors.Count == 0 && village!=_commandVillage) return false;
        _apeWars[village] = war;
        RecruitApeCultureBombers(war, village);
        MobilizeApeVassals(war);
        RecordWarStarted(war);
        return true;
    }

    private bool AreWolfDenWarEnemies(int attacker, int wolf) =>
        TryGetApeWar(attacker, out var war) && war.WolfDen && _species[wolf]==war.CullSpecies &&
        (war.WolfDefenders.Contains(_critterIds[wolf].Value) ||
            war.RoamingCull && WrappedManhattanDistance(_positions[wolf],GetPosition(war.Attacker))<=VillageWolfDenWarRadius ||
            war.CullSpecies is CritterSpecies.MegaSpider && _megaSpiderWebHomes.GetValueOrDefault(_critterIds[wolf].Value,-1)==war.Defender ||
            war.CullSpecies is CritterSpecies.Wolf &&
            (_wolfDenHomes.TryGetValue(_critterIds[wolf].Value, out var home) && home == war.Defender ||
            _wolfDenTargets.TryGetValue(_critterIds[wolf].Value, out var target) && target == war.Defender));

    private void TrackWolfDenWarMembers(ApeWar war)
    {
        if(war.RoamingCull)
        {
            for(var i=0;i<_count;i++)if(_species[i]==war.CullSpecies &&
                WrappedManhattanDistance(_positions[i],GetPosition(war.Attacker))<=VillageWolfDenWarRadius)
                war.WolfDefenders.Add(_critterIds[i].Value);
            return;
        }
        if(war.CullSpecies is CritterSpecies.MegaSpider)
        {
            foreach(var (id,web) in _megaSpiderWebHomes)if(web==war.Defender)war.WolfDefenders.Add(id);
            return;
        }
        foreach (var (id, home) in _wolfDenHomes)
            if (home == war.Defender) war.WolfDefenders.Add(id);
        foreach (var (id, target) in _wolfDenTargets)
            if (target == war.Defender) war.WolfDefenders.Add(id);
    }

    private IEnumerable<int> WolfDenWarMembers(ApeWar war)
    {
        TrackWolfDenWarMembers(war);
        return war.WolfDefenders.Where(id => _critterIndicesById.TryGetValue(id, out var index) &&
            _species[index]==war.CullSpecies);
    }

    private IEnumerable<int> WolfDenWarTargets(ApeWar war) =>
        WolfDenWarMembers(war).Select(id => GetIndex(_positions[_critterIndicesById[id]]));

    private bool TryFinishWolfDenWar(ApeWar war)
    {
        if (WolfDenWarMembers(war).Any()) return false;
        if(!war.RoamingCull)
        {
            if(war.CullSpecies is CritterSpecies.MegaSpider)RemoveMegaSpiderWebAt(GetPosition(war.Defender));
            else RemoveWolfDenAt(GetPosition(war.Defender));
        }
        EndApeWar(war, result: "Attackers won");
        return true;
    }
}
