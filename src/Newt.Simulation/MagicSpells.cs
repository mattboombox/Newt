namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int RageDurationTicks = 120 * TicksPerSecond;
    public const int FreezeDurationTicks = 60 * TicksPerSecond;
    private const int FreezeRecoveryTicks = 30 * TicksPerSecond;
    private readonly Dictionary<int, long> _rageUntil = [];
    private readonly Dictionary<int, long> _magicColdTiles = [];
    private readonly HashSet<int> _frozenCritters = [];
    private readonly HashSet<int> _spellRaisedUndead = [];
    private readonly Dictionary<int, CritterSpecies> _undeadBeastOrigins = [];
    private bool _advancingRageMovement;
    private readonly Dictionary<(CritterSpecies Species, int Length), (long Tick, long Terrain, long Climate, int Count)> _blockedBanishArrivals = [];
    private readonly HashSet<int> _pendingBanishArrivals = [];
    public IReadOnlyList<GridPosition> ConsumeBanishArrivals()
    {
        var positions = _pendingBanishArrivals.Where(id => _critterIndicesById.ContainsKey(id))
            .Select(id => _positions[_critterIndicesById[id]]).ToArray();
        _pendingBanishArrivals.Clear();
        return positions;
    }
    public Func<CritterId, bool>? MagicBanishHandler { get; set; }
    public bool IsCritterRaging(CritterId id) => _rageUntil.TryGetValue(id.Value, out var until) && Tick < until;
    public bool IsCritterFrozen(CritterId id) => _frozenCritters.Contains(id.Value);
    public IEnumerable<CritterSnapshot> MagicAffectedCritters => _rageUntil.Keys.Concat(_fearUntil.Keys).Concat(_frozenCritters).Distinct()
        .Where(id => _critterIndicesById.ContainsKey(id)).Select(id => GetCritter(_critterIndicesById[id])).Concat(FrozenCritterRemains);
    public static bool IsMagicWave(WaveKind kind) => kind is WaveKind.RaiseUndead or WaveKind.Banish or WaveKind.Rage or WaveKind.Resurrect or WaveKind.FlashFreeze or WaveKind.Cure or WaveKind.VanquishUndead or WaveKind.Fear;

    public bool CastMagicSpell(GridPosition center, WaveKind kind, float magnitude)
    {
        if (!Contains(center) || !IsMagicWave(kind) || !float.IsFinite(magnitude)) return false;
        var wave = new ImpactWaveActivity(center, 1 + 20 * Math.Clamp(magnitude, 0, 1), 0.35f, magnitude, kind) { PlanetoidFront = [] };
        foreach(var tile in SpellCandidateTiles(center,wave.MaximumRadius))
        {
            var position = GetPosition(tile);
            if (!Contains(position) || GetTerrain(position) is Terrain.MegaWall) continue;
            var distance = Impacts.DistortedDistance(this, center, position);
            if (distance <= wave.MaximumRadius + Impacts.ShockFrontThickness) wave.PlanetoidFront.Add((position, distance));
        }
        wave.PlanetoidFront.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        _impactWaves.Add(wave);
        AdvanceMagicWave(wave);
        return true;
    }

    internal void AdvanceMagicWave(ImpactWaveActivity wave)
    {
        var front = wave.PlanetoidFront!;
        while (wave.NextPlanetoidTile < front.Count && front[wave.NextPlanetoidTile].Distance <= wave.CurrentRadius + Impacts.ShockFrontThickness)
            Touch(front[wave.NextPlanetoidTile++].Position);
        // Catch creatures walking into the trailing edge without reapplying terrain.
        for (var i = wave.NextPlanetoidTile - 1; i >= 0 && front[i].Distance >= wave.CurrentRadius - Impacts.ShockFrontThickness; i--)
            AffectCritter(front[i].Position);

        void Touch(GridPosition position)
        {
            if (wave.Kind is WaveKind.RaiseUndead) RaiseSpellUndead(position);
            if (wave.Kind is WaveKind.Resurrect)
            {
                if (GetSurfaceCover(position) is SurfaceCover.Stone) SetSurfaceCover(position, SurfaceCover.None, 0);
                if (_apeStructures.GetValueOrDefault(GetIndex(position)) is ApeStructureKind.Ruin && !IsOccupied(position) &&
                    LifeEnabled && _count < _species.Length && CanLiveOn(CritterSpecies.Ape, GetIndex(position)))
                {
                    RemoveApeStructureAt(position);
                    AddCritter(CritterSpecies.Ape, position);
                }
            }
            if (wave.Kind is WaveKind.FlashFreeze)
            {
                _magicColdTiles[GetIndex(position)] = Tick + FreezeDurationTicks;
                RefreshMagicClimate(position);
            }
            AffectCritter(position);
            if (wave.Kind is WaveKind.Banish) SetSurfaceCover(position, SurfaceCover.Stone, Tick + Volcanism.BaseStoneLifetimeTicks);
        }
        void AffectCritter(GridPosition position)
        {
            var tile = GetIndex(position);
            var index = _occupancy[tile];
            if (index < 0 && _sandwormTiles.TryGetValue(tile, out var worm)) _critterIndicesById.TryGetValue(worm, out index);
            if (index < 0) return;
            var id = _critterIds[index];
            if (!wave.TeleportedCritters.Add(id.Value) || IsCritterHeld(id)) return;
            switch (wave.Kind)
            {
                case WaveKind.Banish: MagicBanishHandler?.Invoke(id); break;
                case WaveKind.Fear: FrightenCritter(index); break;
                case WaveKind.Rage when GetCritterCombatDamage(id) >= 1:
                    _fearUntil.Remove(id.Value);
                    _rageUntil[id.Value] = Tick + RageDurationTicks;
                    _nextMovementTicks[index] = Tick + 1;
                    break;
                case WaveKind.Resurrect: ResurrectSpellCritter(index); break;
                case WaveKind.Cure:
                    _plagues.Remove(id.Value);
                    _plagueImmunityRemainders.Remove(id.Value);
                    ResurrectSpellCritter(index, cureVampire: true);
                    break;
                case WaveKind.VanquishUndead when IsVanquishableUndead(_species[index]):
                    // Bypass reanimation: banished undead cannot promote or rise again.
                    RemoveCritterAtIndex(index);
                    break;
                case WaveKind.FlashFreeze:
                    _frozenCritters.Add(id.Value);
                    break;
            }
        }
    }

    private void RaiseSpellUndead(GridPosition position)
    {
        var tile = GetIndex(position);
        if (!LifeEnabled || _count >= _species.Length || _apeStructures.GetValueOrDefault(tile) is not ApeStructureKind.Ruin ||
            _occupancy[tile] >= 0 || !CanLiveOn(CritterSpecies.UndeadApe, tile)) return;
        var species = NextInt(4) switch { 0 => CritterSpecies.UndeadApe, 1 => CritterSpecies.UndeadDog, 2 => CritterSpecies.UndeadWarrior, _ => CritterSpecies.UndeadBeast };
        RemoveApeStructureAt(position);
        var id = AddCritter(species, position);
        _spellRaisedUndead.Add(id.Value);
    }

    private static bool IsVanquishableUndead(CritterSpecies species) => species is
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolf or
        CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast or
        CritterSpecies.Vampire or CritterSpecies.Lich;

    private void ResurrectSpellCritter(int index, bool cureVampire = false)
    {
        var id = _critterIds[index].Value;
        CritterSpecies? living = _species[index] switch
        {
            CritterSpecies.UndeadApe or CritterSpecies.UndeadWarrior => CritterSpecies.Ape,
            CritterSpecies.Vampire when cureVampire => CritterSpecies.Ape,
            CritterSpecies.UndeadDog => CritterSpecies.Dog,
            CritterSpecies.UndeadWolf or CritterSpecies.UndeadWolfDog => CritterSpecies.Wolf,
            CritterSpecies.UndeadBeast => _undeadBeastOrigins.GetValueOrDefault(id, CritterSpecies.Wolf),
            _ => null,
        };
        if (living is not { } species) return;
        RemoveLichArmyOwner(id);
        DetachNecropolisWarrior(id);
        _plagues.Remove(id); _plagueImmunityRemainders.Remove(id);
        _spellRaisedUndead.Remove(id); _undeadBeastOrigins.Remove(id);
        ChangeCritterSpecies(index, species, preserveEnergy: false);
    }

    private float MagicTemperature(int tile, float baseline)
    {
        if (!_magicColdTiles.TryGetValue(tile, out var until)) return baseline;
        return baseline * Math.Clamp((Tick - until) / (float)FreezeRecoveryTicks, 0, 1);
    }
    private void RefreshMagicClimate(GridPosition position)
    {
        ClimateRevision++;
        if(IsGasGiant)return;
        TerrainClassifier.RefreshImpactLandform(this, position);
        ClimateSystem.RebuildBiomeAt(this, position);
        TerrainGeometryChanged?.Invoke(position);
    }

    private void AdvanceMagicEffects()
    {
        ThawFrozenRemains();
        AdvanceFear();
        foreach (var id in _frozenCritters.ToArray())
        {
            if (!_critterIndicesById.TryGetValue(id, out var index)) { _frozenCritters.Remove(id); continue; }
            if (GetTemperature(_positions[index]) < ClimateSystem.FreezingThreshold) continue;
            _frozenCritters.Remove(id);
            RemoveCritterAtIndex(index); // Thawing is lethal, including to undead.
        }
        if (Tick % TicksPerSecond == 0)
            foreach (var (tile, until) in _magicColdTiles.ToArray())
            {
                if (Tick < until) continue;
                if (Tick >= until + FreezeRecoveryTicks) _magicColdTiles.Remove(tile);
                RefreshMagicClimate(GetPosition(tile));
            }
        foreach (var (id, until) in _rageUntil.ToArray())
        {
            if (Tick >= until || !_critterIndicesById.TryGetValue(id, out var index)) { _rageUntil.Remove(id); continue; }
            if (IsCritterHeld(new(id)) || IsCritterFrozen(new(id)) || Tick < _nextMovementTicks[index]) continue;
            _nextMovementTicks[index] = Tick + Math.Clamp(GetCritterMovementIntervalTicks(index), 1, TicksPerSecond);
            _advancingRageMovement = true;
            try { AdvanceRagingCritter(index); }
            finally { _advancingRageMovement = false; }
        }
    }

    private void AdvanceRagingCritter(int index)
    {
        var origin = _positions[index];
        var nearest = -1; var distance = int.MaxValue;
        if (_count <= 1) return;
        if(IsGasGiant)
            for(var other=0;other<_count;other++)
            {
                if(other==index || IsCritterHeld(_critterIds[other]))continue;
                var candidate=WrappedManhattanDistance(origin,_positions[other]);
                if(candidate<distance){nearest=other;distance=candidate;}
            }
        for (var radius = 1; !IsGasGiant && radius <= Width / 2 + Height && nearest < 0; radius++)
        for (var dy = -radius; dy <= radius && nearest < 0; dy++)
        {
            var dx = radius - Math.Abs(dy);
            foreach (var sign in new[] { -1, 1 })
            {
                var position = OffsetTile(origin, new(dx * sign, dy));
                if (!Contains(position)) continue;
                var other = _occupancy[GetIndex(position)];
                if (other < 0 || other == index || IsCritterHeld(_critterIds[other])) continue;
                nearest = other; distance = WrappedManhattanDistance(origin, _positions[other]); break;
            }
        }
        if (nearest < 0) return;
        var target = _positions[nearest];
        foreach (var direction in MovementDirections)
            if (OffsetTile(origin, direction) == target && IsMovementDiagonalClear(origin, direction))
            {
                var attacker = _critterIds[index];
                ApplyCombatDamage(index, nearest);
                SetDamageFlash(nearest);
                if (_energy[nearest] <= 0)
                {
                    var commandMeal=RewardIndividualCommandKill(index,nearest);
                    if(!TryReanimateApe(nearest))
                    {
                        if(commandMeal)RemovePredationVictimAt(target,consumed:true);
                        else RemoveCritterAtIndex(nearest);
                    }
                }
                RemoveSpentBomber(attacker);
                return;
            }
        var best = -1;
        foreach (var direction in _species[index] is CritterSpecies.Sandworm ? CardinalDirections : MovementDirections)
        {
            if (!TryGetPathNeighbor(origin, direction, out var next) || _occupancy[next] >= 0 || !CanCritterOccupyTile(index, next)) continue;
            var candidate = WrappedManhattanDistance(GetPosition(next), target);
            if (candidate >= distance) continue;
            distance = candidate; best = next;
        }
        if (best < 0) return;
        if (_sandworms.TryGetValue(_critterIds[index].Value, out var worm))
        {
            if (!IsSandwormHabitat(GetPosition(best)) || _sandwormTiles.ContainsKey(best)) return;
            var id = _critterIds[index].Value;
            _sandwormTiles.Remove(worm.Tiles[^1]); worm.Tiles.RemoveAt(worm.Tiles.Count - 1);
            MoveSandwormHead(id, worm, best); worm.Tiles.Insert(0, best); _sandwormTiles[best] = id;
        }
        else MoveCritter(index, best, GetPosition(best));
    }

    public bool TryBanishCritterTo(SimulationWorld destination, CritterId id)
    {
        if (!_critterIndicesById.TryGetValue(id.Value, out var index) || IsCritterHeld(id) || IsCritterFrozen(id)) return false;
        if ((!destination.LifeEnabled && !(destination.IsGasGiant && _species[index] is CritterSpecies.Custodian)) || !destination.IsGasGiant && destination._count >= destination._species.Length || ReferenceEquals(this, destination)) return false;
        var key = (_species[index], _sandworms.TryGetValue(id.Value, out var worm) ? worm.Tiles.Count : 0);
        var stamp = (destination.Tick, destination._transportRevision, destination.ClimateRevision, destination._count);
        if (destination._blockedBanishArrivals.TryGetValue(key, out var blocked) && blocked == stamp) return false;
        var original = _positions[index];
        if (!TryPickUpCritter(original, out _)) return false;
        for (var probe = 0; probe < 128; probe++)
            if (TryTransferHeldCritterTo(destination, id, destination.GetPosition(NextInt(destination.IsGasGiant?destination.Width*destination.Height:destination._terrain.Length)), out var arrived))
            { destination._pendingBanishArrivals.Add(arrived.Value); return true; }
        var start = NextInt(destination.IsGasGiant?destination.Width*destination.Height:destination._terrain.Length);
        for (var offset = 0; offset < destination._terrain.Length; offset++)
            if (TryTransferHeldCritterTo(destination, id, destination.GetPosition((start + offset) % destination._terrain.Length), out var arrived))
            { destination._pendingBanishArrivals.Add(arrived.Value); return true; }
        TryPlaceHeldCritter(id, original, ignoreEnvironment: true);
        destination._blockedBanishArrivals[key] = stamp;
        return false;
    }
}
