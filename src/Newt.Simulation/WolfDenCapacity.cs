namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int MaximumWolfDenPopulation = 5;
    public const int WolfDenMinimumSpacing = 5;

    private bool HasWolfDenSpacing(int tile) =>
        _wolfDenCharges.Keys.Concat(_wolfDenTargets.Values).Distinct().All(other => other == tile ||
            WrappedManhattanDistance(GetPosition(tile), GetPosition(other)) >= WolfDenMinimumSpacing);

    private bool WolfDenHasSpace(int tile, int wolfId) =>
        GetWolfDenAssociatedWolfCount(GetPosition(tile)) -
            (_wolfDenHomes.GetValueOrDefault(wolfId, -1) == tile ||
             _wolfDenTargets.GetValueOrDefault(wolfId, -1) == tile ? 1 : 0) < MaximumWolfDenPopulation;

    private void AssignWolfToDenOrFoundNew(int wolfIndex, int preferredDen)
    {
        var id = _critterIds[wolfIndex].Value;
        if (_wolfDenCharges.ContainsKey(preferredDen) && WolfDenHasSpace(preferredDen, id))
        {
            CompleteWolfDenAssignment(id, preferredDen);
            return;
        }
        var site = FindWolfDenSite(wolfIndex, allowExisting: false);
        if (site >= 0 && TryCreateWolfDen(GetPosition(site), initialCharges: 0))
            CompleteWolfDenAssignment(id, site);
    }

    private void SplitOvercrowdedWolfDens()
    {
        var packs = _wolfDenHomes.Concat(_wolfDenTargets)
            .Where(pair => _critterIndicesById.TryGetValue(pair.Key, out var index) && _species[index] is CritterSpecies.Wolf)
            .GroupBy(pair => pair.Value).Select(group => (Den: group.Key,
                Members: group.Select(pair => pair.Key).Distinct().Order().ToArray()))
            .Where(pack => pack.Members.Length > MaximumWolfDenPopulation).ToArray();
        foreach (var pack in packs)
        {
            // A change of den must not let an existing war lose track of its wolves.
            foreach (var war in _apeWars.Values.Distinct().Where(war => war.WolfDen && war.Defender == pack.Den))
                TrackWolfDenWarMembers(war);
            var overflowDen = pack.Den;
            foreach (var id in pack.Members.Skip(MaximumWolfDenPopulation))
            {
                DetachWolfFromDens(id);
                AssignWolfToDenOrFoundNew(_critterIndicesById[id], overflowDen);
                if (_wolfDenHomes.TryGetValue(id, out var newDen)) overflowDen = newDen;
            }
        }
    }
}
