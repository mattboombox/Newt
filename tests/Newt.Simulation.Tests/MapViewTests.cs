using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class MapViewTests
{
    [Fact]
    public void CulturelessSettlementsHaveStableDistinctGrayShades()
    {
        var shades = Enumerable.Range(1, 16).Select(id => MapViewScale.SettlementColor(SettlementFaction.Village, id)).ToArray();
        Assert.Equal(16, shades.Distinct().Count());
        Assert.All(shades, shade => { Assert.Equal(shade.R, shade.G); Assert.Equal(shade.R, shade.B); });
        Assert.Equal(shades[0], MapViewScale.SettlementColor(SettlementFaction.Village, 1));
    }

    [Fact]
    public void WarTypeHoverColorsOnlyGrayFactionsAndPreservesCultureAndWolfColors()
    {
        foreach (var faction in Enum.GetValues<SettlementFaction>())
        {
            var attacking = MapViewScale.WarHoverColor(faction, true);
            var defending = MapViewScale.WarHoverColor(faction, false);
            if (faction is SettlementFaction.None or SettlementFaction.Village)
            {
                Assert.Equal(((byte)195, (byte)65, (byte)65), attacking!.Value);
                Assert.Equal(((byte)65, (byte)110, (byte)200), defending!.Value);
            }
            else
            {
                Assert.Null(attacking);
                Assert.Null(defending);
            }
        }
    }

    [Fact]
    public void SettlementChartHidesRoamingLichAndItsArmyUntilNecropolis()
    {
        var world = new SimulationWorld(30, 30, Terrain.Plains, seed: 17);
        var id = world.AddCritter(CritterSpecies.Lich, new(15, 15));
        var ape = world.AddCritter(CritterSpecies.Ape, new(16, 15));
        for (var i = 0; i < 100 && world.TryGetCritter(ape, out var victim) && victim.Species is CritterSpecies.Ape; i++)
            world.CommitEncounter(new(15, 15), new(16, 15));
        Assert.True(world.TryGetCritter(ape, out var undead));
        Assert.Equal(CritterSpecies.UndeadApe, undead.Species);
        Assert.Empty(world.GetVillagePopulations());
        // Found the existing lich's city rather than spawning another lich.
        var campaigns=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_lichCampaigns",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(world)!;
        var state=campaigns[id.Value]!;
        state.GetType().GetField("Kills")!.SetValue(state,SimulationWorld.NecropolisFoundingKills);
        typeof(SimulationWorld).GetMethod("AdvanceNecropolises",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(world,null);
        var army = Assert.Single(world.GetVillagePopulations());

        Assert.Equal(id, army.Lich);
        Assert.False(army.IsRoamingLich);
        Assert.True(army.IsNecropolis);
        Assert.True(army.Counts[CritterSpecies.UndeadWarrior] > 0);
        Assert.True(army.Counts[CritterSpecies.UndeadApe] > 0);
        foreach (var species in new[] { CritterSpecies.Lich, CritterSpecies.UndeadApe, CritterSpecies.UndeadWarrior })
            Assert.Equal(world.GetCritterCount(species), army.Counts.GetValueOrDefault(species));
    }

    [Theory]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.UndeadApe)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    public void LichArmyAppearsInSettlementViewWithoutNecropolis(CritterSpecies species)
    {
        var world = new SimulationWorld(20, 20, Terrain.Plains, seed: 17);
        var id = world.AddCritter(species, new(10, 10));

        Assert.Null(world.GetNecropolisPopulationHome(id));
        Assert.Equal(SettlementFaction.Necropolis, world.GetSettlementMemberFaction(id));
        Assert.Null(world.GetSettlementMemberHome(id));
    }

    [Fact]
    public void SpecialViewIceAndLakeOverlaysPreserveTheDisplayedFieldColor()
    {
        foreach (var view in Enum.GetValues<MapView>().Where(MapViewScale.IsDataView))
        foreach (var amount in new[] { 0f, 0.5f, 1f })
        {
            var field = view is MapView.Economy
                ? MapViewScale.SettlementColor(SettlementFaction.Barbarian, 5)
                : MapViewScale.Color(view, amount);
            foreach (var ice in new[] { false, true })
            {
                var sheet = MapViewScale.SurfaceOverlay(view, ice, lake: true, field);
                Assert.Equal(field, (sheet.R, sheet.G, sheet.B));
                var alpha = sheet.A / 255f;
                Assert.InRange(Math.Abs(field.R - (sheet.R * alpha + field.R * (1 - alpha))), 0, 0.001f);
                Assert.InRange(Math.Abs(field.G - (sheet.G * alpha + field.G * (1 - alpha))), 0, 0.001f);
                Assert.InRange(Math.Abs(field.B - (sheet.B * alpha + field.B * (1 - alpha))), 0, 0.001f);
            }
        }
    }

    [Fact]
    public void IceSheetsRemainOutlinedWithoutDrawingInternalSharedEdges()
    {
        var world = new SimulationWorld(4, 4, Terrain.DeepOcean);
        var tile = new GridPosition(1, 1);
        var neighbor = new GridPosition(2, 1);
        world.SetTerrain(tile, Terrain.Ice);
        world.SetTerrain(neighbor, Terrain.Ice);
        Assert.Equal(RiverConnection.North | RiverConnection.South | RiverConnection.West,
            MapViewScale.IceOutline(world, tile));
        Assert.Equal(RiverConnection.None, MapViewScale.IceOutline(world, new(0, 0)));
        world.SetTerrain(neighbor, Terrain.DeepOcean);
        Assert.Equal(RiverConnection.North | RiverConnection.South | RiverConnection.East | RiverConnection.West,
            MapViewScale.IceOutline(world, tile));
    }

    [Fact]
    public void BarbarianCampColorsAreStableDistinctShadesOfRed()
    {
        var shades = Enumerable.Range(1, 16).Select(id => MapViewScale.SettlementColor(SettlementFaction.Barbarian, id)).ToArray();
        Assert.Equal(16, shades.Distinct().Count());
        foreach (var shade in shades)
        {
            Assert.InRange(shade.R, (byte)177, (byte)213);
            Assert.True(shade.R > shade.G + 80 && shade.R > shade.B + 80);
        }
        Assert.Equal(MapViewScale.SettlementColor(SettlementFaction.Monarchy),
            MapViewScale.SettlementColor(SettlementFaction.Monarchy, 3));
    }

    [Fact]
    public void EveryViewUsesTranslucentIceAndLakeSheetsAndKeepsFieldColorsReadable()
    {
        foreach (var view in Enum.GetValues<MapView>())
        {
            var ice = MapViewScale.SurfaceOverlay(view, ice: true, lake: false);
            var lake = MapViewScale.SurfaceOverlay(view, ice: false, lake: true);
            var frozenLake = MapViewScale.SurfaceOverlay(view, ice: true, lake: true);
            Assert.InRange(ice.A, (byte)1, (byte)254);
            Assert.InRange(lake.A, (byte)1, (byte)254);
            Assert.Equal(ice, frozenLake);
            Assert.NotEqual(ice, lake);
            if (view is not (MapView.Normal or MapView.Orbital))
            {
                Assert.True(ice.A < 128);
                Assert.True(lake.A < 128);
                // Most of the underlying data color survives compositing.
                Assert.True(1f - lake.A / 255f > 0.75f);
            }
        }
    }

    [Theory]
    [InlineData(356)]
    [InlineData(280)]
    public void NutrientSpectrumBandsCoverBarAndCenterEveryUnitMarker(int width)
    {
        var nextLeft = 0;
        for (var value = 0; value <= MapViewScale.NutrientScaleMaximum; value++)
        {
            var band = MapViewScale.NutrientBand(width, value);
            Assert.Equal(nextLeft, band.Left);
            Assert.True(band.Width > 0);
            Assert.InRange(Math.Abs((band.Left + (band.Width - 1) / 2f) - band.Center), 0, 0.5f);
            nextLeft += band.Width;
        }
        Assert.Equal(width, nextLeft);
        Assert.Equal(MapViewScale.NutrientBand(width, 12), MapViewScale.NutrientBand(width, 50));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(12)]
    public void NutrientTilesGrowDarkerAsNutritionIncreases(int nutrition)
    {
        var world = new SimulationWorld(1, 1, Terrain.Mountain);
        typeof(SimulationWorld).GetMethod("AddTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(world, [0, nutrition]);
        var color = MapViewScale.TileColor(MapView.Nutrient, world, new(0, 0));
        Assert.NotEqual(((byte)255, (byte)255, (byte)255), color);
        Assert.Equal(MapViewScale.Color(MapView.Nutrient, MapViewScale.Normalize(MapView.Nutrient, nutrition)), color);
        if (nutrition > 0)
        {
            var lower = MapViewScale.Color(MapView.Nutrient, MapViewScale.Normalize(MapView.Nutrient, nutrition - 1));
            Assert.True(color.R + color.G + color.B < lower.R + lower.G + lower.B);
        }
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void FreshwaterTilesRetainTheirNutrientColor(SurfaceWaterKind water)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetTemperature(tile, 0.5f);
        world.SetSurfaceWater(tile, water);
        Assert.Equal(3, world.GetTileNutrition(tile));
        Assert.Equal(MapViewScale.Color(MapView.Nutrient, 0.25f), MapViewScale.TileColor(MapView.Nutrient, world, tile));
        Assert.NotEqual(((byte)255, (byte)255, (byte)255), MapViewScale.TileColor(MapView.Nutrient, world, tile));
    }

    [Fact]
    public void CoastlineMarksOnlySeaLandBoundariesIncludingFrozenSeas()
    {
        var world = new SimulationWorld(8, 8, Terrain.Ocean);
        var sea = new GridPosition(3, 3);
        world.SetTerrain(new(4, 3), Terrain.Beach);
        Assert.Equal(RiverConnection.East, MapViewScale.CoastlineOutline(world, sea));
        Assert.Equal(RiverConnection.None, MapViewScale.CoastlineOutline(world, new(0, 3)));
        Assert.Equal(RiverConnection.None, MapViewScale.CoastlineOutline(world, new(4, 3)));
        world.SetTerrain(sea, Terrain.Ice);
        Assert.Equal(RiverConnection.East, MapViewScale.CoastlineOutline(world, sea));
        world.SetSurfaceWater(sea, SurfaceWaterKind.FreshwaterLake);
        Assert.Equal(RiverConnection.None, MapViewScale.CoastlineOutline(world, sea));
        world.SetSurfaceWater(sea, SurfaceWaterKind.None);
        world.HasOceans = false;
        Assert.Equal(RiverConnection.None, MapViewScale.CoastlineOutline(world, sea));
    }

    [Fact]
    public void CoastlineTracksWrappingAndRotatedPlanetoidNeighbors()
    {
        var ring = new SimulationWorld(8, 8, Terrain.Ocean) { Body = WorldBody.RingWorld };
        ring.SetTerrain(new(7, 3), Terrain.Plains);
        Assert.Equal(RiverConnection.West, MapViewScale.CoastlineOutline(ring, new(0, 3)));

        const int size = 4;
        var globe = new SimulationWorld(size * 3, size * 2, Terrain.Ocean) { Body = WorldBody.Planetoid };
        var tile = new GridPosition(size - 1, 1);
        globe.SetTerrain(PlanetoidLayout.Offset(tile, 1, 0, size), Terrain.Plains);
        Assert.Equal(RiverConnection.East, MapViewScale.CoastlineOutline(globe, tile));
    }

    [Fact]
    public void NormalHotClimateStaysMagentaWhileOnlyLavaReachesWhite()
    {
        Assert.Equal(1f, MapViewScale.Normalize(MapView.Temperature, 1.2f));
        var hot = MapViewScale.Normalize(MapView.Temperature, 1f);
        Assert.True(hot < 1f);
        Assert.Equal(((byte)255, (byte)0, (byte)255), MapViewScale.Color(MapView.Temperature, hot));
        Assert.Equal(((byte)255, (byte)255, (byte)255), MapViewScale.Color(MapView.Temperature, 1));
    }

    [Fact]
    public void RiverMarkingsFollowChannelsAndLeaveBanksUnpainted()
    {
        var straight = MapViewScale.RiverChannelRectangles(RiverConnection.North | RiverConnection.South).ToArray();
        Assert.True(Painted(straight, 0.5f, 0.01f));
        Assert.True(Painted(straight, 0.5f, 0.99f));
        Assert.False(Painted(straight, 0.1f, 0.5f));
        Assert.False(Painted(straight, 0.9f, 0.5f));
        var diagonal = MapViewScale.RiverChannelRectangles(RiverConnection.NorthEast).ToArray();
        Assert.True(Painted(diagonal, 0.99f, 0.01f));
        Assert.True(Painted(diagonal, 0.5f, 0.5f));
        Assert.False(Painted(diagonal, 0.1f, 0.9f));

        static bool Painted((float Left, float Top, float Right, float Bottom)[] rectangles, float x, float y) =>
            rectangles.Any(rect => x >= rect.Left && x <= rect.Right && y >= rect.Top && y <= rect.Bottom);
    }

    [Fact]
    public void GrowingRiverConnectionsInvalidateCachedChannelArtwork()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        var tile = new GridPosition(3, 3);
        var changed = new List<GridPosition?>();
        world.TerrainGeometryChanged += changed.Add;
        world.AddRiverConnection(tile, RiverConnection.North, downstream: true);
        Assert.Equal(new GridPosition?[] { tile }, changed);
        world.AddRiverConnection(tile, RiverConnection.North, downstream: true);
        Assert.Single(changed);
    }

    [Fact]
    public void LakeOutlinesFollowShorelineWithoutDrawingInternalTileBorders()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        for (var y = 2; y <= 4; y++)
        for (var x = 2; x <= 4; x++) world.SetSurfaceWater(new(x, y), SurfaceWaterKind.FreshwaterLake);
        Assert.Equal(RiverConnection.None, MapViewScale.LakeOutline(world, new(3, 3)));
        Assert.Equal(RiverConnection.North | RiverConnection.West, MapViewScale.LakeOutline(world, new(2, 2)));
        Assert.Equal(RiverConnection.East, MapViewScale.LakeOutline(world, new(4, 3)));
        world.SetSurfaceWater(new(5, 3), SurfaceWaterKind.River);
        Assert.Equal(RiverConnection.East, MapViewScale.LakeOutline(world, new(4, 3)));
        Assert.Equal(RiverConnection.None, MapViewScale.LakeOutline(world, new(5, 3)));
        world.SetSurfaceWater(new(3, 2), SurfaceWaterKind.None);
        Assert.Equal(RiverConnection.North, MapViewScale.LakeOutline(world, new(3, 3)));
    }

    [Fact]
    public void LakeOutlineContinuesAcrossWrappingAndPlanetoidSeams()
    {
        var ring = new SimulationWorld(8, 8, Terrain.Plains) { Body = WorldBody.RingWorld };
        ring.SetSurfaceWater(new(0, 3), SurfaceWaterKind.FreshwaterLake);
        ring.SetSurfaceWater(new(7, 3), SurfaceWaterKind.FreshwaterLake);
        Assert.False(MapViewScale.LakeOutline(ring, new(0, 3)).HasFlag(RiverConnection.West));
        Assert.False(MapViewScale.LakeOutline(ring, new(7, 3)).HasFlag(RiverConnection.East));

        const int size = 4;
        var globe = new SimulationWorld(size * 3, size * 2, Terrain.Plains) { Body = WorldBody.Planetoid };
        var tile = new GridPosition(size - 1, 1);
        var neighbor = PlanetoidLayout.Offset(tile, 1, 0, size);
        globe.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
        globe.SetSurfaceWater(neighbor, SurfaceWaterKind.FreshwaterLake);
        Assert.False(MapViewScale.LakeOutline(globe, tile).HasFlag(RiverConnection.East));
    }

    [Fact]
    public void ViewsCycleThroughNormalAllFieldsAndCombinedSettlementViewInBothDirections()
    {
        Assert.Equal(MapView.Temperature, MapViewScale.Next(MapView.Normal));
        Assert.Equal(MapView.Elevation, MapViewScale.Next(MapView.Temperature));
        Assert.Equal(MapView.Moisture, MapViewScale.Next(MapView.Elevation));
        Assert.Equal(MapView.Nutrient, MapViewScale.Next(MapView.Moisture));
        Assert.Equal(MapView.Economy, MapViewScale.Next(MapView.Nutrient));
        Assert.Equal(MapView.Orbital, MapViewScale.Next(MapView.Economy));
        Assert.Equal(MapView.Radiation, MapViewScale.Next(MapView.Orbital));
        Assert.Equal(MapView.Normal, MapViewScale.Next(MapView.Radiation));
        foreach (var view in Enum.GetValues<MapView>())
            Assert.Equal(view, MapViewScale.Next(MapViewScale.Next(view), -1));
    }

    [Fact]
    public void EconomyViewUsesDarkerMountainsAndWalls()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains);
        GridPosition tile = new(1, 1);
        foreach (var terrain in new[] { Terrain.Mountain, Terrain.MegaWall })
        {
            world.SetTerrain(tile, terrain);
            Assert.Equal(((byte)90, (byte)90, (byte)90),
                MapViewScale.TileColor(MapView.Economy, world, tile));
        }
    }

    [Fact]
    public void CombinedSettlementViewWaterIsDarkAndDistinctFromUnclaimedLand()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains);
        GridPosition tile = new(1, 1);
        var land = MapViewScale.TileColor(MapView.Economy, world, tile);
        world.SetSurfaceWater(tile, SurfaceWaterKind.FreshwaterLake);
        var lake = MapViewScale.TileColor(MapView.Economy, world, tile);
        Assert.True(lake.R + lake.G + lake.B < land.R + land.G + land.B);
        Assert.True(lake.B > lake.R);
        world.SetSurfaceWater(tile, SurfaceWaterKind.None);
        world.SetTerrain(tile, Terrain.Ocean);
        Assert.Equal(lake, MapViewScale.TileColor(MapView.Economy, world, tile));
    }

    [Fact]
    public void NutrientViewShowsAvailableFoodIncludingDepositsAndUsesItsOwnScale()
    {
        var world = new SimulationWorld(8, 8, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetBiome(tile, Biome.Grassland);
        Assert.Equal(3f, MapViewScale.Value(MapView.Nutrient, world, tile));
        Assert.Equal(0.25f, MapViewScale.Normalize(MapView.Nutrient, 3));
        var consume = typeof(SimulationWorld).GetMethod("TryConsumeNaturalTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.True((bool)consume.Invoke(world, [0])!);
        Assert.Equal(2f, MapViewScale.Value(MapView.Nutrient, world, tile));
        typeof(SimulationWorld).GetMethod("AddTileNutrition",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(world, [0, 10]);
        Assert.Equal(12f, MapViewScale.Value(MapView.Nutrient, world, tile));
        Assert.Equal(1f, MapViewScale.Normalize(MapView.Nutrient, 12));
        Assert.Equal(((byte)232, (byte)229, (byte)235), MapViewScale.Color(MapView.Nutrient, 0));
        Assert.Equal(((byte)67, (byte)30, (byte)96), MapViewScale.Color(MapView.Nutrient, 1));
        Assert.Equal(0.5f, MapViewScale.Normalize(MapView.Nutrient, MapViewScale.MaximumNaturalNutrition));
    }

    [Fact]
    public void SpectraUseRequestedEndpointsAndClampOutOfRangeValues()
    {
        Assert.Equal(((byte)255, (byte)255, (byte)255), MapViewScale.Color(MapView.Moisture, 0));
        Assert.Equal(((byte)8, (byte)30, (byte)105), MapViewScale.Color(MapView.Moisture, 1));
        Assert.Equal(((byte)25, (byte)65, (byte)230), MapViewScale.Color(MapView.Temperature, 0));
        Assert.Equal(((byte)255, (byte)255, (byte)255), MapViewScale.Color(MapView.Temperature, 1));
        foreach (var view in Enum.GetValues<MapView>())
        {
            Assert.Equal(MapViewScale.Color(view, 0), MapViewScale.Color(view, -10));
            Assert.Equal(MapViewScale.Color(view, 1), MapViewScale.Color(view, 10));
        }
        Assert.Equal(0, MapViewScale.Normalize(MapView.Elevation, -1));
        Assert.Equal(1f / 3, MapViewScale.Normalize(MapView.Elevation, 0));
        Assert.Equal(1, MapViewScale.Normalize(MapView.Elevation, 2));
    }

    [Fact]
    public void LavaIsActuallyHotAndUnderlyingClimateReturnsWhenLavaIsRemoved()
    {
        var world = new SimulationWorld(12, 12, Terrain.Plains, seed: 42);
        var tile = new GridPosition(6, 1);
        world.SetTemperature(tile, 0.1f);
        world.SetSurfaceCover(tile, SurfaceCover.Lava, long.MaxValue);
        Assert.Equal(1.2f, world.GetTemperature(tile));
        Assert.Equal(TemperatureBand.Hot, world.GetTemperatureBand(tile));
        Assert.Equal(1.2f, MapViewScale.Value(MapView.Temperature, world, tile));
        Assert.Equal(((byte)255, (byte)255, (byte)255), MapViewScale.Color(MapView.Temperature,
            MapViewScale.Normalize(MapView.Temperature, MapViewScale.Value(MapView.Temperature, world, tile))));
        ClimateSystem.RebuildTemperature(world);
        Assert.Equal(1.2f, world.GetTemperature(tile));
        world.SetSurfaceCover(tile, SurfaceCover.None, 0);
        var cooled = world.GetTemperature(tile);
        ClimateSystem.RebuildTemperature(world);
        Assert.Equal(cooled, world.GetTemperature(tile));
        Assert.True(cooled < 1f);
    }

    [Fact]
    public void ClimateRevisionTracksChangesWithinBandsForLiveOverlayRefresh()
    {
        var world = new SimulationWorld(4, 4, Terrain.Plains);
        var tile = new GridPosition(1, 1);
        world.SetTemperature(tile, 0.5f);
        world.SetMoisture(tile, 0.5f);
        var revision = world.ClimateRevision;
        world.SetTemperature(tile, 0.51f);
        world.SetMoisture(tile, 0.51f);
        Assert.Equal(revision + 2, world.ClimateRevision);
        world.SetTemperature(tile, 0.51f);
        world.SetMoisture(tile, 0.51f);
        Assert.Equal(revision + 2, world.ClimateRevision);
        Assert.Equal(0.51f, MapViewScale.Value(MapView.Temperature, world, tile));
        Assert.Equal(0.51f, MapViewScale.Value(MapView.Moisture, world, tile));
    }
}
