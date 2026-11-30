namespace Newt.Simulation;

public static partial class WorldGenerator
{
    internal static void AddSecondaryLandmassRanges(SimulationWorld world, bool pangaea = false)
    {
        var count = world.Width * world.Height;
        var land = new bool[count];
        var seen = new bool[count];
        var coastDistance = new int[count];
        var relief = new float[count];
        var components = new List<List<int>>();
        var pending = new Queue<int>();
        GridPosition[] cardinal = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];
        for (var i = 0; i < count; i++)
        {
            var tile = Position(i);
            land[i] = world.GetElevation(tile) > Math.Max(0, world.SeaLevel) &&
                (world.Body != WorldBody.Nexus || !NexusLayout.IsWall(world, tile)) &&
                (!world.IsRingHabitat || tile.Y > 0 && tile.Y < world.Height - 1);
        }
        for (var i = 0; i < count; i++)
        {
            if (!land[i] || seen[i]) continue;
            var component = new List<int>();
            pending.Enqueue(i);
            seen[i] = true;
            while (pending.TryDequeue(out var current))
            {
                component.Add(current);
                foreach (var next in Neighbors(current, cardinal))
                    if (!seen[next])
                    {
                        seen[next] = true;
                        pending.Enqueue(next);
                    }
            }
            components.Add(component);
        }
        if (components.Count < 2) return;
        var main = components.MaxBy(component => component.Count)!;
        foreach (var component in components)
        {
            if (ReferenceEquals(component, main) || component.Count < 32 ||
                component.Count(tile => world.GetElevation(Position(tile)) > TerrainClassifier.MountainElevationThreshold)
                    >= Math.Max(2, component.Count / (pangaea ? 12 : 40))) continue;
            foreach (var tile in component)
                if (Neighbors(tile, cardinal).Count() < 4)
                {
                    coastDistance[tile] = 1;
                    pending.Enqueue(tile);
                }
            while (pending.TryDequeue(out var current))
                foreach (var next in Neighbors(current, cardinal))
                    if (coastDistance[next] == 0)
                    {
                        coastDistance[next] = coastDistance[current] + 1;
                        pending.Enqueue(next);
                    }
            var rangeCount = pangaea ? Math.Clamp((component.Count + 399) / 400, 1, 6) : 1;
            for (var range = 0; range < rangeCount; range++)
            {
                var candidatesForStart = component.Where(tile => coastDistance[tile] >= 3 &&
                    relief[tile] < 0.04f && (!pangaea || world.GetElevation(Position(tile)) <= TerrainClassifier.MountainElevationThreshold))
                    .OrderByDescending(tile => pangaea ? Math.Min(coastDistance[tile], 5) : coastDistance[tile])
                    .ThenBy(tile => HashNoise(world.Seed ^ 0xB05F1A47UL ^ (ulong)range, Position(tile).X, Position(tile).Y)).ToArray();
                if (candidatesForStart.Length == 0) break;
                var start = candidatesForStart[0];
                var length = Math.Clamp((int)(Math.Sqrt(component.Count) * 0.55), 3, 14);
                var path = new List<int> { start };
                var random = new GeneratorRandom(world.Seed ^ unchecked((ulong)(start + 1) * 0x9E3779B97F4A7C15UL));
                var headingIndex = random.NextInt(ChainDirections.Length);
                for (var step = 1; step < length; step++)
                {
                    var current = path[^1];
                    if (step % 2 == 0)
                        headingIndex = Mod(headingIndex + (random.NextInt(2) == 0 ? -1 : 1), ChainDirections.Length);
                    var heading = ChainDirections[headingIndex];
                    var candidates = ChainDirections.Select(direction =>
                        (Direction: direction, Tile: world.OffsetTile(Position(current), direction)))
                        .Where(candidate => world.Contains(candidate.Tile))
                        .Select(candidate => (candidate.Direction, Tile: candidate.Tile.Y * world.Width + candidate.Tile.X))
                        .Where(candidate => land[candidate.Tile] && coastDistance[candidate.Tile] >= 3 && !path.Contains(candidate.Tile))
                        .Select(candidate => (candidate.Direction, candidate.Tile, Score:
                            (candidate.Direction.X * heading.X + candidate.Direction.Y * heading.Y) /
                            Math.Sqrt((candidate.Direction.X * candidate.Direction.X + candidate.Direction.Y * candidate.Direction.Y) *
                                (heading.X * heading.X + heading.Y * heading.Y)) * 3 +
                            Math.Min(coastDistance[candidate.Tile], 5) * 0.35 +
                            HashNoise(world.Seed ^ (ulong)step, Position(candidate.Tile).X, Position(candidate.Tile).Y) * 0.6))
                        .OrderByDescending(candidate => candidate.Score).ToArray();
                    if (candidates.Length == 0) break;
                    path.Add(candidates[0].Tile);
                }
                // Match mainland geology with overlapping irregular shields, rather than
                // extruding an equal-height strip along every cell of the path.
                for (var step = 0; step < path.Count; step += 3)
                {
                    var center = Position(path[step]);
                    var radiusX = random.NextDouble(3.0, 5.2);
                    var radiusY = random.NextDouble(2.2, 4.2);
                    var angle = random.NextDouble(0, Math.Tau);
                    var strength = random.NextDouble(0.40, 0.60);
                    var extent = (int)Math.Ceiling(Math.Max(radiusX, radiusY));
                    for (var dy = -extent; dy <= extent; dy++)
                    for (var dx = -extent; dx <= extent; dx++)
                    {
                        var tile = world.OffsetTile(center, new(dx, dy));
                        if (!world.Contains(tile)) continue;
                        var index = tile.Y * world.Width + tile.X;
                        if (!land[index] || coastDistance[index] < 2) continue;
                        var across = (dx * Math.Cos(angle) + dy * Math.Sin(angle)) / radiusX;
                        var along = (-dx * Math.Sin(angle) + dy * Math.Cos(angle)) / radiusY;
                        var noise = GlobeNoise(new System.Numerics.Vector3(tile.X / 3.5f, tile.Y / 3.5f, 0), world.Seed);
                        var distance = across * across + along * along + noise * 0.14;
                        if (distance >= 1) continue;
                        var influence = Math.Clamp(1 - distance, 0, 1);
                        relief[index] += (float)(influence * influence * strength + Math.Pow(influence, 6) * strength * 0.45);
                    }
                }
            }
            foreach (var current in component)
            {
                var coastFade = (float)Smooth(Math.Clamp((coastDistance[current] - 1) / 3.0, 0, 1));
                if (relief[current] <= 0 || coastFade <= 0) continue;
                var tile = Position(current);
                world.SetElevation(tile, world.GetElevation(tile) + relief[current] * coastFade);
            }
        }

        GridPosition Position(int index) => new(index % world.Width, index / world.Width);
        IEnumerable<int> Neighbors(int index, GridPosition[] directions)
        {
            foreach (var direction in directions)
            {
                var tile = world.OffsetTile(Position(index), direction);
                if (world.Contains(tile) && land[tile.Y * world.Width + tile.X]) yield return tile.Y * world.Width + tile.X;
            }
        }
    }
}
