namespace Newt.Simulation;

public readonly record struct SandwormSegment(
    CritterId Worm,
    int Index,
    int Length,
    GridPosition? TowardHead,
    GridPosition? TowardTail);

public sealed partial class SimulationWorld
{
    private const int MealUnitsPerCritter = 2;
    private const int SandwormMealUnitsPerGrowth = 5 * MealUnitsPerCritter;
    private const int SandwormConversionOdds = 20;
    private const int SandwormHuntingLengthAdvantage = 5;
    private const int SandwormSplitLength = 10;
    private const int SandwormDaughterLength = 3;
    public const int SandwormUnsuitableTerrainGraceTicks=60*TicksPerSecond;
    private const int SandwormHabitatSearchBudget=256;

    private sealed class Sandworm(List<int> tiles, int mealUnits)
    {
        public List<int> Tiles { get; } = tiles;
        public int MealUnits { get; set; } = mealUnits;
        public int UnsuitableTicks;
    }

    // Only the head occupies a critter slot. Track every segment for hazards
    // and for collisions with other sandworms.
    private readonly Dictionary<int, Sandworm> _sandworms = [];
    private readonly Dictionary<int, int> _sandwormTiles = [];
    private readonly HashSet<int> _sandwormVisited = [];
    private readonly Queue<(int Tile, int FirstStep)> _sandwormSearch = [];

    public bool TryGetSandwormSegment(GridPosition position, out SandwormSegment segment)
    {
        if (_sandwormTiles.Count > 0 && Contains(position))
        {
            var tile = GetIndex(position);
            if (_sandwormTiles.TryGetValue(tile, out var id))
            {
                var tiles = _sandworms[id].Tiles;
                var index = tiles.IndexOf(tile);
                segment = new SandwormSegment(new CritterId(id), index, tiles.Count,
                    index > 0 ? GetPosition(tiles[index - 1]) : null,
                    index + 1 < tiles.Count ? GetPosition(tiles[index + 1]) : null);
                return true;
            }
        }

        segment = default;
        return false;
    }

    private bool TrySpawnSandworm(GridPosition position, out CritterId id)
    {
        id = default;
        if (!IsSandwormHabitat(position)) return false;
        var head = GetIndex(position);
        if (_occupancy[head] >= 0 || _sandwormTiles.ContainsKey(head)) return false;

        var tail = FindSandwormSpawnTail(position);
        if (tail < 0) return false;
        id = AddSandworm([head, tail]);
        return true;
    }

    private bool TryConvertDesertWorm(int index)
    {
        if(_species[index] is not CritterSpecies.EarthWorm)return false;
        var position = _positions[index];
        var head = GetIndex(position);
        if ((!IsSandwormDesertBiome(head) && !IsSandwormAridBiome(head)) || _sandwormTiles.ContainsKey(head)) return false;
        var tail = FindSandwormSpawnTail(position,requireHabitat:false);
        if (tail < 0 || NextInt(SandwormConversionOdds) != 0) return false;
        ChangeCritterSpecies(index, CritterSpecies.Sandworm, preserveEnergy: true);
        RegisterSandworm(_critterIds[index], [head, tail], mealUnits: 0);
        ScheduleSandwormMovement(_critterIds[index].Value);
        return true;
    }

    private int FindSandwormSpawnTail(GridPosition position,bool requireHabitat=true)
    {
        foreach (var direction in CardinalDirections)
        {
            var neighbor = OffsetSandwormTile(position, direction);
            if (neighbor == position || !Contains(neighbor) ||
                Body is WorldBody.Nexus && !NexusLayout.Contains(this,neighbor) ||
                _terrain[GetIndex(neighbor)] is Terrain.MegaWall ||
                requireHabitat && !IsSandwormHabitat(neighbor)) continue;
            var tail = GetIndex(neighbor);
            if (_occupancy[tail] >= 0 || _sandwormTiles.ContainsKey(tail)) continue;
            return tail;
        }
        return -1;
    }

