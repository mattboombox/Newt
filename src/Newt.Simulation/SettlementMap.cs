namespace Newt.Simulation;

public enum SettlementFaction { None, Village, Monarchy, Luddite, Barbarian, Necropolis, Vampire, Wolf, Predator }

public sealed partial class SimulationWorld
{
    private long _settlementMapRevision = -1;
    private int[]? _settlementTerritoryOwners;
    private readonly List<(int First, int Second)> _settlementBorderContacts = [];

    private SettlementFaction VillageFaction(int village, bool neutralDuringRevolution = true)
    {
        if (_barbarianVillageTiles.Contains(village)) return SettlementFaction.Barbarian;
        if (neutralDuringRevolution && HasUnresolvedCulturalRevolution(village)) return SettlementFaction.Village;
        var culture = EffectiveApeCulture(village);
        if (culture is null && _apeWars.TryGetValue(village, out var war) && war.CivilWar)
            culture = war.Succession?.Culture;
        return culture switch
        {
            ApeCulture.Monarchy => SettlementFaction.Monarchy,
            ApeCulture.Luddite => SettlementFaction.Luddite,
            _ => SettlementFaction.Village,
        };
    }

    public SettlementFaction GetSettlementBuildingFaction(GridPosition position)
    {
        if (!Contains(position)) return SettlementFaction.None;
        var tile = GetIndex(position);
        if (IsWolfDenAtWar(position)) return SettlementFaction.Wolf;
        if(GetPredatorCullName(position) is not null)return SettlementFaction.Predator;
        if (_vampireLairs.Contains(tile)) return SettlementFaction.Vampire;
        if (_necropolisOwners.ContainsKey(tile)) return SettlementFaction.Necropolis;
        if (GetApeStructureVillage(position) is { } village) return VillageFaction(GetIndex(village));
        return _apeConstructionSites.TryGetValue(tile, out var owner) ? VillageFaction(owner) : SettlementFaction.None;
    }

