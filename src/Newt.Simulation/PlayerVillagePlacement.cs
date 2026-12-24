namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    // Uninterrupted, staffed output: show the hovered biome's rate, or a typical
    // base rate when no map tile is under the pointer. Excludes wages and bonuses.
    public double GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind kind, GridPosition? position)
    {
        var tile = position is { } p && Contains(p) ? GetIndex(p) : -1;
        if (kind is ApeStructureKind.Market) return ApeMarketIncomePerMinute;
        if (kind is ApeStructureKind.ResidentialDistrict) return ApeResidentialDistrictTax;
        if (kind is ApeStructureKind.LumberCamp)
        {
            if (tile >= 0) return 60d * TicksPerSecond * GetApeLumberHarvestYield(_biomes[tile]) / GetApeLumberProductionIntervalTicks(_biomes[tile]);
            Biome[] biomes = [Biome.Jungle, Biome.Forest, Biome.Taiga, Biome.Swamp, Biome.Bog, Biome.Grassland, Biome.Savannah];
            return biomes.Average(biome => 60d * TicksPerSecond * GetApeLumberHarvestYield(biome) / GetApeLumberProductionIntervalTicks(biome));
        }
        if (kind is not ApeStructureKind.Farm) return 0;
        if (tile < 0) return 60d * TicksPerSecond / ApeFarmFoodIntervalTicks;
        var farm = IsApeAquacultureTile(tile) ? ApeStructureKind.Aquaculture : _biomes[tile] switch
        {
            Biome.Swamp or Biome.Jungle => ApeStructureKind.RicePaddy,
            Biome.Forest => ApeStructureKind.Orchard,
            _ => ApeStructureKind.Farm,
        };
        return 60d * TicksPerSecond / GetApeFoodProductionIntervalTicks(tile, farm) *
            (farm is ApeStructureKind.Orchard ? 0.75 : 1);
    }

    public double GetPlayerBuildingBaseWoodOutputPerMinute(ApeStructureKind kind, GridPosition? position) =>
        kind is ApeStructureKind.Farm && position is { } p && Contains(p) &&
        !IsApeAquacultureTile(GetIndex(p)) && GetBiome(p) is Biome.Forest
            ? 60d * TicksPerSecond / ApeFarmFoodIntervalTicks / 4 : 0;

    public int GetApeVillageFarmCount(GridPosition village) => GetApeFoodDistrictCount(GetIndex(village));

    public IReadOnlyList<GridPosition> GetApeVillageProductionBuildings(GridPosition village)
    {
        var owner = GetIndex(village);
        return _apeAuxiliaryVillages.Where(pair => pair.Value == owner &&
                _apeStructures.TryGetValue(pair.Key, out var kind) &&
                (IsApeFoodDistrict(kind) || kind is ApeStructureKind.LumberCamp))
            .Select(pair => GetPosition(pair.Key)).ToArray();
    }

    public double GetApeVillageWoodPerMinute(GridPosition village)
    {
        var owner = GetIndex(village);
        return _apeAuxiliaryVillages.Where(pair => pair.Value == owner &&
                _apeStructures.GetValueOrDefault(pair.Key) is ApeStructureKind.LumberCamp or ApeStructureKind.Orchard &&
                IsApeStructureOperational(GetPosition(pair.Key)))
            .Sum(pair => GetApeStructureWoodProductionPerMinute(GetPosition(pair.Key)));
    }

    public double GetApeVillageFoodPerMinute(GridPosition village)
    {
        var villageTile = GetIndex(village);
        return _apeAuxiliaryVillages.Where(pair => pair.Value == villageTile &&
                _apeStructures.TryGetValue(pair.Key, out var kind) && IsApeFoodDistrict(kind) &&
                IsApeStructureOperational(GetPosition(pair.Key)))
            .Sum(pair => GetApeStructureProductionPerMinute(GetPosition(pair.Key)) ?? 0);
    }

    public double GetApeVillageExpectedFoodConsumptionPerMinute(GridPosition village)
    {
        var population = GetCachedApePopulation(GetIndex(village));
        var ape = CritterNutritions.Get(CritterSpecies.Ape);
        var dog = CritterNutritions.Get(CritterSpecies.Dog);
        return population.Residents * (60d * TicksPerSecond * ape.MetabolismCost / ape.MetabolismIntervalTicks) +
            population.Dogs * (60d * TicksPerSecond * dog.MetabolismCost / dog.MetabolismIntervalTicks);
    }

    // Player placement keeps terrain and connection rules, but bypasses progression and affordability.
    public bool TryPlaceApeBuilding(GridPosition position, ApeStructureKind kind)
    {
        if (!LifeEnabled || !Contains(position))
            return false;
        var tile = GetIndex(position);
        if (kind is ApeStructureKind.Farm)
            kind = IsApeAquacultureTile(tile) ? ApeStructureKind.Aquaculture : _biomes[tile] switch
            {
                Biome.Swamp or Biome.Jungle => ApeStructureKind.RicePaddy,
                Biome.Forest => ApeStructureKind.Orchard,
                _ => ApeStructureKind.Farm,
            };
        if (_occupancy[tile] >= 0 || _apeConstructionSites.ContainsKey(tile) || HasBlockingApeStructure(tile) ||
            _teleporters.Contains(tile) || _wolfDenCharges.ContainsKey(tile) || _necropolisOwners.ContainsKey(tile) ||
            _megaSpiderWebFood.ContainsKey(tile) || !IsValidApeAuxiliaryTile(tile, kind))
            return false;

        foreach (var village in _apeStructures.Where(pair => pair.Value is ApeStructureKind.Village &&
                !_barbarianVillageTiles.Contains(pair.Key))
            .Select(pair => pair.Key).Order().ToArray())
        {
            if (kind is ApeStructureKind.Library && ApeCultureBlocksTechnology(village)) continue;
            if (kind is ApeStructureKind.NavalDistrict && HasApeStructure(village, kind)) continue;
            if (kind is ApeStructureKind.LudditeTemple or ApeStructureKind.Castle) return false;
            if (!GetPlayerConnectedVillageTiles(village).Any(connected =>
                ArePlayerBuildingsAdjacent(connected, tile, kind)))
                continue;
            if (kind is ApeStructureKind.Market && HasApeStructure(village, kind))
                continue;
            BuildApeStructureAt(village, tile, kind);
            _apeVillageFood[village] = Math.Max(0,
                _apeVillageFood.GetValueOrDefault(village) - GetApeStructureFoodCost(kind));
            _apeVillageWood[village] = Math.Max(0,
                _apeVillageWood.GetValueOrDefault(village) - GetApeStructureWoodCost(kind));
            AddApeVillageWealth(village, -GetApeStructureWealthCost(kind));
            return true;
        }
        return false;
    }

    private HashSet<int> GetPlayerConnectedVillageTiles(int village)
    {
        var connected = new HashSet<int> { village };
        var pending = new Queue<int>();
        pending.Enqueue(village);
        while (pending.TryDequeue(out var current))
        {
            foreach (var direction in MovementDirections)
            {
                var origin = GetPosition(current);
                var neighbor = OffsetTile(origin, direction);
                if (!Contains(neighbor))
                    continue;
                var tile = GetIndex(neighbor);
                if (!connected.Contains(tile) && _apeAuxiliaryVillages.TryGetValue(tile, out var owner) &&
                    owner == village && _apeStructures.TryGetValue(tile, out var kind) &&
                    kind is not ApeStructureKind.Ruin && ArePlayerBuildingsAdjacent(current, tile, kind))
                {
                    connected.Add(tile);
                    pending.Enqueue(tile);
                }
            }
        }
        return connected;
    }

    private bool ArePlayerBuildingsAdjacent(int existing, int candidate, ApeStructureKind kind)
        => ArePathNeighbors(existing, candidate);
}