    private CritterId AddSandworm(List<int> tiles, int mealUnits = 0)
    {
        var head = tiles[0];
        var id = AddCritterUnchecked(CritterSpecies.Sandworm, GetPosition(head), head);
        RegisterSandworm(id, tiles, mealUnits);
        ScheduleSandwormMovement(id.Value);
        return id;
    }

    private void RegisterSandworm(CritterId id, List<int> tiles, int mealUnits)
    {
        _sandworms.Add(id.Value, new Sandworm(tiles, mealUnits));
        foreach (var tile in tiles)
            _sandwormTiles.Add(tile, id.Value);
    }

    private void RemoveSandworm(int id)
    {
        if (!_sandworms.Remove(id, out var worm)) return;
        foreach (var tile in worm.Tiles)
        {
            _sandwormTiles.Remove(tile);
        }
    }

    internal void KillSandwormAt(GridPosition position)
    {
        if (_sandwormTiles.TryGetValue(GetIndex(position), out var id))
            RemoveCritter(new CritterId(id));
    }

    private GridPosition OffsetSandwormTile(GridPosition tile, GridPosition direction) =>
        Body is WorldBody.Nexus
            ? new GridPosition(tile.X + direction.X, tile.Y + direction.Y)
            : OffsetTile(tile, direction);

    private bool IsSandwormHabitat(GridPosition position)
    {
        if (!Contains(position) || Body is WorldBody.Nexus && !NexusLayout.Contains(this, position))
            return false;
        var tile = GetIndex(position);
        return (IsSandwormDesertBiome(tile) || IsSandwormAridBiome(tile)) &&
            _terrain[tile] is not (Terrain.Shallows or Terrain.Ocean or Terrain.DeepOcean or Terrain.Ice or
                Terrain.Mountain or Terrain.MegaWall) &&
            _surfaceWater[tile] is not SurfaceWaterKind.FreshwaterLake && _surfaceCovers[tile] is not SurfaceCover.Lava;
    }

    private bool IsSandwormDesertBiome(int tile)=>_biomes[tile] is Biome.Desert || LifeLevel is LifeLevel.Simple &&
        ClimateSystem.ClassifyBiome(_temperature[tile],_moisture[tile]) is Biome.Desert;

    private bool IsSandwormAridBiome(int tile)=>_biomes[tile] is Biome.Arid || LifeLevel is LifeLevel.Simple &&
        ClimateSystem.ClassifyBiome(_temperature[tile],_moisture[tile]) is Biome.Arid;

    private bool IsSandwormMovementTile(Sandworm worm,GridPosition position)
    {
        if(IsSandwormHabitat(position))return true;
        if(worm.UnsuitableTicks==0 || !Contains(position) ||
            Body is WorldBody.Nexus && !NexusLayout.Contains(this,position))return false;
        var tile=GetIndex(position);
        return _terrain[tile] is Terrain.Beach or Terrain.Plains or Terrain.Hills or Terrain.Highlands or Terrain.Lowlands or Terrain.Canyon or Terrain.Trench &&
            _surfaceWater[tile] is SurfaceWaterKind.None && _surfaceCovers[tile] is not SurfaceCover.Lava;
    }

    private void ScheduleSandwormMovement(int id)
    {
        if(_critterIndicesById.TryGetValue(id,out var index))
            _nextMovementTicks[index]=Tick+GetCritterMovementIntervalTicks(index);
    }

