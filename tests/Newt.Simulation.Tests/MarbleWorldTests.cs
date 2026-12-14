namespace Newt.Simulation.Tests;

public sealed class MarbleWorldTests
{
    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void MarbleRiversStartOnGentleSlopesAndSurviveAtmosphereChanges(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Test",96,64),42,Shape:shape,
            MapType:WorldMapType.Marble,Atmosphere:AtmosphereKind.Normal,Moisture:WorldMoisture.Normal));
        Assert.Contains(world.SpringSources,s=>s.Origin is SpringOrigin.Natural);
        var original=Enumerable.Range(0,world.Width*world.Height).Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray();
        world.WarmUpGeneration();
        Assert.Contains(Tiles(world),p=>world.GetSurfaceWater(p) is SurfaceWaterKind.River && world.GetRiverConnections(p)!=RiverConnection.None);
        world.SetAtmosphere(AtmosphereKind.Thin);
        Assert.Contains(world.SpringSources,s=>s.Origin is SpringOrigin.Natural);
        world.SetAtmosphere(AtmosphereKind.Normal);
        Assert.Contains(world.SpringSources,s=>s.Origin is SpringOrigin.Natural);
        Assert.Equal(original,Enumerable.Range(0,world.Width*world.Height).Select(i=>world.GetElevation(new(i%world.Width,i/world.Width))).ToArray());
    }
    private static IEnumerable<GridPosition> Tiles(SimulationWorld world)
    {
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)yield return new(x,y);
    }

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void MarbleHasGentleVariedReliefWithoutMountains(WorldMapShape shape)
    {
        var options=new WorldGenerationOptions(new WorldPreset("Test",96,64),42,Shape:shape,MapType:WorldMapType.Marble);
        var world=WorldGenerator.Generate(options);
        var other=WorldGenerator.Generate(options);
        var heights=new List<float>();
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {
            var tile=new GridPosition(x,y);
            if(!world.Contains(tile) || world.GetTerrain(tile) is Terrain.MegaWall)continue;
            var height=world.GetElevation(tile);heights.Add(height);
            Assert.InRange(height,-0.161f,0.161f);
            Assert.Equal(height,other.GetElevation(tile));
        }
        Assert.True(heights.Max()-heights.Min()>0.15f);
        Assert.Contains(heights,h=>h<world.SeaLevel-0.03f);
        Assert.Contains(heights,h=>h>world.SeaLevel+0.03f);
        Assert.Equal(0,world.VolcanoCount);
    }
}
