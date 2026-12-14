using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MapTypeTransitionTests
{
    private static IEnumerable<GridPosition> Tiles(SimulationWorld world) =>
        from y in Enumerable.Range(0, world.Height)
        from x in Enumerable.Range(0, world.Width)
        select new GridPosition(x, y);

    [Theory]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    [InlineData(WorldMapShape.Planetoid)]
    public void FiveWavesMatchGeneratedGeographyAndPreserveCritters(WorldMapShape shape)
    {
        var preset = shape == WorldMapShape.Planetoid ? WorldPreset.PlanetoidMicro : WorldPreset.Micro;
        var options = new WorldGenerationOptions(preset, 42, MapType: WorldMapType.DryWorld, Shape: shape);
        var world = WorldGenerator.Generate(options);
        foreach (var tile in Tiles(world).Where(p => world.GetTerrain(p) != Terrain.MegaWall).Take(3))
            Assert.True(world.TrySpawnCritter(CritterSpecies.Deer, tile));
        var critters = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        var targetOptions = options with { MapType = WorldMapType.AllOcean };
        var target = WorldGenerator.Generate(targetOptions);
        var original = Tiles(world).Select(world.GetTerrain).ToArray();
        var notifications = 0;
        world.TerrainGeometryChanged += _ => notifications++;

        world.BeginMapTypeTransition(targetOptions);
        Assert.Equal(original, Tiles(world).Select(world.GetTerrain));
        for (var step = 1; step <= SimulationWorld.MapTypeTransitionSteps; step++)
        {
            world.AdvanceOneTick();
            Assert.Equal(0, world.Tick);
            world.AdvanceMapTypeTransition();
            Assert.Equal(step, world.MapTypeTransitionStep);
            Assert.Equal(step < SimulationWorld.MapTypeTransitionSteps, world.IsMapTypeTransitioning);
            Assert.Equal(critters.Length, world.CritterCount);
            foreach (var before in critters)
            {
                Assert.True(world.TryGetCritter(before.Id, out var after));
                Assert.Equal(before.Position, after.Position);
                Assert.Equal(before.Energy, after.Energy);
            }
            if (step == 1)
            {
                Assert.Contains(Tiles(world), p => world.GetTerrain(p) != original[p.Y * world.Width + p.X]);
                Assert.Contains(Tiles(world), p => world.GetTerrain(p) != target.GetTerrain(p));
            }
        }
        Assert.True(notifications >= SimulationWorld.MapTypeTransitionSteps);
        foreach (var tile in Tiles(world))
        {
            Assert.Equal(target.GetTerrain(tile), world.GetTerrain(tile));
            Assert.Equal(target.GetElevation(tile), world.GetElevation(tile));
            Assert.Equal(target.GetTemperature(tile), world.GetTemperature(tile));
            Assert.Equal(target.GetMoisture(tile), world.GetMoisture(tile));
            Assert.Equal(target.GetBiome(tile), world.GetBiome(tile));
            Assert.Equal(target.GetSurfaceWater(tile), world.GetSurfaceWater(tile));
            Assert.Equal(target.GetWaterSurfaceElevation(tile), world.GetWaterSurfaceElevation(tile));
            Assert.Equal(target.GetRiverConnections(tile), world.GetRiverConnections(tile));
            Assert.Equal(target.GetRiverOutflows(tile), world.GetRiverOutflows(tile));
        }
        Assert.Equal(target.HasOceans, world.HasOceans);
        Assert.Equal(target.OceanSeed, world.OceanSeed);
        Assert.Equal(target.NaturalSpringsEnabled, world.NaturalSpringsEnabled);
        world.AdvanceMapTypeTransition(); // Completion is idempotent.
        Assert.False(world.IsMapTypeTransitioning);
    }

    [Fact]
    public void FloodedBuildingsAreRemovedWithoutMovingOrDeletingResidents()
    {
        var world = new SimulationWorld(80, 48, Terrain.Plains, seed: 42);
        foreach (var tile in Tiles(world)) world.SetBiome(tile, Biome.Grassland);
        var village = new GridPosition(30, 24);
        Assert.True(world.TrySpawnTestApeVillage(village));
        var den = new GridPosition(50, 24);
        Assert.True(world.TryPlaceWolfDen(den));
        var ruin = new GridPosition(10, 24);
        typeof(SimulationWorld).GetMethod("SetApeStructure",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(world, [ruin.Y * world.Width + ruin.X, ApeStructureKind.Ruin]);
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();

        world.BeginMapTypeTransition(new(WorldPreset.Micro, 42, MapType: WorldMapType.AllOcean, Shape: WorldMapShape.Board));
        while (world.IsMapTypeTransitioning) world.AdvanceMapTypeTransition();

        Assert.Null(world.GetApeStructure(village));
        Assert.Null(world.GetApeStructure(ruin));
        Assert.Null(world.GetWolfDenCharges(den));
        Assert.Equal(residents.Length, world.CritterCount);
        foreach (var resident in residents)
        {
            Assert.True(world.TryGetCritter(resident.Id, out var survivor));
            Assert.Equal(resident.Position, survivor.Position);
        }
    }

    [Fact]
    public void SuitableBuildingsKeepTheirPositionsAndIdentity()
    {
        var options = new WorldGenerationOptions(WorldPreset.Micro, 42, MapType: WorldMapType.DryWorld, Shape: WorldMapShape.Board);
        var world = WorldGenerator.Generate(options);
        var village = Tiles(world).First(world.TrySpawnTestApeVillage);
        var villageId = world.GetApeVillageId(village);
        world.BeginMapTypeTransition(options);
        while (world.IsMapTypeTransitioning) world.AdvanceMapTypeTransition();
        Assert.Equal(ApeStructureKind.Village, world.GetApeStructure(village));
        Assert.Equal(villageId, world.GetApeVillageId(village));
    }

    [Fact]
    public void ReplacingTransitionUsesLatestTargetAndKeepsSimulationSettings()
    {
        var options = new WorldGenerationOptions(WorldPreset.Micro, 42, Shape: WorldMapShape.Board);
        var world = WorldGenerator.Generate(options);
        NaturalEvents.SetEnabled(world, false);
        SeasonSystem.SetEnabled(world, false);
        world.SentienceEnabled = false;
        var targetOptions = options with { MapType = WorldMapType.DryWorld, SeasonsEnabled=false };
        var target = WorldGenerator.Generate(targetOptions);
        world.BeginMapTypeTransition(options with { MapType = WorldMapType.AllOcean });
        world.AdvanceMapTypeTransition();
        world.BeginMapTypeTransition(targetOptions);
        while (world.IsMapTypeTransitioning) world.AdvanceMapTypeTransition();
        Assert.Equal(Tiles(target).Select(target.GetTerrain), Tiles(world).Select(world.GetTerrain));
        Assert.False(world.NaturalEventsEnabled);
        Assert.False(world.SeasonsEnabled);
        Assert.False(world.SentienceEnabled);
        Assert.False(world.NaturalSpringsEnabled);
        world.AdvanceOneTick();
        Assert.Equal(1, world.Tick);
    }

    [Theory]
    [InlineData(WorldMapType.Earth)]
    [InlineData(WorldMapType.Moon)]
    [InlineData(WorldMapType.Mars)]
    [InlineData(WorldMapType.Archipelago)]
    [InlineData(WorldMapType.Pangaea)]
    public void BoardCanChangeToPlanetaryAndProceduralTypes(WorldMapType type)
    {
        var options = new WorldGenerationOptions(WorldPreset.Micro, 42, MapType: type, Shape: WorldMapShape.Board);
        var target = WorldGenerator.Generate(options);
        var world = new SimulationWorld(80, 48, Terrain.Plains, seed: 42);
        var critter = world.AddCritter(CritterSpecies.Deer, new(40, 24));
        world.BeginMapTypeTransition(options);
        while (world.IsMapTypeTransitioning) world.AdvanceMapTypeTransition();
        Assert.Equal(target.Body, world.Body);
        Assert.Equal(Tiles(target).Select(target.GetTerrain), Tiles(world).Select(world.GetTerrain));
        Assert.True(world.TryGetCritter(critter, out var survivor));
        Assert.Equal(new GridPosition(40, 24), survivor.Position);
    }

    [Fact]
    public void SizeAndShapeChangesCannotStartATransition()
    {
        var world = WorldGenerator.Generate(new(WorldPreset.Micro, 42, Shape: WorldMapShape.Board));
        var options = new WorldGenerationOptions(WorldPreset.Micro, 42, MapType: WorldMapType.AllOcean, Shape: WorldMapShape.Board);
        Assert.Throws<ArgumentException>(() => world.BeginMapTypeTransition(options with { Preset = WorldPreset.Small }));
        Assert.Throws<ArgumentException>(() => world.BeginMapTypeTransition(options with { Shape = WorldMapShape.RingWorld }));
        Assert.False(world.IsMapTypeTransitioning);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChangingSeedPreservesCrittersAndTransitionsToNewGeneratedTerrain(bool changeType)
    {
        var options = new WorldGenerationOptions(WorldPreset.Micro, 42, Shape: WorldMapShape.Board);
        var world = WorldGenerator.Generate(options);
        var start = Tiles(world).First(p => world.TrySpawnCritter(CritterSpecies.Deer, p));
        var critter = world.GetCritter(world.CritterCount - 1);
        var next = options with { Seed = 43, MapType = changeType ? WorldMapType.DryWorld : options.MapType };
        var target = WorldGenerator.Generate(next);
        world.BeginMapTypeTransition(next);
        for (var step = 0; step < SimulationWorld.MapTypeTransitionSteps; step++)
        {
            world.AdvanceOneTick();
            world.AdvanceMapTypeTransition();
            Assert.True(world.TryGetCritter(critter.Id, out var survivor));
            Assert.Equal(start, survivor.Position);
            Assert.Equal(critter.Energy, survivor.Energy);
        }
        Assert.False(world.IsMapTypeTransitioning);
        Assert.Equal(43UL, world.Seed);
        Assert.Equal(0, world.Tick);
        Assert.Equal(Tiles(target).Select(target.GetElevation), Tiles(world).Select(world.GetElevation));
        Assert.Equal(Tiles(target).Select(target.GetTerrain), Tiles(world).Select(world.GetTerrain));
    }
}
