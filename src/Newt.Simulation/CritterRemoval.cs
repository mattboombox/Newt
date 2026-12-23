namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    /// <summary>Raised on death before removal or reanimation, while appearance information is available.
    /// The second argument indicates that a bomber has spent its bomb.</summary>
    public event Action<CritterSnapshot, bool>? CritterDied;
    /// <summary>Equipment is released on death, first sickness, or direct undead conversion.</summary>
    public event Action<CritterSnapshot, bool>? CritterEquipmentDropped;
    private readonly HashSet<int> _discardedApeEquipment = [];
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
        LeaveFrozenRemains(index);
        QueueNuclearBomberDeath(index);
        var livingApe = IsLivingApe(_species[index]);
        if (livingApe) DiscardApeEquipment(index);
        var detonated = _detonatedBombers.Remove(_critterIds[index].Value);
        if (!livingApe) CritterEquipmentDropped?.Invoke(GetCritter(index), detonated);
        if (CritterDied is { } handler) handler(GetCritter(index), detonated);
    }
}
