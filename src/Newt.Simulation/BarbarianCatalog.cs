namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, bool> _barbarianCatalogMembers = [];
    private readonly Dictionary<int, byte> _barbarianCatalogSeen = [];
    public int BarbarianWarriorCount { get; private set; }
    public int BarbarianChieftainCount { get; private set; }
    public long HistoricalBarbarianWarriorCount { get; private set; }
    public long HistoricalBarbarianChieftainCount { get; private set; }

    public bool IsBarbarianWarrior(CritterId id) => _critterIndicesById.TryGetValue(id.Value, out var index) &&
        IsBarbarianApe(index) && _species[index] is CritterSpecies.Ape or CritterSpecies.ApeWarrior or CritterSpecies.ApeSailor;

    private void RefreshBarbarianCatalogMember(int id)
    {
        if (_barbarianCatalogMembers.Remove(id, out var wasChief))
        {
            if (wasChief) BarbarianChieftainCount--; else BarbarianWarriorCount--;
        }
        if (!_critterIndicesById.TryGetValue(id, out var index) || !IsBarbarianApe(index)) return;
        var chief = _species[index] == CritterSpecies.ApeChieftain;
        if (!chief && !IsBarbarianWarrior(new(id))) return;
        _barbarianCatalogMembers[id] = chief;
        if (chief) BarbarianChieftainCount++; else BarbarianWarriorCount++;
        var bit = chief ? (byte)2 : (byte)1;
        var seen = _barbarianCatalogSeen.GetValueOrDefault(id);
        if ((seen & bit) != 0) return;
        _barbarianCatalogSeen[id] = (byte)(seen | bit);
        if (chief) HistoricalBarbarianChieftainCount++; else HistoricalBarbarianWarriorCount++;
    }

    private void RefreshBarbarianCampCatalog(int home)
    {
        foreach (var (id, village) in _apeVillageHomes)
            if (home == village) RefreshBarbarianCatalogMember(id);
    }
}
