namespace Newt.Simulation.Tests;

public sealed class BiomeTerraformerTests
{
    private static SimulationWorld World(WorldBody body=WorldBody.Terrarium)
    {
        var world=new SimulationWorld(15,10,Terrain.Plains,42)
            {Body=body,HasOceans=false,NaturalSpringsEnabled=false,SeasonsEnabled=false,UniformClimateTemperature=0.5f,GlobalMoistureOffset=0.6f};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetElevation(new(x,y),0.1f);
        ClimateSystem.RebuildTemperature(world);
        LifeSystem.SetLevel(world,LifeLevel.Sterile);NaturalEvents.SetEnabled(world,false);
        return world;
    }
    private static void Advance(SimulationWorld world,int seconds)
    {for(var i=0;i<seconds*SimulationWorld.TicksPerSecond;i++)world.AdvanceOneTick();}
    [Fact]
    public void SterileUpgradeSpreadsFromBuildingRatherThanRecoveringEverywhere()
    {
        var world=World();var source=new GridPosition(2,4);var far=new GridPosition(9,4);
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.Terraformer));
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        world.AdvanceOneTick();
        Assert.NotEqual(Biome.None,world.GetBiome(source));Assert.Equal(Biome.None,world.GetBiome(far));
        Advance(world,2);Assert.NotEqual(Biome.None,world.GetBiome(new(3,4)));
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.Equal(Biome.None,world.GetBiome(far));
        Advance(world,30);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)Assert.NotEqual(Biome.None,world.GetBiome(new(x,y)));
    }
    [Fact]
    public void RemovingLastTerraformerStopsItsFrontAndReplacementResumes()
    {
        var world=World();var source=new GridPosition(2,4);var far=new GridPosition(9,4);
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.Terraformer));
        Advance(world,2);world.RemoveTerraformBuilding(source);Advance(world,60);
        Assert.Equal(Biome.None,world.GetBiome(far));
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.Terraformer));Advance(world,30);
        Assert.NotEqual(Biome.None,world.GetBiome(far));
    }
    [Fact]
    public void MultipleTerraformersCreateIndependentFrontsWithoutChangingOtherSettings()
    {
        var world=World();var before=(world.Atmosphere,world.Shielding,world.GlobalTemperatureOffset);
        Assert.True(world.TryPlaceTerraformBuilding(new(2,4),TerraformBuildingKind.Terraformer));
        Assert.True(world.TryPlaceTerraformBuilding(new(9,4),TerraformBuildingKind.Terraformer));
        world.AdvanceOneTick();
        Assert.NotEqual(Biome.None,world.GetBiome(new(2,4)));Assert.NotEqual(Biome.None,world.GetBiome(new(9,4)));
        Assert.Equal(before,(world.Atmosphere,world.Shielding,world.GlobalTemperatureOffset));
    }
    [Fact]
    public void CompletedTerraformersBecomeRuinsAndLeaveOtherBuildingsAlone()
    {
        var world=World();var first=new GridPosition(2,4);var second=new GridPosition(9,4);
        var generator=new GridPosition(5,4);
        Assert.True(world.TryPlaceTerraformBuilding(first,TerraformBuildingKind.Terraformer));
        Assert.True(world.TryPlaceTerraformBuilding(second,TerraformBuildingKind.Terraformer));
        Assert.True(world.TryPlaceTerraformBuilding(generator,TerraformBuildingKind.FieldDampener));
        Advance(world,2);
        Assert.Equal(TerraformBuildingKind.Terraformer,world.GetTerraformBuilding(first));
        Assert.Null(world.GetApeStructure(first));
        Advance(world,30);
        foreach(var source in new[]{first,second})
        {
            Assert.Null(world.GetTerraformBuilding(source));
            Assert.Equal(ApeStructureKind.Ruin,world.GetApeStructure(source));
        }
        Assert.Equal(TerraformBuildingKind.FieldDampener,world.GetTerraformBuilding(generator));
    }

    [Fact]
    public void SpreadCrossesPlanetoidFaceSeams()
    {
        var world=World(WorldBody.Planetoid);
        Assert.True(world.TryPlaceTerraformBuilding(new(0,0),TerraformBuildingKind.Terraformer));Advance(world,30);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)Assert.NotEqual(Biome.None,world.GetBiome(new(x,y)));
    }
    [Fact]
    public void TerraformerRespectsUninhabitableAtmosphere()
    {
        var world=World();world.SetAtmosphere(AtmosphereKind.None);
        Assert.True(world.TryPlaceTerraformBuilding(new(2,4),TerraformBuildingKind.Terraformer));Advance(world,30);
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
        Assert.Equal(Biome.None,world.GetBiome(new(2,4)));
    }
}

