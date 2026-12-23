namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int VampireLairCapacity = 3;
    public const int VampireLairBloodCapacity = ApeSettlerFoodCost;
    public int GetVampireLairBlood(GridPosition position) => Contains(position) && HasVampireLair(position)
        ? _vampireLairBlood.GetValueOrDefault(GetIndex(position)):0;
    private readonly HashSet<int> _vampireLairs = [];
    private readonly Dictionary<int, int> _vampireHomes = [];
    private readonly Dictionary<int, (int Id, long FoundedTick)> _vampireLairIdentities = [];
    private int _nextVampireLairId = 1;

    private void RegisterVampireLair(int tile)
    {
        if (!_vampireLairs.Add(tile)) return;
        _vampireLairIdentities[tile] = (_nextVampireLairId++, Tick);
        InvalidateTransportNetwork();
    }

    public int? GetVampireLairId(GridPosition position) => Contains(position) &&
        _vampireLairs.Contains(GetIndex(position)) && _vampireLairIdentities.TryGetValue(GetIndex(position), out var identity)
            ? identity.Id : null;

    public GridPosition? GetVampireLairHome(CritterId id) =>
        _critterIndicesById.TryGetValue(id.Value, out var index) && _species[index] is CritterSpecies.Vampire &&
        _vampireHomes.TryGetValue(id.Value, out var home) && _vampireLairs.Contains(home) ? GetPosition(home) : null;

    public bool HasVampireLair(GridPosition position) => _vampireLairs.Contains(GetIndex(position));
    public int GetVampireLairPopulation(GridPosition position) =>
        _vampireHomes.Count(pair => pair.Value == GetIndex(position));

    private void DetachVampireFromLair(int id)
    {
        if (_vampireColonists.Remove(id))
            _apeSettlerPaths.Remove(id);
        if (_vampireHomes.Remove(id, out var lair) &&
            !_vampireHomes.ContainsValue(lair) && _vampireLairs.Remove(lair))
        {
            _vampireLairBlood.Remove(lair);
            _vampireLairIdentities.Remove(lair);
            InvalidateTransportNetwork();
            AddApeRuin(lair);
        }
    }

    private bool HasVampireBirthSlot(int index) =>
        !_vampireHomes.TryGetValue(_critterIds[index].Value, out var home) ||
        GetVampireLairPopulation(GetPosition(home)) < VampireLairCapacity;

    private int PrepareVampireLair(int index)
    {
        var id = _critterIds[index].Value;
        if (_vampireHomes.TryGetValue(id, out var home))
            return home;
        var tile = GetIndex(_positions[index]);
        if (_apeStructures.ContainsKey(tile) || _wolfDenCharges.ContainsKey(tile) || _necropolisOwners.ContainsKey(tile) ||
            _vampireLairs.Contains(tile) || _surfaceWater[tile] is not SurfaceWaterKind.None ||
            _terrain[tile] is Terrain.Shallows)
            return -1;
        RegisterVampireLair(tile);
        _vampireHomes[id] = tile;
        return tile;
    }

    private void ApplyCombatDamage(int attacker, int victim)
    {
        if (IsCritterFrozen(_critterIds[attacker]) || IsCritterAfraid(_critterIds[attacker])) return;
        RememberTraderAttacker(attacker, victim);
        if (_species[attacker] is CritterSpecies.Vampire && _species[victim] is CritterSpecies.Vampire)
            return;
        var hitDamage = GetMaximumHitDamage(attacker, victim);
        var damage = Math.Min(_energy[victim], hitDamage);
        var victimCapacity = CritterNutritions.Get(_species[victim]).MaximumEnergy;
        var stolenEnergy = Math.Min(damage, Math.Max(0, _energy[victim] - victimCapacity));
        _energy[victim] -= damage;
        // Resident hunters save blood from their catch as colony provisions.
        if (damage > 0 && _species[attacker] is CritterSpecies.Vampire &&
            IsLivingApe(_species[victim]) &&
            _vampireHomes.TryGetValue(_critterIds[attacker].Value, out var lair))
            _vampireLairBlood[lair] = Math.Min(VampireLairBloodCapacity,
                _vampireLairBlood.GetValueOrDefault(lair) + damage);
        if (damage > 0) TryDeclareNecropolisRetaliationWar(attacker, victim);
        // Vampire feeding already includes the stolen portion of the hit.
        var gainedEnergy = _species[attacker] is CritterSpecies.Vampire && IsLivingApe(_species[victim])
            ? damage : stolenEnergy;
        if (gainedEnergy > 0)
        {
            var attackerCapacity = _vampireColonists.ContainsKey(_critterIds[attacker].Value)
                ? ApeSettlerInitialEnergy : CritterNutritions.Get(_species[attacker]).MaximumEnergy;
            var room = Math.Max(0, attackerCapacity - _energy[attacker]);
            _energy[attacker] += Math.Min(room, gainedEnergy);
        }
        if (_species[attacker] is CritterSpecies.ApeBomber && !_nuclearBombers.ContainsKey(_critterIds[attacker].Value))
        {
            _energy[attacker] = Math.Max(0, _energy[attacker] - hitDamage);
            if (_detonatedBombers.Add(_critterIds[attacker].Value))
            {
                var tile = _positions[attacker];
                Impacts.CreateBomberImpact(this, tile);
                BomberDetonated?.Invoke(tile);
            }
        }
    }

    private int GetMaximumHitDamage(int attacker, int victim) => GetCombatDamage(attacker) *
        (_species[attacker] is CritterSpecies.ApeSailor &&
            _species[victim] is CritterSpecies.BaleenWhale or CritterSpecies.ToothedWhale or
                CritterSpecies.Squid or CritterSpecies.SeaScorpion ? 2 : 1);
}
