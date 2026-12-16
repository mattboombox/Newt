using System.Numerics;
using Newt.Game;
namespace Newt.Simulation.Tests;
public sealed class ShellWorldTests
{
    [Fact]
    public void CenterCrossingFlipsGravityAndReleasesSpaceIntoTheOppositeSurface()
    {
        const int width=288;var start=new Vector2(30.5f,40.5f);const float yaw=0.7f;
        var opposite=ShellGeometry.CrossCenter(start,yaw,width);
        var before=ShellGeometry.Frame(start.X,start.Y,width);var after=ShellGeometry.Frame(opposite.Position.X,opposite.Position.Y,width);
        Assert.True(Vector3.Dot(before.Up,after.Up)<-0.9999f);
        var ceiling=ShellGeometry.FlightCeiling(width);
        var a=ShellGeometry.Position(new(start.X,ceiling,start.Y),width);
        var b=ShellGeometry.Position(new(opposite.Position.X,ceiling,opposite.Position.Y),width);
        Assert.True(Vector3.Distance(a,-b)<0.001f);
        Assert.InRange(a.Length(),0.099f,0.101f);
        var descending=ThreeDGeometry.FirstPersonFlightHeight(ceiling,4,null,true,false,true,0.1f,ceiling);
        Assert.True(descending.Height<ceiling);
        Assert.True(float.IsFinite(opposite.Yaw));
    }
    [Fact]
    public void ShellGeneratesSphericalTerrainWithPermanentPolarPortsAndShielding()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.PlanetoidMicro,651,Shape:WorldMapShape.ShellWorld,
            LifeLevel:LifeLevel.Sterile,SeasonsEnabled:true,StellarExposure:9999));
        Assert.True(world.IsShellWorld);Assert.Equal(WorldBody.Planetoid,world.Body);
        Assert.False(world.SeasonsEnabled);Assert.Equal(0,world.BackgroundRadiation);
        var ports=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)))
            .Where(tile=>ShellWorldLayout.IsOpening(world,tile)).ToArray();
        Assert.NotEmpty(ports);Assert.All(ports,tile=>Assert.Equal(Terrain.MegaWall,world.GetTerrain(tile)));
        var rims=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y)))
            .Where(tile=>ShellWorldLayout.IsRim(world,tile)).ToArray();
        Assert.NotEmpty(rims);Assert.All(rims,tile=>Assert.Equal(Terrain.MegaWall,world.GetTerrain(tile)));
        Assert.All(rims,tile=>Assert.False(ShellWorldLayout.IsOpening(world,tile)));
        TerrainClassifier.RebuildAll(world);
        Assert.All(ports,tile=>Assert.Equal(Terrain.MegaWall,world.GetTerrain(tile)));
        Assert.Contains(ports,tile=>world.GetPlanetoidTileDirection(tile).Y>0);
        Assert.Contains(ports,tile=>world.GetPlanetoidTileDirection(tile).Y<0);
    }
    [Fact]
    public void ShellHeightsAndSurfaceFrameFaceTheCenterAndRoundTrip()
    {
        const int width=288;var point=new Vector3(30.5f,4.5f,40.5f);
        var world=ShellGeometry.Position(point,width);var above=ShellGeometry.Position(point+Vector3.UnitY,width);
        Assert.True(above.Length()<world.Length());
        Assert.True(Vector3.Distance(point,ShellGeometry.TilePosition(world,width))<0.001f);
        var frame=ShellGeometry.Frame(point.X,point.Z,width);
        Assert.True(Vector3.Dot(frame.Up,world)<0);
        Assert.True(Vector3.Distance(Vector3.Cross(frame.East,frame.Up),frame.South)<0.0001f);
        Assert.True(ShellGeometry.Position(point with{Y=-20},width).Length()>PlanetoidGeometry.Radius(width));
    }
    [Fact]
    public void WalkingTracksTheInwardFrameAndOpeningsHaveNoFloor()
    {
        const int width=288;var start=new Vector2(30.5f,40.5f);
        var frame=ShellGeometry.Frame(start.X,start.Y,width);
        var moved=ShellGeometry.Move(start,new(0,0.1f),0,width);
        var delta=ShellGeometry.Position(new(moved.Position.X,0,moved.Position.Y),width)-ShellGeometry.Position(new(start.X,0,start.Y),width);
        Assert.True(Vector3.Dot(delta,frame.South)>0);
        var world=WorldGenerator.Generate(new(WorldPreset.PlanetoidMicro,652,Shape:WorldMapShape.ShellWorld,LifeLevel:LifeLevel.Sterile));
        var pole=PlanetoidLayout.AtlasPosition(Vector3.UnitY,PlanetoidLayout.FaceSize(world.Width));
        Assert.True(ThreeDGeometry.PlayerOutsideHabitat(world,pole.X,pole.Y));
    }
    [Fact]
    public void EditingKeepsShellTopologyAndEngineeredClimate()
    {
        var options=new WorldGenerationOptions(WorldPreset.PlanetoidMicro,653,Shape:WorldMapShape.ShellWorld,
            UniformClimate:true,LifeLevel:LifeLevel.Sterile,Temperature:TemperatureBand.Cold);
        var world=WorldGenerator.Generate(options);
        Assert.NotNull(world.UniformClimateTemperature);
        world.ApplyEnvironmentSettings(options with{SeasonsEnabled=true,Temperature=TemperatureBand.Hot});
        Assert.True(world.IsShellWorld);Assert.False(world.SeasonsEnabled);
        world.BeginMapTypeTransition(options with{MapType=WorldMapType.Pangaea});
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.True(world.IsShellWorld);
    }
}
