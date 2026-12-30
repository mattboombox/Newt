namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, ApeWar> _lichWars = [];

    private const int LichAttackWarDeclarationChancePercent = 25;

    private bool TryDeclareNecropolisRetaliationWar(int attacker, int victim)
    {
        if (!LifeEnabled || _species[victim] is not CritterSpecies.Lich ||
            !(IsLivingApe(_species[attacker]) || _species[attacker] is CritterSpecies.Dog or
                CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor)) return false;
        var lich = _critterIds[victim].Value;
        if (!_lichCampaigns.TryGetValue(lich, out var home) || home.Tile < 0 || home.Retreating ||
            GetIndex(_positions[victim]) != home.Tile ||
            _energy[victim] * 3 < CritterNutritions.Get(CritterSpecies.Lich).MaximumEnergy ||
            !_apeVillageHomes.TryGetValue(_critterIds[attacker].Value, out var village) ||
            !IsWarVillage(village) || _apeWars.ContainsKey(village) || _lichWars.ContainsKey(lich) ||
            NextInt(100) >= LichAttackWarDeclarationChancePercent) return false;
        return TryStartLichWar(lich, GetPosition(village), lichAttacking: true);
    }

    private bool TryDeclareWarOnAttackingLich(int attacker, int victim)
    {
        // Run only on an actual attack; reject ineligible participants with
        // constant-time lookups before rolling or building any war routes.
        if (!LifeEnabled || _species[attacker] is not CritterSpecies.Lich ||
            !(IsLivingApe(_species[victim]) || _species[victim] is CritterSpecies.Dog or
                CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor) ||
            !_apeVillageHomes.TryGetValue(_critterIds[victim].Value, out var village) ||
            !IsWarVillage(village) || _apeWars.ContainsKey(village) ||
            _lichWars.ContainsKey(_critterIds[attacker].Value) ||
            NextInt(100) >= LichAttackWarDeclarationChancePercent)
            return false;

        return TryStartLichWar(_critterIds[attacker].Value, GetPosition(village), lichAttacking: false);
    }

    private int GetLichAt(GridPosition position) => !Contains(position) ? -1 :
        _necropolisOwners.TryGetValue(GetIndex(position), out var owner) ? owner :
            _occupancy[GetIndex(position)] is var index && index >= 0 && _species[index] is CritterSpecies.Lich
                ? _critterIds[index].Value : -1;

    public GridPosition? GetWarToolParticipant(GridPosition position)
    {
        if(!Contains(position))return null;
        if(TryGetCritterAt(position,out var critter))
        {
            if(GetWolfDenWarHome(critter.Id) is {} cullHome)return cullHome;
            if(critter.Species is CritterSpecies.Wolf or CritterSpecies.MegaSpider or CritterSpecies.ToothedWhale)return position;
        }
        return GetLichAt(position)>=0 || _wolfDenCharges.ContainsKey(GetIndex(position)) ||
            _megaSpiderWebFood.ContainsKey(GetIndex(position)) || GetPredatorCullName(position) is not null
            ?position:GetApeStructureVillage(position);
    }

    private bool IsLichArmyMember(int index, int lich) =>
        (_critterIds[index].Value == lich && _species[index] is CritterSpecies.Lich) ||
        (_lichArmy.TryGetValue(_critterIds[index].Value, out var leader) && leader == lich &&
            _species[index] is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast);

    private IEnumerable<int> LichWarArmy(ApeWar war) => Enumerable.Range(0, _count)
        .Where(index => IsLichArmyMember(index, war.LichId!.Value));
    private IEnumerable<int> LichWarVillage(ApeWar war) => _apeVillageHomes
        .Where(pair => WarAttackingVillage(war, pair.Value) && _critterIndicesById.TryGetValue(pair.Key, out var index) &&
            !IsTraderWarrior(_critterIds[index]) &&
            (IsLichPrey(_species[index]) || _species[index] is CritterSpecies.Dog))
        .Select(pair => _critterIndicesById[pair.Key]);

    private bool TryGetLichWar(int index, out ApeWar war)
    {
        war = null!;
        if (IsTraderWarrior(_critterIds[index])) return false;
        var id = _critterIds[index].Value;
        if ((_lichWars.TryGetValue(id, out war!) ||
            (_lichArmy.TryGetValue(id, out var lich) && _lichWars.TryGetValue(lich, out war!))) &&
            war.LichId is { } leader && IsLichArmyMember(index, leader))
            return true;
        return _apeVillageHomes.TryGetValue(id, out var village) &&
            _apeWars.TryGetValue(village, out war!) && war.LichId is not null;
    }

    private bool AreLichWarEnemies(int first, int second) =>
        !IsTraderWarrior(_critterIds[first]) && !IsTraderWarrior(_critterIds[second]) &&
        // Raised villagers can retain their old home; undead never fight each other.
        !(IsLichUndead(_species[first]) && IsLichUndead(_species[second])) &&
        TryGetLichWar(first, out var war) &&
        (IsLichArmyMember(first, war.LichId!.Value)
            ? _apeVillageHomes.TryGetValue(_critterIds[second].Value, out var village) && WarAttackingVillage(war, village)
            : IsLichArmyMember(second, war.LichId!.Value));

    private bool TryStartLichWar(int lich, GridPosition building, bool lichAttacking)
    {
        if (!LifeEnabled || _lichWars.ContainsKey(lich) ||
            GetApeStructureVillage(building) is not { } position)
            return false;
        var village = GetIndex(position);
        if (_apeWars.ContainsKey(village) || !IsWarVillage(village) ||
            !_critterIndicesById.TryGetValue(lich, out var leader))
            return false;
        var distances = BuildWarDistances(GetIndex(_positions[leader]));
        if (distances[village] < 0 || GetApeVillageResidentCountByTile(village) == 0)
            return false;
        var war = new ApeWar(village, -lich, distances, true)
            { Id = _nextApeWarId++, LichId = lich, LichAttacking = lichAttacking,
                BarbarianRaid = !lichAttacking && _barbarianVillageTiles.Contains(village) };
        if (!_barbarianVillageTiles.Contains(village))
        {
            var unemployed = _apeVillageHomes.Where(pair => pair.Value == village &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) && CanRecruitWarApe(index) && _species[index] is CritterSpecies.Ape)
                .Select(pair => pair.Key).Order().ToArray();
            foreach (var id in unemployed)
            {
                if (!lichAttacking && !TryAdmitWarAttacker(war, id, recruit: true)) continue;
                if (lichAttacking && !TryPayWarRecruitment(war, id)) continue;
                ChangeWarCritterSpecies(_critterIndicesById[id], WarRecruitSpecies(war, id), true, true);
                war.Levies.Add(id);
            }
        }
        war.AttackingWarriors.UnionWith(_apeVillageHomes.Where(pair => pair.Value == village &&
            !IsTraderWarrior(new CritterId(pair.Key)) &&
            _critterIndicesById.TryGetValue(pair.Key, out var index) &&
            (IsBarbarianWarFighter(index) || IsApeMilitary(_species[index]) && TryPayWarRecruitment(war, pair.Key)))
            .Select(pair => pair.Key));
        _apeWars[village] = _lichWars[lich] = war;
        MobilizeNecropolis(lich);
        RecruitApeCultureBombers(war, village);
        MobilizeApeVassals(war);
        war.StartingTargetPopulation = LichWarVillage(war).Count();
        war.StartingLichArmy = LichWarArmy(war).Count();
        RefreshLichWarRoutes(war);
        RecordWarStarted(war);
        return true;
    }

    private void RefreshLichWarRoutes(ApeWar war)
    {
        war.Distances = BuildWarDistances(LichWarArmy(war).Select(index => GetIndex(_positions[index])));
        war.BlueDistances = BuildWarDistances(LichWarVillage(war).Select(index => GetIndex(_positions[index])));
    }

    private void AdvanceLichWar(ApeWar war)
    {
        if (!IsWarVillage(war.Attacker) || !LichWarVillage(war).Any() || !LichWarArmy(war).Any())
        {
            var villageSurvives = IsWarVillage(war.Attacker) && LichWarVillage(war).Any();
            var armySurvives = LichWarArmy(war).Any();
            if (_lichCampaigns.TryGetValue(war.LichId!.Value, out var campaign) && campaign.Tile >= 0)
            {
                if (war.LichAttacking && !villageSurvives && armySurvives)
                    SeizeWarResources(war, campaign.Tile, war.Attacker);
                else if (!war.LichAttacking && villageSurvives && !armySurvives)
                    SeizeWarResources(war, war.Attacker, campaign.Tile);
            }
            EndApeWar(war, result: villageSurvives == armySurvives ? "Draw" :
                villageSurvives != war.LichAttacking ? "Attackers won" : "Defenders won");
        }
        else if (Tick % TicksPerSecond == 0)
            RefreshLichWarRoutes(war);
    }

    private GridPosition? TryMoveLichWarMember(int index, ApeWar war, IReadOnlySet<GridPosition>? reserved)
    {
        if (IsLichArmyMember(index, war.LichId!.Value)) return null;
        if (TryFollowMonarchDuringWar(index, reserved, out var escortPrey))
            return escortPrey;
        var current = GetIndex(_positions[index]);
        var neighbors = WarTravelNeighbors(current).ToArray();
        foreach (var tile in neighbors)
            if (!IsLandTeleportHop(current, tile) && _occupancy[tile] is var enemy && enemy >= 0 && AreLichWarEnemies(index, enemy) &&
                CanCritterLiveOn(index, tile) && reserved?.Contains(GetPosition(tile)) is not true)
                return GetPosition(tile);
        var distances = IsLichArmyMember(index, war.LichId!.Value) ? war.BlueDistances : war.Distances;
        int Distance(int tile) => distances[tile] < 0 ? int.MaxValue : distances[tile];
        foreach (var tile in neighbors.Where(tile => CanCritterLiveOn(index, tile) &&
            reserved?.Contains(GetPosition(tile)) is not true && Distance(tile) < Distance(current))
            .OrderBy(Distance).ThenBy(tile => tile))
        {
            if (IsLandTeleportHop(current, tile) && _occupancy[tile] >= 0) continue;
            if (_occupancy[tile] >= 0 && (AreLichWarEnemies(index, _occupancy[tile]) ||
                !TryShoveMovementBlocker(index, tile, reserved)))
                continue;
            MoveCritter(index, tile, GetPosition(tile), activateTeleporter: false);
            return null;
        }
        var step = FindWarSidestep(index, current, Distance, reserved);
        if (step >= 0)
            MoveCritter(index, step, GetPosition(step), activateTeleporter: false);
        return null;
    }
}

