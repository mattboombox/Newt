namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private sealed class ApeWar(int attacker, int defender, int[] distances, bool bloodWar)
    {
        public long Id;
        public WarHistoryEntry? History;
        public Dictionary<(int Village, bool Attacking), WarVillageLedger> HistoryVillages = [];
        public Dictionary<int, WarVillageLedger> HistoryMembers = [];
        public HashSet<int> HistoryDeaths = [];
        public int Casualties;
        public long RouteTransportRevision = -1;
        public int Attacker = attacker, Defender = defender;
        public int[] Distances = distances;
        public bool BloodWar = bloodWar;
        public readonly HashSet<int> CommandedCombatants=[];
        public bool Nuclear;
        public bool Jihad;
        public int? AttackerLimit;
        public HashSet<int> RecruitedAttackers = [];
        public HashSet<int> PaidRecruits = [], PlannedBombers = [], BomberPlanVillages = [];
        public bool BarbarianRaid;
        public bool EmpireConflict;
        public bool CivilWar;
        public bool CulturalRevolution, Rebellion;
        public bool MergeOnEnd;
        public HashSet<int> AttackingVassals = [], DefendingVassals = [];
        public CultureSuccession? Succession;
        public bool WolfDen;
        public CritterSpecies CullSpecies=CritterSpecies.Wolf;
        public bool RoamingCull;
        public int? LichId;
        public bool LichAttacking;
        public long NextLevyTick;
        public int StartingTargetPopulation;
        public int StartingLichArmy;
        public HashSet<int> Bombers = [];
        public HashSet<int>? AttackingParticipants;
        public int[] BlueDistances = [];
        public Dictionary<int, CritterSpecies> OriginalRoles = [];
        public HashSet<int> AttackingWarriors = [], DefendingWarriors = [], Levies = [];
        public HashSet<int> WolfDefenders = [];
        public long AttackRoadRevision = -1;
        public int[]? AttackRoadDistances;
        public int[]? AttackNavalDistances;
        public bool AttackNavalBuilt;
        public Dictionary<int, bool> AttackMarchNavalGroups = [];
        public long AttackFrontPeriod = -1, AttackFrontRevision = -1;
        public Dictionary<int, int> AttackFrontDistances = [];
        public long DefenderDeploymentPeriod = -1;
        public int DefenderDeploymentRosterCount = -1;
        public HashSet<int> AdvancingDefenders = [];
        public long DefenderAdvancePeriod = -1, DefenderAdvanceRevision = -1;
        public int[]? DefenderAdvanceDistances;
        public Dictionary<int, int> DefenderPatrolSquads = [];
        public long DefenderRingPeriod = -1;
        public Dictionary<int, int> DefenderRingRanks = [];
    }
    private readonly Dictionary<int, ApeWar> _apeWars = [];
    private long _nextApeWarId = 1;
    private readonly Dictionary<int, CritterSpecies?> _returningWarSailors = [];
    private readonly HashSet<int> _postwarReturningApes = [];
    public const int VillageWarCheckIntervalTicks = 60 * TicksPerSecond;
    public const int VillageWarCooldownTicks = 5 * 60 * TicksPerSecond;
    public const int VillageWarPopulationThreshold = 50;
    public const int BarbarianWarPopulationThreshold = 5;
    public const int VillageSevereWarPopulationThreshold = 100;
    public const int VillageWarChancePercent = 1;
    private readonly Dictionary<int, long> _villageWarCooldowns = [];

    private bool IsWarVillage(int tile) =>
        _apeStructures.TryGetValue(tile, out var kind) && kind is ApeStructureKind.Village;

    internal void AdvanceVillageWarOutbreaks()
    {
        if (!LifeEnabled || !NaturalEventsEnabled || Tick < VillageWarCooldownTicks ||
            Tick % VillageWarCheckIntervalTicks != 0) return;
        foreach (var village in _apeStructures.Where(pair => pair.Value == ApeStructureKind.Village)
                     .Select(pair => pair.Key).Order().ToArray())
            TryStartVillageWar(village);
    }

    internal bool TryStartVillageWar(int village)
    {
        bool Eligible(int tile, int minimum) => IsWarVillage(tile) && !_apeWars.ContainsKey(tile) &&
            Tick >= _villageWarCooldowns.GetValueOrDefault(tile) &&
            _apeVillageHomes.Count(pair => pair.Value == tile &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) && IsLivingApe(_species[index])) >=
                (_barbarianVillageTiles.Contains(tile) ? BarbarianWarPopulationThreshold : minimum);
        if (!LifeEnabled || !NaturalEventsEnabled || Tick < VillageWarCooldownTicks ||
            !Eligible(village, VillageWarPopulationThreshold) || NextInt(100) >= VillageWarChancePercent)
            return false;
        if (_barbarianVillageTiles.Contains(village)) return TryStartBarbarianRaid(village);
        // Share the rare event roll between wars, civil war, and anarchy.
        var variant = NextInt(4);
        var minimum = variant == 0 ? VillageWarPopulationThreshold : VillageSevereWarPopulationThreshold;
        if (!Eligible(village, minimum)) return false;
        if (variant == 2) return TryStartApeCivilWar(GetPosition(village));
        if (variant == 3)
        {
            if (TriggerAnarchy(GetPosition(village)) == 0) return false;
            _villageWarCooldowns[village] = Tick + VillageWarCooldownTicks;
            return true;
        }
        var opponents = _apeStructures.Where(pair => pair.Key != village &&
                pair.Value == ApeStructureKind.Village &&
                Eligible(pair.Key, minimum))
            .Select(pair => pair.Key)
            .Concat(Enumerable.Range(0, _count).Where(index => _species[index] is CritterSpecies.Lich &&
                !_lichWars.ContainsKey(_critterIds[index].Value) &&
                Tick >= _villageWarCooldowns.GetValueOrDefault(-_critterIds[index].Value))
                .Select(index => GetIndex(_positions[index])))
            .Distinct().Order().ToArray();
        // Favor nearby targets without letting an unreachable neighbor block other candidates.
        foreach (var opponent in OrderNaturalWarTargets(village, opponents))
        {
            if (TryStartAutomaticApeWar(GetPosition(village), GetPosition(opponent), bloodWar: variant == 1))
                return true;
        }
        return false;
    }

    internal int[] OrderNaturalWarTargets(int village, IEnumerable<int> opponents) => opponents
        .OrderBy(opponent =>
        {
            var distance = Math.Max(1, WrappedManhattanDistance(GetPosition(village), GetPosition(opponent)));
            // Exponential races sample without replacement with inverse-square distance weights.
            return -Math.Log(1d - NextUnitFloat()) * distance * distance;
        }).ToArray();

    private bool CanWarApeSail(int index) =>
        _species[index] is (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) &&
        (TryGetApeWar(index, out _) || _returningWarSailors.ContainsKey(_critterIds[index].Value));

    private bool IsWarTransitTile(int tile) =>
        CanLiveOn(CritterSpecies.ApeWarrior, tile) || CanLiveOn(CritterSpecies.ApeSailor, tile);
    public bool IsApeVillageAtWar(GridPosition position) =>
        GetApeStructureVillage(position) is { } village && _apeWars.ContainsKey(GetIndex(village));

    public bool TryGetApeWarSide(CritterId id, out bool attacking)
    {
        attacking = false;
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) || !TryGetApeWar(index, out var war))
            return false;
        attacking = war.LichId is { } lich ? IsLichArmyMember(index, lich) == war.LichAttacking :
            war.CivilWar ? war.AttackingWarriors.Contains(id.Value) : WarAttackingVillage(war, _apeVillageHomes[id.Value]);
        return true;
    }

    public string? GetApeWarBehavior(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) ||
            !TryGetApeWar(index, out var war) || !TryGetApeWarSide(id, out var attacking))
            return null;
        var kind = war.CivilWar ? "C" : war.BloodWar ? "B" : "W";
        if (war.WolfDen) return $"W Attacking {PredatorCullName(war)} at {GetPosition(war.Defender)}";
        var village = war.Defender;
        if (war.LichId is { } lich)
        {
            if (attacking && !IsLichArmyMember(index, lich))
                return $"{kind} Attacking Lich #{lich}";
            village = war.Attacker;
        }
        var villageId = GetApeVillageId(GetPosition(village));
        var settlement = _barbarianVillageTiles.Contains(village) ? "camp" :
            ApeSettlementNames.Kind(false, GetApeVillageCulture(GetPosition(village))).ToLowerInvariant();
        return $"{kind} {(attacking ? "Attacking" : "Defending")} {settlement} #{villageId}";
    }

    public ApeWarStatus? GetApeWarStatus(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) || !TryGetApeWar(index, out var war))
            return null;
        return GetApeWarStatus(war);
    }

    public IReadOnlyList<CritterSnapshot> GetApeWarParticipants(long warId, bool attacking)
    {
        var selectedWar = _apeWars.Values.FirstOrDefault(war => war.Id == warId);
        if (!attacking && selectedWar is { WolfDen: true })
            return WolfDenWarMembers(selectedWar).Select(id => GetCritter(_critterIndicesById[id])).ToArray();
        var participants = new List<CritterSnapshot>();
        for (var index = 0; index < _count; index++)
            if ((IsLivingApe(_species[index]) || IsBarbarianWarFighter(index) || IsLichUndead(_species[index])) &&
                TryGetApeWar(index, out var war) && war.Id == warId &&
                TryGetApeWarSide(_critterIds[index], out var side) && side == attacking &&
                (war.LichId is not null || !attacking && war.BloodWar ||
                    (attacking ? war.AttackingWarriors : war.DefendingWarriors).Contains(_critterIds[index].Value) ||
                    war.Bombers.Contains(_critterIds[index].Value)))
                participants.Add(GetCritter(index));
        return participants;
    }

    public bool IsCulturelessCivilWarAttacker(CritterId id) =>
        _critterIndicesById.TryGetValue(id.Value, out var index) && TryGetApeWar(index, out var war) &&
        war.CivilWar && !war.CulturalRevolution && war.AttackingWarriors.Contains(id.Value);

    private static HashSet<int> CivilWarCulturalArmy(ApeWar war) =>
        war.CulturalRevolution ? war.AttackingWarriors : war.DefendingWarriors;

    public IReadOnlyList<ActiveApeWar> GetActiveApeWars() => _apeWars.Values.Distinct()
        .OrderBy(war => war.Id).Select(war =>
        {
            var attacker = WarSettlementName(war.Attacker);
            var defender = war.WolfDen ? PredatorCullName(war) : war.LichId is { } lich ? $"Lich #{lich}" :
                WarSettlementName(war.Defender);
            GridPosition? attackerPosition = GetPosition(war.Attacker);
            GridPosition? defenderPosition = war.LichId is { } leader
                ? _critterIndicesById.TryGetValue(leader, out var leaderIndex) ? _positions[leaderIndex] : null
                : GetPosition(war.Defender);
            if (war.LichAttacking)
            {
                (attacker, defender) = (defender, attacker);
                (attackerPosition, defenderPosition) = (defenderPosition, attackerPosition);
            }
            return new ActiveApeWar(war.Id, attacker, defender,
                GetApeWarName(war), GetApeWarStatus(war))
                { AttackerPosition = attackerPosition, DefenderPosition = defenderPosition, IsCivilWar = war.CivilWar };
        }).ToArray();

    private string GetApeWarName(ApeWar war)
    {
        if (war.WolfDen) return "Predator Cull";
        if (war.Nuclear) return "Nuclear War";
        if (war.CivilWar) return war.Succession is not null ? "Succession War" :
            war.CulturalRevolution ? "Cultural Revolution" : war.Rebellion ? "Rebellion" : "Civil War";
        if (war.MergeOnEnd) return "Unification War";
        if (_barbarianVillageTiles.Contains(war.Attacker))
            return _barbarianVillageTiles.Contains(war.Defender) ? "Clan War" : "Raid";
        if (_barbarianVillageTiles.Contains(war.Defender)) return "Camp Assault";
        if (war.Jihad) return war.BloodWar ? "Jihad / Blood War" : "Jihad / Conquest";
        if (war.BloodWar) return "Blood War";
        if (war.LichId is null && !war.WolfDen && EffectiveApeCulture(war.Attacker) is not null) return "Conquest";
        return "War";
    }

    private string WarSettlementName(int tile) =>
        GetApeSettlementName(GetPosition(tile), includeOverlord: false);

    private ApeWarStatus GetApeWarStatus(ApeWar war)
    {
        ApeCulture? Culture(int village, bool attacking) => war.CivilWar && attacking != war.CulturalRevolution
            ? null : war.Succession?.Culture ?? EffectiveApeCulture(village);
        if (war.LichId is not null)
        {
            var village = new ApeWarArmyStatus(LichWarVillage(war).Count(), war.StartingTargetPopulation,
                0, Culture(war.Attacker, !war.LichAttacking), PopulationTarget: true);
            var undead = new ApeWarArmyStatus(LichWarArmy(war).Count(), war.StartingLichArmy, 0, null, Undead: true);
            return war.LichAttacking ? new(undead, village) : new(village, undead);
        }
        bool Surviving(int fighter) => war.CivilWar
            ? IsSurvivingCivilWarFighter(fighter) : IsSurvivingWarrior(fighter);
        var attackers = new ApeWarArmyStatus(war.AttackingWarriors.Count(Surviving),
            war.AttackingWarriors.Count, war.AttackingWarriors.Count / 10, Culture(war.Attacker, true));
        if (war.WolfDen)
            return new(attackers, new ApeWarArmyStatus(WolfDenWarMembers(war).Count(),
                war.StartingTargetPopulation, 0, null, PopulationTarget: true, Wolves: true));
        var defenders = war.BloodWar
            ? new ApeWarArmyStatus(GetBloodWarTargets(war).Count(), war.StartingTargetPopulation, 0,
                Culture(war.Defender, false), PopulationTarget: true)
            : new ApeWarArmyStatus(war.DefendingWarriors.Count(Surviving), war.DefendingWarriors.Count,
                war.DefendingWarriors.Count / 10, Culture(war.Defender, false));
        return new(attackers, defenders);
    }

    public bool TryStartApeCivilWar(GridPosition villageBuilding, bool culturalRevolution = false)
    {
        if (!LifeEnabled || GetApeStructureVillage(villageBuilding) is not { } position)
            return false;
        var village = GetIndex(position);
        if (!IsRoadVillage(village) || _apeWars.ContainsKey(village)) return false;
        var residents = GetVillageResidents(village).Where(pair =>
                !IsTraderWarrior(new CritterId(pair.Key)) &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                (_species[index] is CritterSpecies.Ape or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen ||
                    IsApeMilitary(_species[index]) || IsApeCulturalCombatUnit(village, _species[index])) &&
                CanRecruitWarApe(index) &&
                !(GetApeCultureDefinition(village)?.Units.Any(unit => unit.Species == _species[index] && !unit.Combatant) is true))
            .Select(pair => pair.Key).Order().ToArray();
        if (residents.Length < 2) return false;
        // Shuffle once, then split evenly. Team membership stays fixed as casualties occur.
        for (var i = residents.Length - 1; i > 0; i--)
        {
            var other = NextInt(i + 1);
            (residents[i], residents[other]) = (residents[other], residents[i]);
        }
        var war = new ApeWar(village, village, [], false)
        {
            Id = _nextApeWarId++, CivilWar = true,
            CulturalRevolution = culturalRevolution && EffectiveApeCulture(village) is not null,
            Rebellion = _apeOverlords.ContainsKey(village),
        };
        var culturalDefenders = residents.Where(id => IsApeCulturalCombatUnit(village, _species[_critterIndicesById[id]]) ||
            GetApeCultureDefinition(village) is { } culture && IsCultureLeader(culture, _species[_critterIndicesById[id]])).ToHashSet();
        if (residents.Length - culturalDefenders.Count < 2) return false;
        var redSlots = (residents.Length - culturalDefenders.Count) / 2;
        for (var i = 0; i < residents.Length; i++)
        {
            var id = residents[i];
            var index = _critterIndicesById[id];
            war.OriginalRoles[id] = _species[index];
            (culturalDefenders.Contains(id) || redSlots == 0 ? war.DefendingWarriors : war.AttackingWarriors).Add(id);
            if (!culturalDefenders.Contains(id) && war.AttackingWarriors.Contains(id)) redSlots--;
            if (_species[index] is not (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen))
                ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, preserveEnergy: true, preserveApeVillage: true);
        }
        // New cultures challenge the cultureless village. Later civil wars
        // instead put cultureless rebels against the established culture.
        if (war.CulturalRevolution)
            (war.AttackingWarriors, war.DefendingWarriors) = (war.DefendingWarriors, war.AttackingWarriors);
        _apeWars[village] = war;
        if (war.CulturalRevolution) TerrainGeometryChanged?.Invoke(null);
        RecruitApeCultureBombers(war, village);
        MobilizeVassalCivilWarDefenders(war);
        RefreshCivilWarRoutes(war);
        RecordWarStarted(war);
        return true;
    }

    private void RefreshCivilWarRoutes(ApeWar war)
    {
        IEnumerable<int> Positions(HashSet<int> army) => army.Where(IsSurvivingCivilWarFighter)
            .Select(id => GetIndex(_positions[_critterIndicesById[id]]));
        war.Distances = BuildWarDistances(Positions(war.DefendingWarriors));
        war.BlueDistances = BuildWarDistances(Positions(war.AttackingWarriors));
    }

    public bool TryStartApeWar(GridPosition attackerBuilding, GridPosition defenderBuilding, bool bloodWar = false)
    {
        if(!_issuingSettlementWar && Contains(attackerBuilding) && GetApeStructureVillage(attackerBuilding) is {} commanded && GetIndex(commanded)==_commandVillage)return false;
        if (!Contains(attackerBuilding) || !Contains(defenderBuilding))
            return false;
        if (_wolfDenCharges.ContainsKey(GetIndex(defenderBuilding)))
            return TryStartWolfDenWar(attackerBuilding, defenderBuilding);
        if(_megaSpiderWebFood.ContainsKey(GetIndex(defenderBuilding)))
            return TryStartPredatorCullWar(attackerBuilding,defenderBuilding,CritterSpecies.MegaSpider,false);
        if(TryGetCritterAt(defenderBuilding,out var predatorTarget) &&
            predatorTarget.Species is CritterSpecies.Wolf or CritterSpecies.MegaSpider or CritterSpecies.ToothedWhale)
            return TryStartPredatorCull(attackerBuilding,defenderBuilding);
        var attackingLich = GetLichAt(attackerBuilding);
        var defendingLich = GetLichAt(defenderBuilding);
        if (attackingLich >= 0 || defendingLich >= 0)
            return attackingLich >= 0 && defendingLich >= 0 ? false :
                TryStartLichWar(attackingLich >= 0 ? attackingLich : defendingLich,
                    attackingLich >= 0 ? defenderBuilding : attackerBuilding, attackingLich >= 0);
        if (!LifeEnabled || GetApeStructureVillage(attackerBuilding) is not { } attackerPosition ||
            GetApeStructureVillage(defenderBuilding) is not { } defenderPosition)
            return false;
        var attacker = GetIndex(attackerPosition);
        var defender = GetIndex(defenderPosition);
        var attackingEmpire = EmpireRoot(attacker);
        var defendingEmpire = EmpireRoot(defender);
        var empireConflict = attackingEmpire != defendingEmpire &&
            _apeVillageCultures.ContainsKey(attackingEmpire) && _apeVillageCultures.ContainsKey(defendingEmpire);
        if (empireConflict && (attacker != attackingEmpire || defender != defendingEmpire))
            return TryStartApeWar(GetPosition(attackingEmpire), GetPosition(defendingEmpire), bloodWar);
        if (attacker == defender || SameEmpire(attacker, defender) || !IsWarVillage(attacker) || !IsWarVillage(defender) ||
            _apeWars.ContainsKey(attacker) || _apeWars.ContainsKey(defender))
            return false;
        var barbarianDefender = _barbarianVillageTiles.Contains(defender);
        bloodWar |= barbarianDefender;
        var defendingRealm = empireConflict ? _apeOverlords.Where(pair => pair.Value == defender)
            .Select(pair => pair.Key).Prepend(defender).ToArray() : [defender];
        var attackingRealm = AttackingWarVillages(attacker, defender).ToArray();
        var distances = BuildWarDistances(defendingRealm);
        if (!attackingRealm.Any(village => distances[village] >= 0))
            return false;
        var residents = new[] { attacker, defender }.Select(village => _apeVillageHomes
            .Where(pair => pair.Value == village && _critterIndicesById.ContainsKey(pair.Key) &&
                !IsTraderWarrior(new CritterId(pair.Key)) &&
                !_apeSettlerTargets.ContainsKey(pair.Key))
            .Select(pair => pair.Key).Order().ToArray()).ToArray();
        var available = new[] { attackingRealm, defendingRealm }.Select(realm => _apeVillageHomes
            .Where(pair => realm.Contains(pair.Value) && _critterIndicesById.ContainsKey(pair.Key) &&
                !IsTraderWarrior(new CritterId(pair.Key)) && !_apeSettlerTargets.ContainsKey(pair.Key))
            .Select(pair => pair.Key).ToArray()).ToArray();
        if (!available[0].Any(id => IsBarbarianWarFighter(_critterIndicesById[id]) ||
                _species[_critterIndicesById[id]] is CritterSpecies.Ape or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard) ||
            (bloodWar ? available[1].Length == 0 : !available[1].Any(id =>
                _species[_critterIndicesById[id]] is CritterSpecies.Ape or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard)))
            return false;
        var war = new ApeWar(attacker, defender, distances, bloodWar)
        {
            Id = _nextApeWarId++, EmpireConflict = empireConflict,
            Jihad = !barbarianDefender && EffectiveApeCulture(attacker) is ApeCulture.Luddite &&
                defendingRealm.Any(village => GetApeScholarCount(village) > 0),
        };
        if (barbarianDefender)
        {
            var standingArmy = residents[0].Where(id => IsBarbarianWarFighter(_critterIndicesById[id]) || IsApeMilitary(_species[_critterIndicesById[id]]) ||
                _species[_critterIndicesById[id]] is CritterSpecies.Dog or CritterSpecies.ApeChieftain or
                    CritterSpecies.ApeKing or CritterSpecies.ApeQueen).ToArray();
            war.AttackerLimit = 2 * residents[1].Count(id =>
                _species[_critterIndicesById[id]] is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor));
            war.AttackingParticipants = [];
            foreach (var id in standingArmy.OrderBy(id => IsApeMilitary(_species[_critterIndicesById[id]]) ? 0 : 1).ThenBy(id => id))
                TryAdmitWarAttacker(war, id, recruit: false);
        }
        for (var side = 0; side < 2; side++)
        {
            if (_barbarianVillageTiles.Contains(side == 0 ? attacker : defender))
            {
                // Camps fight with their existing warriors, pirates, and chiefs.
                var campArmy = side == 0 ? war.AttackingWarriors : war.DefendingWarriors;
                campArmy.UnionWith(residents[side].Where(id => IsBarbarianWarFighter(_critterIndicesById[id]) &&
                    (side != 0 || TryAdmitWarAttacker(war, id, recruit: false))));
                continue;
            }
            if (bloodWar && side == 1)
            {
                // Keep food and wood production running; chiefs also retain their role.
                foreach (var id in residents[side])
                {
                    var index = _critterIndicesById[id];
                    if (_species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor ||
                        !CanRecruitWarApe(index) ||
                        _species[index] is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
                            CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack ||
                        GetApeCultureDefinition(side == 0 ? attacker : defender)?.Units.Any(unit =>
                            unit.Species == _species[index] && !unit.Combatant) is true)
                        continue;
                    if (!TryPayWarRecruitment(war, id)) continue;
                    war.OriginalRoles[id] = _species[index];
                    ChangeWarCritterSpecies(index, WarRecruitSpecies(war, id),
                        preserveEnergy: true, preserveApeVillage: true);
                }
                war.DefendingWarriors.UnionWith(residents[side].Where(id =>
                    IsApeMilitary(_species[_critterIndicesById[id]]) && TryPayWarRecruitment(war, id)));
                continue;
            }
            var unemployed = residents[side].Where(id => _species[_critterIndicesById[id]] is CritterSpecies.Ape && CanRecruitWarApe(_critterIndicesById[id])).ToArray();
            foreach (var id in unemployed)
            {
                if(_apeVillageHomes.GetValueOrDefault(id,-1)==_commandVillage)
                {
                    if(side==1 && _settlementOrders.ContainsKey(id))
                    {war.CommandedCombatants.Add(id);war.DefendingWarriors.Add(id);continue;}
                    continue;
                }
                if (side == 0 && !TryAdmitWarAttacker(war, id, recruit: true)) continue;
                if (side == 1 && !TryPayWarRecruitment(war, id)) continue;
                ChangeWarCritterSpecies(_critterIndicesById[id], WarRecruitSpecies(war, id),
                    preserveEnergy: true, preserveApeVillage: true);
                war.Levies.Add(id);
            }
            var army = side == 0 ? war.AttackingWarriors : war.DefendingWarriors;
            army.UnionWith(residents[side].Where(id =>
                (side != 0 || war.AttackingParticipants is null || war.AttackingParticipants.Contains(id)) &&
                IsApeMilitary(_species[_critterIndicesById[id]]) &&
                (side == 0 ? TryAdmitWarAttacker(war, id, recruit: false) : TryPayWarRecruitment(war, id))));
        }
        _apeWars[attacker] = _apeWars[defender] = war;
        RecruitApeCultureBombers(war, attacker);
        RecruitApeCultureBombers(war, defender);
        war.BarbarianRaid = bloodWar && _barbarianVillageTiles.Contains(attacker);
        MobilizeApeVassals(war);
        if (bloodWar) war.Distances = BuildWarDistances(GetBloodWarTargets(war));
        war.StartingTargetPopulation = bloodWar ? GetBloodWarTargets(war).Count() : 0;
        RecordWarStarted(war);
        return true;
    }

    private IEnumerable<int> GetBloodWarTargets(ApeWar war) => _apeVillageHomes
        .Where(pair => WarDefendingVillage(war, pair.Value) && _critterIndicesById.TryGetValue(pair.Key, out var index) &&
            !_apeSettlerTargets.ContainsKey(pair.Key) &&
            _species[index] is not (CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor))
        .Select(pair => GetIndex(_positions[_critterIndicesById[pair.Key]]));

    private int[] BuildWarDistances(int target) => BuildWarDistances([target]);

    private IEnumerable<int> GetWarMarchTargets(ApeWar war) => war.EmpireConflict
        ? war.DefendingVassals.Prepend(war.Defender) : [war.Defender];

    private int[] BuildWarDistances(IEnumerable<int> targets, int maxDistance = int.MaxValue)
    {
        var distances = new int[_terrain.Length];
        Array.Fill(distances, -1);
        var queue = new Queue<int>();
        foreach (var target in targets.Distinct())
        {
            distances[target] = 0;
            queue.Enqueue(target);
        }
        while (queue.TryDequeue(out var tile))
        {
            if (distances[tile] >= maxDistance) continue;
            foreach (var next in WarTravelNeighbors(tile))
                if (distances[next] < 0 && IsWarTransitTile(next))
                {
                    distances[next] = distances[tile] + 1;
                    queue.Enqueue(next);
                }
        }
        return distances;
    }

    private bool TryGetApeWar(int index, out ApeWar war)
    {
        if (IsCritterAfraid(_critterIds[index]) || IsTraderWarrior(_critterIds[index]) || _apeSettlerTargets.ContainsKey(_critterIds[index].Value))
        {
            war = null!;
            return false;
        }
        if (TryGetLichWar(index, out war))
            return true;
        war = null!;
        return _apeVillageHomes.TryGetValue(_critterIds[index].Value, out var village) &&
            _apeWars.TryGetValue(village, out war!) &&
            (!IsApeMilitary(_species[index]) || war.AttackingWarriors.Contains(_critterIds[index].Value) ||
                war.DefendingWarriors.Contains(_critterIds[index].Value)) &&
            (!WarAttackingVillage(war, village) || war.AttackingParticipants is null ||
                war.AttackingParticipants.Contains(_critterIds[index].Value)) && (!war.CivilWar ||
                war.OriginalRoles.ContainsKey(_critterIds[index].Value));
    }

    private bool AreWarEnemies(int first, int second)
    {
        if (IsTraderWarrior(_critterIds[first]) || IsTraderWarrior(_critterIds[second])) return false;
        return
        AreWolfDenWarEnemies(first, second) || AreWolfDenWarEnemies(second, first) ||
        AreLichWarEnemies(first, second) ||
        TryGetApeWar(first, out var war) &&
        _apeVillageHomes.TryGetValue(_critterIds[first].Value, out var home) &&
        _apeVillageHomes.TryGetValue(_critterIds[second].Value, out var other) &&
        (war.CivilWar
            ? home == other && (war.AttackingWarriors.Contains(_critterIds[first].Value) &&
                war.DefendingWarriors.Contains(_critterIds[second].Value) ||
                war.DefendingWarriors.Contains(_critterIds[first].Value) && war.AttackingWarriors.Contains(_critterIds[second].Value))
            : WarIncludesVillage(war, other) && WarAttackingVillage(war, home) != WarAttackingVillage(war, other));
    }

    private bool CanTargetWarApe(int first, int second) =>
        !IsTraderWarrior(_critterIds[first]) && !IsTraderWarrior(_critterIds[second]) &&
        !_apeSettlerTargets.ContainsKey(_critterIds[first].Value) &&
        !_apeSettlerTargets.ContainsKey(_critterIds[second].Value) &&
        (AreWolfDenWarEnemies(first, second) || AreLichWarEnemies(first, second) || (AreWarEnemies(first, second) &&
        (IsBarbarianWarFighter(first) && IsLivingApe(_species[second]) ||
            TryGetApeWar(first,out var commandedWar) && commandedWar.CommandedCombatants.Contains(_critterIds[second].Value) ||
            IsBarbarianWarFighter(second) || _species[second] is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen ||
            TryGetApeWar(first, out var war) && war.BloodWar &&
            WarAttackingVillage(war, _apeVillageHomes[_critterIds[first].Value]))));

    internal void AdvanceApeWars()
    {
        foreach (var war in _apeWars.Values.Distinct().ToArray())
        {
            if (!_apeWars.Values.Contains(war)) continue;
            RefreshWarTransportRoutes(war);
            if (war.WolfDen)
            {
                if (!IsRoadVillage(war.Attacker) ||
                    war.Attacker!=_commandVillage && war.AttackingWarriors.Count(IsSurvivingWarrior) * 10 <= war.AttackingWarriors.Count)
                {
                    EndApeWar(war, result: "Defenders won");
                    continue;
                }
                if (TryFinishWolfDenWar(war)) continue;
                if (Tick >= war.NextLevyTick)
                {
                    war.NextLevyTick = Tick + TicksPerSecond;
                    RecruitUnemployedWarApes(war);
                }
                if (Tick % TicksPerSecond == 0) war.Distances = BuildWarDistances(WolfDenWarTargets(war));
                continue;
            }
            if (war.LichId is not null)
            {
                AdvanceLichWar(war);
                continue;
            }
            if (TrySurrenderWarDefender(war)) continue;
            if ((!war.CivilWar || war.CulturalRevolution) && Tick >= war.NextLevyTick)
            {
                war.NextLevyTick = Tick + TicksPerSecond;
                if (war.CulturalRevolution) RecruitUnemployedRevolutionApes(war);
                else RecruitUnemployedWarApes(war);
            }
            bool Surviving(int id) => war.CivilWar
                ? IsSurvivingCivilWarFighter(id)
                : IsSurvivingWarrior(id);
            var attackers = war.AttackingWarriors.Count(Surviving);
            var defenders = war.DefendingWarriors.Count(Surviving);
            var attackerLost = !IsWarVillage(war.Attacker) ||
                attackers * 10 <= war.AttackingWarriors.Count;
            var defenderLost = war.BloodWar
                ? !IsWarVillage(war.Defender) || !GetBloodWarTargets(war).Any()
                : !IsWarVillage(war.Defender) ||
                    defenders * 10 <= war.DefendingWarriors.Count;
            // A player decides whether to keep fighting; an army-ratio check
            // must not surrender or merge away a still-inhabited controlled village.
            if(_commandVillage==war.Attacker && IsWarVillage(war.Attacker) && GetApeVillageResidentCountByTile(war.Attacker)>0)
                attackerLost=false;
            if(_commandVillage==war.Defender && IsWarVillage(war.Defender) && GetApeVillageResidentCountByTile(war.Defender)>0)
                defenderLost=false;
            if (!attackerLost && !defenderLost)
            {
                if (war.CivilWar && Tick % TicksPerSecond == 0)
                    RefreshCivilWarRoutes(war);
                else if (!war.CivilWar && Tick % ((war.BloodWar ? 1 : 30) * TicksPerSecond) == 0)
                {
                    war.Distances = war.BloodWar ? BuildWarDistances(GetBloodWarTargets(war)) : BuildWarDistances(GetWarMarchTargets(war));
                }
                continue;
            }
            // Simultaneous defeat ends in a draw; there is no victor to receive spoils.
            if (!war.CivilWar && !attackerLost && defenderLost)
            {
                SeizeWarResources(war, war.Attacker, war.Defender);
            }
            var cultureLost = war.CivilWar && (war.CulturalRevolution ? attackerLost : defenderLost);
            var fallenCulture = cultureLost && attackerLost != defenderLost &&
                _apeVillageCultures.TryGetValue(war.Attacker, out var existingCulture)
                ? existingCulture : (ApeCulture?)null;
            var formerVassals = fallenCulture is not null ? ReleaseApeVassals(war.Attacker) : [];
            if (cultureLost)
            {
                var inheritedCulture = EffectiveApeCulture(war.Attacker);
                if (_apeOverlords.Remove(war.Attacker))
                {
                    // Strip inherited cultural roles and buildings just as for an independent village.
                    if (inheritedCulture is { } culture) _apeVillageCultures[war.Attacker] = culture;
                    InvalidateTransportNetwork();
                }
                RemoveApeCulture(war.Attacker);
            }
            var winnerVillage = attackerLost != defenderLost ? attackerLost ? war.Defender : war.Attacker : -1;
            EndApeWar(war, !defenderLost && attackerLost, winnerVillage,
                attackerLost == defenderLost ? "Draw" : attackerLost ? "Defenders won" : "Attackers won");
            if (fallenCulture is { } lostCulture) StartCultureSuccession(lostCulture, formerVassals);
            var loserVillage = winnerVillage == war.Attacker ? war.Defender : war.Attacker;
            if (!war.MergeOnEnd && !war.CivilWar && !war.BarbarianRaid && winnerVillage >= 0)
                TryEstablishVassalage(EmpireRoot(winnerVillage), loserVillage, conquered: true);
        }
    }

    private void RecruitUnemployedRevolutionApes(ApeWar war)
    {
        var recruited = false;
        foreach (var id in GetVillageResidents(war.Attacker).Select(pair => pair.Key).Order().ToArray())
        {
            if (!_critterIndicesById.TryGetValue(id, out var index) || _species[index] is not CritterSpecies.Ape ||
                !CanRecruitWarApe(index) || _apeWorkplaces.ContainsKey(id) || war.OriginalRoles.ContainsKey(id)) continue;
            var attacking = war.AttackingWarriors.Count(IsSurvivingCivilWarFighter) <
                war.DefendingWarriors.Count(IsSurvivingCivilWarFighter);
            war.OriginalRoles[id] = CritterSpecies.Ape;
            (attacking ? war.AttackingWarriors : war.DefendingWarriors).Add(id);
            ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, preserveEnergy: true, preserveApeVillage: true);
            RecordWarParticipant(war, id, attacking);
            recruited = true;
        }
        if (!recruited) return;
        RecruitApeCultureBombers(war, war.Attacker);
        RefreshCivilWarRoutes(war);
    }

    private void RecruitUnemployedWarApes(ApeWar war)
    {
        foreach (var (id, home) in _apeVillageHomes.Where(pair =>
            WarIncludesVillage(war, pair.Value)).ToArray())
        {
            if(_critterIndicesById.TryGetValue(id,out var soldier) && IsApeMilitary(_species[soldier]) &&
                home==_commandVillage && !_settlementOrders.ContainsKey(id))
            {
                var existingArmy=WarAttackingVillage(war,home)?war.AttackingWarriors:war.DefendingWarriors;
                if(!WarAttackingVillage(war,home) || TryAdmitWarAttacker(war,id,false))existingArmy.Add(id);
                continue;
            }
            if (!_critterIndicesById.TryGetValue(id, out var index) ||
                _species[index] is not CritterSpecies.Ape || !CanRecruitWarApe(index) ||
                _apeWorkplaces.ContainsKey(id) || _apeSettlerTargets.ContainsKey(id)) continue;
            var army = WarAttackingVillage(war, home) ? war.AttackingWarriors : war.DefendingWarriors;
            if (army.Contains(id)) continue;
            if (WarAttackingVillage(war, home) && !TryAdmitWarAttacker(war, id, recruit: true)) continue;
            if (!WarAttackingVillage(war, home) && !TryPayWarRecruitment(war, id)) continue;
            if (!_barbarianVillageTiles.Contains(home))
            {
                ChangeWarCritterSpecies(index, WarRecruitSpecies(war, id), preserveEnergy: true, preserveApeVillage: true);
                war.Levies.Add(id);
            }
            army.Add(id);
        }
    }

    /// <summary>Ends either war variant without declaring a winner or transferring stores.</summary>
    public bool TryStopApeWar(GridPosition villageBuilding)
    {
        if (!Contains(villageBuilding))
            return false;
        var denWar = _apeWars.Values.FirstOrDefault(war => war.WolfDen && war.Defender == GetIndex(villageBuilding));
        if (denWar is not null)
        {
            EndApeWar(denWar, result: "Stopped");
            return true;
        }
        if (GetLichAt(villageBuilding) is var lich && lich >= 0 && _lichWars.TryGetValue(lich, out var lichWar))
        {
            EndApeWar(lichWar, result: "Stopped");
            return true;
        }
        if (GetApeStructureVillage(villageBuilding) is not { } village ||
            !_apeWars.TryGetValue(GetIndex(village), out var war))
            return false;
        EndApeWar(war, result: "Stopped");
        return true;
    }

    private void EndApeWar(ApeWar war, bool defendersWon = false, int mergeWinner = -1, string result = "Ended")
    {
        RecordWarEnded(war, result);
        foreach(var home in war.AttackingVassals.Concat(war.DefendingVassals).Append(war.Attacker).Append(war.Defender))
            _conscriptPeaceSince.Remove(home);
        foreach(var id in war.AttackingWarriors.Where(_demobilizingConscripts.Contains).ToArray())
        {
            if(!_critterIndicesById.TryGetValue(id,out var conscript))continue;
            if(CanLiveOn(CritterSpecies.Ape,GetIndex(_positions[conscript])))DemobilizeExpeditionConscript(conscript);
            else _returningWarSailors[id]=CritterSpecies.Ape;
        }
        foreach (var id in _warArmyDetours.Where(pair => pair.Value.War == war.Id).Select(pair => pair.Key).ToArray())
            _warArmyDetours.Remove(id);
        foreach (var id in _failedArmyDetours.Where(pair => pair.Value.War == war.Id).Select(pair => pair.Key).ToArray())
            _failedArmyDetours.Remove(id);
        _apeVillageMergeCheckNeeded = true;
        foreach (var id in war.Bombers)
            if (_critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.ApeBomber)
                ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, true, true);
        if (war.LichId is { } lich)
            _lichWars.Remove(lich);
        _villageWarCooldowns[war.Attacker] = _villageWarCooldowns[war.Defender] = Tick + VillageWarCooldownTicks;
        foreach (var pair in _apeVillageHomes)
            if (WarIncludesVillage(war, pair.Value) &&
                _critterIndicesById.TryGetValue(pair.Key, out var sailor) && CanWarApeSail(sailor) &&
                !CanLiveOn(_species[sailor], GetIndex(_positions[sailor])))
                _returningWarSailors[pair.Key] = _demobilizingConscripts.Contains(pair.Key)?CritterSpecies.Ape:IsVeteranWarrior(sailor) ? null : war.OriginalRoles.TryGetValue(pair.Key, out var role)
                    ? role : war.Levies.Contains(pair.Key) ? CritterSpecies.Ape : null;
        foreach (var village in _apeWars.Where(pair => pair.Value == war).Select(pair => pair.Key).ToArray())
        {
            _villageWarCooldowns[village] = Tick + VillageWarCooldownTicks;
            _apeWars.Remove(village);
        }
        if (war.CulturalRevolution) TerrainGeometryChanged?.Invoke(null);
        foreach (var pair in _apeVillageHomes)
            if (WarIncludesVillage(war, pair.Value))
                _chieftainAttackTargets.Remove(pair.Key);
        foreach (var id in war.Levies)
            if (!_returningWarSailors.ContainsKey(id) && _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard && !IsVeteranWarrior(index))
                ChangeWarCritterSpecies(index, CritterSpecies.Ape, preserveEnergy: true, preserveApeVillage: true);
        foreach (var (id, role) in war.OriginalRoles)
            if (!_returningWarSailors.ContainsKey(id) && _critterIndicesById.TryGetValue(id, out var index) &&
                _species[index] is CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard && role != CritterSpecies.ApeWarrior && !IsVeteranWarrior(index))
                ChangeWarCritterSpecies(index, role, preserveEnergy: true, preserveApeVillage: true);
        if (!_barbarianVillageTiles.Contains(war.Attacker))
            PrioritizeVillageVeterans(war.Attacker);
        if (war.Defender != war.Attacker && !_barbarianVillageTiles.Contains(war.Defender))
            PrioritizeVillageVeterans(war.Defender);
        foreach (var village in war.AttackingVassals.Concat(war.DefendingVassals).Where(IsWarVillage))
            PrioritizeVillageVeterans(village);
        foreach (var pair in _apeVillageHomes)
            if (WarIncludesVillage(war, pair.Value) &&
                _critterIndicesById.TryGetValue(pair.Key, out var index) &&
                (war.AttackingWarriors.Contains(pair.Key) || war.DefendingWarriors.Contains(pair.Key) ||
                    war.OriginalRoles.ContainsKey(pair.Key) ||
                    _species[index] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen))
                _postwarReturningApes.Add(pair.Key);
        ResolveCultureSuccession(war, defendersWon);
        if (war.MergeOnEnd && IsWarVillage(war.Attacker) && IsWarVillage(war.Defender))
        {
            var survivor = mergeWinner >= 0 ? mergeWinner :
                _apeVillageIds[war.Attacker] <= _apeVillageIds[war.Defender] ? war.Attacker : war.Defender;
            MergeApeVillageInto(survivor == war.Attacker ? war.Defender : war.Attacker, survivor);
        }
    }

    private bool TryReturnApeAfterWar(int index, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        if (!_postwarReturningApes.Contains(id)) return false;
        if (TryGetApeWar(index, out _) || !_apeVillageHomes.TryGetValue(id, out var village) ||
            !_apeStructures.ContainsKey(village) || IsAtOrAdjacentToConnectedApeStructure(index, village))
        {
            _postwarReturningApes.Remove(id);
            return false;
        }
        var target = FindNearestConnectedApeStructure(index, village);
        if (target < 0)
        {
            _postwarReturningApes.Remove(id);
            return false;
        }
        TryMoveAlongSurfacePath(index, target, reserved, stopAdjacent: true);
        return true;
    }

    private bool IsBarbarianWarFighter(int index) => IsBarbarianApe(index) &&
        (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog);

    private bool IsSurvivingWarrior(int id) => _critterIndicesById.TryGetValue(id, out var index) &&
        (IsApeMilitary(_species[index]) || IsBarbarianWarFighter(index) ||
            _apeWars.TryGetValue(SettlementUnitHome(new(id)),out var war) && war.CommandedCombatants.Contains(id));

    private bool IsSurvivingCivilWarFighter(int id) => _critterIndicesById.TryGetValue(id, out var index) &&
        (IsApeMilitary(_species[index]) || _species[index] is CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen);

    private GridPosition? TryReturnWarSailor(int index, IReadOnlySet<GridPosition>? reserved)
    {
        var id = _critterIds[index].Value;
        var current = GetIndex(_positions[index]);
        if (CanLiveOn(_species[index], current))
        {
            if(_demobilizingConscripts.Contains(id)){_returningWarSailors.Remove(id);DemobilizeExpeditionConscript(index);}
            else if (_returningWarSailors.Remove(id, out var role) && role is { } originalRole && !IsVeteranWarrior(index))
                ChangeWarCritterSpecies(index, originalRole, preserveEnergy: true, preserveApeVillage: true);
            return null;
        }
        // Search outward for a reachable landing, remembering the first step of each route.
        var queue = new Queue<(int Tile, int Step)>();
        var seen = new HashSet<int> { current };
        queue.Enqueue((current, -1));
        while (queue.TryDequeue(out var route))
            foreach (var next in WarTravelNeighbors(route.Tile))
            {
                if (!seen.Add(next) || !IsWarTransitTile(next) || _occupancy[next] >= 0 ||
                    reserved?.Contains(GetPosition(next)) is true) continue;
                var step = route.Step < 0 ? next : route.Step;
                if (CanLiveOn(_species[index], next))
                {
                    MoveCritter(index, step, GetPosition(step), activateTeleporter: false);
                    if (CanLiveOn(_species[index], step))
                    {
                        if(_demobilizingConscripts.Contains(id)){_returningWarSailors.Remove(id);DemobilizeExpeditionConscript(index);}
                        else if (_returningWarSailors.Remove(id, out var role) && role is { } originalRole && !IsVeteranWarrior(index))
                            ChangeWarCritterSpecies(index, originalRole, preserveEnergy: true, preserveApeVillage: true);
                    }
                    return null;
                }
                queue.Enqueue((next, step));
            }
        return null;
    }

    private GridPosition? TryMoveWarApe(int index, IReadOnlySet<GridPosition>? reserved)
    {
        if (!TryGetApeWar(index, out var war))
            return null;
        if (TryFollowMonarchDuringWar(index, reserved, out var escortPrey))
            return escortPrey;
        if (war.LichId is not null)
            return TryMoveLichWarMember(index, war, reserved);
        var current = GetIndex(_positions[index]);
        if (war.WolfDen && TryFinishWolfDenWar(war)) return null;
        var neighbors = WarTravelNeighbors(current).ToArray();
        foreach (var tile in neighbors)
            if (!IsLandTeleportHop(current, tile) && _occupancy[tile] is var enemy && enemy >= 0 && CanTargetWarApe(index, enemy) &&
                CanCritterLiveOn(index, tile) && reserved?.Contains(GetPosition(tile)) is not true)
            {
                _warArmyDetours.Remove(_critterIds[index].Value);
                return GetPosition(tile);
            }
        if (!war.CivilWar && WarDefendingVillage(war, _apeVillageHomes.GetValueOrDefault(_critterIds[index].Value, -1)) &&
            !IsAdvancingWarDefender(war, _critterIds[index].Value))
        {
            _warArmyDetours.Remove(_critterIds[index].Value);
            TryPatrolWarVillage(index, war, reserved);
            return null;
        }
        if (TryFollowWarArmyDetour(index, war, reserved)) return null;
        if (IsBarbarianApe(index) && _energy[index] <= CritterNutritions.Get(_species[index]).HungryThreshold &&
            FindHunterPrey(index, _species[index], ApeDefenderPerceptionRadius, reserved) is { } food)
            return TryMoveHunter(index, ApeDefenderPerceptionRadius, reserved, preferredTarget: food);
        var defending = !war.CivilWar && WarDefendingVillage(war, _apeVillageHomes[_critterIds[index].Value]);
        var attacking = !war.CivilWar && WarAttackingVillage(war, _apeVillageHomes[_critterIds[index].Value]);
        var distances = war.CivilWar && war.DefendingWarriors.Contains(_critterIds[index].Value)
            ? war.BlueDistances : war.Distances;
        Dictionary<int, int>? front = null;
        if (attacking && !war.WolfDen)
        {
            var sharedFront = GetAttackingFrontDistances(war);
            if (sharedFront.ContainsKey(current)) front = sharedFront;
            else distances = GetAttackingMarchDistances(index, war) ?? distances;
        }
        if (defending)
        {
            var advance = GetDefendingArmyAdvanceDistances(war);
            if (advance is null || advance[current] < 0)
            {
                TryPatrolWarVillage(index, war, reserved);
                return null;
            }
            distances = advance;
        }
        int Distance(int tile) => front is not null ? front.GetValueOrDefault(tile, int.MaxValue) :
            distances[tile] < 0 ? int.MaxValue : distances[tile];
        long StepScore(int tile) => (long)Distance(tile) * 4 +
            (attacking || defending ? WarArmyCrowding(index, tile) * 5 : 0);
        var best = neighbors.Where(tile => CanCritterLiveOn(index, tile) && _occupancy[tile] < 0 &&
                reserved?.Contains(GetPosition(tile)) is not true && Distance(tile) < Distance(current))
            .OrderBy(StepScore)
            .ThenBy(_ => NextInt(8)).DefaultIfEmpty(-1).First();
        if (best < 0 && IsApeMilitary(_species[index]))
            foreach (var tile in neighbors.Where(tile => !IsLandTeleportHop(current, tile) && CanCritterLiveOn(index, tile) &&
                         reserved?.Contains(GetPosition(tile)) is not true && Distance(tile) < Distance(current))
                         .OrderBy(StepScore).ThenBy(tile => tile))
            {
                var blocker = _occupancy[tile];
                if (blocker < 0 || AreWarEnemies(index, blocker)) continue;
                if (AreFriendlyMilitary(index, blocker) && TrySwapPastMovementBlocker(index, tile, reserved)) return null;
                if (TryShoveMovementBlocker(index, tile, reserved))
                {
                    best = tile;
                    break;
                }
                if (TrySwapPastMovementBlocker(index, tile, reserved)) return null;
            }
        if (best < 0 && TryStartWarArmyDetour(index, war, Distance, reserved)) return null;
        if (best >= 0)
            MoveCritter(index, best, GetPosition(best), activateTeleporter: false);
        return null;
    }

    private void TryPatrolWarVillage(int index, ApeWar war, IReadOnlySet<GridPosition>? reserved)
    {
        if (!IsBarbarianApe(index))
        {
            var perimeter = GetVillagePerimeter(war.Defender);
            if (perimeter.Length == 0) return;
            var period = Tick / TicksPerSecond;
            if (war.DefenderRingPeriod != period)
            {
                war.DefenderRingPeriod = period;
                var escorts = GetChieftainEscort(GetPosition(war.Defender)).Select(id => id.Value).ToHashSet();
                var survivors = war.DefendingWarriors.Where(id =>
                    _critterIndicesById.TryGetValue(id, out var warrior) && IsSurvivingWarrior(id) &&
                    WarDefendingVillage(war, _apeVillageHomes.GetValueOrDefault(id, -1)) && !escorts.Contains(id) &&
                    !war.AdvancingDefenders.Contains(id))
                    .OrderBy(id => war.DefenderRingRanks.TryGetValue(id, out var rank) ? rank :
                        perimeter.Length + Array.IndexOf(perimeter, perimeter.MinBy(tile =>
                            WrappedManhattanDistance(_positions[_critterIndicesById[id]], GetPosition(tile)))))
                    .ThenBy(id => id).ToArray();
                war.DefenderRingRanks.Clear();
                for (var rank = 0; rank < survivors.Length; rank++) war.DefenderRingRanks[survivors[rank]] = rank;
            }
            if (war.DefenderRingRanks.TryGetValue(_critterIds[index].Value, out var slot))
            {
                var waypoint = (int)((slot * (long)perimeter.Length / war.DefenderRingRanks.Count +
                    Tick / (3 * TicksPerSecond)) % perimeter.Length);
                MoveVillagePerimeterPatrol(index, war.Defender, 1, reserved, waypoint);
                return;
            }
        }
        var squad = 1;
        var id = _critterIds[index].Value;
        if (!IsBarbarianApe(index) && _species[index] is CritterSpecies.ApeWarrior &&
            !war.DefenderPatrolSquads.TryGetValue(id, out squad))
        {
            foreach (var (warrior, group) in CreateVillageSquadRoster(war.Defender, includeWar: true))
                war.DefenderPatrolSquads[warrior] = group.Number;
            if (!war.DefenderPatrolSquads.TryGetValue(id, out squad)) war.DefenderPatrolSquads[id] = squad = 1;
        }
        MoveVillagePerimeterPatrol(index, war.Defender, squad, reserved);
    }

    private int FindWarSidestep(int index, int current, Func<int, int> distance,
        IReadOnlySet<GridPosition>? reserved)
    {
        // Only take a lateral step when a short open route actually leads forward.
        // Keeping the same distance until then avoids retreat/advance oscillation.
        var baseline = distance(current);
        var queue = new Queue<(int Tile, int FirstStep, int Depth)>();
        var seen = new HashSet<int> { current };
        queue.Enqueue((current, -1, 0));
        while (queue.TryDequeue(out var route))
        {
            if (route.Depth >= 4) continue;
            foreach (var next in WarTravelNeighbors(route.Tile))
            {
                if (!seen.Add(next) || !CanCritterLiveOn(index, next) || _occupancy[next] >= 0 ||
                    reserved?.Contains(GetPosition(next)) is true || distance(next) > baseline)
                    continue;
                var firstStep = route.FirstStep < 0 ? next : route.FirstStep;
                if (distance(next) < baseline) return firstStep;
                queue.Enqueue((next, firstStep, route.Depth + 1));
            }
        }
        return -1;
    }
}

