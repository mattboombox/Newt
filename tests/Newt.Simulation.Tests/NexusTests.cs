using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class NexusTests
{
    [Fact]
    public void TenPetalsDistributeTemperatureBandsWithCoolerRemaindersAndHotCenter()
    {
        var world = new SimulationWorld(384, 384, Terrain.Plains) { Body = WorldBody.Nexus };
        ClimateSystem.RebuildTemperature(world);
        var bands = Enumerable.Range(0, NexusLayout.ArmCount)
            .Select(arm => world.GetTemperatureBand(NexusLayout.ArmPosition(world, arm))).ToArray();
        Assert.Equal(3, bands.Count(band => band == TemperatureBand.Freezing));
        Assert.Equal(3, bands.Count(band => band == TemperatureBand.Cold));
        Assert.Equal(2, bands.Count(band => band == TemperatureBand.Temperate));
        Assert.Equal(2, bands.Count(band => band == TemperatureBand.Hot));
        Assert.Equal(TemperatureBand.Hot, world.GetTemperatureBand(NexusLayout.Center(world)));
    }

    [Fact]
    public void InnerNexusIsHotAndNaturallyDryWithoutEngineeredMoistureBands()
    {
        var nexus = new SimulationWorld(96, 96, Terrain.Plains, seed: 731) { Body = WorldBody.Nexus };
        var natural = new SimulationWorld(96, 96, Terrain.Plains, seed: 731);
        ClimateSystem.RebuildTemperature(nexus);
        ClimateSystem.RebuildMoistureAndBiomes(nexus);
        ClimateSystem.RebuildMoistureAndBiomes(natural);
        for (var arm = 0; arm < NexusLayout.ArmCount; arm++)
        {
            var inner = NexusLayout.ArmPosition(nexus, arm, 0.22f);
            Assert.True(nexus.GetTemperature(inner) > 0.8f);
            Assert.Equal(nexus.GetMoisture(inner) < ClimateSystem.ParchedThreshold ? Biome.Desert : Biome.Arid,
                nexus.GetBiome(inner));
            var outer = NexusLayout.ArmPosition(nexus, arm);
            Assert.Equal(natural.GetMoisture(outer), nexus.GetMoisture(outer), 5);
            Assert.Equal(natural.GetMoisture(inner), nexus.GetMoisture(inner), 5);
        }
    }

    [Fact]
    public void OuterTemperatureTransitionsAreBroadAndContinuousAroundAllPetals()
    {
        var world = new SimulationWorld(384, 384, Terrain.Plains) { Body = WorldBody.Nexus };
        var center = NexusLayout.Center(world);
        float At(int degree)
        {
            var angle = degree * MathF.PI / 180;
            var radius = NexusLayout.Radius(world) * 0.75f;
            return NexusLayout.Temperature(world, new(center.X + (int)MathF.Round(MathF.Cos(angle) * radius),
                center.Y + (int)MathF.Round(MathF.Sin(angle) * radius)));
        }
        Assert.Equal(0.9f, NexusLayout.Temperature(world, center), 4);
        for (var degree = 0; degree < 360; degree++) Assert.InRange(Math.Abs(At(degree + 1) - At(degree)), 0, 0.06f);
    }

    [Fact]
    public void PetalTerrainIsDeterministicAndVariesBetweenArmsAndSeeds()
    {
        var world = new SimulationWorld(192, 192, Terrain.Plains) { Body = WorldBody.Nexus };
        var first = WorldGenerator.GenerateNexusElevations(world, 731);
        Assert.Equal(first, WorldGenerator.GenerateNexusElevations(world, 731));
        var second = WorldGenerator.GenerateNexusElevations(world, 19);
        var profiles = new List<double[]>();
        for (var arm = 0; arm < NexusLayout.ArmCount; arm++)
        {
            var profile = new List<double>();
            for (var step = 55; step <= 90; step++)
            {
                var tile = NexusLayout.ArmPosition(world, arm, step / 100f);
                Assert.Equal(arm, NexusLayout.ArmIndex(world, tile));
                var index = tile.Y * world.Width + tile.X;
                profile.Add(first[index]);
                Assert.NotEqual(first[index], second[index]);
            }
            Assert.True(profile.Max() - profile.Min() > 0.01);
            Assert.All(profiles, previous => Assert.False(previous.SequenceEqual(profile)));
            profiles.Add(profile.ToArray());
        }
    }

    [Fact]
    public void IndependentPetalsStillRespectRequestedLandCoverage()
    {
        double LandCoverage(double fraction)
        {
            var world = WorldGenerator.Generate(new(new("Test Nexus", 192, 192), 731,
                LandFraction: fraction, MapType: WorldMapType.Nexus));
            var elevations = new List<float>();
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                if (!NexusLayout.IsWall(world, new(x, y)))
                    elevations.Add(world.GetElevation(new(x, y)));
            return elevations.Count(value => value >= 0) / (double)elevations.Count;
        }
        Assert.InRange(LandCoverage(0.3), 0.27, 0.33);
        Assert.InRange(LandCoverage(0.7), 0.67, 0.73);
    }

    [Fact]
    public void StructuralWallsPreserveCustodiansAndRemoveOtherOccupants()
    {
        var world = new SimulationWorld(20, 20, Terrain.Plains) { Body = WorldBody.Nexus };
        var apeTile = NexusLayout.ArmPosition(world, 0, 0.5f);
        var custodianTile = NexusLayout.ArmPosition(world, 5, 0.5f);
        var ape = world.AddCritter(CritterSpecies.Ape, apeTile);
        var custodian = world.AddCritter(CritterSpecies.Custodian, custodianTile);
        world.SetStructuralTerrain(new(0, 0), Terrain.MegaWall, SimulationWorld.MegaWallElevation);
        Assert.Equal(2, world.CritterCount);
        world.SetStructuralTerrain(apeTile, Terrain.MegaWall, SimulationWorld.MegaWallElevation);
        world.SetStructuralTerrain(custodianTile, Terrain.MegaWall, SimulationWorld.MegaWallElevation);
        Assert.False(world.TryGetCritter(ape, out _));
        Assert.True(world.TryGetCritter(custodian, out var survivor));
        Assert.Equal(custodianTile, survivor.Position);
        Assert.Equal(1, world.CritterCount);
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.Ape));
        Assert.Equal(1, world.GetCritterCount(CritterSpecies.Custodian));
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void FreshwaterChangesNexusMoistureAndBiome(SurfaceWaterKind water)
    {
        var world = new SimulationWorld(384, 384, Terrain.Plains, seed: 731) { Body = WorldBody.Nexus };
        var target = NexusLayout.ArmPosition(world, 8);
        world.SetTemperature(target, 0.84f);
        world.SetElevation(target, 0.1f);
        ClimateSystem.RebuildMoistureAndBiomes(world);
        var before = world.GetMoisture(target);
        Assert.Equal(Biome.Desert, world.GetBiome(target));
        world.SetSurfaceWater(target, water);
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.True(world.GetMoisture(target) > before + 0.4f);
        Assert.NotEqual(Biome.Desert, world.GetBiome(target));
        world.SetSurfaceWater(target, SurfaceWaterKind.None);
        ClimateSystem.RebuildMoistureAndBiomes(world);
        Assert.Equal(before, world.GetMoisture(target), 5);
        Assert.Equal(Biome.Desert, world.GetBiome(target));
    }

    [Fact]
    public void TemperatureBlendsAtPetalBoundariesIncludingAngularSeam()
    {
        var world = new SimulationWorld(384, 384, Terrain.Plains) { Body = WorldBody.Nexus };
        var center = NexusLayout.Center(world);
        GridPosition Boundary(float degrees)
        {
            var angle = degrees * MathF.PI / 180 - MathF.PI / 2;
            var radius = NexusLayout.Radius(world) * 0.72f;
            return new(center.X + (int)MathF.Round(MathF.Cos(angle) * radius),
                center.Y + (int)MathF.Round(MathF.Sin(angle) * radius));
        }
        Assert.InRange(NexusLayout.Temperature(world, Boundary(90)), 0.12f, 0.20f);
        Assert.InRange(NexusLayout.Temperature(world, Boundary(342)), 0.30f, 0.60f);
        Assert.Equal(0.06f, NexusLayout.Temperature(world, NexusLayout.ArmPosition(world, 0)), 4);
        Assert.Equal(0.84f, NexusLayout.Temperature(world, NexusLayout.ArmPosition(world, 9)), 4);
    }

    [Fact]
    public void CentralOpeningLeavesSeededTerrainWithoutAHubPortal()
    {
        SimulationWorld Generate(ulong seed) => WorldGenerator.Generate(new(new("Test Nexus", 96, 96),
            seed, MapType: WorldMapType.Nexus));
        var first = Generate(19);
        var second = Generate(731);
        var center = NexusLayout.Center(first);
        var hub = NexusLayout.ArmPosition(first, 0, 0.25f);
        Assert.False(NexusLayout.Contains(first, center));
        Assert.False(first.HasTeleporter(center));
        Assert.False(first.TrySpawnCritter(CritterSpecies.Ape, center));
        Assert.NotEqual(first.GetElevation(hub), second.GetElevation(hub));
        Assert.False(first.HasTeleporter(hub));
        Assert.False(second.HasTeleporter(hub));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NexusHasTenPetalPortalsAndOppositeFabricators(bool mega)
    {
        var world = WorldGenerator.Generate(new(mega ? WorldPreset.NexusMega : WorldPreset.Nexus,
            731, MapType: WorldMapType.Nexus));
        Assert.Equal(WorldBody.Nexus, world.Body);
        Assert.False(world.SeasonsEnabled);
        SeasonSystem.SetEnabled(world, true);
        Assert.False(world.SeasonsEnabled);
        var center = NexusLayout.Center(world);
        Assert.False(NexusLayout.Contains(world, center));
        Assert.False(world.HasTeleporter(NexusLayout.ArmPosition(world, 0, 0.25f)));
        var expected = new[] { TemperatureBand.Freezing, TemperatureBand.Freezing, TemperatureBand.Freezing,
            TemperatureBand.Cold, TemperatureBand.Cold, TemperatureBand.Cold,
            TemperatureBand.Temperate, TemperatureBand.Temperate, TemperatureBand.Hot, TemperatureBand.Hot };
        for (var arm = 0; arm < NexusLayout.ArmCount; arm++)
        {
            var position = NexusLayout.ArmPosition(world, arm);
            Assert.True(world.HasTeleporter(position));
            Assert.Equal(expected[arm], world.GetTemperatureBand(position));
        }
        Assert.Equal(NexusLayout.ArmCount, world.TeleporterCount);
        var terrainKinds = new HashSet<Terrain>();
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            if (NexusLayout.Contains(world, new(x, y))) terrainKinds.Add(world.GetTerrain(new(x, y)));
        Assert.Contains(Terrain.Hills, terrainKinds);
        Assert.Contains(Terrain.Mountain, terrainKinds);
        Assert.Contains(Terrain.Ocean, terrainKinds);
        Assert.Contains(Terrain.Shallows, terrainKinds);
        Assert.Equal(mega ? 2 : 1, world.CustodianFabricators.Count);
        Assert.Equal(mega ? 10 : 5, world.GetCritterCount(CritterSpecies.Custodian));
        Assert.All(world.CustodianFabricators, position =>
        {
            Assert.True(NexusLayout.Contains(world, position));
            Assert.Equal(Terrain.MegaWall, world.GetTerrain(position));
        });
        if (mega)
        {
            Assert.Equal(world.CustodianFabricators[0].X, world.CustodianFabricators[1].X);
            Assert.Equal(2 * center.Y, world.CustodianFabricators.Sum(position => position.Y));
        }
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            if (NexusLayout.IsWall(world, new(x, y)))
                Assert.Equal(Terrain.MegaWall, world.GetTerrain(new(x, y)));
        Assert.False(world.TrySpawnCritter(CritterSpecies.Ape, new(0, 0)));
        Assert.False(world.TryAddCritter(CritterSpecies.Custodian, new(0, 0)));
    }

    [Fact]
    public void NexusWallsSurviveClimateRebuildAndPortalRemovalIsRepairable()
    {
        var world = WorldGenerator.Generate(new(new("Test Nexus", 96, 96), 19, MapType: WorldMapType.Nexus));
        var wall = world.CustodianFabricator!.Value;
        world.SetElevation(wall, -0.5f);
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(Terrain.MegaWall, world.GetTerrain(wall));
        Assert.Equal(SimulationWorld.MegaWallElevation, world.GetElevation(wall));
        var portal = NexusLayout.ArmPosition(world, 3);
        Assert.True(world.RemoveTeleporterAt(portal));
        for (var tick = 0; tick < SimulationWorld.CustodianRecruitmentIntervalTicks; tick++)
            world.AdvanceOneTick();

        Assert.True(world.HasTeleporter(portal));
        Assert.Equal(NexusLayout.ArmCount, world.TeleporterCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockedNexusPortalGetsAnAlternativeInTheSameBranch(bool afterGeneration)
    {
        var world = new SimulationWorld(96, 96, Terrain.Plains) { Body = WorldBody.Nexus };
        TerrainClassifier.ApplyMegaWalls(world);
        const int arm = 6;
        var blocked = NexusLayout.ArmPosition(world, arm);

        if (afterGeneration)
        {
            world.SeedNexusTeleporters();
            Assert.True(world.HasTeleporter(blocked));
        }
        world.SetSurfaceCover(blocked, SurfaceCover.Lava, long.MaxValue);
        if (afterGeneration)
        {
            for (var tick = 0; tick < SimulationWorld.CustodianRecruitmentIntervalTicks; tick++)
                world.AdvanceOneTick();
        }
        else
        {
            world.SeedNexusTeleporters();
        }

        Assert.False(world.HasTeleporter(blocked));
        Assert.Equal(NexusLayout.ArmCount, world.TeleporterCount);
        var replacement = Assert.Single(
            from y in Enumerable.Range(blocked.Y - 1, 3)
            from x in Enumerable.Range(blocked.X - 1, 3)
            let site = new GridPosition(x, y)
            where world.HasTeleporter(site)
            select site);
        Assert.Equal(arm, NexusLayout.ArmIndex(world, replacement));

        world.SetSurfaceCover(blocked, SurfaceCover.None, 0);
        world.AddCritter(CritterSpecies.Custodian, blocked);
        for (var tick = 0; tick < SimulationWorld.CustodianRecruitmentIntervalTicks; tick++)
            world.AdvanceOneTick();
        Assert.Equal(NexusLayout.ArmCount, world.TeleporterCount);
        Assert.True(world.HasTeleporter(replacement));
    }
}
