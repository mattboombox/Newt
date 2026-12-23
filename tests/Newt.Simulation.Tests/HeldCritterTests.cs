using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class HeldCritterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlayerCanPlaceHeldLandCrittersOnUnsuitableTerrainLocallyOrAcrossWorlds(bool travel)
    {
        foreach (var terrain in new[] { Terrain.Ocean, Terrain.Mountain, Terrain.MegaWall })
        {
            var source = World(); var destination = travel ? World() : source;
            var origin = new GridPosition(8, 8); var target = new GridPosition(20, 15);
            var id = source.AddCritter(CritterSpecies.Deer, origin);
            var before = source.GetCritter(0);
            Assert.True(source.TryPickUpCritter(origin, out _));
            destination.SetTerrain(target, terrain);
            Assert.True(source.TryTransferHeldCritterTo(destination, id, target, out var placed, ignoreEnvironment: true));
            Assert.True(destination.TryGetCritter(placed, out var after));
            Assert.Equal(target, after.Position); Assert.Equal(before.Energy, after.Energy);
            Assert.False(after.IsHeld);
            Assert.True(destination.TryPickUpCritter(target, out _));
        }
    }

    [Fact]
    public void PlayerCanMoveFishOntoDryLandAndStillCannotOverwriteAnotherCritter()
    {
        var world = World(); var origin = new GridPosition(8, 8); var target = new GridPosition(20, 15);
        world.SetTerrain(origin, Terrain.Ocean);
        var id = world.AddCritter(CritterSpecies.Fish, origin);
        Assert.True(world.TryPickUpCritter(origin, out _));
        world.AddCritter(CritterSpecies.Deer, target);
        Assert.False(world.TryPlaceHeldCritter(id, target, ignoreEnvironment: true));
        Assert.True(world.IsCritterHeld(id));
        world.RemoveCritterAt(target);
        Assert.True(world.TryPlaceHeldCritter(id, target, ignoreEnvironment: true));
        Assert.True(world.TryGetCritterAt(target, out var fish));
        Assert.Equal(CritterSpecies.Fish, fish.Species);
    }

    [Fact]
    public void PlayerCanPlaceSandwormOffDesertWithItsBodyIntact()
    {
        var source = World(Biome.Desert); var destination = World(Biome.Grassland);
        var id = source.AddCritter(CritterSpecies.Sandworm, new(8, 8));
        Assert.True(source.TryPickUpCritter(new(8, 8), out _));
        Assert.True(source.TryTransferHeldCritterTo(destination, id, new(20, 15), out var placed, ignoreEnvironment: true));
        Assert.True(destination.TryGetSandwormSegment(new(20, 15), out var segment));
        Assert.Equal(placed, segment.Worm); Assert.Equal(2, segment.Length);
    }

    [Fact]
    public void PlayerCanPlaceAndPickUpAgainOnAnAirlessSterileWorld()
    {
        var source = World(); var destination = World(); destination.SetAtmosphere(AtmosphereKind.None);
        var id = source.AddCritter(CritterSpecies.Deer, new(8, 8));
        Assert.True(source.TryPickUpCritter(new(8, 8), out _));
        Assert.True(source.TryTransferHeldCritterTo(destination, id, new(20, 15), out var placed, ignoreEnvironment: true));
        Assert.True(destination.TryGetCritter(placed, out _));
        Assert.True(destination.TryPickUpCritter(new(20, 15), out _));
    }

    [Fact]
    public void TravelMovesOneCritterWithoutDeathAndPreservesEnergyDiseaseAndFertility()
    {
        var source = World();
        var destination = World();
        var origin = new GridPosition(8, 8);
        var id = source.AddCritter(CritterSpecies.Ape, origin);
        source.TryInfectApeAt(origin, PlagueKind.Mega, 0);
        var births = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_critterBirthCounts", Private)!.GetValue(source)!;
        births[id.Value] = 1;
        var before = source.GetCritter(0);
        var deaths = 0; var equipment = 0;
        source.CritterDied += (_, _) => deaths++;
        source.CritterEquipmentDropped += (_, _) => equipment++;
        Assert.True(source.TryPickUpCritter(origin, out _));
        Assert.True(source.TryTransferHeldCritterTo(destination, id, new(20, 15), out var moved));
        Assert.False(source.TryGetCritter(id, out _));
        Assert.Equal(0, source.CritterCount);
        Assert.Equal(1, destination.CritterCount);
        Assert.True(destination.TryGetCritter(moved, out var after));
        Assert.Equal(before.Species, after.Species);
        Assert.Equal(before.Energy, after.Energy);
        Assert.Equal(before.Plague, after.Plague);
        Assert.Equal(before.BirthLimit, after.BirthLimit);
        Assert.Equal(before.BirthsRemaining, after.BirthsRemaining);
        Assert.False(after.IsHeld);
        Assert.Equal(0, deaths);
        Assert.Equal(0, equipment);
    }

    [Fact]
    public void FailedTravelPlacementKeepsCritterProtectedInSource()
    {
        var source = World(); var destination = World();
        var id = source.AddCritter(CritterSpecies.Deer, new(8, 8));
        source.TryPickUpCritter(new(8, 8), out _);
        destination.AddCritter(CritterSpecies.Deer, new(20, 15));
        Assert.False(source.TryTransferHeldCritterTo(destination, id, new(20, 15), out _));
        destination.SetTerrain(new(21, 15), Terrain.Ocean);
        Assert.False(source.TryTransferHeldCritterTo(destination, id, new(21, 15), out _));
        Assert.True(source.IsCritterHeld(id));
        Assert.Equal(1, source.CritterCount);
        Assert.Equal(1, destination.CritterCount);
        Assert.True(source.TryTransferHeldCritterTo(destination, id, new(22, 15), out _));
    }

    [Fact]
    public void SandwormTravelsWithItsWholeBody()
    {
        var source = World(Biome.Desert); var destination = World(Biome.Desert);
        var id = source.AddCritter(CritterSpecies.Sandworm, new(8, 8));
        source.TryGetSandwormSegment(new(8, 8), out var before);
        source.TryPickUpCritter(new(8, 8), out _);
        Assert.True(source.TryTransferHeldCritterTo(destination, id, new(20, 15), out var moved));
        Assert.True(destination.TryGetSandwormSegment(new(20, 15), out var after));
        Assert.Equal(before.Length, after.Length);
        Assert.Equal(moved, after.Worm);
        Assert.Equal(0, source.CritterCount);
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static SimulationWorld World(Biome biome = Biome.Grassland)
    {
        var world = new SimulationWorld(40, 30, Terrain.Plains) { SeasonsEnabled = false, ApeVillageMergingEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), biome);
        return world;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HoldingPausesMovementBirthsHungerAndDiseaseAndDropRetainsIdentity(bool sick)
    {
        var world = World();
        var origin = new GridPosition(8, 8);
        var id = world.AddCritter(CritterSpecies.Ape, origin);
        if (sick) Assert.True(world.TryInfectApeAt(origin, PlagueKind.Plague, 0));
        var before = world.GetCritter(0);
        var metabolism = ((long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks", Private)!.GetValue(world)!)[0];
        Assert.True(world.TryPickUpCritter(origin, out var picked));
        Assert.Equal(id, picked);
        Assert.False(world.IsOccupied(origin));
        for (var tick = 0; tick < 180 * SimulationWorld.TicksPerSecond; tick++) world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id, out var held));
        Assert.True(held.IsHeld);
        Assert.Equal(before.Energy, held.Energy);
        Assert.Equal(before.BirthsRemaining, held.BirthsRemaining);
        Assert.Equal(1, world.CritterCount);
        var destination = new GridPosition(20, 15);
        Assert.True(world.TryPlaceHeldCritter(id, destination));
        Assert.True(world.TryGetCritterAt(destination, out var placed));
        Assert.Equal(id, placed.Id);
        Assert.False(placed.IsHeld);
        Assert.Equal(before.Energy, placed.Energy);
        Assert.True(((long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks", Private)!.GetValue(world)!)[0] >= world.Tick + metabolism);
        if (sick)
        {
            var plagues = (Dictionary<int, (PlagueKind Kind, long InfectedTick, long DrainTick)>)typeof(SimulationWorld)
                .GetField("_plagues", Private)!.GetValue(world)!;
            Assert.Equal(world.Tick + SimulationWorld.PlagueDrainIntervalTicks, plagues[id.Value].DrainTick);
        }
    }

    [Fact]
    public void FailedPlacementRetainsCritterAndHeldStateSurvivesArrayCompactionAndTileHazards()
    {
        var world = World();
        world.AddCritter(CritterSpecies.Deer, new(4, 4));
        var origin = new GridPosition(8, 8);
        var id = world.AddCritter(CritterSpecies.Ape, origin);
        Assert.True(world.TryPickUpCritter(origin, out _));
        world.RemoveCritterAt(new(4, 4)); // Move held critter's array slot.
        world.AddCritter(CritterSpecies.Deer, origin);
        Assert.False(world.TryPlaceHeldCritter(id, origin));
        Assert.False(world.TryPlaceHeldCritter(id, new(-1, 0)));
        world.SetTerrain(new(15, 15), Terrain.Ocean);
        Assert.False(world.TryPlaceHeldCritter(id, new(15, 15)));
        world.RemoveCritterAt(origin);
        world.SetSurfaceCover(origin, SurfaceCover.Lava, long.MaxValue);
        Assert.True(world.IsCritterHeld(id));
        Assert.True(world.TryGetCritter(id, out var protectedApe));
        Assert.Equal(CritterNutritions.Get(CritterSpecies.Ape).InitialEnergy, protectedApe.Energy);
        Assert.True(world.TryPlaceHeldCritter(id, new(20, 15)));
        Assert.Equal(1, world.CritterCount);
    }

    [Fact]
    public void SandwormCanBePickedUpByItsTailAndPlacedWithItsBodyIntact()
    {
        var world = World(Biome.Desert);
        var id = world.AddCritter(CritterSpecies.Sandworm, new(8, 8));
        var tail = Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .First(position => world.TryGetSandwormSegment(position, out var segment) && segment.Index > 0);
        Assert.True(world.TryPickUpCritter(tail, out var picked));
        Assert.Equal(id, picked);
        Assert.False(world.TryGetSandwormSegment(tail, out _));
        for (var tick = 0; tick < 20; tick++) world.AdvanceOneTick();
        var destination = new GridPosition(20, 15);
        Assert.True(world.TryPlaceHeldCritter(id, destination));
        Assert.True(world.TryGetSandwormSegment(destination, out var head));
        Assert.Equal(id, head.Worm);
        Assert.Equal(2, head.Length);
    }

    [Fact]
    public void DisablingLifeSafelyClearsHeldCritters()
    {
        var world = World();
        var id = world.AddCritter(CritterSpecies.Ape, new(8, 8));
        Assert.True(world.TryPickUpCritter(new(8, 8), out _));
        LifeSystem.SetEnabled(world, false);
        Assert.Equal(0, world.CritterCount);
        Assert.False(world.IsCritterHeld(id));
    }
}