    public SettlementFaction GetSettlementMemberFaction(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index)) return SettlementFaction.None;
        if (GetWolfDenWarHome(id) is not null) return _species[index] is CritterSpecies.Wolf?SettlementFaction.Wolf:SettlementFaction.Predator;
        if (GetVampireLairHome(id) is not null) return SettlementFaction.Vampire;
        if (_species[index] is CritterSpecies.Vampire) return SettlementFaction.None;
        if (IsLichUndead(_species[index]))
            return SettlementFaction.Necropolis;
        if (GetApeHomeVillage(id) is not { } village || !IsWarVillage(GetIndex(village))) return SettlementFaction.None;
        if (HasUnresolvedCulturalRevolution(GetIndex(village)) &&
            _apeWars.TryGetValue(GetIndex(village), out var revolution) &&
            !CivilWarCulturalArmy(revolution).Contains(id.Value) &&
            _species[index] is not (CritterSpecies.ApeLudditePriest or CritterSpecies.ApeBishop or
                CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeRoyalGuard) &&
            !IsApeBaron(_critterIds[index])) return SettlementFaction.Village;
        if (_apeWars.TryGetValue(GetIndex(village), out var war) && war.CivilWar &&
            (war.AttackingWarriors.Contains(id.Value) || war.DefendingWarriors.Contains(id.Value)) &&
            !CivilWarCulturalArmy(war).Contains(id.Value))
            return SettlementFaction.Village;
        return VillageFaction(GetIndex(village), neutralDuringRevolution: false);
    }

    public GridPosition? GetSettlementMemberHome(CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index)) return null;
        if (GetWolfDenWarHome(id) is { } den) return den;
        if (GetVampireLairHome(id) is { } lair) return lair;
        if (_species[index] is CritterSpecies.Vampire) return null;
        if (GetNecropolisPopulationHome(id) is { } necropolis) return necropolis;
        if (IsLichUndead(_species[index])) return null;
        return GetApeHomeVillage(id) is { } village && IsWarVillage(GetIndex(village)) ? village : null;
    }

    /// <summary>Counts exactly the members highlighted for this settlement, excluding allied settlements.</summary>
    public int GetSettlementPopulation(GridPosition owner)
    {
        var count = 0;
        for (var index = 0; index < _count; index++)
            if (GetSettlementMemberHome(_critterIds[index]) == owner) count++;
        return count;
    }

    /// <summary>Identifies the settlement of a hovered member, including members away from home.</summary>
    public GridPosition? GetSettlementHoverOwner(GridPosition position)
    {
        if (!Contains(position)) return null;
        if (GetPredatorCullName(position) is not null) return position;
        if (HasVampireLair(position)) return position;
        if (TryGetCritterAt(position, out var member) && GetSettlementMemberHome(member.Id) is { } home) return home;
        return GetSettlementTerritoryOwner(position);
    }

    /// <summary>Building footprints and their immediate one-tile perimeter; footprints win overlaps.</summary>
    public SettlementFaction GetSettlementTerritoryFaction(GridPosition position)
    {
        if (GetSettlementTerritoryOwner(position) is not { } settlement) return SettlementFaction.None;
        var owner = GetIndex(settlement);
        return _vampireLairs.Contains(owner) ? SettlementFaction.Vampire :
            _necropolisOwners.ContainsKey(owner) ? SettlementFaction.Necropolis : VillageFaction(owner);
    }

    /// <summary>Marks edges against unclaimed land or a different settlement, even within one culture.</summary>
    public RiverConnection GetSettlementTerritoryEdges(GridPosition position)
    {
        if (GetSettlementTerritoryOwner(position) is not { } owner) return RiverConnection.None;
        var edges = RiverConnection.None;
        Check(new(0, -1), RiverConnection.North);
        Check(new(1, 0), RiverConnection.East);
        Check(new(0, 1), RiverConnection.South);
        Check(new(-1, 0), RiverConnection.West);
        return edges;

        void Check(GridPosition direction, RiverConnection edge)
        {
            var neighbor = OffsetTile(position, direction);
            if (!Contains(neighbor) || GetSettlementTerritoryOwner(neighbor) != owner) edges |= edge;
        }
    }

    /// <summary>Returns the owning settlement center for a building or its perimeter.</summary>
    public GridPosition? GetSettlementTerritoryOwner(GridPosition position)
    {
        if (!Contains(position)) return null;
        // Atmospheric grids have no ground territory to rasterize. Keep direct
        // building ownership available without allocating a terrain-sized map.
        if (IsGasGiant) return GetApeStructureVillage(position);
        if (_terrain[GetIndex(position)] is Terrain.MegaWall) return null;
        if (_settlementTerritoryOwners is null || _settlementMapRevision != TransportRevision)
            RebuildSettlementTerritory();
        var owner = _settlementTerritoryOwners![GetIndex(position)];
        return owner < 0 ? null : GetPosition(owner);
    }

    private void RebuildSettlementTerritory()
    {
        _settlementMapRevision = TransportRevision;
        _settlementTerritoryOwners ??= new int[_terrain.Length];
        Array.Fill(_settlementTerritoryOwners, -1);
        var buildings = new List<int>();
        foreach (var tile in _apeStructures.Keys.Concat(_apeConstructionSites.Keys).Concat(_necropolisOwners.Keys)
            .Concat(_vampireLairs).Distinct().Order())
        {
            if (_terrain[tile] is Terrain.MegaWall ||
                _apeStructures.TryGetValue(tile, out var kind) && kind is ApeStructureKind.Ruin) continue;
            var owner = _vampireLairs.Contains(tile) || _necropolisOwners.ContainsKey(tile) ? tile :
                GetApeStructureVillage(GetPosition(tile)) is { } village ? GetIndex(village) :
                _apeConstructionSites.GetValueOrDefault(tile, -1);
            if (owner < 0) continue;
            _settlementTerritoryOwners[tile] = owner;
            buildings.Add(tile);
        }
        var claimed = buildings.ToHashSet();
        // Lair perimeters win shared perimeter tiles, while every building keeps its footprint.
        foreach (var tile in buildings.OrderByDescending(tile => _vampireLairs.Contains(tile)))
        {
            foreach (var direction in MovementDirections)
            {
                var next = OffsetTile(GetPosition(tile), direction);
                if (!Contains(next)) continue;
                var neighbor = GetIndex(next);
                if (_terrain[neighbor] is Terrain.MegaWall || _settlementTerritoryOwners[neighbor] >= 0) continue;
                _settlementTerritoryOwners[neighbor] = _settlementTerritoryOwners[tile];
                claimed.Add(neighbor);
            }
        }
        var contacts = new HashSet<(int First, int Second)>();
        foreach (var tile in claimed)
        {
            var owner = _settlementTerritoryOwners[tile];
            if (owner < 0 || !IsWarVillage(owner)) continue;
            foreach (var direction in MovementDirections)
            {
                var neighbor = OffsetTile(GetPosition(tile), direction);
                if (!Contains(neighbor)) continue;
                var other = _settlementTerritoryOwners[GetIndex(neighbor)];
                if (other >= 0 && other != owner && IsWarVillage(other))
                    contacts.Add((Math.Min(owner, other), Math.Max(owner, other)));
            }
        }
        _settlementBorderContacts.Clear();
        _settlementBorderContacts.AddRange(contacts.OrderBy(pair => pair.First).ThenBy(pair => pair.Second));
    }
}
