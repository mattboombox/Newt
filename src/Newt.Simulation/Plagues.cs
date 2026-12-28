namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int PlagueSpreadIntervalTicks = TicksPerSecond;
    public const int PlagueDrainIntervalTicks = 10 * TicksPerSecond;
    public const int VillagePlaguePopulationThreshold = 100;
    public const int VillagePlagueCheckIntervalTicks = 60 * TicksPerSecond;
    public const int VillagePlagueChancePercent = 1;

    // Stable IDs keep sparse infections valid when the critter arrays compact.
    private readonly Dictionary<int, (PlagueKind Kind, long InfectedTick, long DrainTick)> _plagues = [];
    private readonly Dictionary<int, int> _plagueImmunityRemainders = [];

    public int SickCritterCount => _plagues.Count;
    /// <summary>Infected living apes and specialists; excludes undead and vampires.</summary>
    public int SickApeCount => _plagues.Keys.Count(id => _critterIndicesById.TryGetValue(id, out var index) && (IsLivingApe(_species[index]) || _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor));

    /// <summary>Seeds an outbreak with a random immune ID remainder, protecting about half of apes.</summary>
    public bool TryInfectApeAt(GridPosition position, PlagueKind kind) =>
        TryInfectApeAt(position, kind, NextInt(2));

    internal bool TryInfectApeAt(GridPosition position, PlagueKind kind, int immuneRemainder, int? lichOrigin = null)
        => TryInfectCritterAt(position, kind, immuneRemainder, lichOrigin);

    /// <summary>Seeds an outbreak; the outbreak's immune ID remainder is shared by every subsequent infection.</summary>
    public bool TryInfectCritterAt(GridPosition position, PlagueKind kind) =>
        TryInfectCritterAt(position, kind, NextInt(2));

    internal bool TryInfectCritterAt(GridPosition position, PlagueKind kind, int immuneRemainder, int? lichOrigin = null)
    {
        if (kind is PlagueKind.Blight)
            return TryBlightFarmAt(position);
        if (kind is not (PlagueKind.Plague or PlagueKind.Zombie or PlagueKind.Vampire or PlagueKind.Mega) || !Contains(position))
        {
            return false;
        }
        if (kind is PlagueKind.Zombie && lichOrigin is { } origin)
            immuneRemainder = GetOrCreatePlagueImmunityRemainder(origin, immuneRemainder);
        var index = _occupancy[GetIndex(position)];
        if (index < 0 || (kind is not PlagueKind.Mega && _critterIds[index].Value % 2 == immuneRemainder) ||
            (!(IsLivingApe(_species[index]) || kind is PlagueKind.Mega && _species[index] is CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor || kind is PlagueKind.Zombie && _species[index] is CritterSpecies.Dog or CritterSpecies.Wolf) ||
                _species[index] is CritterSpecies.ApeSailor && kind is not PlagueKind.Mega))
        {
            return false;
        }
        var id = _critterIds[index].Value;
        if (!_plagues.ContainsKey(id)) DiscardApeEquipment(index);
        if (_plagues.TryGetValue(id, out var infection))
        {
            // Stronger strains supersede ordinary plague without resetting its damage clock.
            if (kind == infection.Kind ||
                (infection.Kind is PlagueKind.Mega || kind is not PlagueKind.Mega && (infection.Kind is PlagueKind.Vampire || kind is PlagueKind.Plague)))
            {
                return false;
            }
            _plagues[id] = (kind, Tick, infection.DrainTick);
        }
        else
        {
            _plagues[id] = (kind, Tick, Tick + PlagueDrainIntervalTicks);
        }
        if (_species[index] is (CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen))
        {
            ChangeCritterSpecies(index, CritterSpecies.Ape, preserveEnergy: true, preserveApeVillage: true);
        }
        _plagueImmunityRemainders[id] = immuneRemainder;
        if (kind is PlagueKind.Zombie && lichOrigin is { } lich)
            SetLichArmyOwner(id, lich);
        else
            RemoveLichArmyOwner(id);
        return true;
    }

    private bool TrySpreadCritterPlague(int source, GridPosition position, PlagueKind kind, int immuneRemainder) =>
        _species[source] is not (CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast) &&
        TryInfectCritterAt(position, kind, immuneRemainder,
            _species[source] is CritterSpecies.Lich ? _critterIds[source].Value :
                _lichArmy.TryGetValue(_critterIds[source].Value, out var lich) ? lich : null);

    private static bool IsLivingApe(CritterSpecies species) =>
        species is CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or
            CritterSpecies.ApeScholar or CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or CritterSpecies.ApeBomber;

    private bool CanRecruitApeForRole(int index,CritterSpecies role)=>CanRecruitApe(index) &&
        (!_settlementOrders.ContainsKey(_critterIds[index].Value) || _species[index]==role);

    private bool CanRecruitApe(int index) =>
        !_settlementTrainingRecruits.Contains(_critterIds[index].Value) &&
        !IsCritterAfraid(_critterIds[index]) && !IsCritterHeld(_critterIds[index]) && !_apeBuildingStaffReservations.Contains(_critterIds[index].Value) &&
        IsLivingApe(_species[index]) && !_plagues.ContainsKey(_critterIds[index].Value) &&
        !_apeSettlerTargets.ContainsKey(_critterIds[index].Value);

    internal void AdvanceVillagePlagueOutbreaks()
    {
        if (!NaturalEventsEnabled || Tick == 0 ||
            Tick % VillagePlagueCheckIntervalTicks != 0 ||
            _apeVillageHomes.Count < VillagePlaguePopulationThreshold)
        {
            return;
        }

        foreach (var (tile, structure) in _apeStructures.ToArray())
        {
            if (structure is ApeStructureKind.Village)
            {
                TryStartVillagePlague(tile);
            }
        }
    }

    internal bool TryStartVillagePlague(int villageTile)
    {
        if (!NaturalEventsEnabled ||
            !_apeStructures.TryGetValue(villageTile, out var structure) ||
            structure is not ApeStructureKind.Village ||
            GetApeVillageResidentCountByTile(villageTile) < VillagePlaguePopulationThreshold)
        {
            return false;
        }

        // Do not seed another outbreak while any strain is circulating here.
        foreach (var infectedId in _plagues.Keys)
        {
            if (_apeVillageHomes.TryGetValue(infectedId, out var home) && home == villageTile)
            {
                return false;
            }
        }
        if (NextInt(100) >= VillagePlagueChancePercent)
        {
            return false;
        }

        var outcome = NextInt(4);
        if (outcome == 3)
        {
            if (TryStartVillageBlight(villageTile)) return true;
            // Villages without crop farms can still suffer an ape outbreak.
            outcome = NextInt(3);
        }

        var selected = -1;
        var candidates = 0;
        var immuneRemainder = NextInt(2);
        foreach (var (id, home) in _apeVillageHomes)
        {
            if (home == villageTile && id % 2 != immuneRemainder &&
                _critterIndicesById.TryGetValue(id, out var index) && IsLivingApe(_species[index]) &&
                _species[index] is not CritterSpecies.ApeSailor &&
                NextInt(++candidates) == 0)
            {
                selected = index;
            }
        }
        if (selected < 0) return false;
        var kind = outcome switch
        {
            0 => PlagueKind.Plague,
            1 => PlagueKind.Zombie,
            _ => PlagueKind.Vampire,
        };
        return TryInfectApeAt(_positions[selected], kind, immuneRemainder);
    }

    private int GetPlagueImmunityRemainder(int index)
    {
        var id = _critterIds[index].Value;
        var origin = _lichArmy.GetValueOrDefault(id, id);
        var remainder = GetOrCreatePlagueImmunityRemainder(origin);
        _plagueImmunityRemainders[id] = remainder;
        return remainder;
    }

    private int GetOrCreatePlagueImmunityRemainder(int id, int? initial = null)
    {
        if (!_plagueImmunityRemainders.TryGetValue(id, out var remainder))
            _plagueImmunityRemainders[id] = remainder = initial ?? NextInt(2);
        return remainder;
    }

    private PlagueKind GetPlague(int index) =>
        _species[index] is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf ? PlagueKind.Zombie :
        _plagues.TryGetValue(_critterIds[index].Value, out var infection) ? infection.Kind : PlagueKind.None;

    private void SpreadPlagues()
    {
        if (Tick % PlagueSpreadIntervalTicks != 0 ||
            (_plagues.Count == 0 && GetCritterCount(CritterSpecies.UndeadApe) == 0 &&
                GetCritterCount(CritterSpecies.UndeadDog) == 0 && GetCritterCount(CritterSpecies.UndeadWolfDog) == 0 &&
                GetCritterCount(CritterSpecies.UndeadWolf) == 0))
        {
            return;
        }
        for (var index = 0; index < _count; index++)
        {
            if (IsCritterHeld(_critterIds[index])) continue;
            var kind = GetPlague(index);
            if (kind is PlagueKind.None or PlagueKind.Vampire ||
                (_plagues.TryGetValue(_critterIds[index].Value, out var infection) &&
                    infection.InfectedTick >= Tick))
            {
                continue;
            }
            // Eight grid lookups per contagious ape, never a population search.
            var immuneRemainder = GetPlagueImmunityRemainder(index);
            foreach (var direction in MovementDirections)
            {
                var position = _positions[index];
                TrySpreadCritterPlague(index, new GridPosition(
                    Mod(position.X + direction.X, Width), position.Y + direction.Y), kind, immuneRemainder);
            }
        }
    }

    private void DrainPlagueEnergy(int index)
    {
        if (_plagues.Count == 0)
        {
            return;
        }
        var id = _critterIds[index].Value;
        if (!_plagues.TryGetValue(id, out var infection) || Tick < infection.DrainTick)
        {
            return;
        }
        _plagues[id] = (infection.Kind, infection.InfectedTick, Tick + PlagueDrainIntervalTicks);
        _energy[index] = Math.Max(0, _energy[index] - 1);
        SetDamageFlash(index, sickness: true);
    }

    private void SetDamageFlash(int index, bool sickness = false, bool radiation = false, bool atmosphere = false)
    {
        _damageFlashUntilTicks[index] = Tick + CombatDamageFlashTicks;
        _sicknessDamageFlashes[index] = sickness;
        _radiationDamageFlashes[index] = radiation;
        _atmosphereDamageFlashes[index] = atmosphere;
    }

    private bool TryReanimateApe(int index)
    {
        var hasLich = _lichArmy.TryGetValue(_critterIds[index].Value, out var lich);
        if ((hasLich || _spellRaisedUndead.Contains(_critterIds[index].Value)) &&
            _species[index] is (CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf))
        {
            if (hasLich && GetLichUndeadWarriorCount(new CritterId(lich)) >= LichUndeadWarriorLimit) return false;
            if (_species[index] is not CritterSpecies.UndeadApe)
                _undeadBeastOrigins[_critterIds[index].Value] = _species[index] is CritterSpecies.UndeadDog ? CritterSpecies.Dog : CritterSpecies.Wolf;
            ChangeCritterSpecies(index, _species[index] is CritterSpecies.UndeadApe
                ? CritterSpecies.UndeadWarrior : CritterSpecies.UndeadBeast, preserveEnergy: false);
            RegisterNecropolisWarrior(index);
            return true;
        }
        if (!(IsLivingApe(_species[index]) || _species[index] is CritterSpecies.Dog or CritterSpecies.Wolf) ||
            GetPlague(index) is not (PlagueKind.Zombie or PlagueKind.Vampire))
        {
            return false;
        }
        var risen = GetPlague(index) is PlagueKind.Vampire ? CritterSpecies.Vampire :
            _species[index] is CritterSpecies.Wolf ? CritterSpecies.UndeadWolf :
            _species[index] is CritterSpecies.Dog ? IsBarbarianApe(index)
                ? CritterSpecies.UndeadWolfDog : CritterSpecies.UndeadDog : CritterSpecies.UndeadApe;
        NotifyCritterDeath(index);
        if (risen is CritterSpecies.Vampire)
            RemoveLichArmyOwner(_critterIds[index].Value);
        ChangeCritterSpecies(index, risen, preserveEnergy: false);
        _reproductionTruces.Remove(_critterIds[index].Value);
        return true;
    }
}
