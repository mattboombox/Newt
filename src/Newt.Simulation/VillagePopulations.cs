namespace Newt.Simulation;

public sealed record VillagePopulationSnapshot(int Id, GridPosition Position, bool Barbarian,
    ApeCulture? Culture, int Capacity, IReadOnlyDictionary<CritterSpecies, int> Counts, CritterId? Lich = null)
{
    public bool IsNecropolis => Lich is not null;
    public bool IsRoamingLich { get; init; }
    public bool IsVampireLair { get; init; }
    public GridPosition? Overlord { get; init; }
    public string SettlementName => IsVampireLair ? $"Vampire lair #{Id - int.MinValue}" :
        Lich is { } lich ? $"{(IsRoamingLich ? "Lich army" : "Necropolis")} (Lich #{lich.Value})" :
        Overlord is not null ? $"{(Culture is ApeCulture.Monarchy ? "Barony" : "Vassal Sanctum")} #{Id}" :
        $"{ApeSettlementNames.Kind(Barbarian, Culture)} #{Id}";
    public long FoundedTick { get; init; }
    public int ApeCount => Counts.Where(pair => pair.Key != CritterSpecies.Dog).Sum(pair => pair.Value);
}

public sealed partial class SimulationWorld
{
    private readonly Dictionary<int, long> _apeVillageFoundedTicks = [];
    public int ApeColonistCount => _apeSettlerTargets.Keys.Count(id =>
        _critterIndicesById.TryGetValue(id, out var index) && _species[index] is CritterSpecies.Ape);

    public GridPosition? GetNecropolisPopulationHome(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) || !IsLichUndead(_species[index])) return null;
        var lich = _species[index] is CritterSpecies.Lich ? id.Value : _lichArmy.GetValueOrDefault(id.Value, -1);
        return _lichCampaigns.TryGetValue(lich, out var home) && home.Tile >= 0 ? GetPosition(home.Tile) : null;
    }

    // Necropolis IDs use a separate range so chart histories cannot collide with villages.
    public int? GetPopulationSettlementId(GridPosition position) =>
        GetVampireLairId(position) is { } lair ? int.MinValue + lair :
        Contains(position) && _necropolisOwners.TryGetValue(GetIndex(position), out var lich) ? -lich : GetApeVillageId(position);

    /// <summary>Groups village residents and each necropolis's owned undead, wherever they are.</summary>
    public IReadOnlyList<VillagePopulationSnapshot> GetVillagePopulations()
    {
        var counts = new Dictionary<int, Dictionary<CritterSpecies, int>>();
        foreach (var (tile, structure) in _apeStructures)
            if (structure == ApeStructureKind.Village) counts[tile] = [];
        foreach (var (id, tile) in _apeVillageHomes)
            if (counts.TryGetValue(tile, out var village) && _critterIndicesById.TryGetValue(id, out var index) &&
                !IsLichUndead(_species[index]) && _species[index] is not CritterSpecies.Vampire)
                village[_species[index]] = village.GetValueOrDefault(_species[index]) + 1;
        var liches = _critterIndicesById.Where(pair => _species[pair.Value] is CritterSpecies.Lich)
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        var undead = liches.Keys.ToDictionary(lich => lich,
            _ => new Dictionary<CritterSpecies, int> { [CritterSpecies.Lich] = 1 });
        foreach (var (id, lich) in _lichArmy)
            if (undead.TryGetValue(lich, out var army) && _critterIndicesById.TryGetValue(id, out var index) &&
                _species[index] is CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast)
                army[_species[index]] = army.GetValueOrDefault(_species[index]) + 1;
        return counts.Select(pair => new VillagePopulationSnapshot(_apeVillageIds[pair.Key],
            GetPosition(pair.Key), _barbarianVillageTiles.Contains(pair.Key),
            GetApeVillageCulture(GetPosition(pair.Key)), GetApeVillageDisplayedPopulationCapacityByTile(pair.Key), pair.Value)
                { FoundedTick = _apeVillageFoundedTicks.GetValueOrDefault(pair.Key),
                    Overlord = _apeOverlords.TryGetValue(pair.Key, out var lord) ? GetPosition(lord) : null })
            .Concat(liches.Where(pair => GetNecropolisPopulationHome(new CritterId(pair.Key)) is not null).Select(pair =>
            {
                var home = GetNecropolisPopulationHome(new CritterId(pair.Key));
                return new VillagePopulationSnapshot(-pair.Key,
                    home ?? _positions[pair.Value], false, null, 0, undead[pair.Key], new CritterId(pair.Key))
                {
                    FoundedTick = _lichCampaigns.TryGetValue(pair.Key, out var campaign) ? campaign.FoundedTick : 0,
                    IsRoamingLich = home is null,
                };
            }))
            .Concat(_vampireLairs.Order().Select(tile => new VillagePopulationSnapshot(
                int.MinValue + _vampireLairIdentities[tile].Id, GetPosition(tile), false, null,
                VampireLairCapacity, new Dictionary<CritterSpecies, int>
                {
                    [CritterSpecies.Vampire] = _vampireHomes.Count(pair => pair.Value == tile &&
                        _critterIndicesById.TryGetValue(pair.Key, out var index) && _species[index] is CritterSpecies.Vampire),
                }) { IsVampireLair = true, FoundedTick = _vampireLairIdentities[tile].FoundedTick }))
            .OrderBy(village => village.IsNecropolis || village.IsVampireLair).ThenBy(village => Math.Abs(village.Id)).ToArray();
    }
}
