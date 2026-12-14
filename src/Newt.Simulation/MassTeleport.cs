namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    /// <summary>Claims a teleport front once for the separately controlled player.</summary>
    public bool TryConsumePlayerTeleportWave(GridPosition tile, out ImpactWaveSnapshot snapshot)
    {
        snapshot = default;
        if (!Contains(tile)) return false;
        foreach (var wave in _impactWaves)
        {
            if (wave.PlayerTeleported || wave.Kind is not (WaveKind.Banish or WaveKind.MassTeleport)) continue;
            var front = new ImpactWaveSnapshot(wave.Center,wave.CurrentRadius,wave.MaximumRadius,wave.Magnitude,wave.Kind);
            if (!Impacts.IsOnShockFront(this,tile,front)) continue;
            wave.PlayerTeleported = true;
            snapshot = front;
            return true;
        }
        return false;
    }

    public event Action<GridPosition>? CritterTeleported;
    /// <summary>Starts a harmless expanding teleport pulse, leaving stone on touched tiles.</summary>
    public bool CreateMassTeleport(GridPosition center, float magnitude)
    {
        if (!Contains(center) || !float.IsFinite(magnitude)) return false;
        var radius = 1 + 20 * Math.Clamp(magnitude, 0, 1);
        var wave = new ImpactWaveActivity(center, radius, 0.35f, magnitude, WaveKind.MassTeleport)
        {
            PlanetoidFront = []
        };
        // The same surface distance drives both the effect and its gameplay,
        // including wrapping and the seams of a planetoid atlas.
        foreach(var tile in SpellCandidateTiles(center,radius))
        {
            var position = GetPosition(tile);
            if (!Contains(position)) continue;
            var distance = Impacts.DistortedDistance(this, center, position);
            if (distance <= radius + Impacts.ShockFrontThickness) wave.PlanetoidFront.Add((position, distance));
        }
        wave.PlanetoidFront.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        _impactWaves.Add(wave);
        AdvanceMassTeleportWave(wave);
        return true;
    }

    internal void AdvanceMassTeleportWave(ImpactWaveActivity wave)
    {
        var front = wave.PlanetoidFront!;
        var previouslyReached = wave.NextPlanetoidTile;
        while (wave.NextPlanetoidTile < front.Count &&
            front[wave.NextPlanetoidTile].Distance <= wave.CurrentRadius + Impacts.ShockFrontThickness)
            TouchTile(front[wave.NextPlanetoidTile++].Position);

        // A critter can walk onto a tile after its leading edge was processed.
        // Keep checking the whole visible ring until its trailing edge passes.
        for (var i = previouslyReached - 1; i >= 0 &&
            front[i].Distance >= wave.CurrentRadius - Impacts.ShockFrontThickness; i--)
            TouchTile(front[i].Position);

        void TouchTile(GridPosition position)
        {
            var tile = GetIndex(position);
            SetSurfaceCover(position, SurfaceCover.Stone, Tick + Volcanism.BaseStoneLifetimeTicks);
            var index = _occupancy[tile];
            if (index >= 0) TeleportTouched(index);
            if (_sandwormTiles.TryGetValue(tile, out var wormId))
                TeleportTouched(_critterIndicesById[wormId]);
        }

        void TeleportTouched(int index)
        {
            if (wave.TeleportedCritters.Add(_critterIds[index].Value)) TryMassTeleportCritter(index, wave);
        }
    }

    private bool TryMassTeleportCritter(int index, ImpactWaveActivity wave)
    {
        var id = _critterIds[index].Value;
        // Random probes make ordinary arrivals cheap; a final complete search
        // still finds a valid destination for rare habitats in a crowded world.
        for (var attempt = 0; attempt < 128; attempt++)
            if (TryArrival(NextInt(IsGasGiant?Width*Height:_terrain.Length), avoidPulse: true)) return true;
        var start = NextInt(IsGasGiant?Width*Height:_terrain.Length);
        for (var offset = 0; offset < _terrain.Length; offset++)
            if (TryArrival((start + offset) % _terrain.Length, avoidPulse: true)) return true;
        // A small isolated habitat may lie wholly inside the pulse.
        // Still relocate within it if no safe arrival outside the pulse exists.
        for (var attempt = 0; attempt < 128; attempt++)
            if (TryArrival(NextInt(IsGasGiant?Width*Height:_terrain.Length), avoidPulse: false)) return true;
        for (var offset = 0; offset < _terrain.Length; offset++)
            if (TryArrival((start + offset) % _terrain.Length, avoidPulse: false)) return true;
        return false;

        bool TryArrival(int tile, bool avoidPulse)
        {
            var destination = GetPosition(tile);
            if (!Contains(destination) || _occupancy[tile] >= 0 || _sandwormTiles.ContainsKey(tile) ||
                _teleporters.Contains(tile) || !CanCritterOccupyTile(index, tile)) return false;
            if (avoidPulse && Impacts.DistortedDistance(this, wave.Center, destination) <=
                wave.MaximumRadius + Impacts.ShockFrontThickness) return false;
            if (_sandworms.TryGetValue(id, out var worm))
            {
                var relocated = new List<int> { tile };
                for (var segment = 1; segment < worm.Tiles.Count; segment++)
                {
                    var oldPrevious = GetPosition(worm.Tiles[segment - 1]);
                    var oldCurrent = GetPosition(worm.Tiles[segment]);
                    var found = false;
                    foreach (var direction in CardinalDirections)
                    {
                        if (OffsetSandwormTile(oldPrevious, direction) != oldCurrent) continue;
                        var next = OffsetSandwormTile(GetPosition(relocated[^1]), direction);
                        if (!IsSandwormHabitat(next)) return false;
                        if (avoidPulse && Impacts.DistortedDistance(this, wave.Center, next) <=
                            wave.MaximumRadius + Impacts.ShockFrontThickness) return false;
                        var nextTile = GetIndex(next);
                        if (_occupancy[nextTile] >= 0 || _sandwormTiles.ContainsKey(nextTile) ||
                            relocated.Contains(nextTile)) return false;
                        relocated.Add(nextTile);
                        found = true;
                        break;
                    }
                    if (!found) return false;
                }
                if (!IsSandwormHabitat(destination)) return false;
                foreach (var old in worm.Tiles) _sandwormTiles.Remove(old);
                worm.Tiles.Clear();
                worm.Tiles.AddRange(relocated);
                foreach (var next in relocated) _sandwormTiles[next] = id;
            }
            _occupancy[GetIndex(_positions[index])] = -1;
            _occupancy[tile] = index;
            _positions[index] = destination;
            _preyTargets[index] = -1;
            CritterTeleported?.Invoke(destination);
            return true;
        }
    }
}
