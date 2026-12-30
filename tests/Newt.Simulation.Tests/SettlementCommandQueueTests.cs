using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    private static void AdvanceTrainingTicks(SimulationWorld world,int ticks)
    {for(var i=0;i<ticks;i++)world.AdvanceOneTick();}
    private static void FeedTrainingParents(SimulationWorld world)
    {
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        for(var i=0;i<world.CritterCount;i++)energy[i]=CritterNutritions.Get(world.GetCritter(i).Species).MaximumEnergy;
    }

    [Fact]
    public void QueuedApeTakesTimePaysOnceAndShowsProgress()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        FeedTrainingParents(world);
        var fertility=world.GetSettlementAvailableFertility();
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out var reason),reason);
        Assert.Equal(1,world.CritterCount);Assert.Equal(44,world.GetApeVillageFood(Home));
        Assert.Equal(fertility-1,world.GetSettlementAvailableFertility());
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks/2);
        Assert.Equal(1,world.CritterCount);Assert.Equal(.5f,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Progress);
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks/2-1);Assert.Equal(1,world.CritterCount);
        world.AdvanceOneTick();Assert.Equal(2,world.CritterCount);Assert.Equal(44,world.GetApeVillageFood(Home));
        Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Count);
    }
    [Fact]
    public void QueueIsSerialAndCancellationRefundsReservedFoodAndFertility()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));Resident(world,CritterSpecies.Ape,new(11,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        FeedTrainingParents(world);
        var fertility=world.GetSettlementAvailableFertility();
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.Equal(38,world.GetApeVillageFood(Home));
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks/2);
        Assert.True(world.TryCancelSettlementTraining(SettlementRecruitKind.Ape,out _));
        Assert.Equal(44,world.GetApeVillageFood(Home));Assert.Equal(.5f,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Progress);
        Assert.True(world.TryCancelSettlementTraining(SettlementRecruitKind.Ape,out _));
        Assert.Equal(50,world.GetApeVillageFood(Home));Assert.Equal(fertility,world.GetSettlementAvailableFertility());
        Assert.False(world.TryCancelSettlementTraining(SettlementRecruitKind.Ape,out _));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks);
        Assert.Equal(3,world.CritterCount);Assert.Equal(1,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Count);
        Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Progress);
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks-1);
        var beforeCompletion=world.GetApeVillageFood(Home);world.AdvanceOneTick();
        Assert.Equal(4,world.CritterCount);Assert.Equal(beforeCompletion,world.GetApeVillageFood(Home));
    }
    [Fact]
    public void QueueReservesHousingAndDoesNotChargeRejectedOrders()
    {
        var world=Create();for(var i=0;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.False(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.Equal(44,world.GetApeVillageFood(Home));
        Assert.True(world.TryCancelSettlementTraining(SettlementRecruitKind.Ape,out _));Assert.Equal(50,world.GetApeVillageFood(Home));
    }
    [Fact]
    public void WarriorQueueReservesCiviliansCapacityAndExactProfessionalPrices()
    {
        var world=Create();for(var i=0;i<5;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        for(var i=0;i<4;i++)Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Warrior,Home,out var reason),reason);
        Assert.False(world.TryQueueSettlementTraining(SettlementRecruitKind.Warrior,Home,out _));
        Assert.Equal(42,world.GetApeVillageWood(Home));Assert.Equal(42,world.GetApeVillageWealth(Home));
        Assert.DoesNotContain(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),c=>c.Species is CritterSpecies.ApeWarrior);
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks);
        Assert.Single(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),c=>c.Species is CritterSpecies.ApeWarrior);
        for(var i=0;i<3;i++)Assert.True(world.TryCancelSettlementTraining(SettlementRecruitKind.Warrior,out _));
        Assert.Equal(48,world.GetApeVillageWood(Home));Assert.Equal(48,world.GetApeVillageWealth(Home));
    }
    [Fact]
    public void ReservedRecruitDeathCancelsAndRefundsTraining()
    {
        var world=Create();var first=Resident(world,CritterSpecies.Ape,new(10,9));
        for(var i=1;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Warrior,Home,out _));
        Assert.Equal(48,world.GetApeVillageWealth(Home));
        Assert.True(world.TryGetCritter(first,out var recruit));Assert.True(world.RemoveCritterAt(recruit.Position));world.AdvanceOneTick();
        Assert.Equal(50,world.GetApeVillageWealth(Home));Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Warrior).Count);
    }
    [Fact]
    public void PaidTrainingFinishesAfterSwitchingControlToAnotherVillage()
    {
        var world=Create(true);Resident(world,CritterSpecies.Ape,new(10,9));Resident(world,CritterSpecies.Ape,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        Assert.True(world.TryBeginSettlementCommand(Enemy));world.SetSettlementAutoReproduction(false);
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks);
        Assert.Equal(Enemy,world.CommandedSettlement);Assert.False(world.SettlementAutoReproduction);
        Assert.True(world.GetApeVillageResidentCount(Home)>=2);
        var queues=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_settlementTrainingQueues",Private)!.GetValue(world)!;
        Assert.False(queues.Contains(Tile(world,Home)));
    }
    [Fact]
    public void BlockedBirthWaitsWithoutDoubleChargingAndCompletesWhenAnExitClears()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        FeedTrainingParents(world);
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Ape,Home,out _));
        for(var y=7;y<=9;y++)for(var x=7;x<=9;x++)world.AddCritter(CritterSpecies.Custodian,new(x,y));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        for(var i=1;i<world.CritterCount;i++)schedule[i]=long.MaxValue;
        AdvanceTrainingTicks(world,SimulationWorld.SettlementTrainingDurationTicks+SimulationWorld.TicksPerSecond);
        Assert.Equal(1,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Count);
        Assert.Equal(1,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Progress);
        Assert.Equal(44,world.GetApeVillageFood(Home));
        Assert.True(world.RemoveCritterAt(Home));AdvanceTrainingTicks(world,SimulationWorld.TicksPerSecond);
        Assert.Equal(0,world.GetSettlementTrainingProgress(SettlementRecruitKind.Ape).Count);
        Assert.Equal(2,world.GetApeVillageResidentCount(Home));Assert.Equal(44,world.GetApeVillageFood(Home));
    }
}
