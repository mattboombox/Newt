using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CampOverflowTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly GridPosition Camp = new(10, 10);
    private static SimulationWorld World()
    {
        var world = new SimulationWorld(100, 40, Terrain.Plains, seed: 17)
            { ApeVillageMergingEnabled = false, SeasonsEnabled = false };
        NaturalEvents.SetEnabled(world, false);
        for (var y = 0; y < world.Height; y++)
        for (var x = 0; x < world.Width; x++) world.SetBiome(new(x, y), Biome.Grassland);
        Assert.True(world.TrySpawnBarbarianApeVillage(Camp));
        foreach (var ape in Apes(world).Where(ape => ape.Species != CritterSpecies.ApeChieftain).ToArray())
            world.RemoveCritterAt(ape.Position);
        for (var i = 1; i < 15; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(25 + i, 3)), Camp));
        return world;
    }
    private static CritterSnapshot[] Apes(SimulationWorld world) => Enumerable.Range(0, world.CritterCount).Select(world.GetCritter).ToArray();
    private static CritterSnapshot Birth(SimulationWorld world)
    {
        var original = Apes(world).Select(ape => ape.Id).ToHashSet();
        var energies = (int[])typeof(SimulationWorld).GetField("_energy", Private)!.GetValue(world)!;
        Array.Fill(energies, 4);
        var parent = Array.FindIndex(Apes(world), ape => ape.Position == Camp);
        energies[parent] = 12;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 1L);
        Array.Fill((long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks", Private)!.GetValue(world)!, long.MaxValue);
        typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles", Private)!.Invoke(world, null);
        return Assert.Single(Apes(world), ape => !original.Contains(ape.Id));
    }

    [Theory]
    [InlineData(24, false)]
    [InlineData(25, true)]
    public void OverflowBirthIsSettlerWhenAffordableOtherwiseFleesAndCannotRejoin(int food, bool settler)
    {
        var world = World();
        world.StoreApeVillageFood(Camp, food);
        var child = Birth(world);
        Assert.Equal(15, world.GetApeVillageResidentCount(Camp));
        Assert.Equal(15, world.GetApeVillageHousingCapacity(Camp));
        Assert.Equal(2, Enumerable.Range(0, world.Width * world.Height).Count(tile =>
            world.GetApeStructure(new(tile % world.Width, tile / world.Width)) is ApeStructureKind.Shanty));
        Assert.Null(world.GetApeHomeVillage(child.Id));
        Assert.Equal(settler, child.IsColonist);
        Assert.Equal(food - (settler ? 25 : 0), world.GetApeVillageFood(Camp));
        Assert.False(world.TryAssignApeToVillage(child.Id, Camp));
        world.RemoveCritterAt(new(26, 3)); // Even a later vacancy cannot admit its own overflow child.
        Assert.False(world.TryAssignApeToVillage(child.Id, Camp));
        if (!settler)
        {
            var index = Array.FindIndex(Apes(world), ape => ape.Id == child.Id);
            for (var step = 0; step < 8; step++)
                typeof(SimulationWorld).GetMethod("TryScatterApeRefugee", Private)!.Invoke(world, [index, null]);
            Assert.True(world.TryGetCritter(child.Id, out var fled));
            Assert.True(Math.Abs(fled.Position.X - Camp.X) + Math.Abs(fled.Position.Y - Camp.Y) >= 6);
        }
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, 31L * SimulationWorld.TicksPerSecond);
        Assert.False(world.TryAssignApeToVillage(child.Id, Camp));
        var foreign = new GridPosition(50, 25);
        Assert.True(world.TrySpawnBarbarianApeVillage(foreign));
        for (var i = 0; i < 5; i++)
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(60 + i, 33)), foreign));
        Assert.False(world.TryAssignApeToVillage(child.Id, foreign));
        world.RemoveCritterAt(new(60, 33));
        Assert.True(world.TryAssignApeToVillage(child.Id, foreign));
        var other = new GridPosition(65, 15);
        Assert.True(world.TrySpawnTestApeVillage(other));
        Assert.True(world.TryAssignApeToVillage(child.Id, other));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingOversizedCampIsCappedWithoutCountingReleasedApesAsWarCasualties(bool alreadyAtWar)
    {
        var world = World();
        var homes = (Dictionary<int, int>)typeof(SimulationWorld).GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        for (var i = 0; i < 200; i++)
            homes[world.AddCritter(CritterSpecies.ApeWarrior, new(40 + i % 50, 30 + i / 50)).Value] = Camp.Y * world.Width + Camp.X;
        var target = new GridPosition(60, 15);
        Assert.True(world.TrySpawnTestApeVillage(target));
        WarTestSetup.Fund(world);
        if (alreadyAtWar) Assert.True(world.TryStartApeWar(Camp, target));
        typeof(SimulationWorld).GetMethod("AdvanceApeVillages", Private)!.Invoke(world, null);
        Assert.Equal(15, world.GetApeVillageResidentCount(Camp));
        Assert.Equal(15, world.GetApeVillageHousingCapacity(Camp));
        Assert.Equal(200, Apes(world).Count(ape => world.GetApeHomeVillage(ape.Id) is null));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Equal(15, war.Armies.Attacking.StartingFighters);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(Camp));
    }

    [Fact]
    public void FullCampRejectsNewcomersButAdmitsThemAfterAVacancy()
    {
        var world = World();
        var stranger = world.AddCritter(CritterSpecies.Ape, new(80, 30));
        Assert.False(world.TryAssignApeToVillage(stranger, Camp));
        world.RemoveCritterAt(new(26, 3));
        Assert.True(world.TryAssignApeToVillage(stranger, Camp));
        Assert.Equal(15, world.GetApeVillageResidentCount(Camp));
    }

    [Theory]
    [InlineData("village")]
    [InlineData("camp")]
    [InlineData("kingdom")]
    [InlineData("sanctum")]
    [InlineData("necropolis")]
    public void UnfundedOverflowCanTriggerRaidAgainstAnySettlement(string kind)
    {
        var world = World();
        var target = new GridPosition(60, 15);
        if (kind == "necropolis") Assert.True(world.TryPlaceNecropolis(target));
        else
        {
            Assert.True(kind == "camp" ? world.TrySpawnBarbarianApeVillage(target) : world.TrySpawnTestApeVillage(target));
            if (kind is "kingdom" or "sanctum")
                Assert.True(world.TryAssignApeCulture(target, kind == "kingdom" ? ApeCulture.Monarchy : ApeCulture.Luddite, ignorePopulationRequirement: true));
            Assert.True(world.TryAssignApeToVillage(world.AddCritter(CritterSpecies.ApeWarrior, new(80, 35)), target));
        }
        var child = Birth(world);
        Assert.Null(world.GetApeHomeVillage(child.Id));
        var war = Assert.Single(world.GetActiveApeWars());
        Assert.Contains(war.WarType,new[]{"Raid","Clan War"});
        Assert.Equal(Camp, war.AttackerPosition);
        Assert.Equal(15, war.Armies.Attacking.Fighters);
        Assert.DoesNotContain(world.GetApeWarParticipants(war.Id, true), ape => ape.Id == child.Id);
        world.AdvanceApeWars();
        Assert.True(world.IsApeVillageAtWar(Camp));
    }
}
