namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public event Action<GridPosition>? UndeadRaisedFromRuin;

    internal bool TryRaiseDeadFromRuin(int lich)
    {
        if(_commandCritter==_critterIds[lich] && !_commandRaiseRuins)return false;
        if (_species[lich] is not CritterSpecies.Lich || IsCritterHeld(_critterIds[lich]) ||
            GetLichUndeadWarriorCount(_critterIds[lich]) >= LichUndeadWarriorLimit) return false;
        var origin = _positions[lich];
        foreach (var direction in MovementDirections)
        {
            var position = OffsetTile(origin, direction);
            if (!Contains(position) || !IsMovementDiagonalClear(origin, direction)) continue;
            var tile = GetIndex(position);
            if (_apeStructures.GetValueOrDefault(tile) is not ApeStructureKind.Ruin || _occupancy[tile] >= 0 ||
                !CanLiveOn(CritterSpecies.UndeadApe, tile)) continue;
            var species = NextInt(4) switch
            {
                0 => CritterSpecies.UndeadApe,
                3 => CritterSpecies.UndeadBeast,
                _ => CritterSpecies.UndeadWarrior,
            };
            RemoveApeStructureAt(position);
            var raised = AddCritter(species, position);
            SetLichArmyOwner(raised.Value, _critterIds[lich].Value);
            _plagueImmunityRemainders[raised.Value] = GetOrCreatePlagueImmunityRemainder(_critterIds[lich].Value);
            RegisterNecropolisWarrior(_critterIndicesById[raised.Value]);
            UndeadRaisedFromRuin?.Invoke(position);
            return true;
        }
        return false;
    }
}
