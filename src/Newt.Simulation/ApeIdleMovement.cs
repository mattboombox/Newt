namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private const int UnemployedApeMovementMultiplier = 4;
    private readonly bool[] _slowApeMovementScheduled;

    private bool UsesSlowUnemployedApeMovement(int index)
    {
        if (!IsUnemployedResidentApe(index)) return false;
        var id = _critterIds[index].Value;
        return _apeVillageHomes.ContainsKey(id) && !_apeCarriedFood.ContainsKey(id) &&
            !IsScatteringApeRefugee(id) && !_returningWarSailors.ContainsKey(id) &&
            _preyTargets[index] < 0 && !ShouldApeHunt(index) &&
            CanCritterRemainOnTile(index, GetIndex(_positions[index]));
    }
}
