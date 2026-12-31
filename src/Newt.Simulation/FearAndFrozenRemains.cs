namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int FearDurationTicks = 60 * TicksPerSecond;
    private readonly Dictionary<int, long> _fearUntil = [];
    private readonly Dictionary<int, CritterSnapshot> _frozenRemains = [];
    private bool _advancingFearMovement;
    public IEnumerable<CritterSnapshot> FrozenCritterRemains => _frozenRemains.Values
        .Where(remains => CanSupportFrozenRemains(remains.Position));
    public bool HasFrozenCritterRemains(GridPosition position)=>!IsGasGiant &&
        _frozenRemains.ContainsKey(GetIndex(position)) && CanSupportFrozenRemains(position);
    public bool IsCritterAfraid(CritterId id) => _fearUntil.TryGetValue(id.Value, out var until) && Tick < until;

    private void FrightenCritter(int index)
    {
        var id = _critterIds[index].Value;
        _fearUntil[id] = Tick + FearDurationTicks;
        _rageUntil.Remove(id);
        _nextMovementTicks[index] = Tick + 1;
        if (!IsLivingApe(_species[index])) return;
        foreach (var war in _apeWars.Values.Distinct().ToArray())
        {
            var member = war.AttackingWarriors.Remove(id) | war.DefendingWarriors.Remove(id);
            if (!member && !war.OriginalRoles.ContainsKey(id)) continue;
            var original = war.OriginalRoles.GetValueOrDefault(id, CritterSpecies.Ape);
            war.Bombers.Remove(id); war.PlannedBombers.Remove(id);
            war.Levies.Remove(id); war.OriginalRoles.Remove(id);
            war.AttackingParticipants?.Remove(id);
            war.RecruitedAttackers.Remove(id); war.PaidRecruits.Remove(id);
            if (IsApeMilitary(_species[index]))
                ChangeWarCritterSpecies(index, IsApeMilitary(original) ? CritterSpecies.Ape : original, true, true);
        }
        _warArmyDetours.Remove(id); _postwarReturningApes.Remove(id);
        _returningWarSailors.Remove(id); _chieftainAttackTargets.Remove(id);
        _warriorPatrolTargets.Remove(id);
    }

    private void AdvanceFear()
    {
        foreach (var (id, until) in _fearUntil.ToArray())
        {
            if (Tick >= until || !_critterIndicesById.TryGetValue(id, out var index))
            { _fearUntil.Remove(id); continue; }
            if (IsCritterHeld(new(id)) || IsCritterFrozen(new(id)) || Tick < _nextMovementTicks[index]) continue;
            _nextMovementTicks[index] = Tick + Math.Clamp(GetCritterMovementIntervalTicks(index), 1, TicksPerSecond);
            var origin = _positions[index];
            var candidates = new List<int>();
            foreach (var direction in _species[index] is CritterSpecies.Sandworm ? CardinalDirections : MovementDirections)
                if (TryGetPathNeighbor(origin, direction, out var tile) && _occupancy[tile] < 0 &&
                    (IsGasGiant || CanCritterOccupyTile(index, tile)) &&
                    (!_sandworms.ContainsKey(id) || IsSandwormHabitat(GetPosition(tile)) && !_sandwormTiles.ContainsKey(tile)))
                    candidates.Add(tile);
            if (candidates.Count == 0) continue;
            var next = candidates[NextInt(candidates.Count)];
            _advancingFearMovement = true;
            try
            {
                if (_sandworms.TryGetValue(id, out var worm))
                {
                    _sandwormTiles.Remove(worm.Tiles[^1]); worm.Tiles.RemoveAt(worm.Tiles.Count - 1);
                    MoveSandwormHead(id, worm, next); worm.Tiles.Insert(0, next); _sandwormTiles[next] = id;
                }
                else MoveCritter(index, next, GetPosition(next));
            }
            finally { _advancingFearMovement = false; }
        }
    }

    private static bool CanLeaveFrozenRemains(CritterSpecies species) =>
        CritterHabitats.GetHabitat(species) is CritterHabitat.LandDweller or CritterHabitat.Flier or CritterHabitat.LandAndWaterDweller ||
        species is CritterSpecies.ApeSailor or CritterSpecies.ApeTraderSailor;

    private bool CanSupportFrozenRemains(GridPosition position)
    {
        var terrain = GetSurfaceTerrain(position);
        if (terrain is Terrain.Ice) return true;
        var water = GetSurfaceWater(position);
        if (water is SurfaceWaterKind.FreshwaterLake)
            return GetBiome(position) is Biome.Arctic or Biome.FrozenLake;
        if (water is SurfaceWaterKind.River) return false;
        return terrain is not (Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows);
    }

    private void LeaveFrozenRemains(int index)
    {
        if (IsGasGiant || IsCritterHeld(_critterIds[index]) || !CanLeaveFrozenRemains(_species[index])) return;
        var position = _positions[index];
        if (GetTemperature(position) >= ClimateSystem.FreezingThreshold) return;
        if (!CanSupportFrozenRemains(position)) return;
        // One set of remains per tile bounds memory even on lifeless frozen worlds.
        _frozenRemains[GetIndex(position)] = GetCritter(index) with
        {
            Energy = 0, CanReproduce = false, IsFrozen = true, IsFrozenRemains = true,
            IsRaging = false, IsAfraid = false, IsDamageFlashing = false,
            IsSicknessDamageFlashing = false, IsRadiationDamageFlashing = false, IsAtmosphereDamageFlashing = false,
        };
    }

    private void ThawFrozenRemains()
    {
        if (Tick % TicksPerSecond != 0) return;
        foreach (var (tile, remains) in _frozenRemains.ToArray())
            if (!CanLeaveFrozenRemains(remains.Species) || !CanSupportFrozenRemains(remains.Position) ||
                GetTemperature(remains.Position) >= ClimateSystem.FreezingThreshold)
                _frozenRemains.Remove(tile);
    }
}
