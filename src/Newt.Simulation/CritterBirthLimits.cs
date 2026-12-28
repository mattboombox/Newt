namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, int> _critterBirthCounts = [];

    internal static int GetCritterBirthLimit(CritterId id, CritterSpecies species)
    {
        if (!IsPredator(species)) return int.MaxValue;
        // Mix the stable ID without consuming simulation randomness. Role changes
        // retain the same lifetime count and apes retain the same limit.
        var hash = unchecked((uint)id.Value * 0x9e3779b9u);
        hash ^= hash >> 16;
        return IsLivingApe(species) ? 1 + (int)(hash % 3) : 2 + (int)(hash % 4);
    }

    private bool HasCritterBirthsRemaining(int index) =>
        _critterBirthCounts.GetValueOrDefault(_critterIds[index].Value)+
            (IsLivingApe(_species[index])?ReservedSettlementBirths(_critterIds[index].Value):0) <
            GetCritterBirthLimit(_critterIds[index], _species[index]);

    private int? GetCritterBirthsRemaining(int index)
    {
        if (!CanSpeciesReproduce(_species[index])) return 0;
        var limit = GetCritterBirthLimit(_critterIds[index], _species[index]);
        return limit == int.MaxValue ? null :
            Math.Max(0, limit - _critterBirthCounts.GetValueOrDefault(_critterIds[index].Value));
    }

    private void RecordCritterBirth(CritterId parent, CritterSpecies parentSpecies)
    {
        if (IsPredator(parentSpecies) && _critterIndicesById.ContainsKey(parent.Value))
            _critterBirthCounts[parent.Value] = _critterBirthCounts.GetValueOrDefault(parent.Value) + 1;
    }
}
