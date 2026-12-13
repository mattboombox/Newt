using Newt.Game;
namespace Newt.Simulation.Tests;

public sealed class RadiationTests
{
    [Fact]
    public void CylinderBlocksStellarRadiationButRetainsNuclearContamination()
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,
            Shape:WorldMapShape.ONeillCylinder,Atmosphere:AtmosphereKind.None,Shielding:MagneticShielding.None,StellarExposure:1440));
        Assert.Equal(0,world.BackgroundRadiation);
        var tile=new GridPosition(20,20);
        Assert.Equal(0,world.GetRadiation(tile));
        world.AddNuclearContamination(tile,24);
        Assert.Equal(24,world.GetRadiation(tile));
        world.ConfigureRadiation(2000,MagneticShielding.Weak);
        Assert.Equal(0,world.BackgroundRadiation);
        Assert.Equal(24,world.GetRadiation(tile));
    }
    private static readonly GridPosition Tile=new(8,8);
    private static SimulationWorld World()
    {
        var world=new SimulationWorld(24,20,Terrain.Plains,42){SeasonsEnabled=false};
        NaturalEvents.SetEnabled(world,false);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)
        {var tile=new GridPosition(x,y);world.SetTemperature(tile,0.6f);world.SetMoisture(tile,0.5f);world.SetBiome(tile,Biome.Grassland);}
        return world;
    }
    [Fact]
    public void GeneratedWorldHonorsShieldingAndRadiationBiomeRules()
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",48,32),42,
            Shape:WorldMapShape.Board,Shielding:MagneticShielding.None,StellarExposure:200));
        Assert.Equal(MagneticShielding.None,world.Shielding);Assert.Equal(20,world.BackgroundRadiation);
        var tiles=Enumerable.Range(0,world.Height).SelectMany(y=>Enumerable.Range(0,world.Width).Select(x=>new GridPosition(x,y))).ToArray();
        Assert.Contains(tiles,tile=>world.GetBiome(tile)==Biome.IrradiatedWasteland);
        Assert.All(tiles,tile=>Assert.InRange(world.GetRadiation(tile),0,27));
        Assert.True(tiles.Select(world.GetRadiation).Distinct().Count()>3);
    }

    [Fact]
    public void YellowStarNormalAtmosphereStrongFieldIsZeroInEveryOrbit()
    {
        for(var orbit=0;orbit<5;orbit++)Assert.Equal(0,RadiationSystem.Background(RadiationSystem.StellarExposure(40,orbit),MagneticShielding.Strong,AtmosphereKind.Normal));
    }
    [Fact]
    public void LargerStarsAndCloserOrbitsHaveMoreIntegerExposure()
    {
        Assert.True(RadiationSystem.StellarExposure(8,1)<RadiationSystem.StellarExposure(40,1));
        Assert.True(RadiationSystem.StellarExposure(40,1)<RadiationSystem.StellarExposure(160,1));
        Assert.True(RadiationSystem.StellarExposure(160,1)<RadiationSystem.StellarExposure(640,1));
        for(var orbit=0;orbit<4;orbit++)Assert.True(RadiationSystem.StellarExposure(160,orbit)>RadiationSystem.StellarExposure(160,orbit+1));
        Assert.Equal(40,RadiationSystem.StellarExposure(40,1));
    }
    [Fact]
    public void AtmosphereAndShieldingIndependentlyReduceRadiation()
    {
        Assert.Equal(100,RadiationSystem.Background(100,MagneticShielding.None,AtmosphereKind.None));
        Assert.Equal(50,RadiationSystem.Background(100,MagneticShielding.Weak,AtmosphereKind.None));
        Assert.Equal(10,RadiationSystem.Background(100,MagneticShielding.Strong,AtmosphereKind.None));
        Assert.Equal(50,RadiationSystem.Background(100,MagneticShielding.None,AtmosphereKind.Thin));
        Assert.Equal(10,RadiationSystem.Background(100,MagneticShielding.None,AtmosphereKind.Normal));
    }
    [Fact]
    public void SurfaceVariationIsStableAndElevationWaterAndIceModifyExposure()
    {
        var world=World();world.ConfigureRadiation(200,MagneticShielding.None);
        world.SetElevation(Tile,-0.5f);var low=world.GetSurfaceRadiation(Tile);
        world.SetElevation(Tile,1);var high=world.GetSurfaceRadiation(Tile);
        Assert.True(high>low);
        world.SetElevation(Tile,0);var dry=world.GetSurfaceRadiation(Tile);
        world.SetTerrain(Tile,Terrain.Shallows);var water=world.GetSurfaceRadiation(Tile);
        world.SetTerrain(Tile,Terrain.Ice);var ice=world.GetSurfaceRadiation(Tile);
        Assert.True(dry>water);Assert.True(water>ice);
        world.SetTerrain(Tile,Terrain.Glacier);Assert.True(world.GetSurfaceRadiation(Tile)<dry);
        world.SetTerrain(Tile,Terrain.Plains);
        var tiles=Enumerable.Range(0,20).Select(x=>new GridPosition(x,8)).ToArray();
        var before=tiles.Select(world.GetSurfaceRadiation).ToArray();
        Assert.True(before.Distinct().Count()>1);
        for(var tick=0;tick<100;tick++)world.AdvanceOneTick();
        Assert.Equal(before,tiles.Select(world.GetSurfaceRadiation).ToArray());
        world.AddNuclearContamination(Tile,15);
        Assert.Equal(world.GetSurfaceRadiation(Tile)+15,world.GetRadiation(Tile));
        world.ConfigureRadiation(0,MagneticShielding.Strong);
        Assert.All(tiles,t=>Assert.Equal(0,world.GetSurfaceRadiation(t)));
    }
    [Fact]
    public void PersistentNuclearContaminationReducesProductivityThenCreatesBarrenGround()
    {
        var world=World();world.AddNuclearContamination(Tile,20);
        Assert.Equal(20,world.GetRadiation(Tile));Assert.Equal(Biome.Forest,world.GetBiome(Tile));
        Assert.Equal(3,world.GetTileNutritionCapacity(Tile));Assert.Equal(0,world.GetRadiation(new(9,8)));
        world.ConfigureRadiation(0,MagneticShielding.Strong);
        for(var tick=0;tick<100;tick++)world.AdvanceOneTick();
        Assert.Equal(20,world.GetNuclearContamination(Tile));
        world.AddNuclearContamination(Tile,30);Assert.Equal(Biome.None,world.GetBiome(Tile));Assert.Equal(0,world.GetTileNutritionCapacity(Tile));
        world.SetBiome(Tile,Biome.Forest);Assert.Equal(Biome.None,world.GetBiome(Tile));
    }
    [Fact]
    public void WaterKeepsItsPhysicalIdentityButLosesProductivity()
    {
        var world=World();world.SetTerrain(Tile,Terrain.Shallows);world.AddNuclearContamination(Tile,60);
        Assert.Equal(Terrain.Shallows,world.GetTerrain(Tile));Assert.Equal(0,world.GetTileNutritionCapacity(Tile));
    }
    [Fact]
    public void ContaminationSaturatesWithoutOverflowAndSurvivesTerrainTransition()
    {
        var world=World();world.AddNuclearContamination(Tile,int.MaxValue);world.AddNuclearContamination(Tile,int.MaxValue);
        Assert.Equal(100,world.GetRadiation(Tile));
        world.BeginMapTypeTransition(new WorldGenerationOptions(new WorldPreset("Test",24,20),44,Shape:WorldMapShape.Board));
        for(var i=0;i<SimulationWorld.MapTypeTransitionSteps;i++)world.AdvanceMapTypeTransition();
        Assert.Equal(100,world.GetNuclearContamination(Tile));
    }
    [Fact]
    public void RadViewReadsAndNormalizesTileRadiation()
    {
        var world=World();world.AddNuclearContamination(Tile,40);
        Assert.Equal(40,MapViewScale.Value(MapView.Radiation,world,Tile));
        Assert.Equal(0.4f,MapViewScale.Normalize(MapView.Radiation,40));
        Assert.NotEqual(MapViewScale.Color(MapView.Radiation,0),MapViewScale.Color(MapView.Radiation,1));
    }
}




