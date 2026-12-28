namespace Newt.Simulation.Tests;

public sealed class IceMovementSpeedTests
{
    public static IEnumerable<object[]> Species()=>Enum.GetValues<CritterSpecies>()
        .Where(species=>species is not CritterSpecies.Sandworm).Select(species=>new object[]{species});
    [Theory]
    [MemberData(nameof(Species))]
    public void IceSheetsHaveNormalSpeedEvenAboveWaterOrGlacier(CritterSpecies species)
    {
        var world=new SimulationWorld(12,12,Terrain.Ice,42){SeaLevel=.5f};
        var tile=new GridPosition(6,6);world.AddCritter(species,tile);
        world.SetTerrain(tile,Terrain.Plains);var normal=world.GetCritterMovementIntervalTicks(0);
        world.SetTerrain(tile,Terrain.Ice);
        foreach(var water in new[]{SurfaceWaterKind.None,SurfaceWaterKind.River,SurfaceWaterKind.FreshwaterLake})
        {
            world.SetSurfaceWater(tile,water);Assert.Equal(normal,world.GetCritterMovementIntervalTicks(0));
        }
        world.SetTerrain(tile,Terrain.Glacier);world.SetElevation(tile,.1f);world.SetTemperature(tile,.01f);
        world.SetGlacierOceanCoverage(tile,true);
        Assert.Equal(Terrain.Ice,world.GetSurfaceTerrain(tile));
        Assert.Equal(normal,world.GetCritterMovementIntervalTicks(0));
    }
    [Theory]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    public void OpenWaterStillSlowsWaterWalkingUndeadButIceDoesNot(CritterSpecies species)
    {
        var world=new SimulationWorld(12,12,Terrain.Ice,42);var tile=new GridPosition(6,6);
        world.AddCritter(species,tile);var normal=world.GetCritterMovementIntervalTicks(0);
        world.SetTerrain(tile,Terrain.Ocean);Assert.Equal(normal*3,world.GetCritterMovementIntervalTicks(0));
        world.SetTerrain(tile,Terrain.Ice);Assert.Equal(normal,world.GetCritterMovementIntervalTicks(0));
    }
}
