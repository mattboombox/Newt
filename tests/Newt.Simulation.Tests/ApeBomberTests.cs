using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class ApeBomberTests
{
    [Fact]
    public void BombersUseNormalApeEnergyReserve()
    {
        var nutrition = CritterNutritions.Get(CritterSpecies.ApeBomber);
        Assert.Equal(12, nutrition.MaximumEnergy);
        Assert.Equal(4, nutrition.InitialEnergy);
        Assert.False(nutrition.CanReproduce);
    }

    [Theory]
    [InlineData(PlagueKind.Plague)]
    [InlineData(PlagueKind.Zombie)]
    [InlineData(PlagueKind.Vampire)]
    public void InfectedBombersBecomeSickOrdinaryApesAndKeepTheirHome(PlagueKind plague)
    {
        var world = new SimulationWorld(24, 16, Terrain.Plains);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        GridPosition home = new(10, 8), position = new(15, 8);
        Assert.True(world.TrySpawnTestApeVillage(home));
        var id = world.AddCritter(CritterSpecies.ApeBomber, position);
        Assert.True(world.TryAssignApeToVillage(id, home));
        Assert.True(world.TryInfectApeAt(position, plague, (id.Value + 1) % 2));
        Assert.True(world.TryGetCritter(id, out var infected));
        Assert.Equal(CritterSpecies.Ape, infected.Species);
        Assert.Equal(plague, infected.Plague);
        Assert.Equal(12, infected.MaximumEnergy);
        Assert.Equal(home, world.GetApeHomeVillage(id));
        Assert.Equal(0, world.GetCritterCount(CritterSpecies.ApeBomber));
        Assert.Equal(1, world.SickApeCount);
    }
}