    private void AdvanceSandworms()
    {
        // Commit snake movement after ordinary encounters, since swallowing
        // prey can compact the critter arrays. Daughters act on a later tick.
        if (_sandworms.Count == 0) return;
        foreach (var id in _sandworms.Keys.ToArray())
        {
            if (IsCritterHeld(new CritterId(id)) || IsCritterFrozen(new(id)) || !_critterIndicesById.TryGetValue(id, out var index))
                continue;
            var worm = _sandworms[id];
            if (worm.Tiles.Exists(tile => !IsSandwormHabitat(GetPosition(tile))))
            {
                if(++worm.UnsuitableTicks>=SandwormUnsuitableTerrainGraceTicks)
                {RemoveCritterAtIndex(index);continue;}
            }
            else worm.UnsuitableTicks=0;
            if(IsCritterRaging(new(id)) || IsCritterAfraid(new(id)))continue;
            if (Tick < _nextMovementTicks[index]) continue;
            ScheduleSandwormMovement(id);
            var direct=_commandCritter.Value==id && _commandMovement is not null;
            var aimedStep=-1;
            if(direct && _commandAttack.IsValid)
            {
                var target=_commandAttack;_commandAttack=default;
                if(_critterIndicesById.TryGetValue(target.Value,out var victim) && !IsCritterHeld(target))
                    foreach(var aim in CardinalDirections)
                    {
                        var candidate=SandwormPathTile(worm,GetPosition(worm.Tiles[0]),aim,worm.Tiles[^1]);
                        if(candidate>=0 && candidate==GetIndex(_positions[victim])){aimedStep=candidate;break;}
                    }
            }
            if(direct && _commandMovement==default(GridPosition) && aimedStep<0)continue;
            var direction=_commandMovement.GetValueOrDefault();
            // Segmented worms retain cardinal, contiguous body movement.
            if(direction.X!=0)direction=new(direction.X,0);
            var step = aimedStep>=0?aimedStep:direct?SandwormPathTile(worm,GetPosition(worm.Tiles[0]),direction,worm.Tiles[^1]):FindSandwormStep(worm);
            if (step < 0)
            {
                if(direct)continue;
                var tail = GetPosition(worm.Tiles[^1]);
                if (IsSandwormMovementTile(worm,tail) &&
                    CardinalDirections.Any(direction => SandwormPathTile(worm, tail, direction, worm.Tiles[0]) >= 0))
                {
                    worm.Tiles.Reverse();
                    MoveSandwormHead(id, worm, worm.Tiles[0]);
                    ScheduleSandwormMovement(id);
                }
                continue;
            }

            MoveSandwormHead(id, worm, step);
            ScheduleSandwormMovement(id);
            if (worm.MealUnits >= SandwormMealUnitsPerGrowth && step != worm.Tiles[^1])
            {
                worm.MealUnits -= SandwormMealUnitsPerGrowth;
            }
            else
            {
                _sandwormTiles.Remove(worm.Tiles[^1]);
                worm.Tiles.RemoveAt(worm.Tiles.Count - 1);
            }
            worm.Tiles.Insert(0, step);
            _sandwormTiles.Add(step, id);
            if (worm.Tiles.Count == SandwormSplitLength)
                SplitSandworm(worm);
        }
    }

    private void MoveSandwormHead(int id, Sandworm worm, int tile)
    {
        var preyId = SandwormPreyAt(worm, tile);
        if (preyId != 0)
        {
            // One unit per segment gives a five-segment prey exactly 2.5 meals.
            worm.MealUnits += _sandworms[preyId].Tiles.Count;
            RemoveConsumedCritter(new CritterId(preyId));
        }
        var prey = _occupancy[tile];
        if (prey >= 0)
        {
            RemoveConsumedCritter(_critterIds[prey]);
            worm.MealUnits += MealUnitsPerCritter;
        }
        MoveCritter(_critterIndicesById[id], tile, GetPosition(tile), activateTeleporter: false);
    }

    private void SplitSandworm(Sandworm worm)
    {
        var tiles = worm.Tiles;
        // Keep both daughters contiguous. If a passing critter is on the
        // preferred second head tile, look for a clear spot along the tail.
        var secondHead = tiles.Count - SandwormDaughterLength;
        for (var candidate = secondHead; candidate >= SandwormDaughterLength; candidate--)
        {
            if (_occupancy[tiles[candidate]] >= 0) continue;
            secondHead = candidate;
            break;
        }

        var daughter = tiles.GetRange(secondHead, SandwormDaughterLength);
        var prey = _occupancy[daughter[0]];
        if (prey >= 0) RemoveConsumedCritter(_critterIds[prey]);
        for (var index = SandwormDaughterLength; index < tiles.Count; index++)
            _sandwormTiles.Remove(tiles[index]);
        tiles.RemoveRange(SandwormDaughterLength, tiles.Count - SandwormDaughterLength);
        worm.MealUnits = 0;
        AddSandworm(daughter, mealUnits: prey >= 0 ? MealUnitsPerCritter : 0);
    }

