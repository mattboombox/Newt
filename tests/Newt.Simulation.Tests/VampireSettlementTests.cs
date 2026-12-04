using System.Reflection;
using Newt.Game;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class VampireSettlementTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static CritterId FoundLair(SimulationWorld world, GridPosition tile)
    {
        var id = world.AddCritter(CritterSpecies.Vampire, tile);
        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == id);
        Assert.Equal(tile.Y * world.Width + tile.X,
            (int)typeof(SimulationWorld).GetMethod("PrepareVampireLair", Private)!.Invoke(world, [index])!);
        return id;
    }

    [Fact]
    public void LairInsideVillageHasPinkPerimeterWithoutTakingVillageBuildingAndCountsOnlyItsVampires()
    {
        var world = new SimulationWorld(40, 30, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        var village = new GridPosition(15, 15);
        Assert.True(world.TrySpawnTestApeVillage(village));
        while (world.CritterCount > 0) world.RemoveCritterAt(world.GetCritter(0).Position);
        var lair = new GridPosition(16, 15);
        Assert.Equal(village, world.GetSettlementTerritoryOwner(lair));
        var vampire = FoundLair(world, lair);
        var otherLair = new GridPosition(18, 15);
        FoundLair(world, otherLair);
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        homes[vampire.Value] = village.Y * world.Width + village.X; // Legacy village membership must not double count.

        Assert.Equal(village, world.GetSettlementTerritoryOwner(village));
        Assert.Equal(SettlementFaction.Village, world.GetSettlementTerritoryFaction(village));
        Assert.Equal(lair, world.GetSettlementTerritoryOwner(new(16, 14)));
        Assert.Equal(lair, world.GetSettlementTerritoryOwner(new(17, 15)));
        Assert.Equal(SettlementFaction.Vampire, world.GetSettlementTerritoryFaction(lair));
        Assert.Equal(SettlementFaction.Vampire, world.GetSettlementBuildingFaction(lair));
        Assert.Equal(lair, world.GetSettlementHoverOwner(lair));
        Assert.Equal(lair, world.GetSettlementMemberHome(vampire));
        Assert.Equal(SettlementFaction.Vampire, world.GetSettlementMemberFaction(vampire));
        Assert.NotEqual(MapViewScale.TileColor(MapView.Settlement, world, lair),
            MapViewScale.TileColor(MapView.Settlement, world, otherLair));
        var rows = world.GetVillagePopulations();
        var row = Assert.Single(rows, row => row.Position == lair);
        Assert.True(row.IsVampireLair);
        Assert.Equal(1, row.Counts[CritterSpecies.Vampire]);
        Assert.Equal(SimulationWorld.VampireLairCapacity, row.Capacity);
        Assert.Equal(row.Id, world.GetPopulationSettlementId(lair));
        Assert.DoesNotContain(CritterSpecies.Vampire, Assert.Single(rows, row => row.Position == village).Counts.Keys);
        Assert.Equal(vampire, PopulationCounts.FindCritter(world, CritterSpecies.Vampire, village: lair)!.Value.Id);
        Assert.Null(PopulationCounts.FindCritter(world, CritterSpecies.Vampire, village: village));

        var index = Enumerable.Range(0, world.CritterCount).Single(i => world.GetCritter(i).Id == vampire);
        var away = new GridPosition(12, 12);
        var move = typeof(SimulationWorld).GetMethod("MoveCritter", Private)!;
        move.Invoke(world, [index, away.Y * world.Width + away.X, away, false]);
        Assert.Equal(lair, world.GetSettlementHoverOwner(away));
        Assert.Equal(vampire, PopulationCounts.FindCritter(world, CritterSpecies.Vampire, village: lair)!.Value.Id);
        move.Invoke(world, [index, lair.Y * world.Width + lair.X, lair, false]);

        world.RemoveCritterAt(lair);
        Assert.False(world.HasVampireLair(lair));
        Assert.DoesNotContain(world.GetVillagePopulations(), remaining => remaining.Id == row.Id);
        Assert.NotEqual(lair, world.GetSettlementTerritoryOwner(lair));
        world.RemoveApeStructureAt(lair); // Clear the abandoned lair's ruin before rebuilding.
        var replacement = FoundLair(world, lair);
        Assert.NotEqual(row.Id, world.GetPopulationSettlementId(lair));
        Assert.Equal(lair, world.GetSettlementMemberHome(replacement));
    }

    [Fact]
    public void LairColorsAreDistinctStablePinkShades()
    {
        var colors = Enumerable.Range(1, 16).Select(id => MapViewScale.SettlementColor(SettlementFaction.Vampire, id)).ToArray();
        Assert.Equal(16, colors.Distinct().Count());
        Assert.All(colors, color => Assert.True(color.R > color.B && color.B > color.G));
    }
}
