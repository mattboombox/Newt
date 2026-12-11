using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MassTeleportTests
{
    [Fact]
    public void SuccessfulTeleportSignalsArrivalOnceWithoutCreatingAnotherGameplayWave()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        GridPosition source = new(20, 10);
        var id = world.AddCritter(CritterSpecies.Deer, source);
        var arrivals = new List<GridPosition>();
        world.CritterTeleported += arrivals.Add;
        Assert.True(world.CreateMassTeleport(source, 0.2f));
        Assert.True(world.TryGetCritter(id, out var critter));
        Assert.Equal(critter.Position, Assert.Single(arrivals));
        Assert.Equal(1, world.ActiveImpactWaveCount);
        for (var i = 0; i < 30; i++) Impacts.Advance(world);
        Assert.Single(arrivals);
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(critter.Position));
        Assert.Equal(0, world.ActiveImpactWaveCount);
    }

    [Theory]
    [InlineData(WaveKind.TeleportArrival)]
    [InlineData(WaveKind.NecromancyArrival)]
    [InlineData(WaveKind.BanishArrival)]
    public void TeleportArrivalPulseCoversOnlyItsDestinationTile(WaveKind kind)
    {
        var world = new SimulationWorld(10, 10, Terrain.Plains);
        GridPosition center = new(5, 5);
        var pulse = new ImpactWaveSnapshot(center, 0.5f, 1, 0, kind);
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
            Assert.Equal(dx == 0 && dy == 0, Impacts.IsOnShockFront(world, new(center.X + dx, center.Y + dy), pulse));
    }

    [Fact]
    public void PulseStoneRecoversToUnderlyingBiomeLikeOrdinaryStone()
    {
        var world = new SimulationWorld(20, 12, Terrain.Beach) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        GridPosition center = new(5, 6), ordinaryStone = new(15, 6);
        foreach (var tile in new[] { center, ordinaryStone })
        {
            world.SetTemperature(tile, 0.5f);
            world.SetMoisture(tile, 0.5f);
            world.SetBiome(tile, Biome.Forest);
        }
        var elevation = world.GetElevation(center);
        Assert.True(Volcanism.PlaceStone(world, ordinaryStone));
        Assert.True(world.CreateMassTeleport(center, 0));
        Assert.Equal(world.GetSurfaceCoverUntilTick(ordinaryStone), world.GetSurfaceCoverUntilTick(center));
        Assert.True(LifeSystem.IsStoneBiome(world, center));
        for (var i = 0; i < 50 * SimulationWorld.TicksPerSecond; i++) world.AdvanceOneTick();
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(center));
        Assert.False(LifeSystem.IsStoneBiome(world, center));
        Assert.NotEqual(Biome.None, world.GetBiome(center));
        Assert.Equal(Terrain.Beach, world.GetTerrain(center));
        Assert.Equal(elevation, world.GetElevation(center));
        Assert.Equal(2, world.GetTileNutritionCapacity(center));
    }

    [Fact]
    public void EveryVisibleRingTileGetsStoneAndTeleportsItsCritter()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        GridPosition center = new(20, 10);
        var travelers = new List<(CritterId Id, GridPosition Position)>();
        for (var dx = -6; dx <= 6; dx++)
        {
            GridPosition tile = new(center.X + dx, center.Y);
            travelers.Add((world.AddCritter(CritterSpecies.Deer, tile), tile));
        }
        world.CreateMassTeleport(center, 0.2f);
        while (world.ActiveImpactWaveCount > 0)
        {
            var wave = world.GetImpactWave(0);
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
            {
                GridPosition tile = new(x, y);
                if (!Impacts.IsOnShockFront(world, tile, wave)) continue;
                Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(tile));
                foreach (var traveler in travelers.Where(c => c.Position == tile))
                {
                    Assert.True(world.TryGetCritter(traveler.Id, out var after));
                    Assert.NotEqual(tile, after.Position);
                }
            }
            Impacts.Advance(world);
        }
    }

    [Fact]
    public void CritterEnteringAnAlreadyReachedTileIsTeleportedWhileRingIsVisible()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        GridPosition center = new(20, 10), tile = new(21, 10);
        world.CreateMassTeleport(center, 0.5f);
        for (var i = 0; i < 3; i++) Impacts.Advance(world);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(tile));
        Assert.True(Impacts.IsOnShockFront(world, tile, world.GetImpactWave(0)));
        world.SetSurfaceCover(tile, SurfaceCover.None, 0);
        var id = world.AddCritter(CritterSpecies.Deer, tile);
        Impacts.Advance(world);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(tile));
        Assert.True(world.TryGetCritter(id, out var after));
        Assert.NotEqual(tile, after.Position);
    }

    [Fact]
    public void PulseCrossesPlanetoidFaceSeams()
    {
        const int size = 16;
        var world = new SimulationWorld(3 * size, 2 * size, Terrain.Plains) { Body = WorldBody.Planetoid };
        GridPosition center = new(4, size - 1);
        var neighbor = PlanetoidLayout.Offset(center, 0, 1, size);
        Assert.True(world.CreateMassTeleport(center, 0.2f));
        for (var i = 0; i < 20; i++) Impacts.Advance(world);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(neighbor));
        Assert.Equal(0, world.ActiveImpactWaveCount);
    }

    [Fact]
    public void FullWorldDoesNotOverwriteAnotherCritterOrLoseTheTraveler()
    {
        var world = new SimulationWorld(3, 3, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.AddCritter(CritterSpecies.Deer, new(x, y));
        var before = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        world.CreateMassTeleport(new(1, 1), 0);
        for (var i = 0; i < 5; i++) Impacts.Advance(world);
        Assert.Equal(before.Length, world.CritterCount);
        foreach (var critter in before)
        {
            Assert.True(world.TryGetCritterAt(critter.Position, out var after));
            Assert.Equal(critter.Id, after.Id);
        }
    }

    [Fact]
    public void TouchingSandwormTailRelocatesItsWholeBodyWithoutLeavingSegmentsBehind()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Desert);
        GridPosition head = new(20, 10);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Sandworm, head));
        Assert.True(world.TryGetSandwormSegment(head, out var before));
        var tail = before.TowardTail!.Value;
        world.CreateMassTeleport(tail, 0.3f);
        Assert.True(world.TryGetCritter(before.Worm, out var after));
        Assert.NotEqual(head, after.Position);
        Assert.True(world.TryGetSandwormSegment(after.Position, out var moved));
        Assert.Equal(before.Length, moved.Length);
        Assert.Equal(before.Worm, moved.Worm);
        Assert.True(world.TryGetSandwormSegment(moved.TowardTail!.Value, out var movedTail));
        Assert.Equal(after.Position, movedTail.TowardHead);
        Assert.False(world.TryGetSandwormSegment(head, out _));
        Assert.False(world.TryGetSandwormSegment(tail, out _));
        for (var i = 0; i < 25; i++) Impacts.Advance(world);
        Assert.Equal(1, world.CritterCount);
    }

    [Fact]
    public void PulseExpandsLeavesStoneAndPreservesCritterIdentityAndEnergy()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        GridPosition center = new(20, 10), edge = new(24, 10);
        var id = world.AddCritter(CritterSpecies.Deer, edge);
        var before = world.GetCritter(0);
        Assert.True(world.CreateMassTeleport(center, 0.5f));
        Assert.Equal(edge, world.GetCritter(0).Position);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(center));
        for (var i = 0; i < 40; i++) Impacts.Advance(world);
        Assert.Equal(0, world.ActiveImpactWaveCount);
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(edge));
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(new(0, 0)));
        Assert.True(world.TryGetCritter(id, out var after));
        Assert.NotEqual(edge, after.Position);
        Assert.Equal(before.Energy, after.Energy);
        Assert.Equal(before.Species, after.Species);
        Assert.True(world.TryGetCritterAt(after.Position, out var occupant));
        Assert.Equal(id, occupant.Id);
    }

    [Fact]
    public void OceanCritterArrivesOnlyInValidHabitatAndIsTeleportedOnce()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 42);
        GridPosition source = new(20, 10), destination = new(23, 10);
        world.SetTerrain(source, Terrain.Ocean);
        world.SetTerrain(destination, Terrain.Ocean);
        var id = world.AddCritter(CritterSpecies.Jellyfish, source);
        Assert.True(world.CreateMassTeleport(source, 0.5f));
        Assert.True(world.TryGetCritter(id, out var arrived));
        Assert.Equal(destination, arrived.Position);
        for (var i = 0; i < 40; i++) Impacts.Advance(world);
        Assert.True(world.TryGetCritter(id, out var after));
        Assert.Equal(destination, after.Position);
        Assert.Equal(1, world.CritterCount);
    }

    [Fact]
    public void MagnitudeChangesRadiusWithoutImpactDamageOrElevationChanges()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 17);
        GridPosition center = new(20, 10);
        var elevation = world.GetElevation(center);
        world.CreateMassTeleport(center, 0);
        Assert.Equal(1, world.GetImpactWave(0).MaximumRadius);
        Assert.Equal(WaveKind.MassTeleport, world.GetImpactWave(0).Kind);
        for (var i = 0; i < 5; i++) Impacts.Advance(world);
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(new(23, 10)));
        world.CreateMassTeleport(center, 1);
        Assert.Equal(21, world.GetImpactWave(0).MaximumRadius);
        Assert.Equal(elevation, world.GetElevation(center));
    }
}
