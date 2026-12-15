namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private static readonly ApeCultureDefinition MonarchyVassalCulture = ApeCultures.Get(ApeCulture.Monarchy) with
        { ReplacesChieftain = false, Units = [new(CritterSpecies.ApeBishop, 1)] };
    private readonly Dictionary<int, int> _apeOverlords = [];
    private sealed class CultureSuccession(ApeCulture culture)
    {
        public ApeCulture Culture = culture;
        public HashSet<int> Pending = [], Victors = [];
        public Dictionary<int, int> Identities = [];
    }
    private readonly List<CultureSuccession> _cultureSuccessions = [];
    private long _cultureBorderWarRevision = -1, _nextCultureBorderWarCheckTick;

    private void AdvanceCultureBorderWars()
    {
        if (!LifeEnabled || _apeVillageCultures.Count == 0 ||
            Tick < _nextCultureBorderWarCheckTick && _cultureBorderWarRevision == TransportRevision)
            return;
        _cultureBorderWarRevision = TransportRevision;
        _nextCultureBorderWarCheckTick = Tick + TicksPerSecond;
        if (_settlementTerritoryOwners is null || _settlementMapRevision != TransportRevision)
            RebuildSettlementTerritory();
        foreach (var (first, second) in _settlementBorderContacts.ToArray())
        {
            if (SameEmpire(first, second) || _apeWars.ContainsKey(first) || _apeWars.ContainsKey(second)) continue;
            var attacker = EffectiveApeCulture(first) is not null ? first :
                EffectiveApeCulture(second) is not null ? second : -1;
            if (attacker >= 0 && EffectiveApeCulture(first) is not null && EffectiveApeCulture(second) is not null)
            {
                // Border vassals represent their whole realm; never flip their allegiance on a peaceful roll.
                TryStartApeWar(GetPosition(EmpireRoot(first)), GetPosition(EmpireRoot(second)));
                continue;
            }
            if (attacker >= 0)
                TryStartApeWar(GetPosition(attacker), GetPosition(attacker == first ? second : first));
        }
    }

    public GridPosition? GetApeOverlord(GridPosition building) =>
        Contains(building) && GetApeStructureVillage(building) is { } village && _apeOverlords.TryGetValue(GetIndex(village), out var lord)
            ? GetPosition(lord) : null;

    public IReadOnlyList<GridPosition> GetApeVassals(GridPosition building) =>
        Contains(building) && GetApeStructureVillage(building) is { } village
            ? _apeOverlords.Where(pair => pair.Value == GetIndex(village)).Select(pair => GetPosition(pair.Key)).ToArray() : [];

    private int EmpireRoot(int village) => _apeOverlords.GetValueOrDefault(village, village);
    private bool SameEmpire(int first, int second) => first != second && EmpireRoot(first) == EmpireRoot(second);
    private ApeCulture? EffectiveApeCulture(int village) =>
        _apeVillageCultures.TryGetValue(EmpireRoot(village), out var culture) ? culture : null;
    private bool CultureAvailable(ApeCulture culture) => !_apeVillageCultures.ContainsValue(culture) &&
        !_cultureSuccessions.Any(succession => succession.Culture == culture);
    public bool IsApeBaron(CritterId id) => _critterIndicesById.TryGetValue(id.Value, out var index) &&
        _species[index] is CritterSpecies.ApeChieftain && _apeVillageHomes.TryGetValue(id.Value, out var home) &&
        _apeOverlords.ContainsKey(home) && EffectiveApeCulture(home) is ApeCulture.Monarchy;

    internal bool TryEstablishVassalage(int overlord, int village, bool conquered = false)
    {
        if (overlord == village || !IsRoadVillage(overlord) || !IsRoadVillage(village) ||
            _apeOverlords.ContainsKey(overlord) || !_apeVillageCultures.ContainsKey(overlord)) return false;
        if (EmpireRoot(village) == overlord) return true;
        if (!conquered && _apeVillageCultures.ContainsKey(EmpireRoot(village)))
        {
            TryStartApeWar(GetPosition(overlord), GetPosition(EmpireRoot(village)));
            return false;
        }
        ReleaseApeVassals(village);
        RemoveApeCulture(village);
        _apeOverlords[village] = overlord;
        ClearVassalIncomeRemainders(village);
        NormalizeVassalRoles(village);
        InvalidateTransportNetwork();
        _apeVillageMergeCheckNeeded = true;
        return true;
    }

    private int[] ReleaseApeVassals(int overlord)
    {
        var villages = _apeOverlords.Where(pair => pair.Value == overlord).Select(pair => pair.Key).ToArray();
        foreach (var village in villages)
        {
            if (_apeWars.TryGetValue(village, out var war) &&
                (war.AttackingVassals.Contains(village) || war.DefendingVassals.Contains(village)))
                WithdrawWarVassal(war, village);
            _apeOverlords.Remove(village);
            ClearVassalIncomeRemainders(village);
            foreach (var id in _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key).ToArray())
                if (_critterIndicesById.TryGetValue(id, out var index) &&
                    _species[index] is CritterSpecies.ApeBishop or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeRoyalGuard)
                    ChangeWarCritterSpecies(index, CritterSpecies.Ape, true, true);
        }
        if (villages.Length > 0) InvalidateTransportNetwork();
        return villages;
    }

    private void NormalizeVassalRoles(int village)
    {
        var chief = false;
        foreach (var id in _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key).Order().ToArray())
        {
            if (!_critterIndicesById.TryGetValue(id, out var index)) continue;
            if (_species[index] is CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeChieftain)
            {
                ChangeWarCritterSpecies(index, chief ? CritterSpecies.Ape : CritterSpecies.ApeChieftain, true, true);
                chief = true;
            }
            else if (_species[index] is CritterSpecies.ApeRoyalGuard)
                ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, true, true);
            else if (EffectiveApeCulture(village) is ApeCulture.Monarchy && _species[index] is CritterSpecies.ApeLudditePriest ||
                EffectiveApeCulture(village) is ApeCulture.Luddite && _species[index] is CritterSpecies.ApeBishop or CritterSpecies.ApeScholar)
                ChangeWarCritterSpecies(index, CritterSpecies.Ape, true, true);
            if (ApeCultureBlocksTechnology(village)) _apeColonistTechnologies.Remove(id);
        }
        if (ApeCultureBlocksTechnology(village))
        {
            _apeVillageTechnologies.Remove(village);
            foreach (var tile in _apeAuxiliaryVillages.Where(pair => pair.Value == village &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.Library).Select(pair => pair.Key).ToArray())
                RemoveApeStructureAt(GetPosition(tile));
        }
        RecruitApeCultureUnits(village);
    }

    private bool WarAttackingVillage(ApeWar war, int village) => village == war.Attacker || war.AttackingVassals.Contains(village);
    private bool WarDefendingVillage(ApeWar war, int village) => village == war.Defender || war.DefendingVassals.Contains(village);
    private bool WarIncludesVillage(ApeWar war, int village) => WarAttackingVillage(war, village) || WarDefendingVillage(war, village);
    private void WithdrawWarVassal(ApeWar war, int village)
    {
        war.AttackingVassals.Remove(village);
        war.DefendingVassals.Remove(village);
        _apeWars.Remove(village);
        foreach (var id in _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key).ToArray())
        {
            war.AttackingWarriors.Remove(id);
            war.DefendingWarriors.Remove(id);
            war.AttackingParticipants?.Remove(id);
            if (_critterIndicesById.TryGetValue(id, out var index))
            {
                if (war.Bombers.Remove(id) && _species[index] is CritterSpecies.ApeBomber)
                    ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, true, true);
                if (war.Levies.Remove(id) && !IsVeteranWarrior(index))
                    ChangeWarCritterSpecies(index, CritterSpecies.Ape, true, true);
                if (war.OriginalRoles.Remove(id, out var role)) ChangeWarCritterSpecies(index, role, true, true);
                _postwarReturningApes.Add(id);
            }
        }
    }

    private void MobilizeVassalCivilWarDefenders(ApeWar war)
    {
        if (!_apeOverlords.TryGetValue(war.Attacker, out var overlord) ||
            war.DefendingWarriors.Count >= war.AttackingWarriors.Count * 2) return;
        var allies = _apeOverlords.Where(pair => pair.Value == overlord && pair.Key != war.Attacker)
            .Select(pair => pair.Key).Prepend(overlord).Order().ToArray();
        foreach (var village in allies)
        {
            if (!IsRoadVillage(village) || _apeWars.ContainsKey(village)) continue;
            war.DefendingVassals.Add(village);
            _apeWars[village] = war;
            foreach (var id in _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key).Order().ToArray())
            {
                if (IsTraderWarrior(new CritterId(id)) || !_critterIndicesById.TryGetValue(id, out var index) || !CanRecruitWarApe(index) ||
                    _apeSettlerTargets.ContainsKey(id)) continue;
                var species = _species[index];
                if (!IsApeMilitary(species) && !IsApeCulturalCombatUnit(village, species) &&
                    species is not (CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen) &&
                    !(species is CritterSpecies.Ape && !_apeWorkplaces.ContainsKey(id))) continue;
                war.OriginalRoles[id] = species;
                war.DefendingWarriors.Add(id);
                if (species is not (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or
                    CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen))
                    ChangeWarCritterSpecies(index, CritterSpecies.ApeWarrior, true, true);
            }
            RecruitApeCultureBombers(war, village);
        }
    }

    private void MobilizeApeVassals(ApeWar war)
    {
        if (war.CivilWar) return;
        var allies = _apeOverlords.Where(pair => !war.BarbarianRaid &&
                !_barbarianVillageTiles.Contains(war.Defender) &&
                (pair.Value == war.Attacker || pair.Value == war.Defender))
            .Select(pair => (Village: pair.Key, Attacking: pair.Value == war.Attacker)).ToList();
        if (_apeOverlords.TryGetValue(war.Attacker, out var attackingLord)) allies.Add((attackingLord, true));
        if (_apeOverlords.TryGetValue(war.Defender, out var defendingLord)) allies.Add((defendingLord, false));
        foreach (var (village, attacking) in allies.Distinct())
        {
            if (village == war.Attacker || village == war.Defender || !IsRoadVillage(village)) continue;
            // An overlord's call supersedes a vassal's local war.
            if (_apeWars.TryGetValue(village, out var local) && local != war)
            {
                if (village == attackingLord || village == defendingLord) continue;
                EndApeWar(local);
            }
            (attacking ? war.AttackingVassals : war.DefendingVassals).Add(village);
            _apeWars[village] = war;
            foreach (var id in _apeVillageHomes.Where(pair => pair.Value == village).Select(pair => pair.Key).ToArray())
            {
                if (IsTraderWarrior(new CritterId(id)) || !_critterIndicesById.TryGetValue(id, out var index) || _apeSettlerTargets.ContainsKey(id)) continue;
                if (_species[index] is CritterSpecies.Ape && CanRecruitWarApe(index) && !_apeWorkplaces.ContainsKey(id))
                {
                    if (attacking && !TryAdmitWarAttacker(war, id, recruit: true)) continue;
                    if (!attacking && !TryPayWarRecruitment(war, id)) continue;
                    ChangeWarCritterSpecies(index, WarRecruitSpecies(war, id), true, true);
                    war.Levies.Add(id);
                }
                if (IsApeMilitary(_species[index]))
                {
                    if (attacking && !TryAdmitWarAttacker(war, id, recruit: false)) continue;
                    if (!attacking && !TryPayWarRecruitment(war, id)) continue;
                    (attacking ? war.AttackingWarriors : war.DefendingWarriors).Add(id);
                    if (attacking) war.AttackingParticipants?.Add(id);
                }
            }
            RecruitApeCultureBombers(war, village);
        }
    }

    private void StartCultureSuccession(ApeCulture culture, int[] formerVassals)
    {
        var succession = new CultureSuccession(culture);
        var village = formerVassals.Where(IsRoadVillage).OrderByDescending(GetApeVillageResidentCountByTile)
            .ThenBy(tile => _apeVillageIds[tile]).FirstOrDefault(-1);
        if (village >= 0 && TryStartApeCivilWar(GetPosition(village)))
        {
            succession.Pending.Add(village);
            succession.Identities[village] = _apeVillageIds[village];
            _apeWars[village].Succession = succession;
        }
        if (succession.Pending.Count > 0)
        {
            _cultureSuccessions.Add(succession);
            InvalidateTransportNetwork();
        }
    }

    private void ResolveCultureSuccession(ApeWar war, bool defendersWon)
    {
        if (war.Succession is not { } succession || !succession.Pending.Remove(war.Attacker)) return;
        if (defendersWon) succession.Victors.Add(war.Attacker);
        if (succession.Pending.Count > 0) return;
        _cultureSuccessions.Remove(succession);
        var inheritor = succession.Victors.Where(village => IsRoadVillage(village) && !_apeOverlords.ContainsKey(village) &&
                !_apeVillageCultures.ContainsKey(village) &&
                _apeVillageIds.GetValueOrDefault(village) == succession.Identities[village])
            .OrderByDescending(GetApeVillageResidentCountByTile).ThenBy(village => _apeVillageIds[village]).FirstOrDefault(-1);
        if (inheritor >= 0 && CultureAvailable(succession.Culture))
        {
            _apeVillageCultures[inheritor] = succession.Culture;
            _apeVillageCultureChoicesCompleted.Add(inheritor);
            var definition = ApeCultures.Get(succession.Culture);
            var site = FindApeConstructionSite(inheritor, definition.Building);
            if (site >= 0) BuildApeStructureAt(inheritor, site, definition.Building);
            RecruitApeCultureLeader(inheritor);
            RecruitApeCultureUnits(inheritor);
            InvalidateTransportNetwork();
        }
    }
}
