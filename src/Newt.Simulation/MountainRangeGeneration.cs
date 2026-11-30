namespace Newt.Simulation;

public static partial class WorldGenerator
{
    internal static void SharpenMountainRanges(SimulationWorld world)
    {
        // Read an immutable height field so shaping never depends on traversal order.
        var heights = new float[world.Width * world.Height];
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            heights[y * world.Width + x] = world.GetElevation(new(x, y));

        GridPosition[] axes = [new(1, 0), new(0, 1), new(1, 1), new(1, -1)];
        var mountains = new bool[heights.Length];
        var depth = new int[heights.Length];
        var crestDistance = new int[heights.Length];
        Array.Fill(crestDistance, int.MaxValue);
        var pending = new Queue<int>();
        for (var i = 0; i < heights.Length; i++)
            mountains[i] = heights[i] > TerrainClassifier.MountainElevationThreshold && !IsWall(new(i % world.Width, i / world.Width));
        for (var i = 0; i < heights.Length; i++)
            if (mountains[i] && axes.Take(2).Any(axis => !IsMountainNeighbor(i, axis) || !IsMountainNeighbor(i, new(-axis.X, -axis.Y))))
            {
                depth[i] = 1;
                pending.Enqueue(i);
            }
        while (pending.TryDequeue(out var current))
            foreach (var neighbor in Neighbors(current))
                if (depth[neighbor] == 0)
                {
                    depth[neighbor] = depth[current] + 1;
                    pending.Enqueue(neighbor);
                }
        // Leave the already compact ranges intact. Only broad mountain masses need narrowing.
        var visited = new bool[heights.Length];
        var reshape = new bool[heights.Length];
        for (var i = 0; i < heights.Length; i++)
        {
            if (!mountains[i] || visited[i]) continue;
            var component = new List<int>();
            var broad = false;
            visited[i] = true;
            pending.Enqueue(i);
            while (pending.TryDequeue(out var tile))
            {
                component.Add(tile);
                broad |= depth[tile] >= 4;
                foreach (var neighbor in Neighbors(tile))
                    if (!visited[neighbor])
                    {
                        visited[neighbor] = true;
                        pending.Enqueue(neighbor);
                    }
            }
            if (broad) foreach (var tile in component) reshape[tile] = true;
        }
        var ridgeHeights = SmoothField((float[])heights.Clone(), 3, capOriginal: false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
        {
            var tile = new GridPosition(x, y);
            var height = ridgeHeights[y * world.Width + x];
            var index = y * world.Width + x;
            if (!reshape[index]) continue;
            var crest = false;
            foreach (var axis in axes)
            {
                var first = world.OffsetTile(tile, axis);
                var second = world.OffsetTile(tile, new(-axis.X, -axis.Y));
                if (!world.Contains(first) || !world.Contains(second) || IsWall(first) || IsWall(second)) continue;
                // A crest is high across a slope, but can continue along its range.
                var firstHeight = ridgeHeights[first.Y * world.Width + first.X];
                var secondHeight = ridgeHeights[second.Y * world.Width + second.X];
                if (height >= firstHeight && height >= secondHeight &&
                    height - Math.Min(firstHeight, secondHeight) > 0.002f)
                {
                    crest = true;
                    break;
                }
            }
            if (crest)
            {
                crestDistance[index] = 0;
                pending.Enqueue(index);
            }
        }

        while (pending.TryDequeue(out var current))
            foreach (var neighbor in Neighbors(current))
                if (crestDistance[neighbor] > crestDistance[current] + 1)
                {
                    crestDistance[neighbor] = crestDistance[current] + 1;
                    pending.Enqueue(neighbor);
                }
        var shaped = (float[])heights.Clone();
        for (var i = 0; i < heights.Length; i++)
        {
            if (!reshape[i]) continue;
            var excess = heights[i] - TerrainClassifier.MountainElevationThreshold;
            // A continuous rounded profile avoids terraces at integer crest distances.
            var distance = (double)crestDistance[i] / 1.6;
            var crestWeight = (float)Math.Exp(-0.5 * distance * distance);
            var foothill = 0.40f + excess * 0.08f;
            var height = foothill + (heights[i] - foothill) * crestWeight;
            var blend = (float)Smooth(Math.Clamp(excess / 0.08f, 0, 1));
            shaped[i] = Math.Min(heights[i], heights[i] + (height - heights[i]) * blend);
        }

        // Round off jagged ridge junctions and peaks, reading a separate field each pass.
        shaped = SmoothField(shaped, 3, capOriginal: true);
        for (var i = 0; i < heights.Length; i++)
            if (reshape[i]) world.SetElevation(new(i % world.Width, i / world.Width), shaped[i]);

        float[] SmoothField(float[] field, int passes, bool capOriginal)
        {
            var smoothed = (float[])field.Clone();
            for (var pass = 0; pass < passes; pass++)
            {
                for (var i = 0; i < heights.Length; i++)
                {
                    if (!reshape[i]) continue;
                    var tile = new GridPosition(i % world.Width, i / world.Width);
                    var total = field[i] * 4;
                    var weights = 4;
                    foreach (var direction in ChainDirections)
                    {
                        var neighbor = world.OffsetTile(tile, direction);
                        if (!world.Contains(neighbor) || IsWall(neighbor)) continue;
                        var weight = direction.X == 0 || direction.Y == 0 ? 2 : 1;
                        total += field[neighbor.Y * world.Width + neighbor.X] * weight;
                        weights += weight;
                    }
                    smoothed[i] = capOriginal ? Math.Min(heights[i], total / weights) : total / weights;
                }
                (field, smoothed) = (smoothed, field);
            }
            return field;
        }

        bool IsMountainNeighbor(int index, GridPosition direction)
        {
            var tile = world.OffsetTile(new(index % world.Width, index / world.Width), direction);
            return world.Contains(tile) && mountains[tile.Y * world.Width + tile.X];
        }

        IEnumerable<int> Neighbors(int index)
        {
            foreach (var direction in ChainDirections)
            {
                var tile = world.OffsetTile(new(index % world.Width, index / world.Width), direction);
                if (world.Contains(tile) && mountains[tile.Y * world.Width + tile.X]) yield return tile.Y * world.Width + tile.X;
            }
        }

        bool IsWall(GridPosition tile) => world.Body == WorldBody.Nexus ? NexusLayout.IsWall(world, tile)
            : world.IsRingHabitat && (tile.Y == 0 || tile.Y == world.Height - 1);
    }
}
