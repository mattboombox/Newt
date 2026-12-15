namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int VillageWolfDenWarRadius = 16;

    public bool IsWolfDenAtWar(GridPosition position) => Contains(position) &&
        _apeWars.Values.Any(war => war.WolfDen && war.Defender == GetIndex(position));

    public GridPosition? GetWolfDenWarHome(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) || _species[index] is not CritterSpecies.Wolf)
            return null;
        foreach (var war in _apeWars.Values)
            if (war.WolfDen && (war.WolfDefenders.Contains(id.Value) ||
                _wolfDenHomes.GetValueOrDefault(id.Value, -1) == war.Defender ||
                _wolfDenTargets.GetValueOrDefault(id.Value, -1) == war.Defender))
                return GetPosition(war.Defender);
        return null;
    }

    private bool TryStartWolfDenWar(GridPosition building, GridPosition denPosition)
    {
        if (!LifeEnabled || GetApeStructureVillage(building) is not { } villagePosition) return false;
        var village = GetIndex(villagePosition);
        var den = GetIndex(denPosition);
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
            Id = _nextApeWarId++, WolfDen = true, AttackingParticipants = [],
        };
        war.StartingTargetPopulation = WolfDenWarMembers(war).Count();
        // Den charges represent wolves that emerge when the expedition reaches it.
        war.AttackerLimit = 2 * (war.StartingTargetPopulation + _wolfDenCharges.GetValueOrDefault(den));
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
        if (war.AttackingWarriors.Count == 0) return false;
        _apeWars[village] = war;
        RecruitApeCultureBombers(war, village);
        MobilizeApeVassals(war);
        RecordWarStarted(war);
        return true;
    }

    private bool AreWolfDenWarEnemies(int attacker, int wolf) =>
        _species[wolf] is CritterSpecies.Wolf && TryGetApeWar(attacker, out var war) && war.WolfDen &&
        (war.WolfDefenders.Contains(_critterIds[wolf].Value) ||
            _wolfDenHomes.TryGetValue(_critterIds[wolf].Value, out var home) && home == war.Defender ||
            _wolfDenTargets.TryGetValue(_critterIds[wolf].Value, out var target) && target == war.Defender);

    private void TrackWolfDenWarMembers(ApeWar war)
    {
        foreach (var (id, home) in _wolfDenHomes)
            if (home == war.Defender) war.WolfDefenders.Add(id);
        foreach (var (id, target) in _wolfDenTargets)
            if (target == war.Defender) war.WolfDefenders.Add(id);
    }

    private IEnumerable<int> WolfDenWarMembers(ApeWar war)
    {
        TrackWolfDenWarMembers(war);
        return war.WolfDefenders.Where(id => _critterIndicesById.TryGetValue(id, out var index) &&
            _species[index] is CritterSpecies.Wolf);
    }

    private IEnumerable<int> WolfDenWarTargets(ApeWar war) =>
        WolfDenWarMembers(war).Select(id => GetIndex(_positions[_critterIndicesById[id]]));

    private bool TryFinishWolfDenWar(ApeWar war)
    {
        if (WolfDenWarMembers(war).Any()) return false;
        RemoveWolfDenAt(GetPosition(war.Defender));
        EndApeWar(war, result: "Attackers won");
        return true;
    }
}
