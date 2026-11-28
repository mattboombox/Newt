using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeEquipmentTransitionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Tile = new(3, 3);

    [Theory]
    [InlineData(CritterSpecies.ApeFarmer, false)]
    [InlineData(CritterSpecies.ApeFarmer, true)]
    [InlineData(CritterSpecies.ApeLumberjack, false)]
    [InlineData(CritterSpecies.ApeWarrior, true)]
    [InlineData(CritterSpecies.ApeRoyalGuard, true)]
    [InlineData(CritterSpecies.ApeChieftain, true)]
    [InlineData(CritterSpecies.ApeBishop, false)]
    [InlineData(CritterSpecies.ApeLudditePriest, false)]
    [InlineData(CritterSpecies.ApeBomber, true)]
    public void SicknessDropsOriginalEquipmentOnceAndDoesNotRestartWreck(CritterSpecies species, bool water)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var id = world.AddCritter(species, Tile);
        if (water) world.SetTerrain(Tile, Terrain.Ocean);
        var drops = new List<CritterSnapshot>();
        world.CritterEquipmentDropped += (critter, _) => drops.Add(critter);
        var immuneRemainder = 1 - id.Value % 2;
        Assert.True(world.TryInfectApeAt(Tile, PlagueKind.Plague, immuneRemainder));
        Assert.Equal(species, Assert.Single(drops).Species);
        Assert.Equal(PlagueKind.None, drops[0].Plague);
        Assert.Equal(water ? ShipwreckKind.Ship : (ShipwreckKind?)null, world.GetShipwreck(Tile));
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)SimulationWorld.TicksPerSecond);
        var sinking = world.GetShipwreckSinkProgress(Tile);
        Assert.True(world.TryInfectApeAt(Tile, PlagueKind.Zombie, immuneRemainder));
        Assert.Single(drops);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryReanimateApe", Private)!.Invoke(world, [0])!);
        Assert.Single(drops); // Reanimation must not release the old tools again.
        Assert.Equal(sinking, world.GetShipwreckSinkProgress(Tile));
        world.RemoveCritterAt(Tile);
        Assert.Equal(CritterSpecies.UndeadApe, drops[1].Species);
        Assert.Equal(2, drops.Count);
        Assert.Equal(sinking, world.GetShipwreckSinkProgress(Tile));
    }

    [Theory]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    public void DirectUndeadConversionDropsEquipmentAndSinksBoat(CritterSpecies undead)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        world.AddCritter(CritterSpecies.ApeFarmer, Tile);
        world.SetTerrain(Tile, Terrain.Ocean);
        var drops = new List<CritterSnapshot>();
        world.CritterEquipmentDropped += (critter, _) => drops.Add(critter);
        typeof(SimulationWorld).GetMethod("ChangeCritterSpecies", Private)!.Invoke(world, [0, undead, false, false]);
        Assert.Equal(CritterSpecies.ApeFarmer, Assert.Single(drops).Species);
        Assert.Equal(ShipwreckKind.Ship, world.GetShipwreck(Tile));
        world.RemoveCritterAt(Tile);
        Assert.Equal(undead, drops[1].Species); // The new undead role can still drop its own remains.
        Assert.Equal(2, drops.Count);
    }

    [Fact]
    public void ImmuneApeKeepsEquipmentAndBoat()
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        var id = world.AddCritter(CritterSpecies.ApeFarmer, Tile);
        world.SetTerrain(Tile, Terrain.Ocean);
        var drops = 0;
        world.CritterEquipmentDropped += (_, _) => drops++;
        Assert.False(world.TryInfectApeAt(Tile, PlagueKind.Plague, id.Value % 2));
        Assert.Equal(0, drops);
        Assert.Null(world.GetShipwreck(Tile));
    }
}
