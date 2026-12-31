using System.Numerics;

namespace Newt.Game;

// Web's numeric identity is retired; old values normalize to Irregular.
internal enum GalaxyShape { Web, Spiral2, Spiral3, Spiral4, Spiral6, Ring, Irregular }

internal static class GalaxyGeometry
{
    internal static readonly GalaxyShape[] AvailableShapes = [GalaxyShape.Spiral2, GalaxyShape.Spiral3, GalaxyShape.Spiral4, GalaxyShape.Spiral6, GalaxyShape.Ring, GalaxyShape.Irregular];
    internal static GalaxyShape NormalizeShape(GalaxyShape shape)=>shape is GalaxyShape.Web?GalaxyShape.Irregular:shape;
    internal static GalaxyShape RandomShape(Random random) => AvailableShapes[random.Next(AvailableShapes.Length)];
    internal const int DefaultSystems = 1000;
    internal const int MinimumSystems = 2;
    internal const int MaximumSystems = 1000;
    internal static float Extent(int count, GalaxyShape shape) => 2 *
        (NormalizeShape(shape) is GalaxyShape.Irregular ? MathF.Cbrt(Math.Max(1, count / 5f)) : MathF.Sqrt(Math.Max(1, count / 5f)));
    internal static string ShapeName(GalaxyShape shape) => NormalizeShape(shape) switch
    {
        GalaxyShape.Spiral2 => "Spiral / 2 arms", GalaxyShape.Spiral3 => "Spiral / 3 arms",
        GalaxyShape.Spiral4 => "Spiral / 4 arms", GalaxyShape.Spiral6 => "Spiral / 6 arms",
        GalaxyShape.Ring => "Ring", _ => "Irregular"
    };
    internal static Vector3[] Positions(Random random, int count = 5, GalaxyShape shape = GalaxyShape.Irregular)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaximumSystems);
        shape=NormalizeShape(shape);
        var extent = Extent(count, shape);
        var radius = 24 * extent;
        var positions = new Vector3[count];
        float Signed() => random.NextSingle() * 2 - 1;
        // Reserve the origin for the galaxy's unique central black hole.
        positions[0] = Vector3.Zero;
        for (var i = 1; i < count; i++)
        {
            Vector3 point;
            var attempts = 0;
            do
            {
                if (shape is GalaxyShape.Irregular)
                {
                    // Overlapping, uneven lobes make a mass rather than a flat disc.
                    var lobe = random.Next(3);
                    Vector3 offset = lobe switch { 0 => new(-.35f,0,-.15f), 1 => new(.3f,.12f,0), _ => new(0,-.14f,.3f) };
                    Vector3 local;
                    do local = new(Signed(), Signed(), Signed()); while (local.LengthSquared()>1);
                    point = (offset + local * new Vector3(.65f,.38f,.6f)) * radius;
                }
                else
                {
                    var ring = shape is GalaxyShape.Ring;
                    // Use the same dense central bulge for every spiral arm count.
                    var core = !ring && i < Math.Max(1,count/5);
                    var r = radius * (core ? .28f*MathF.Sqrt(random.NextSingle()) :
                        ring ? .72f+.28f*random.NextSingle() : .12f+.88f*MathF.Sqrt(random.NextSingle()));
                    var arms = shape switch { GalaxyShape.Spiral3=>3, GalaxyShape.Spiral4=>4, GalaxyShape.Spiral6=>6, _=>2 };
                    var angle = ring || core ? random.NextSingle()*MathF.Tau :
                        random.Next(arms)*MathF.Tau/arms + r/radius*7 + Signed()*.12f;
                    point = new(MathF.Cos(angle)*r, Signed()*Math.Max(10,radius*.045f), MathF.Sin(angle)*r);
                }
                // Gently pull the inner population inward without shrinking the outskirts
                // or filling the deliberate hole in ring galaxies.
                if (shape is not GalaxyShape.Ring)
                {
                    var distance = MathF.Sqrt(point.X*point.X+point.Z*point.Z)/radius;
                    point *= 1-.22f*MathF.Pow(Math.Clamp(1-distance,0,1),2);
                }
                // Loosen crowded patches gradually, preserving the overall form.
                if (++attempts > 100) point += new Vector3(Signed(),Signed(),Signed()) * (attempts/100f);
            }
            while (positions.Take(i).Any(other => Vector3.DistanceSquared(point, other) < 400));
            positions[i] = point;
        }
        return positions;
    }

    // Cached once per galaxy; isolated systems contribute no background glow.
    internal static float[] DensityGlow(IReadOnlyList<Vector3> positions, float radius)
    {
        var weights = new float[positions.Count];
        var radiusSquared = radius*radius;
        for(var a=0;a<positions.Count;a++)
        for(var b=a+1;b<positions.Count;b++)
        {
            var falloff=1-Vector3.DistanceSquared(positions[a],positions[b])/radiusSquared;
            if(falloff<=0)continue;
            var contribution=falloff*falloff;
            weights[a]+=contribution; weights[b]+=contribution;
        }
        for(var i=0;i<weights.Length;i++)weights[i]=Math.Clamp(weights[i]/6,0,1);
        return weights;
    }

    internal static (int A, int B)[] Links(IReadOnlyList<Vector3> positions, Random? random = null)
    {
        var links = new HashSet<(int A, int B)>();
        var groups = Enumerable.Range(0, positions.Count).ToArray();
        var degree = new int[positions.Count];
        random ??= new Random(0);
        var capacity = Enumerable.Range(0, positions.Count).Select(_ => random.Next(6) == 0 ? 4 : 3).ToArray();
        var pairs = Enumerable.Range(0, positions.Count)
            .SelectMany(a => Enumerable.Range(a + 1, positions.Count - a - 1).Select(b => (A:a, B:b)))
            .OrderBy(pair => Vector3.DistanceSquared(positions[pair.A], positions[pair.B]))
            .ThenBy(pair => pair.A).ThenBy(pair => pair.B).ToArray();
        int Root(int id) { while (groups[id] != id) id = groups[id]; return id; }
        void Add(int a, int b)
        {
            links.Add((a, b));
            degree[a]++; degree[b]++;
            groups[Root(a)] = Root(b);
        }
        // Reserve connectivity first: tree components always retain free
        // endpoints with at least three connection slots, so none can be stranded.
        foreach (var (a, b) in pairs)
            if (degree[a] < capacity[a] && degree[b] < capacity[b] && Root(a) != Root(b)) Add(a, b);
        // In every shape, spare connections must stay within the neighborhood of
        // both endpoints; spanning bridges above are only added when needed.
        var localRangeSquared = new float[positions.Count];
        for(var i=0;i<positions.Count;i++)
        {
            var nearest=Enumerable.Range(0,positions.Count).Where(j=>j!=i)
                .Select(j=>Vector3.DistanceSquared(positions[i],positions[j])).DefaultIfEmpty(0).Min();
            localRangeSquared[i]=Math.Max(1600,nearest*6.25f);
        }
        foreach (var (a, b) in pairs)
            if (degree[a] < capacity[a] && degree[b] < capacity[b] && !links.Contains((a, b)) &&
                Vector3.DistanceSquared(positions[a],positions[b])<=Math.Min(localRangeSquared[a],localRangeSquared[b])) Add(a, b);
        // Local loops may make an earlier spanning bridge unnecessary. Remove
        // those long shortcuts too, regardless of the galaxy's shape.
        var adjacent=Enumerable.Range(0,positions.Count).Select(_=>new HashSet<int>()).ToArray();
        foreach(var (a,b) in links) { adjacent[a].Add(b);adjacent[b].Add(a); }
        foreach(var (a,b) in links.Where(link=>Vector3.DistanceSquared(positions[link.A],positions[link.B])>
            Math.Min(localRangeSquared[link.A],localRangeSquared[link.B])).ToArray())
        {
            adjacent[a].Remove(b);adjacent[b].Remove(a);
            var seen=new HashSet<int>{a};var pending=new Stack<int>();pending.Push(a);
            while(pending.TryPop(out var current) && !seen.Contains(b))
                foreach(var neighbor in adjacent[current])if(seen.Add(neighbor))pending.Push(neighbor);
            if(seen.Contains(b))links.Remove((a,b));
            else { adjacent[a].Add(b);adjacent[b].Add(a); }
        }
        return links.OrderBy(pair => pair.A).ThenBy(pair => pair.B).ToArray();
    }

    internal static int[] Neighbors(IEnumerable<(int A, int B)> links, int system) =>
        links.Where(link => link.A == system || link.B == system)
            .Select(link => link.A == system ? link.B : link.A).Distinct().Order().ToArray();

    internal static Vector3 Direction(Vector3 source, Vector3 destination) => Vector3.Normalize(destination - source);
}
