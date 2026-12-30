namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Theory]
    [InlineData(9,50,50,5)]
    [InlineData(4,50,50,3)]
    [InlineData(9,2,50,2)]
    [InlineData(9,50,3,3)]
    [InlineData(1,50,50,0)]
    public void BatchConscriptionRecruitsUpToFiveWithinResourcesAndAvailableResidents(int residents,int wood,int wealth,int expected)
    {
        var world=Create();for(var i=0;i<residents;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Store(world,"_apeVillageWood")[Tile(world,Home)]=wood;
        Store(world,"_apeVillageWealth")[Tile(world,Home)]=wealth;
        Assert.Equal(expected,world.RecruitSettlementConscripts(Home,5,out _));
        Assert.Equal(expected,Enumerable.Range(0,world.CritterCount).Count(i=>world.IsApeConscript(world.GetCritter(i).Id)));
        Assert.Equal(wood-expected,world.GetApeVillageWood(Home));
        Assert.Equal(wealth-expected,world.GetApeVillageWealth(Home));
        Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Conscript).Count);
    }

    [Fact]
    public void DismissalOnlyReturnsSelectedOwnedConscriptsAndDoesNotRefundResources()
    {
        var world=Create(true);
        for(var i=0;i<5;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        var foreign=Resident(world,CritterSpecies.ApeWarrior,new(41,9),Enemy);
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,
            [Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Warrior,Home,out _));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        var own=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Where(c=>c.Position.X<20).ToArray();
        var conscripts=own.Where(c=>world.IsApeConscript(c.Id)).ToArray();
        var professional=own.Single(c=>c.Species is CritterSpecies.ApeWarrior && !world.IsApeConscript(c.Id));
        var wood=world.GetApeVillageWood(Home);var wealth=world.GetApeVillageWealth(Home);
        Assert.Equal(1,world.DismissSettlementConscripts([conscripts[0].Id,conscripts[0].Id,professional.Id,foreign]));
        Assert.True(world.TryGetCritter(conscripts[0].Id,out var civilian));
        Assert.Equal(CritterSpecies.Ape,civilian.Species);Assert.Equal(conscripts[0].Position,civilian.Position);
        Assert.Equal(Home,world.GetApeHomeVillage(civilian.Id));
        Assert.False(world.IsApeConscript(civilian.Id));Assert.True(world.IsApeConscript(conscripts[1].Id));
        Assert.Equal(wood,world.GetApeVillageWood(Home));Assert.Equal(wealth,world.GetApeVillageWealth(Home));
        world.EndSettlementCommand();Assert.Equal(0,world.DismissSettlementConscripts([conscripts[1].Id]));
    }

    [Fact]
    public void DismissedConscriptsLeaveWarAndAreNotAutomaticallyRecruitedWhileCommanded()
    {
        var world=Create(true);
        for(var i=0;i<3;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Resident(world,CritterSpecies.ApeWarrior,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        var conscript=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>world.IsApeConscript(c.Id) && c.Position.X<20);
        Assert.True(world.TryStartApeWar(Enemy,Home));
        Assert.True(world.TryGetApeWarSide(conscript.Id,out _));
        Assert.Equal(1,world.DismissSettlementConscripts([conscript.Id]));
        world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(conscript.Id,out var civilian));Assert.Equal(CritterSpecies.Ape,civilian.Species);
        var wars=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars",Private)!.GetValue(world)!;
        foreach(var war in wars.Values)
            foreach(var field in new[]{"AttackingWarriors","DefendingWarriors","CommandedCombatants"})
                Assert.DoesNotContain(conscript.Id.Value,(HashSet<int>)war!.GetType().GetField(field)!.GetValue(war)!);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
    }

    [Fact]
    public void PaidConscriptsAreNotChargedAgainWhenAutonomousWarBegins()
    {
        var world=Create(true);
        for(var i=0;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Resident(world,CritterSpecies.ApeWarrior,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        var levy=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>world.IsApeConscript(c.Id) && c.Position.X<20);
        world.EndSettlementCommand();
        Store(world,"_apeVillageWood")[Tile(world,Home)]=0;
        Store(world,"_apeVillageWealth")[Tile(world,Home)]=0;
        Assert.True(world.TryStartApeWar(Home,Enemy));
        Assert.True(world.TryGetApeWarSide(levy.Id,out var attacking));Assert.True(attacking);
        Assert.Equal(0,world.GetApeVillageWood(Home));Assert.Equal(0,world.GetApeVillageWealth(Home));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConscriptsRecruitInstantlyOutsideWarAndLeaveOneCivilian(bool district)
    {
        var world=Create();
        for(var i=0;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        if(district)typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,
            [Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        for(var i=0;i<3;i++)Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out var reason),reason);
        Assert.False(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        Assert.Equal(47,world.GetApeVillageWood(Home));Assert.Equal(47,world.GetApeVillageWealth(Home));
        Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Conscript).Count);
        var levy=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).First(c=>world.IsApeConscript(c.Id));
        Assert.Equal(3,world.GetCritterCombatDamage(levy.Id));
        world.EndSettlementCommand();
        Assert.True(world.IsApeConscript(levy.Id));
    }

    [Fact]
    public void ProfessionalCapacityExcludesConscriptsAndTrainingKeepsItsDelay()
    {
        var world=Create();for(var i=0;i<7;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,
            [Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        for(var i=0;i<4;i++)Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Warrior,Home,out var reason),reason);
        Assert.False(world.TryQueueSettlementTraining(SettlementRecruitKind.Warrior,Home,out _));
        Assert.Equal(41,world.GetApeVillageWealth(Home));Assert.Equal(41,world.GetApeVillageWood(Home));
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks);
        var professional=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter)
            .Single(c=>c.Species is CritterSpecies.ApeWarrior && !world.IsApeConscript(c.Id));
        Assert.Equal(4,world.GetCritterCombatDamage(professional.Id));
    }
}
