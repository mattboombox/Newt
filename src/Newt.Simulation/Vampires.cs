namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int VampireLairCapacity = 3;
    private readonly HashSet<int> _vampireLairs = [];
    private readonly Dictionary<int, int> _vampireHomes = [];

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
            _vampireLairFood.Remove(lair);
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
        _vampireLairs.Add(tile);
        _vampireHomes[id] = tile;
        return tile;
    }

    private void ApplyCombatDamage(int attacker, int victim)
    {
        RememberTraderAttacker(attacker, victim);
        if (_species[attacker] is CritterSpecies.Vampire && _species[victim] is CritterSpecies.Vampire)
            return;
        var hitDamage = GetCombatDamage(attacker);
        var damage = Math.Min(_energy[victim], hitDamage);
        // Trader capacity includes carried provisions; their personal reserve
        // is the ordinary ape reserve. Settlers use their species' normal cap.
        var victimCapacity = CritterNutritions.Get(_species[victim] is
            CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor
                ? CritterSpecies.Ape : _species[victim]).MaximumEnergy;
        var stolenEnergy = Math.Min(damage, Math.Max(0, _energy[victim] - victimCapacity));
        _energy[victim] -= damage;
        // Resident hunters save a portion of their catch as colony provisions.
        if (damage > 0 && _species[attacker] is CritterSpecies.Vampire &&
            IsLivingApe(_species[victim]) &&
            _vampireHomes.TryGetValue(_critterIds[attacker].Value, out var lair))
            _vampireLairFood[lair] = Math.Min(ApeSettlerFoodCost,
                _vampireLairFood.GetValueOrDefault(lair) + damage);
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
        if (_species[attacker] is CritterSpecies.ApeBomber)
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

    private int GetMaximumHitDamage(int attacker, int victim) => GetCombatDamage(attacker);
}
