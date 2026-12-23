namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    /// <summary>Raised on death before removal or reanimation, while appearance information is available.
    /// The second argument indicates that a bomber has spent its bomb.</summary>
    public event Action<CritterSnapshot, bool>? CritterDied;
    /// <summary>Equipment is released on death, first sickness, or direct undead conversion.</summary>
    public event Action<CritterSnapshot, bool>? CritterEquipmentDropped;
    private readonly HashSet<int> _discardedApeEquipment = [];
    private readonly HashSet<int> _consumedDeaths = [];
    private readonly HashSet<int> _deathNutritionDeposited = [];

    private void DepositCritterDeathNutrition(int index)
    {
        if (_deathNutritionDeposited.Add(_critterIds[index].Value))
            DepositTileNutrition(GetIndex(_positions[index]));
    }

    private static bool PredatorConsumesVictim(CritterSpecies predator, CritterSpecies prey) =>
        !(IsLivingApe(predator) && IsLivingApe(prey)) &&
        predator is not (CritterSpecies.Custodian or CritterSpecies.Vampire or CritterSpecies.Lich or
            CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or CritterSpecies.ApeBomber or CritterSpecies.Jellyfish);

    private bool RemovePredationVictimAt(GridPosition position, bool consumed = true)
    {
        if (!consumed) return RemoveCritterAt(position);
        return TryGetCritterAt(position, out var prey) && RemoveConsumedCritter(prey.Id);
    }

    private bool RemoveConsumedCritter(CritterId id)
    {
        _consumedDeaths.Add(id.Value);
        try { return RemoveCritter(id); }
        finally { _consumedDeaths.Remove(id.Value); }
    }
    private void DiscardApeEquipment(int index)
    {
        var id = _critterIds[index].Value;
        if (_discardedApeEquipment.Contains(id)) return;
        CritterEquipmentDropped?.Invoke(GetCritter(index), _detonatedBombers.Contains(id));
        DepositShipwreck(index, GetIndex(_positions[index]));
        _discardedApeEquipment.Add(id);
    }
    /// <summary>Raised when a bomber spends its bomb by reflecting its own attack damage.</summary>
    public event Action<GridPosition>? BomberDetonated;
    private readonly HashSet<int> _detonatedBombers = [];
    private void NotifyCritterDeath(int index)
    {
        var id = _critterIds[index].Value;
        if (!_consumedDeaths.Contains(id)) LeaveFrozenRemains(index);
        QueueNuclearBomberDeath(index);
        var livingApe = IsLivingApe(_species[index]);
        if (livingApe) DiscardApeEquipment(index);
        var detonated = _detonatedBombers.Remove(_critterIds[index].Value);
        if (!livingApe) CritterEquipmentDropped?.Invoke(GetCritter(index), detonated);
        if (CritterDied is { } handler) handler(GetCritter(index), detonated);
        _deathNutritionDeposited.Remove(id);
    }
}