    private int FindSandwormStep(Sandworm worm)
    {
        var tiles = worm.Tiles;
        var head = GetPosition(tiles[0]);
        var tail = tiles[^1];
        Span<int> steps = stackalloc int[CardinalDirections.Length];
        var count = 0;
        var reverse = -1;
        foreach (var direction in CardinalDirections)
        {
            var next = SandwormPathTile(worm, head, direction, tail);
            if (next < 0 || steps[..count].Contains(next)) continue;
            if (next == tiles[1])
            {
                // A two-segment worm can step onto its vacating tail to turn
                // back down a narrow passage without flipping its trail.
                reverse = next;
                continue;
            }
            steps[count++] = next;
        }
        var patrolCount = count;
        if (reverse >= 0) steps[count++] = reverse;
        if (count == 0) return -1;

        if(worm.UnsuitableTicks>0)
        {
            // Seek nearby habitat before hunting. Bound this search while the
            // worm crosses other land, rather than scanning an entire world.
            _sandwormVisited.Clear();_sandwormSearch.Clear();
            foreach(var step in steps[..count])
            {_sandwormVisited.Add(step);_sandwormSearch.Enqueue((step,step));}
            var budget=SandwormHabitatSearchBudget;
            while(budget-->0 && _sandwormSearch.TryDequeue(out var entry))
            {
                if(IsSandwormHabitat(GetPosition(entry.Tile)))return entry.FirstStep;
                foreach(var direction in CardinalDirections)
                {
                    var next=SandwormPathTile(worm,GetPosition(entry.Tile),direction,tail);
                    if(next>=0 && _sandwormVisited.Add(next))_sandwormSearch.Enqueue((next,entry.FirstStep));
                }
            }
            return steps[NextInt(Math.Max(1,patrolCount))];
        }

        // Breadth-first search finds the nearest prey reachable through this
        // desert, even across wrapping or planetoid face boundaries.
        if (HasSandwormPrey(worm))
        {
            _sandwormVisited.Clear();
            _sandwormSearch.Clear();
            foreach (var step in steps[..count])
            {
                _sandwormVisited.Add(step);
                _sandwormSearch.Enqueue((step, step));
            }
            while (_sandwormSearch.TryDequeue(out var entry))
            {
                if (_occupancy[entry.Tile] >= 0 || SandwormPreyAt(worm, entry.Tile) != 0)
                    return entry.FirstStep;
                var position = GetPosition(entry.Tile);
                foreach (var direction in CardinalDirections)
                {
                    var next = SandwormPathTile(worm, position, direction, tail);
                    if (next >= 0 && _sandwormVisited.Add(next))
                        _sandwormSearch.Enqueue((next, entry.FirstStep));
                }
            }
        }
        return steps[NextInt(Math.Max(1, patrolCount))];
    }

    private bool HasSandwormPrey(Sandworm hunter)
    {
        if (_sandworms.Values.Any(prey => CanHuntSandworm(hunter, prey)))
            return true;
        for (var index = 0; index < _count; index++)
            if (_species[index] is not CritterSpecies.Sandworm && IsSandwormHabitat(_positions[index]))
                return true;
        return false;
    }

    private static bool CanHuntSandworm(Sandworm hunter, Sandworm prey) =>
        hunter.Tiles.Count - prey.Tiles.Count >= SandwormHuntingLengthAdvantage;

    private int SandwormPreyAt(Sandworm hunter, int tile) =>
        _sandwormTiles.TryGetValue(tile, out var id) && CanHuntSandworm(hunter, _sandworms[id]) ? id : 0;

    private int SandwormPathTile(Sandworm hunter, GridPosition position, GridPosition direction, int openTail)
    {
        var neighbor = OffsetSandwormTile(position, direction);
        if (!IsSandwormMovementTile(hunter,neighbor)) return -1;
        var tile = GetIndex(neighbor);
        return tile == openTail || !_sandwormTiles.ContainsKey(tile) || SandwormPreyAt(hunter, tile) != 0 ? tile : -1;
    }
}
