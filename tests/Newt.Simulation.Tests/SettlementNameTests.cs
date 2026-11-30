using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class SettlementNameTests
{
    [Theory]
    [InlineData(null, "Village")]
    [InlineData(ApeCulture.Monarchy, "Kingdom")]
    [InlineData(ApeCulture.Luddite, "Sanctum")]
    public void CultureNamesAgreeForCenterDistrictResidentsAndPopulationRows(ApeCulture? culture, string expected)
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition village = new(10, 10), district = new(11, 10);
        Assert.True(world.TrySpawnTestApeVillage(village));
        world.RemoveCritterAt(district);
        Assert.True(world.TryPlaceApeBuilding(district, ApeStructureKind.ResidentialDistrict));
        var cultures = (Dictionary<int, ApeCulture>)typeof(SimulationWorld)
            .GetField("_apeVillageCultures", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world)!;
        if (culture is { } selected) cultures[village.Y * world.Width + village.X] = selected;
        var name = $"{expected} #{world.GetApeVillageId(village)}";
        Assert.Equal(name, world.GetApeSettlementName(village));
        Assert.Equal(name, world.GetApeSettlementName(district));
        Assert.Equal(name, Assert.Single(world.GetVillagePopulations()).SettlementName);
        var ape = world.GetCritter(0);
        Assert.Equal(name, world.GetApeSettlementName(world.GetApeHomeVillage(ape.Id)!.Value));
        cultures.Remove(village.Y * world.Width + village.X);
        Assert.StartsWith("Village #", world.GetApeSettlementName(village));
    }

    [Fact]
    public void CampsKeepTheirNameRegardlessOfCultureMetadata()
    {
        Assert.Equal("Barbarian Camp", ApeSettlementNames.Kind(true, ApeCulture.Monarchy));
        Assert.Equal("Barbarian Camp", ApeSettlementNames.Kind(true, ApeCulture.Luddite));
    }
}
