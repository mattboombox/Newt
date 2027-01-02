using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class PlayerImpactIceTests
{
    private static readonly GridPosition Center=new(15,10);
    private static SimulationWorld FrozenOcean(int width=31,int height=21,WorldBody body=WorldBody.Terrarium)
    {
        var world=new SimulationWorld(width,height,Terrain.Ice,seed:17)
        {Body=body,HasOceans=true,SeaLevel=0,OceanSeed=new(0,0),UniformClimateTemperature=.1f,
            SeasonsEnabled=false,LifeLevel=LifeLevel.Sterile};
        NaturalEvents.SetEnabled(world,false);
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)world.SetElevation(new(x,y),-.4f);
        TerrainClassifier.RebuildAll(world);
        return world;
    }

    [Fact]
    public void HardLandingBreaksIceWithoutHeatingOrCrateringTheWater()
    {
        var world=FrozenOcean();var elevation=world.GetElevation(Center);var temperature=world.GetTemperature(Center);
        Impacts.CreatePlayerImpact(world,Center,20,false);
        Assert.True(world.IsIceBroken(Center));
        Assert.Equal(Terrain.DeepOcean,world.GetSurfaceTerrain(Center));
        Assert.Equal(Terrain.Ice,world.GetTerrain(new(18,10)));
        Assert.Equal(temperature,world.GetTemperature(Center));
        Assert.Equal(elevation,world.GetElevation(Center));
        Assert.Equal(0,world.ActiveImpactWaveCount);
    }

    [Fact]
    public void BrokenIceSurvivesClimateRebuildAndRefreezesOnSchedule()
    {
        var world=FrozenOcean();Impacts.CreatePlayerImpact(world,Center,20,false);
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(Terrain.DeepOcean,world.GetTerrain(Center));
        for(var i=0;i<SimulationWorld.PlayerImpactIceRecoveryTicks-1;i++)world.AdvanceOneTick();
        Assert.True(world.IsIceBroken(Center));
        world.AdvanceOneTick();
        Assert.False(world.IsIceBroken(Center));
        Assert.Equal(Terrain.Ice,world.GetSurfaceTerrain(Center));
    }

    [Fact]
    public void RepeatedImpactExtendsTheOpeningAndWarmerWaterDoesNotRefreeze()
    {
        var world=FrozenOcean();Impacts.CreatePlayerImpact(world,Center,20,false);
        for(var i=0;i<200;i++)world.AdvanceOneTick();
        Impacts.CreatePlayerImpact(world,Center,20,true);
        for(var i=0;i<400;i++)world.AdvanceOneTick();
        Assert.True(world.IsIceBroken(Center));
        world.UniformClimateTemperature=.5f;TerrainClassifier.RebuildAll(world);
        for(var i=0;i<200;i++)world.AdvanceOneTick();
        Assert.False(world.IsIceBroken(Center));
        Assert.Equal(Terrain.DeepOcean,world.GetSurfaceTerrain(Center));
    }

    [Fact]
    public void FrozenLakeOpeningRemovesItsSolidSurfaceTemporarily()
    {
        var world=new SimulationWorld(31,21,Terrain.Plains,seed:18)
        {HasOceans=false,UniformClimateTemperature=.1f,SeasonsEnabled=false,LifeLevel=LifeLevel.Sterile};
        NaturalEvents.SetEnabled(world,false);
        world.SetSurfaceWater(Center,SurfaceWaterKind.FreshwaterLake);
        world.SetBiome(Center,Biome.FrozenLake);
        Assert.True(ThreeDGeometry.IsIce(world.GetTerrain(Center),world.GetSurfaceWater(Center),world.GetBiome(Center)));
        Impacts.CreatePlayerImpact(world,Center,20,false);
        Assert.Equal(SurfaceWaterKind.FreshwaterLake,world.GetSurfaceWater(Center));
        Assert.False(ThreeDGeometry.IsIce(world.GetTerrain(Center),world.GetSurfaceWater(Center),world.GetBiome(Center)));
        for(var i=0;i<SimulationWorld.PlayerImpactIceRecoveryTicks;i++)world.AdvanceOneTick();
        Assert.True(ThreeDGeometry.IsIce(world.GetTerrain(Center),world.GetSurfaceWater(Center),world.GetBiome(Center)));
    }

    [Fact]
    public void ImpactOpeningCrossesPlanetoidFaceSeams()
    {
        var world=FrozenOcean(96,64,WorldBody.Planetoid);var tile=new GridPosition(31,15);
        var neighbor=world.OffsetTile(tile,new(1,0));
        Assert.NotEqual(PlanetoidLayout.FaceAt(tile.X,tile.Y,32),PlanetoidLayout.FaceAt(neighbor.X,neighbor.Y,32));
        Impacts.CreatePlayerImpact(world,tile,20,false);
        Assert.True(world.IsIceBroken(neighbor));
        Assert.NotEqual(Terrain.Ice,world.GetSurfaceTerrain(neighbor));
    }

    [Fact]
    public void SoftLandingsLeaveIceIntact()
    {
        var world=FrozenOcean();Impacts.CreatePlayerImpact(world,Center,11,false);
        Assert.False(world.IsIceBroken(Center));
        Assert.Equal(Terrain.Ice,world.GetTerrain(Center));
    }

    [Fact]
    public void BreakingOceanIceAboveAGlacierDoesNotRemoveTheGlacier()
    {
        var world=FrozenOcean();world.SetTerrain(Center,Terrain.Glacier);TerrainClassifier.RebuildAll(world);
        Assert.Equal(Terrain.Ice,world.GetSurfaceTerrain(Center));
        Impacts.CreatePlayerImpact(world,Center,20,false);
        Assert.Equal(Terrain.Glacier,world.GetTerrain(Center));
        Assert.Equal(Terrain.DeepOcean,world.GetSurfaceTerrain(Center));
        for(var i=0;i<SimulationWorld.PlayerImpactIceRecoveryTicks;i++)world.AdvanceOneTick();
        Assert.Equal(Terrain.Glacier,world.GetTerrain(Center));
        Assert.Equal(Terrain.Ice,world.GetSurfaceTerrain(Center));
    }
}
