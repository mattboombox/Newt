using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class PlayerVillagePlacementTests
{
    [Theory]
    [InlineData(Biome.Savannah, 2, 1)]
    [InlineData(Biome.Forest, 3, 5)]
    [InlineData(Biome.Taiga, 4, 5)]
    [InlineData(Biome.Jungle, 4, 4)]
    public void BuildingToolBaseOutputUsesBiomeAndFullLumberYield(Biome biome, double food, double wood)
    {
        var world = new SimulationWorld(1, 1, Terrain.Plains);
        var tile = new GridPosition(0, 0);
        world.SetBiome(tile, biome);
        Assert.Equal(food, world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.Farm, tile), 6);
        Assert.Equal(wood, world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.LumberCamp, tile), 6);
        Assert.Equal(2, world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.Market, tile));
        Assert.Equal(1, world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.ResidentialDistrict, tile));
        Assert.Equal(0, world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.Library, tile));
    }

    private static readonly GridPosition Village = new(10, 10);

    [Fact]
    public void StaffedOrchardProducesThreeFoodAndOneWoodPerMinute()
    {
        var world = CreateWorld();
        var orchard = new GridPosition(11, 10);
        world.SetBiome(orchard, Biome.Forest);
        Assert.True(world.TryPlaceApeBuilding(orchard, ApeStructureKind.Farm));
        var farmer = world.AddCritter(CritterSpecies.Ape, new(20, 10));
        Assert.True(world.TryAssignApeToVillage(farmer, Village));
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var home = Village.Y * world.Width + Village.X;
        var tile = orchard.Y * world.Width + orchard.X;
        typeof(SimulationWorld).GetMethod("AssignApeFarmer", flags)!.Invoke(world, [farmer.Value, tile]);
        var food = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageFood", flags)!.GetValue(world)!;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageWood", flags)!.GetValue(world)!;
        food[home] = wood[home] = 0;
        for (var harvest = 1; harvest <= 8; harvest++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, (long)harvest * 15 * SimulationWorld.TicksPerSecond);
            typeof(SimulationWorld).GetMethod("AdvanceApeFoodDistrict", flags)!.Invoke(world, [home, tile, ApeStructureKind.Orchard]);
        }
        Assert.Equal(6, world.GetApeVillageFood(Village));
        Assert.Equal(2, world.GetApeVillageWood(Village));
        Assert.Equal(3, world.GetApeVillageFoodPerMinute(Village));
        Assert.Equal(1, world.GetApeVillageWoodPerMinute(Village));
        world.SetBiome(orchard, Biome.Grassland);
        Assert.Equal(0, world.GetApeVillageWoodPerMinute(Village));
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 180L * SimulationWorld.TicksPerSecond);
        typeof(SimulationWorld).GetMethod("AdvanceApeFoodDistrict", flags)!.Invoke(world, [home, tile, ApeStructureKind.Orchard]);
        Assert.Equal(6, world.GetApeVillageFood(Village));
        Assert.Equal(2, world.GetApeVillageWood(Village));
    }

    private static SimulationWorld CreateWorld()
    {
        var world = new SimulationWorld(40, 20, Terrain.Plains, seed: 1701);
        world.SeasonsEnabled = false;
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++)
            world.SetBiome(new GridPosition(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Village));
        foreach (var critter in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
            world.RemoveCritterAt(critter.Position);
        return world;
    }

    [Theory]
    [InlineData(Biome.Grassland, Terrain.Plains, ApeStructureKind.Farm)]
    [InlineData(Biome.Savannah, Terrain.Plains, ApeStructureKind.Farm)]
    [InlineData(Biome.Swamp, Terrain.Plains, ApeStructureKind.RicePaddy)]
    [InlineData(Biome.Jungle, Terrain.Plains, ApeStructureKind.RicePaddy)]
    [InlineData(Biome.Forest, Terrain.Plains, ApeStructureKind.Orchard)]
    [InlineData(Biome.Grassland, Terrain.Shallows, ApeStructureKind.Aquaculture)]
    public void FarmToolChoosesBiomeVariantWithoutResearch(Biome biome, Terrain terrain, ApeStructureKind expected)
    {
        var world = CreateWorld();
        var target = new GridPosition(11, 10);
        world.SetTerrain(target, terrain);
        world.SetBiome(target, biome);
        var wood = world.GetApeVillageWood(Village);
        Assert.Empty(world.GetApeVillageTechnologies(Village));
        Assert.True(world.TryPlaceApeBuilding(target, ApeStructureKind.Farm));
        Assert.Equal(expected, world.GetApeStructure(target));
        if (expected is not ApeStructureKind.Aquaculture)
            Assert.Equal(biome is Biome.Savannah ? 2d : biome is Biome.Forest ? 3d : 4d, world.GetApeStructureProductionPerMinute(target));
        Assert.Equal(Village, world.GetApeStructureVillage(target));
        Assert.Equal(Math.Max(0, wood - SimulationWorld.GetApeStructureWoodCost(expected)),
            world.GetApeVillageWood(Village));
        Assert.Equal(1, world.GetApeVillageFarmCount(Village));
        Assert.Equal(0, world.GetApeVillageFoodPerMinute(Village));
    }

    [Theory]
    [InlineData(0.9f, 3, 2d)]
    [InlineData(0.5f, 4, 2d)]
    [InlineData(0.2f, 5, 3d)]
    [InlineData(0.0f, 6, 4d)]
    public void AquacultureUsesItsTilesNaturalNutritionCapacity(float temperature, int capacity, double rate)
    {
        var world = CreateWorld();
        var target = new GridPosition(11, 10);
        world.SetTerrain(target, Terrain.Shallows);
        world.SetTemperature(target, temperature);
        Assert.True(world.TryPlaceApeBuilding(target, ApeStructureKind.Farm));
        Assert.Equal(ApeStructureKind.Aquaculture, world.GetApeStructure(target));
        Assert.Equal(capacity, world.GetTileNutritionCapacity(target));
        Assert.Equal(rate, world.GetApeStructureProductionPerMinute(target));
    }

    [Theory]
    [InlineData(ApeStructureKind.LumberCamp)]
    [InlineData(ApeStructureKind.NavalDistrict)]
    [InlineData(ApeStructureKind.ResidentialDistrict)]
    [InlineData(ApeStructureKind.MilitaryDistrict)]
    [InlineData(ApeStructureKind.Library)]
    public void PlayerBuildingsIgnorePopulationAndClampCosts(ApeStructureKind kind)
    {
        var world = CreateWorld();
        world.StoreApeVillageFood(Village, 3);
        for (var x = 11; x <= (kind is ApeStructureKind.NavalDistrict?11:15); x++)
        {
            var target = new GridPosition(x, 10);
            if (kind is ApeStructureKind.NavalDistrict)
                world.SetTerrain(target, Terrain.Shallows);
            var food = world.GetApeVillageFood(Village);
            var wood = world.GetApeVillageWood(Village);
            Assert.True(world.TryPlaceApeBuilding(target, kind));
            Assert.Equal(Math.Max(0, food - SimulationWorld.GetApeStructureFoodCost(kind)), world.GetApeVillageFood(Village));
            Assert.Equal(Math.Max(0, wood - SimulationWorld.GetApeStructureWoodCost(kind)), world.GetApeVillageWood(Village));
        }
    }

    [Fact]
    public void PlacementRequiresUnbrokenConnectionAndDoesNotChargeForInvalidTiles()
    {
        var world = CreateWorld();
        var wood = world.GetApeVillageWood(Village);
        Assert.False(world.TryPlaceApeBuilding(new GridPosition(15, 10), ApeStructureKind.Library));
        Assert.Equal(wood, world.GetApeVillageWood(Village));
        Assert.True(world.TryPlaceApeBuilding(new GridPosition(11, 10), ApeStructureKind.Library));
        Assert.True(world.TryPlaceApeBuilding(new GridPosition(12, 10), ApeStructureKind.Library));
        Assert.True(world.RemoveApeStructureAt(new GridPosition(11, 10)));
        Assert.False(world.TryPlaceApeBuilding(new GridPosition(13, 10), ApeStructureKind.Library));
        Assert.False(world.TryPlaceApeBuilding(Village, ApeStructureKind.Library));
        var unsuitable = new GridPosition(10, 11);
        world.SetTerrain(unsuitable, Terrain.Mountain);
        Assert.False(world.TryPlaceApeBuilding(unsuitable, ApeStructureKind.Farm));
    }

    [Fact]
    public void DogsJoinNearestVillageRegardlessOfPopulationLimit()
    {
        var world = CreateWorld();
        var second = new GridPosition(30, 10);
        Assert.True(world.TrySpawnTestApeVillage(second));
        for (var y = 2; y < 7; y++)
        {
            var position = new GridPosition(29, y);
            Assert.True(world.TrySpawnCritter(CritterSpecies.Dog, position));
            Assert.True(world.TryGetCritterAt(position, out var dog));
            Assert.Equal(CritterSpecies.Dog, dog.Species);
            Assert.Equal(second, world.GetApeHomeVillage(dog.Id));
        }
    }

    [Fact]
    public void DogWithoutVillageSpawnsAsWolf()
    {
        var world = new SimulationWorld(5, 5, Terrain.Plains);
        var position = new GridPosition(2, 2);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Dog, position));
        Assert.True(world.TryGetCritterAt(position, out var wolf));
        Assert.Equal(CritterSpecies.Wolf, wolf.Species);
        Assert.Null(world.GetApeHomeVillage(wolf.Id));
    }

    [Fact]
    public void PlayerSpawnedDogJoinsNearestBarbarianCamp()
    {
        var world = CreateWorld();
        var camp = new GridPosition(30, 10);
        Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        var position = new GridPosition(29, 5);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Dog, position));
        Assert.True(world.TryGetCritterAt(position, out var dog));
        Assert.Equal(CritterSpecies.Dog, dog.Species);
        Assert.Equal(camp, world.GetApeHomeVillage(dog.Id));
        Assert.True(world.IsBarbarianApe(dog.Id));
        Assert.Equal(1, world.GetApeVillageDogCount(camp));
    }

    [Theory]
    [InlineData(ApeStructureKind.Farm)]
    [InlineData(ApeStructureKind.LumberCamp)]
    [InlineData(ApeStructureKind.NavalDistrict)]
    [InlineData(ApeStructureKind.ResidentialDistrict)]
    [InlineData(ApeStructureKind.MilitaryDistrict)]
    [InlineData(ApeStructureKind.Library)]
    public void PlayerCannotAttachBuildingsToBarbarianCamp(ApeStructureKind kind)
    {
        var world = CreateWorld();
        Assert.True(world.RemoveApeStructureAt(Village));
        Assert.True(world.TrySpawnBarbarianApeVillage(Village));
        foreach (var resident in Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray())
            world.RemoveCritterAt(resident.Position);
        var target = new GridPosition(11, 10);
        if (kind is ApeStructureKind.NavalDistrict)
            world.SetTerrain(target, Terrain.Shallows);
        var food = world.GetApeVillageFood(Village);
        var wood = world.GetApeVillageWood(Village);
        Assert.False(world.TryPlaceApeBuilding(target, kind));
        Assert.Null(world.GetApeStructure(target));
        Assert.Equal(food, world.GetApeVillageFood(Village));
        Assert.Equal(wood, world.GetApeVillageWood(Village));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DestroyedCampSurvivorsBecomeRegularApes(bool coastal)
    {
        var world = CreateWorld();
        Assert.True(world.RemoveApeStructureAt(Village));
        if (coastal)
        {
            for (var y = 0; y < world.Height; y++)
            for (var x = 0; x < world.Width; x++)
                world.SetTerrain(new GridPosition(x, y), Terrain.Beach);
            world.SetTerrain(new GridPosition(10, 11), Terrain.Shallows);
        }
        Assert.True(world.TrySpawnBarbarianApeVillage(Village));
        var residents = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
        Assert.Contains(residents, critter => critter.Species is CritterSpecies.ApeWarrior);
        Assert.Contains(residents, critter => critter.Species is CritterSpecies.ApeChieftain);
        if (coastal)
            Assert.Contains(residents, critter => critter.Species is CritterSpecies.ApeSailor);

        Assert.True(world.RemoveApeStructureAt(Village));

        foreach (var resident in residents)
        {
            Assert.True(world.TryGetCritter(resident.Id, out var survivor));
            Assert.Equal(CritterSpecies.Ape, survivor.Species);
            Assert.Equal(resident.Position, survivor.Position);
            Assert.Equal(Math.Min(resident.Energy, CritterNutritions.Get(CritterSpecies.Ape).MaximumEnergy), survivor.Energy);
            Assert.Null(world.GetApeHomeVillage(survivor.Id));
            Assert.False(world.IsBarbarianApe(survivor.Id));
        }
    }
}
