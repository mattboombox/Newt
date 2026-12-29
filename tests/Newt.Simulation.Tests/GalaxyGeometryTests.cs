using System.Numerics;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class GalaxyGeometryTests
{
    [Fact]
    public void GlowFollowsLocalClustersRatherThanDistanceFromTheCenter()
    {
        Vector3[] points=[Vector3.Zero,new(500,0,0),new(520,0,0),new(500,20,0),new(1500,0,0)];
        var glow=GalaxyGeometry.DensityGlow(points,80);
        Assert.Equal(0,glow[0]);
        Assert.Equal(0,glow[4]);
        Assert.All(glow.Skip(1).Take(3),strength=>Assert.InRange(strength,.2f,1));
        Assert.Equal(glow,GalaxyGeometry.DensityGlow(points.Select(p=>p+new Vector3(100)).ToArray(),80));
    }

    [Fact]
    public void WebHasMoreSystemsInItsInnerRegionThanAUniformWeb()
    {
        var points=Enumerable.Range(0,10).SelectMany(seed=>GalaxyGeometry.Positions(new Random(seed),1000,GalaxyShape.Web)).ToArray();
        var radius=24*GalaxyGeometry.Extent(1000,GalaxyShape.Web);
        // A uniform rectangular web puts about 8.5% inside this cylindrical region.
        var inner=points.Count(p=>p.X*p.X+p.Z*p.Z<radius*radius*.3f*.3f);
        Assert.True(inner>900,$"Inner systems: {inner}");
    }

    [Fact]
    public void AllSpiralsAreAvailableAlongsideWebRingAndIrregular()
    {
        Assert.Equal(Enum.GetValues<GalaxyShape>(),GalaxyGeometry.AvailableShapes);
        var random=new Random(42);
        for(var i=0;i<1000;i++)Assert.Contains(GalaxyGeometry.RandomShape(random),GalaxyGeometry.AvailableShapes);
    }
    [Theory]
    [InlineData(1,100)]
    [InlineData(1,1000)]
    [InlineData(2,100)]
    [InlineData(2,1000)]
    [InlineData(3,100)]
    [InlineData(3,1000)]
    [InlineData(4,100)]
    [InlineData(4,1000)]
    public void EverySpiralHasTheSixArmStyleDenseCenterAndOuterArms(int value,int count)
    {
        var shape=(GalaxyShape)value;
        var points=GalaxyGeometry.Positions(new Random(42),count,shape);
        var radius=24*GalaxyGeometry.Extent(count,shape);
        Assert.True(points.Count(p=>p.X*p.X+p.Z*p.Z<=radius*radius*.29f*.29f)>=count/5);
        Assert.True(points.Count(p=>p.X*p.X+p.Z*p.Z>radius*radius*.4f*.4f)>=count/2);
    }
    [Fact]
    public void DistantGroupsOnlyGetTheBridgeNeededToStayReachable()
    {
        Vector3[] points=[new(0,0,0),new(20,0,0),new(10,0,20),
            new(1000,0,0),new(1020,0,0),new(1010,0,20)];
        var links=GalaxyGeometry.Links(points,new Random(4));
        var bridges=links.Where(link=>Vector3.DistanceSquared(points[link.A],points[link.B])>1600).ToArray();
        Assert.Single(bridges);
        Assert.Contains((0,1),links);
        Assert.Contains((3,4),links);
    }

    [Fact]
    public void EveryGalaxyShapeReservesExactlyOneSeparatedCenter()
    {
        foreach(var shape in GalaxyGeometry.AvailableShapes)
        {
            var points=GalaxyGeometry.Positions(new Random(573),100,shape);
            Assert.Equal(Vector3.Zero,points[0]);
            Assert.Single(points,point=>point==Vector3.Zero);
            Assert.All(points.Skip(1),point=>Assert.True(point.LengthSquared()>=400));
            Assert.NotEmpty(GalaxyGeometry.Neighbors(GalaxyGeometry.Links(points),0));
        }
    }

    [Fact]
    public void GalaxyDefaultsToOneThousandAndRejectsCountsAboveOneThousand()
    {
        Assert.Equal(1000,GalaxyGeometry.DefaultSystems);
        Assert.Equal(1000,GalaxyGeometry.MaximumSystems);
        Assert.Throws<ArgumentOutOfRangeException>(()=>GalaxyGeometry.Positions(new Random(1),1001));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void EveryShapeSupportsTheMaximumSeparatedConnectedSystems(int value)
    {
        var shape=(GalaxyShape)value;
        var points=GalaxyGeometry.Positions(new Random(73),GalaxyGeometry.MaximumSystems,shape);
        Assert.Equal(points,GalaxyGeometry.Positions(new Random(73),GalaxyGeometry.MaximumSystems,shape));
        var links=GalaxyGeometry.Links(points,new Random(73));
        var seen=new HashSet<int>{0};
        var pending=new Queue<int>();pending.Enqueue(0);
        while(pending.TryDequeue(out var current))
            foreach(var neighbor in GalaxyGeometry.Neighbors(links,current))
                if(seen.Add(neighbor))pending.Enqueue(neighbor);
        Assert.Equal(GalaxyGeometry.MaximumSystems,seen.Count);
        var ranges=points.Select((point,i)=>Math.Max(1600,Enumerable.Range(0,points.Length)
            .Where(j=>j!=i).Min(j=>Vector3.DistanceSquared(point,points[j]))*6.25f)).ToArray();
        foreach(var (a,b) in links)
        {
            if(Vector3.DistanceSquared(points[a],points[b])<=Math.Min(ranges[a],ranges[b]))continue;
            var reachable=new HashSet<int>{a};var queue=new Queue<int>();queue.Enqueue(a);
            while(queue.TryDequeue(out var current))
                foreach(var next in GalaxyGeometry.Neighbors(links,current))
                    if(!((current==a && next==b)||(current==b && next==a)) && reachable.Add(next))queue.Enqueue(next);
            Assert.DoesNotContain(b,reachable);
        }
        for(var i=0;i<points.Length;i++)
        {
            Assert.InRange(GalaxyGeometry.Neighbors(links,i).Length,1,4);
            for(var j=i+1;j<points.Length;j++)
                Assert.True(Vector3.DistanceSquared(points[i],points[j])>=400);
        }
        if(shape is GalaxyShape.Ring)
        {
            var radius=24*GalaxyGeometry.Extent(GalaxyGeometry.MaximumSystems,shape);
            Assert.All(points.Skip(1),p=>Assert.InRange(MathF.Sqrt(p.X*p.X+p.Z*p.Z),radius*.7f,radius*1.05f));
        }
    }

    [Fact]
    public void FourthConnectionsAreAvailableToRoughlyOneSixthOfSystems()
    {
        var fourthConnections = 0;
        for (var seed = 0; seed < 20; seed++)
        {
            var positions = GalaxyGeometry.Positions(new Random(seed), GalaxyGeometry.MaximumSystems);
            var links = GalaxyGeometry.Links(positions, new Random(seed));
            var capacityRolls = new Random(seed);
            for (var i = 0; i < positions.Length; i++)
            {
                var allowsFourth = capacityRolls.Next(6) == 0;
                var degree = GalaxyGeometry.Neighbors(links, i).Length;
                Assert.InRange(degree, 1, allowsFourth ? 4 : 3);
                if (degree == 4) fourthConnections++;
            }
        }
        Assert.InRange(fourthConnections, GalaxyGeometry.MaximumSystems*20*11/100, GalaxyGeometry.MaximumSystems*20/5);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(25)]
    [InlineData(100)]
    public void StressGalaxiesFormConnectedLocalWebs(int count)
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var points = GalaxyGeometry.Positions(new Random(seed), count);
            var links = GalaxyGeometry.Links(points,new Random(seed));
            Assert.Equal(count, points.Length);
            Assert.Equal(links.Length, links.Distinct().Count());
            var seen = new HashSet<int> { 0 };
            var pending = new Queue<int>();
            pending.Enqueue(0);
            while (pending.TryDequeue(out var current))
                foreach (var neighbor in GalaxyGeometry.Neighbors(links, current))
                    if (seen.Add(neighbor)) pending.Enqueue(neighbor);
            Assert.Equal(count, seen.Count);
            for (var i = 0; i < count; i++)
            {
                Assert.InRange(GalaxyGeometry.Neighbors(links, i).Length, count == 1 ? 0 : 1, Math.Min(4, count - 1));
                for (var j = i + 1; j < count; j++)
                    Assert.True(Vector3.DistanceSquared(points[i], points[j]) >= 100);
            }
            if (count >= 5) Assert.True(links.Length > count - 1, "A web should have loops, not just a tree.");
        }
    }

    [Fact]
    public void SkyNeighborsIncludeOnlyDirectConnectionsRegardlessOfLinkDirection()
    {
        (int A,int B)[] links=[(0,1),(2,0),(1,3),(3,4)];
        Assert.Equal(new[]{1,2},GalaxyGeometry.Neighbors(links,0));
        Assert.Equal(new[]{0,3},GalaxyGeometry.Neighbors(links,1));
        Assert.Equal(new[]{3},GalaxyGeometry.Neighbors(links,4));
    }

    [Fact]
    public void FiveSystemsHaveDistinctThreeDimensionalPositionsAndCappedConnections()
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var points = GalaxyGeometry.Positions(new Random(seed));
            Assert.Equal(5, points.Length);
            Assert.True(points.Max(p => p.Y) - points.Min(p => p.Y) > 0.01f);
            var links = GalaxyGeometry.Links(points,new Random(seed));
            foreach (var i in Enumerable.Range(0, points.Length))
            {
                Assert.InRange(GalaxyGeometry.Neighbors(links, i).Length, 1, 4);
                Assert.All(points.Where((_, j) => j != i), other => Assert.True(Vector3.DistanceSquared(points[i], other) >= 100));
            }
            var seen = new HashSet<int> { 0 };
            while (true)
            {
                var before = seen.Count;
                foreach (var (a,b) in links) if (seen.Contains(a) || seen.Contains(b)) { seen.Add(a); seen.Add(b); }
                if (before == seen.Count) break;
            }
            Assert.Equal(5, seen.Count);
        }
    }

    [Fact]
    public void SkyDirectionsMatchRelativePositionsAndReverseWhenTravelingBack()
    {
        var points = GalaxyGeometry.Positions(new Random(7));
        for (var a = 0; a < points.Length; a++)
        for (var b = 0; b < points.Length; b++)
        {
            if (a == b) continue;
            var direction = GalaxyGeometry.Direction(points[a], points[b]);
            Assert.InRange(direction.Length(), 0.9999f, 1.0001f);
            Assert.True(Vector3.Distance(direction, -GalaxyGeometry.Direction(points[b], points[a])) < 0.0001f);
        }
    }
}
