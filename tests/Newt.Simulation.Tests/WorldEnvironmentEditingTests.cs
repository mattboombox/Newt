namespace Newt.Simulation.Tests;

public sealed class WorldEnvironmentEditingTests
{
    [Fact]
    public void DirectShieldEditPreservesFieldBuildingContributionOnRemoval()
    {
        var world=new SimulationWorld(8,6,Terrain.Plains,42){Shielding=MagneticShielding.Weak,SeasonsEnabled=false};
        var source=new GridPosition(3,3);
        Assert.True(world.TryPlaceTerraformBuilding(source,TerraformBuildingKind.FieldGenerator));
        Assert.Equal(MagneticShielding.Strong,world.Shielding);
        world.ApplyEnvironmentSettings(new(new WorldPreset("Test",8,6),42,SeasonsEnabled:false,Shielding:MagneticShielding.Weak));
        Assert.Equal(MagneticShielding.Weak,world.Shielding);
        Assert.True(world.RemoveTerraformBuilding(source));Assert.Equal(MagneticShielding.None,world.Shielding);
    }

    [Fact]
    public void ColorOnlyEditDoesNotRegenerateOrAdvanceAnyWorldState()
    {
        var options=new WorldGenerationOptions(WorldPreset.Micro,42,Shape:WorldMapShape.Board,StoneColor:StonePalette.Charcoal);
        var world=WorldGenerator.Generate(options);
        var tiles=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y))).ToArray();
        var site=tiles.First(t=>world.GetTerrain(t) is Terrain.Plains or Terrain.Hills or Terrain.Highlands && world.GetSurfaceWater(t) is SurfaceWaterKind.None);
        Assert.True(world.TryPlaceTerraformBuilding(site,TerraformBuildingKind.GeothermalHeater));
        Assert.True(world.TrySpawnCritter(CritterSpecies.Ape,site));
        var before=tiles.Select(t=>(world.GetTerrain(t),world.GetElevation(t),world.GetBiome(t),world.GetSurfaceWater(t))).ToArray();
        var residents=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).ToArray();
        var tick=world.Tick;var temperature=world.GlobalTemperatureOffset;var springs=world.ActiveSpringCount;
        world.ApplyEnvironmentSettings(options with{Temperature=world.ConfiguredTemperature,StoneColor=StonePalette.MossGreen});
        Assert.Equal(StonePalette.MossGreen,world.StoneColor);Assert.Equal(tick,world.Tick);
        Assert.Equal(temperature,world.GlobalTemperatureOffset);Assert.Equal(springs,world.ActiveSpringCount);
        Assert.False(world.IsMapTypeTransitioning);
        Assert.Equal(before,tiles.Select(t=>(world.GetTerrain(t),world.GetElevation(t),world.GetBiome(t),world.GetSurfaceWater(t))).ToArray());
        Assert.Equal(residents,Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).ToArray());
        Assert.Equal(TerraformBuildingKind.GeothermalHeater,world.GetTerraformBuilding(site));
    }
    [Fact]
    public void ColorOnlyEditPreservesExplicitComplexLifeOnAirlessWorld()
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(WorldPreset.Micro,42,Atmosphere:AtmosphereKind.None));
        LifeSystem.SetLevel(world,LifeLevel.Complex);
        world.ApplyEnvironmentSettings(new(WorldPreset.Micro,42,Atmosphere:AtmosphereKind.None,
            LifeLevel:LifeLevel.Complex,StoneColor:StonePalette.Burgundy));
        Assert.Equal(LifeLevel.Complex,world.LifeLevel);
    }
    [Fact]
    public void EnvironmentalEditsPreserveElevationAndStillSterilizeAtmosphereLoss()
    {
        var world=new SimulationWorld(8,6,Terrain.Plains,42){HasOceans=false};
        world.SetElevation(new(3,3),0.27f);world.AddCritter(CritterSpecies.Ape,new(3,3));
        world.ApplyEnvironmentSettings(new(new WorldPreset("Test",8,6),42,Temperature:TemperatureBand.Hot,
            Atmosphere:AtmosphereKind.Trace,Shielding:MagneticShielding.Weak));
        Assert.Equal(0.27f,world.GetElevation(new(3,3)));
        Assert.Equal(TemperatureBand.Hot,world.ConfiguredTemperature);
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);Assert.Equal(0,world.CritterCount);
        Assert.Equal(MagneticShielding.Weak,world.Shielding);
    }
}
