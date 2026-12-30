namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int ProfessionalRecruitmentWoodCost = 2;
    public const int ProfessionalRecruitmentWealthCost = 2;
    private readonly HashSet<int> _settlementConscripts = [];
    public bool IsApeConscript(CritterId id) => _critterIndicesById.TryGetValue(id.Value,out var index) &&
        _species[index] is CritterSpecies.ApeWarrior && _apeVillageHomes.ContainsKey(id.Value) && !_barracksWarriors.Contains(id.Value) &&
        !IsTraderWarrior(id) && !IsBarbarianApe(index);
    public bool TryGetApeConscriptSide(CritterId id,out bool attacking)
    {
        attacking=false;
        if(!IsApeConscript(id))return false;
        TryGetApeWarSide(id,out attacking);
        return true;
    }
    public const int WarRecruitmentWealthCost = 1;
    public const int WarRecruitmentWoodCost = 1;
    public bool IsApeVillageAttacking(GridPosition building) => Contains(building) &&
        GetApeStructureVillage(building) is {} home && _apeWars.TryGetValue(GetIndex(home),out var war) &&
        WarAttackingVillage(war,GetIndex(home));

    // Border conquests, unification, and player tools call TryStartApeWar
    // directly. Only discretionary automatic declarations use this gate.
    internal bool TryStartAutomaticApeWar(GridPosition attackerBuilding, GridPosition defenderBuilding, bool bloodWar = false)
    {
        if (!Contains(attackerBuilding) || !Contains(defenderBuilding)) return false;
        if (GetLichAt(attackerBuilding) >= 0 || GetLichAt(defenderBuilding) >= 0 ||
            _wolfDenCharges.ContainsKey(GetIndex(defenderBuilding)))
            return TryStartApeWar(attackerBuilding, defenderBuilding, bloodWar);
        if (GetApeStructureVillage(attackerBuilding) is not { } attackerPosition ||
            GetApeStructureVillage(defenderBuilding) is not { } defenderPosition) return false;
        var attacker = GetIndex(attackerPosition);
        var defender = GetIndex(defenderPosition);
        var attackingEmpire = EmpireRoot(attacker);
        var defendingEmpire = EmpireRoot(defender);
        if (attackingEmpire != defendingEmpire && _apeVillageCultures.ContainsKey(attackingEmpire) &&
            _apeVillageCultures.ContainsKey(defendingEmpire))
        {
            attacker = attackingEmpire;
            defender = defendingEmpire;
        }
        if (AutomaticWarAttackerPotential(attacker, defender) <= GetApeVillageUnemployedCount(GetPosition(defender)))
            return false;
        return TryStartApeWar(GetPosition(attacker), GetPosition(defender), bloodWar);
    }

    internal int AutomaticWarAttackerPotential(int attacker, int defender)
    {
        var homes = AttackingWarVillages(attacker, defender);
        var plan = new ApeWar(attacker, defender, [], false);
        var potential = 0;
        foreach (var home in homes)
        {
            PlanWarBombers(plan, home);
            var free = 0;
            var bombers = 0;
            var ordinary = 0;
            foreach (var (id, village) in _apeVillageHomes)
            {
                if (village != home || !_critterIndicesById.TryGetValue(id, out var index) ||
                    IsTraderWarrior(_critterIds[index]) || _apeSettlerTargets.ContainsKey(id)) continue;
                if (_barbarianVillageTiles.Contains(home))
                {
                    if (IsBarbarianWarFighter(index)) free++;
                    continue;
                }
                if (!CanRecruitWarApe(index) || !(IsApeMilitary(_species[index]) ||
                    _species[index] is CritterSpecies.Ape && !_apeWorkplaces.ContainsKey(id))) continue;
                if (_barracksWarriors.Contains(id) || _settlementConscripts.Contains(id)) free++;
                else if (_species[index] is CritterSpecies.ApeBomber || plan.PlannedBombers.Contains(id)) bombers++;
                else ordinary++;
            }
            var wood = Math.Max(0, _apeVillageWood.GetValueOrDefault(home)) / WarRecruitmentWoodCost;
            var wealth = Math.Max(0, _apeVillageWealth.GetValueOrDefault(home)) / WarRecruitmentWealthCost;
            potential += free + Math.Min(wood, bombers + Math.Min(wealth, ordinary));
        }
        if (_barbarianVillageTiles.Contains(defender))
        {
            var defenders = _apeVillageHomes.Count(pair => pair.Value == defender &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) && !IsTraderWarrior(_critterIds[index]) &&
                !_apeSettlerTargets.ContainsKey(pair.Key) &&
                _species[index] is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor));
            potential = Math.Min(potential, 2 * defenders);
        }
        return potential;
    }

    private HashSet<int> AttackingWarVillages(int attacker, int defender)
    {
        var homes = new HashSet<int> { attacker };
        if (!_barbarianVillageTiles.Contains(attacker) && !_barbarianVillageTiles.Contains(defender))
            homes.UnionWith(_apeOverlords.Where(pair => pair.Value == attacker && IsRoadVillage(pair.Key)).Select(pair => pair.Key));
        if (_apeOverlords.TryGetValue(attacker, out var lord) && IsRoadVillage(lord) && !_apeWars.ContainsKey(lord))
            homes.Add(lord);
        return homes;
    }

    private bool TryPayWarRecruitment(ApeWar war, int id)
    {
        if (IsCritterAfraid(new(id))) return false;
        if (war.PaidRecruits.Contains(id)) return true;
        if (!_apeVillageHomes.TryGetValue(id, out var home)) return false;
        if(home==_conscriptExpeditionVillage && _critterIndicesById.TryGetValue(id,out var recruitIndex) &&
            _species[recruitIndex] is CritterSpecies.Ape)return false;
        if(home==_conscriptExpeditionVillage && IsApeConscript(new(id)))return true;
        if(home==_commandVillage)return _critterIndicesById.TryGetValue(id,out var commandedIndex) && IsApeMilitary(_species[commandedIndex]);
        if (war.CivilWar || _barbarianVillageTiles.Contains(home) || _barracksWarriors.Contains(id) || _settlementConscripts.Contains(id)) return true;
        PlanWarBombers(war, home);
        var wealth = war.PlannedBombers.Contains(id) ||
            _species[_critterIndicesById[id]] is CritterSpecies.ApeBomber ? 0 : WarRecruitmentWealthCost;
        if (_apeVillageWood.GetValueOrDefault(home) < WarRecruitmentWoodCost ||
            _apeVillageWealth.GetValueOrDefault(home) < wealth) return false;
        _apeVillageWood[home] -= WarRecruitmentWoodCost;
        AddApeVillageWealth(home, -wealth);
        war.PaidRecruits.Add(id);
        RecordWarRecruitmentCost(war, id, WarRecruitmentWoodCost, wealth);
        return true;
    }

    private void PlanWarBombers(ApeWar war, int home)
    {
        if (war.CivilWar || !war.BomberPlanVillages.Add(home) || EffectiveApeCulture(home) is not ApeCulture.Luddite) return;
        var candidates = _apeVillageHomes.Where(pair => pair.Value == home &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) && CanRecruitWarApe(index) &&
                _species[index] is CritterSpecies.Ape or CritterSpecies.ApeWarrior &&
                !_apeSettlerTargets.ContainsKey(pair.Key))
            .Select(pair => pair.Key).Order().ToArray();
        war.PlannedBombers.UnionWith(candidates.Take((candidates.Length + 3) / 4));
    }

    private CritterSpecies WarRecruitSpecies(ApeWar war, int id)
    {
        if (!war.PlannedBombers.Contains(id)) return CritterSpecies.ApeWarrior;
        war.Bombers.Add(id);
        return CritterSpecies.ApeBomber;
    }

    // Check expedition capacity before paying; rejected recruits spend nothing.
    private bool TryAdmitWarAttacker(ApeWar war, int id, bool recruit)
    {
        if (!_critterIndicesById.ContainsKey(id)) return false;
        var alreadyParticipating = war.AttackingParticipants?.Contains(id) is true;
        if (!alreadyParticipating && war.AttackerLimit is { } limit &&
            war.AttackingParticipants!.Count(member => _critterIndicesById.ContainsKey(member)) >= limit) return false;
        if (recruit && !war.RecruitedAttackers.Contains(id))
        {
            if (!TryPayWarRecruitment(war, id)) return false;
            war.RecruitedAttackers.Add(id);
        }
        else if (IsApeMilitary(_species[_critterIndicesById[id]]) && !TryPayWarRecruitment(war, id)) return false;
        war.AttackingParticipants?.Add(id);
        return true;
    }
}
