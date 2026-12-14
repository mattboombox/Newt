namespace Newt.Simulation.Tests;

public sealed class SurfaceFreeGasGiantTests
{
    [Fact]
    public void AtmosphericEconomyQueriesKeepSparseBuildingOwnership()
    {
        var world = Create();
        var village = new GridPosition(20, 20);
        var market = new GridPosition(21, 20);
        var villageIndex = village.Y * world.Width + village.X;
        var marketIndex = market.Y * world.Width + market.X;
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        // Seed ownership metadata only; floating building placement is a separate feature.
        var structures = (Dictionary<int, ApeStructureKind>)typeof(SimulationWorld)
            .GetField("_apeStructures", flags)!.GetValue(world)!;
        var owners = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeAuxiliaryVillages", flags)!.GetValue(world)!;
        structures[villageIndex] = ApeStructureKind.Village;
        structures[marketIndex] = ApeStructureKind.Market;
        owners[marketIndex] = villageIndex;

        Assert.Equal(village, world.GetSettlementHoverOwner(market));
        Assert.Equal(village, world.GetSettlementTerritoryOwner(market));
        Assert.Equal(SettlementFaction.Village, world.GetSettlementTerritoryFaction(market));
        Assert.Equal(Newt.Game.MapViewScale.SettlementColor(SettlementFaction.Village),
            Newt.Game.MapViewScale.TileColor(Newt.Game.MapView.Economy, world, market));
        Assert.Null(world.GetSettlementTerritoryOwner(new(22, 20)));
        Assert.Equal(0, world.StoredSurfaceTileCount);
        Assert.Null(typeof(SimulationWorld).GetField("_settlementTerritoryOwners", flags)!.GetValue(world));
    }

    [Theory]
    [InlineData(WorldMapType.GasGiant)]
    [InlineData(WorldMapType.IceGiant)]
    public void SpecialViewsCanInspectAtmosphereWithoutAllocatingGroundTerritory(WorldMapType type)
    {
        var world = WorldGenerator.Generate(new(WorldPreset.PlanetoidHuge, 42,
            MapType: type, Shape: WorldMapShape.Planetoid));
        foreach (var tile in new[] { new GridPosition(0, 0), new GridPosition(world.Width - 1, world.Height - 1) })
        {
            Assert.Null(world.GetSettlementHoverOwner(tile));
            Assert.Null(world.GetSettlementTerritoryOwner(tile));
            Assert.Equal(SettlementFaction.None, world.GetSettlementTerritoryFaction(tile));
            Assert.Equal(RiverConnection.None, world.GetSettlementTerritoryEdges(tile));
            foreach (var view in Enum.GetValues<Newt.Game.MapView>())
                Newt.Game.MapViewScale.TileColor(view, world, tile);
        }
        Assert.Equal(0, world.StoredSurfaceTileCount);
        Assert.Null(typeof(SimulationWorld).GetField("_settlementTerritoryOwners",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(world));
    }

    private static SimulationWorld Create(bool huge=false)=>WorldGenerator.Generate(new(
        huge?WorldPreset.PlanetoidHuge:WorldPreset.PlanetoidLarge,42,
        MapType:WorldMapType.GasGiant,Shape:WorldMapShape.Planetoid,Temperature:TemperatureBand.Subzero,
        SeasonsEnabled:true,OrbitalColdLevels:2));

    [Theory]
    [InlineData(false,576,384)]
    [InlineData(true,1152,768)]
    public void CoordinatesExistWithoutSurfaceStorage(bool huge,int width,int height)
    {
        var world=Create(huge);
        Assert.True(world.IsGasGiant);Assert.False(world.HasSurface);
        Assert.Equal(width,world.Width);Assert.Equal(height,world.Height);
        Assert.Equal(0,world.StoredSurfaceTileCount);
        foreach(var name in new[]{"_terrain","_elevation","_temperature","_moisture","_biomes","_surfaceWater","_occupants","_positions"})
            Assert.Empty((Array)typeof(SimulationWorld).GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(world)!);
        var tile=new GridPosition(width-1,height-1);
        Assert.Equal(Terrain.Atmosphere,world.GetTerrain(tile));Assert.Equal(Biome.None,world.GetBiome(tile));
        Assert.Equal(0,world.GetTileNutrition(tile));Assert.Null(world.GetWaterSurfaceElevation(tile));
        Assert.False(world.TrySpawnCritter(CritterSpecies.Ape,tile));
    }

    [Fact]
    public void EnvironmentEditsKeepGiantConstraintsAndSeasonalTemperatureStable()
    {
        var world=Create();var tile=new GridPosition(20,20);var temperature=world.GetTemperature(tile);
        world.NaturalEventsEnabled=false;
        SeasonSystem.AlignWithOrbit(world,0,120,true);
        for(var tick=0;tick<300;tick++)world.AdvanceOneTick();
        SeasonSystem.AlignWithOrbit(world,Math.PI,120,true);
        Assert.Equal(temperature,world.GetTemperature(tile));Assert.Equal(0,SeasonSystem.GetTemperatureChange(world,tile));
        world.ApplyEnvironmentSettings(new(WorldPreset.PlanetoidLarge,42,MapType:WorldMapType.GasGiant,
            Atmosphere:AtmosphereKind.None,Shielding:MagneticShielding.None,LifeLevel:LifeLevel.Complex,
            Moisture:WorldMoisture.High,StoneColor:StonePalette.RustRed));
        Assert.Equal(AtmosphereKind.Thick,world.Atmosphere);Assert.Equal(MagneticShielding.Strong,world.Shielding);
        Assert.Equal(LifeLevel.Sterile,world.LifeLevel);Assert.Equal(WorldMoisture.None,world.MoistureLevel);
        Assert.Equal(StonePalette.RustRed,world.StoneColor);Assert.Equal(0,world.StoredSurfaceTileCount);
        ClimateSystem.AdjustGlobalTemperature(world,0.1f);
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }

    [Fact]
    public void MeteorsDissipateWithoutTerrainWhileSurfaceEventsAreRejected()
    {
        var world=Create();world.NaturalEventsEnabled=false;var tile=new GridPosition(20,20);
        Assert.False(Volcanism.SpawnVolcano(world,tile));Assert.False(Tsunamis.Create(world,tile,0.5f));
        Assert.False(world.TryPlaceTerraformBuilding(tile,TerraformBuildingKind.GeothermalHeater));
        var impact=Impacts.CreateMeteorImpact(world,tile,0.5f);
        Assert.Equal(0,impact.CraterRadius);Assert.True(world.ActiveImpactWaveCount>0);
        for(var tick=0;tick<300;tick++)world.AdvanceOneTick();
        Assert.Equal(0,world.ActiveImpactWaveCount);Assert.Equal(Terrain.Atmosphere,world.GetTerrain(tile));
        Assert.Equal(0,world.StoredSurfaceTileCount);
    }
}
