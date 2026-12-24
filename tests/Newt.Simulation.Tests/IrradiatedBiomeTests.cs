using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class IrradiatedBiomeTests
{
    [Theory]
    [InlineData(9,6,Biome.Jungle)]
    [InlineData(10,5,Biome.Jungle)]
    [InlineData(24,5,Biome.Jungle)]
    [InlineData(25,4,Biome.Jungle)]
    [InlineData(39,4,Biome.Jungle)]
    [InlineData(40,0,Biome.None)]
    public void JungleRetainsClimateIdentityWithTieredNutrition(int radiation,int capacity,Biome biome)
    {
        var world=World(0.85f,0.85f);
        world.AddNuclearContamination(new(1,1),radiation);
        Assert.Equal(biome,world.GetBiome(new(1,1)));
        Assert.Equal(capacity,world.GetTileNutritionCapacity(new(1,1)));
        Assert.Equal(Biome.Jungle,world.GetBiome(new(2,1)));
        Assert.Equal(6,world.GetTileNutritionCapacity(new(2,1)));
    }
    [Fact]
    public void SparseBiomeBecomesZeroFoodWastelandAndClimateCanRestoreAfterRadiationDrops()
    {
        var world=World(0.85f,0.5f);
        Assert.Equal(Biome.Savannah,world.GetBiome(new(1,1)));
        world.AddNuclearContamination(new(1,1),10);
        Assert.Equal(Biome.IrradiatedWasteland,world.GetBiome(new(1,1)));
        Assert.Equal(0,world.GetTileNutritionCapacity(new(1,1)));
        // Stellar exposure can be removed without discarding the underlying climate.
        var stellar=World(0.85f,0.5f);
        stellar.ConfigureRadiation(3000,MagneticShielding.None);
        Assert.Equal(Biome.IrradiatedWasteland,stellar.GetBiome(new(1,1)));
        stellar.ConfigureRadiation(0,MagneticShielding.Strong);
        Assert.Equal(Biome.Savannah,stellar.GetBiome(new(1,1)));
        Assert.Equal(1,stellar.GetTileNutritionCapacity(new(1,1)));
    }
    [Theory]
    [InlineData(0.5f,0.2f,Biome.Grassland,1)]
    [InlineData(0.5f,0.5f,Biome.Forest,2)]
    [InlineData(0.5f,0.85f,Biome.Swamp,3)]
    public void HigherTierReducesOtherProductiveBiomesWithoutReplacingThem(float temperature,float moisture,Biome biome,int capacity)
    {
        var world=World(temperature,moisture);
        world.AddNuclearContamination(new(1,1),25);
        Assert.Equal(biome,world.GetBiome(new(1,1)));
        Assert.Equal(capacity,world.GetTileNutritionCapacity(new(1,1)));
    }
    [Theory]
    [InlineData(0)] [InlineData(10)] [InlineData(25)] [InlineData(40)] [InlineData(100)]
    public void DesertRemainsDesertWithoutNaturalNutritionAtAnyRadiation(int radiation)
    {
        var world = World(0.85f, 0.05f);
        GridPosition tile = new(1, 1);
        world.AddNuclearContamination(tile, radiation);
        Assert.Equal(Biome.Desert, world.GetBiome(tile));
        Assert.Equal(0, world.GetTileNutritionCapacity(tile));
        Assert.Equal(0, world.GetTileNutrition(tile));
    }

    private static SimulationWorld World(float temperature,float moisture)
    {
        var world=new SimulationWorld(4,4,Terrain.Plains,42){SeasonsEnabled=false};
        for(var y=0;y<4;y++)for(var x=0;x<4;x++)
        {
            var tile=new GridPosition(x,y);
            world.SetTemperature(tile,temperature);world.SetMoisture(tile,moisture);
            ClimateSystem.RebuildBiomeAt(world,tile);
        }
        world.InitializeFullTileNutrition();return world;
    }
}
