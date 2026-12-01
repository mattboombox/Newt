using System.Numerics;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class LightningTests
{
    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.Wolf)]
    public void LightningKillsTheStruckCritterWithoutHarmingAdjacentCritters(CritterSpecies species)
    {
        var world = new SimulationWorld(20, 20, Terrain.Plains);
        GridPosition target = new(10, 10), next = new(11, 10);
        world.SetBiome(target, Biome.Grassland);
        world.SetBiome(next, Biome.Grassland);
        var struck = world.AddCritter(species, target);
        var neighbor = world.AddCritter(CritterSpecies.Deer, next);
        var elevation = world.GetElevation(target);
        Assert.True(Volcanism.CreateLightningStrike(world, target));
        Assert.False(world.TryGetCritter(struck, out _));
        Assert.True(world.TryGetCritter(neighbor, out _));
        Assert.Equal(elevation, world.GetElevation(target));
    }

    [Theory]
    [InlineData(ApeStructureKind.Village)]
    [InlineData(ApeStructureKind.Farm)]
    public void LightningLavaDestroysTheStruckBuilding(ApeStructureKind building)
    {
        var world = new SimulationWorld(24, 24, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition village = new(10, 10);
        Assert.True(world.TrySpawnTestApeVillage(village));
        var target = village;
        if (building is ApeStructureKind.Farm)
        {
            target = new(11, 10);
            world.RemoveCritterAt(target);
            Assert.True(world.TryPlaceApeBuilding(target, building));
        }
        var elevation = world.GetElevation(target);
        Assert.True(Volcanism.CreateLightningStrike(world, target));
        Assert.Null(world.GetApeStructure(target));
        Assert.Equal(SurfaceCover.Lava, world.GetSurfaceCover(target));
        Assert.Equal(elevation, world.GetElevation(target));
    }

    [Fact]
    public void ManualLightningSourceStaysAboveMaximumTerrain()
    {
        var maximumGround = ThreeDGeometry.ColumnHeight(SimulationWorld.MaximumGroundElevation);
        Assert.Equal(maximumGround + 1f, LightningVisuals.ToolSourceHeight);
        var bolt = LightningVisuals.Bolt(new(4, LightningVisuals.ToolSourceHeight, 5),
            new(4, maximumGround + 0.035f, 5), 31);
        Assert.True(bolt[0].Y > bolt[^1].Y);
        Assert.All(bolt, point => Assert.True(float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z)));
    }

    [Theory]
    [InlineData(Terrain.Plains)]
    [InlineData(Terrain.Mountain)]
    public void ManualLightningCanLeaveLavaOnOccupiedAndHighTiles(Terrain terrain)
    {
        var world = new SimulationWorld(12, 12, terrain);
        GridPosition target = new(6, 6);
        if (terrain is Terrain.Mountain) world.SetElevation(target, SimulationWorld.MaximumGroundElevation);
        var critter = world.AddCritter(CritterSpecies.Custodian, target);
        var elevation = world.GetElevation(target);
        Assert.True(Volcanism.CreateLightningStrike(world, target));
        Assert.Equal(SurfaceCover.Lava, world.GetSurfaceCover(target));
        Assert.Equal(elevation, world.GetElevation(target));
        Assert.False(world.TryGetCritter(critter, out _));
    }

    [Theory]
    [InlineData(Terrain.Ocean, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.DeepOcean, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.Shallows, SurfaceWaterKind.None, false)]
    [InlineData(Terrain.Ice, SurfaceWaterKind.None, true)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.River, false)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake, false)]
    [InlineData(Terrain.Plains, SurfaceWaterKind.FreshwaterLake, true)]
    public void WaterAndIceStrikesStillKillWithoutSpawningLava(Terrain terrain, SurfaceWaterKind water, bool frozen)
    {
        var world = new SimulationWorld(12, 12, terrain);
        GridPosition target = new(6, 6);
        world.SetTemperature(target, frozen ? 0.1f : 0.5f);
        world.SetSurfaceWater(target, water);
        var critter = world.AddCritter(CritterSpecies.Custodian, target);
        var elevation = world.GetElevation(target);
        Assert.True(Volcanism.CreateLightningStrike(world, target));
        Assert.Equal(SurfaceCover.None, world.GetSurfaceCover(target));
        Assert.Equal(terrain, world.GetTerrain(target));
        Assert.Equal(water, world.GetSurfaceWater(target));
        Assert.Equal(elevation, world.GetElevation(target));
        Assert.False(world.TryGetCritter(critter, out _));
    }

    [Fact]
    public void AboutOneInTenRainCloudSourcesCanStrikeAtFrequentIntervals()
    {
        var eligible = 0;
        for (uint seed = 0; seed < 1200; seed++)
        {
            Assert.False(LightningVisuals.CanStrike(CloudKind.White, seed));
            Assert.False(LightningVisuals.CanStrike(CloudKind.None, seed));
            if (LightningVisuals.CanStrike(CloudKind.Moist, seed)) eligible++;
            Assert.InRange(LightningVisuals.NextDelay(seed), 5, 12);
        }
        Assert.InRange(eligible, 80, 160);
    }

    [Fact]
    public void BoltIsAStableZigzagFromCloudToTargetAndFlashExpires()
    {
        Vector3 source = new(2, 10, 3), target = new(2, 0, 3);
        var bolt = LightningVisuals.Bolt(source, target, 17);
        Assert.Equal(source, bolt[0]);
        Assert.Equal(target, bolt[^1]);
        Assert.Equal(bolt, LightningVisuals.Bolt(source, target, 17));
        Assert.Contains(bolt.Skip(1).SkipLast(1), p => Math.Abs(p.X - 2) + Math.Abs(p.Z - 3) > 0.1f);
        Assert.Equal(1, LightningVisuals.Intensity(0));
        Assert.Equal(0, LightningVisuals.Intensity(LightningVisuals.Lifetime));
    }

    [Fact]
    public void LightningLeavesNormallyCoolingLavaOnDryDesertWithoutRaisingGround()
    {
        var world = new SimulationWorld(12, 12, Terrain.Plains) { SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        GridPosition target = new(6, 6);
        world.SetBiome(target, Biome.Desert);
        world.SetMoisture(target, 0);
        var elevation = world.GetElevation(target);
        Assert.True(Volcanism.CreateLightningStrike(world, target));
        Assert.Equal(SurfaceCover.Lava, world.GetSurfaceCover(target));
        Assert.Equal(elevation, world.GetElevation(target));
        for (var tick = 0; tick < 15 * SimulationWorld.TicksPerSecond; tick++) world.AdvanceOneTick();
        Assert.Equal(SurfaceCover.Stone, world.GetSurfaceCover(target));
    }
}
