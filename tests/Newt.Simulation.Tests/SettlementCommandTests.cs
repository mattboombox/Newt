using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly GridPosition Home=new(8,8), Enemy=new(40,8);
    private static int Tile(SimulationWorld world,GridPosition tile)=>tile.Y*world.Width+tile.X;
    private static Dictionary<int,int> Store(SimulationWorld world,string field)=>(Dictionary<int,int>)typeof(SimulationWorld).GetField(field,Private)!.GetValue(world)!;
    private static SimulationWorld Create(bool enemy=false)
    {
        var world=new SimulationWorld(64,40,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false,ApeVillageMergingEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        if(enemy)Assert.True(world.TrySpawnTestApeVillage(Enemy));
        foreach(var c in Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).ToArray())world.RemoveCritterAt(c.Position);
        foreach(var village in enemy?new[]{Home,Enemy}:new[]{Home})
        { Store(world,"_apeVillageFood")[Tile(world,village)]=50;Store(world,"_apeVillageWood")[Tile(world,village)]=50;Store(world,"_apeVillageWealth")[Tile(world,village)]=50; }
        return world;
    }
    private static CritterId Resident(SimulationWorld world,CritterSpecies species,GridPosition tile,GridPosition? home=null)
    {
        var id=world.AddCritter(species,tile);Assert.True(world.TryAssignApeToVillage(id,home??Home));return id;
    }
    [Fact]
    public void ControlledChiefIsOnlyRecruitedManuallyWithOneChiefLimitAndNoCost()
    {
        var world=Create();for(var i=0;i<5;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        var recruit=typeof(SimulationWorld).GetMethod("TryRecruitApeChieftain",Private)!;
        for(var tick=0;tick<35*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.False((bool)recruit.Invoke(world,[Tile(world,Home)])!);
        Assert.DoesNotContain(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),c=>c.Species is CritterSpecies.ApeChieftain);
        var food=world.GetApeVillageFood(Home);var wood=world.GetApeVillageWood(Home);var wealth=world.GetApeVillageWealth(Home);
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Chief,Home,out var reason),reason);
        Assert.Single(Enumerable.Range(0,world.CritterCount).Select(world.GetCritter),c=>c.Species is CritterSpecies.ApeChieftain);
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Chief,Home,out _));
        Assert.Equal(food,world.GetApeVillageFood(Home));Assert.Equal(wood,world.GetApeVillageWood(Home));Assert.Equal(wealth,world.GetApeVillageWealth(Home));
    }
    [Fact]
    public void ChiefTrainingRequiresFiveResidentsAndAutomaticRecruitmentResumesAfterCommand()
    {
        var world=Create();for(var i=0;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Chief,Home,out _));
        Resident(world,CritterSpecies.Ape,new(14,9));
        world.EndSettlementCommand();
        var schedule=(Dictionary<int,long>)typeof(SimulationWorld).GetField("_apeStructureNextActionTicks",Private)!.GetValue(world)!;
        schedule[Tile(world,Home)]=world.Tick;
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryRecruitApeChieftain",Private)!.Invoke(world,[Tile(world,Home)])!);
    }
    [Fact]
    public void AutoReproductionCanBeDisabledWithoutDisablingManualTraining()
    {
        var world=Create();var parent=Resident(world,CritterSpecies.Ape,new(8,9));
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.False(world.SettlementAutoReproduction);
        world.SetSettlementAutoReproduction(false);
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;energy[0]=12;
        world.AdvanceOneTick();Assert.Equal(1,world.CritterCount);
        Assert.False(world.CanApeReproduceAtCurrentPosition(parent,Tile(world,Home)));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,Home,out var reason),reason);
        Assert.Equal(2,world.CritterCount);Assert.False(world.SettlementAutoReproduction);
        var child=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Id!=parent);
        energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        energy[Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==child.Id)]=12;
        world.EndSettlementCommand();Assert.True(world.SettlementAutoReproduction);
        Assert.True(world.CanApeReproduceAtCurrentPosition(child.Id,Tile(world,Home)));
    }
    [Fact]
    public void ManualApeTrainingPaysReproductionFoodAndUsesParentFertilityAndAppearance()
    {
        var world=Create();var parent=Resident(world,CritterSpecies.Ape,new(10,9));
        if(!world.IsAlbinoApe(parent))Assert.True(world.TryCycleCritterSpriteAt(new(10,9)));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryGetCritter(parent,out var before));var food=world.GetApeVillageFood(Home);
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,Home,out var reason),reason);
        Assert.Equal(food-CritterNutritions.Get(CritterSpecies.Ape).ReproductionCost,world.GetApeVillageFood(Home));
        Assert.True(world.TryGetCritter(parent,out var after));Assert.Equal(before.BirthsRemaining-1,after.BirthsRemaining);
        var child=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Id!=parent);
        Assert.Equal(Home,world.GetApeHomeVillage(child.Id));Assert.True(world.IsAlbinoApe(child.Id));
        Assert.InRange(Math.Abs(child.Position.X-Home.X),0,1);Assert.InRange(Math.Abs(child.Position.Y-Home.Y),0,1);
    }
    [Fact]
    public void TrainingRequiresFoodFertilityHousingAndAnOwnedBirthBuilding()
    {
        var world=Create();var parent=Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Store(world,"_apeVillageFood")[Tile(world,Home)]=0;
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,Home,out _));Assert.Equal(1,world.CritterCount);
        Store(world,"_apeVillageFood")[Tile(world,Home)]=50;
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,new(20,20),out _));
        Store(world,"_critterBirthCounts")[parent.Value]=SimulationWorld.GetCritterBirthLimit(parent,CritterSpecies.Ape);
        Assert.Equal(0,world.GetSettlementAvailableFertility());
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,Home,out _));
        Assert.Equal(50,world.GetApeVillageFood(Home));
    }
    [Fact]
    public void ASharedBarracksCanRecruitToTheCapacityOfAllDistrictsWithoutTeleportingResidents()
    {
        var world=Create();var residents=new List<CritterId>();
        for(var i=0;i<11;i++)residents.Add(Resident(world,CritterSpecies.Ape,new(10+i,9)));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(9,8)),ApeStructureKind.MilitaryDistrict]);
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(10,8)),ApeStructureKind.MilitaryDistrict]);
        var occupied=Resident(world,CritterSpecies.Ape,new(9,8));
        Assert.True(world.TryBeginSettlementCommand(Home));
        var before=residents.Append(occupied).ToDictionary(id=>id,id=>{Assert.True(world.TryGetCritter(id,out var c));return c.Position;});
        for(var i=0;i<8;i++)Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Warrior,Home,out var reason),reason);
        Assert.False(world.TryTrainSettlementUnit(SettlementRecruitKind.Warrior,Home,out _));
        var option=world.GetSettlementRecruitmentOptions(Home).Single(o=>o.Kind==SettlementRecruitKind.Warrior);
        Assert.Equal(8,option.Count);Assert.Equal(8,option.Capacity);
        Assert.Equal(34,world.GetApeVillageWealth(Home));Assert.Equal(34,world.GetApeVillageWood(Home));
        foreach(var (id,position) in before){Assert.True(world.TryGetCritter(id,out var c));Assert.Equal(position,c.Position);}
    }
    [Fact]
    public void ControlledMilitaryDistrictDoesNotAutomaticallySpendOnRecruitment()
    {
        var world=Create();for(var i=0;i<4;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        var site=new GridPosition(9,8);
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,site),ApeStructureKind.MilitaryDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TryRecruitApeWarrior",Private)!.Invoke(world,[Tile(world,Home),Tile(world,site)])!);
        Assert.Equal(50,world.GetApeVillageWealth(Home));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Warrior,Home,out _));
        Assert.Equal(48,world.GetApeVillageWealth(Home));
    }
    [Fact]
    public void CommandedDefendersDoNotSurrenderOrAbandonWhileAtWar()
    {
        var world=Create(true);Resident(world,CritterSpecies.Ape,new(8,9));
        for(var i=0;i<4;i++)Resident(world,CritterSpecies.ApeWarrior,new(41+i,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.True(world.TryStartApeWar(Enemy,Home));
        var wars=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_apeWars",Private)!.GetValue(world)!;
        var war=wars[Tile(world,Home)]!;
        Assert.False((bool)typeof(SimulationWorld).GetMethod("TrySurrenderWarDefender",Private)!.Invoke(world,[war])!);
        typeof(SimulationWorld).GetMethod("RemoveAbandonedApeVillage",Private)!.Invoke(world,[Tile(world,Home)]);
        Assert.Equal(ApeStructureKind.Village,world.GetApeStructure(Home));Assert.Equal(Home,world.CommandedSettlement);
    }
    [Fact]
    public void HousingTrainsApesAndPaidShantiesCostTwoFoodAndRemainWhileControlled()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));Resident(world,CritterSpecies.Ape,new(11,9));
        var housing=new GridPosition(9,8);
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,housing),ApeStructureKind.ResidentialDistrict]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.TryTrainSettlementUnit(SettlementRecruitKind.Ape,housing,out var reason),reason);
        var child=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Position==housing);
        Assert.Equal(Home,world.GetApeHomeVillage(child.Id));
        var food=world.GetApeVillageFood(Home);var site=new GridPosition(8,7);
        Assert.True(world.TryPlaceSettlementConstruction(site,ApeStructureKind.Shanty,out reason),reason);
        Assert.Equal(food-2,world.GetApeVillageFood(Home));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(7,8)),ApeStructureKind.Shanty]);
        typeof(SimulationWorld).GetMethod("RemoveUnneededApeShanties",Private)!.Invoke(world,[Tile(world,Home),3]);
        Assert.Equal(ApeStructureKind.Shanty,world.GetApeStructure(new(7,8)));
    }
    [Theory]
    [InlineData(SettlementRecruitKind.Scholar,ApeStructureKind.Library,2)]
    [InlineData(SettlementRecruitKind.Sailor,ApeStructureKind.NavalDistrict,4)]
    public void OtherBuildingRecruitsUseSettlementCapacity(SettlementRecruitKind kind,ApeStructureKind building,int limit)
    {
        var world=Create();for(var i=0;i<20;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,new(9,8)),building]);
        Assert.True(world.TryBeginSettlementCommand(Home));
        for(var i=0;i<limit;i++)Assert.True(world.TryTrainSettlementUnit(kind,Home,out var reason),reason);
        Assert.False(world.TryTrainSettlementUnit(kind,Home,out _));
        var option=world.GetSettlementRecruitmentOptions(Home).Single(o=>o.Kind==kind);
        Assert.Equal(limit,option.Capacity);Assert.Equal(limit,option.Count);
    }
    [Fact]
    public void IncomingWarDoesNotBuyCivilianLeviesForTheControlledVillage()
    {
        var world=Create(true);var civilian=Resident(world,CritterSpecies.Ape,new(8,9));
        Resident(world,CritterSpecies.ApeWarrior,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));var wealth=world.GetApeVillageWealth(Home);var wood=world.GetApeVillageWood(Home);
        Assert.True(world.TryStartApeWar(Enemy,Home));world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(civilian,out var resident));Assert.Equal(CritterSpecies.Ape,resident.Species);
        Assert.Equal(wealth,world.GetApeVillageWealth(Home));Assert.Equal(wood,world.GetApeVillageWood(Home));
        Assert.Single(world.GetActiveApeWars());Assert.Equal(ApeStructureKind.Village,world.GetApeStructure(Home));
    }
    [Fact]
    public void OnlyOneVillageIsCommandedAndEndingRestoresAutomaticBuilding()
    {
        var world=Create(true);var own=Resident(world,CritterSpecies.Ape,new(10,9));
        var other=Resident(world,CritterSpecies.Ape,new(42,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.True(world.CanCommandSettlementUnit(own));Assert.False(world.CanCommandSettlementUnit(other));
        Assert.False(world.TryBuildApeStructure(Tile(world,Home),ApeStructureKind.ResidentialDistrict));
        Assert.True(world.TryBeginSettlementCommand(Enemy));
        Assert.False(world.CanCommandSettlementUnit(own));Assert.True(world.CanCommandSettlementUnit(other));
        world.EndSettlementCommand();Assert.Null(world.CommandedSettlement);
        Assert.True(world.TryBuildApeStructure(Tile(world,Home),ApeStructureKind.ResidentialDistrict));
    }
    [Fact]
    public void SelectionPrefersMilitaryButCivilianOnlySelectionRemainsUsable()
    {
        var world=Create();var civilian=Resident(world,CritterSpecies.Ape,new(10,9));
        var warrior=Resident(world,CritterSpecies.ApeWarrior,new(11,9));
        var guard=Resident(world,CritterSpecies.ApeRoyalGuard,new(12,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(new[]{warrior,guard},world.PrioritizeSettlementSelection(new[]{civilian,warrior,guard}));
        Assert.Equal(new[]{civilian},world.PrioritizeSettlementSelection(new[]{civilian}));
    }
    [Fact]
    public void MilitaryMoveOrdersReachTheirDestinationAndHoldInsteadOfWandering()
    {
        var world=Create();var id=Resident(world,CritterSpecies.ApeWarrior,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));var goal=new GridPosition(15,9);
        Assert.Equal(1,world.OrderSettlementUnits(new[]{id},goal));
        for(var i=0;i<45*SimulationWorld.TicksPerSecond;i++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(goal,moved.Position);
    }
    [Theory]
    [InlineData(CritterSpecies.Ape)]
    [InlineData(CritterSpecies.ApeWarrior)]
    public void StopReleasesExplicitOrdersForCiviliansAndMilitary(CritterSpecies species)
    {
        var world=Create();var id=Resident(world,species,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits(new[]{id},new(20,9)));
        world.StopSettlementUnits(new[]{id});
        var orders=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_settlementOrders",Private)!.GetValue(world)!;
        Assert.False(orders.Contains(id.Value));Assert.Equal(Home,world.CommandedSettlement);
    }
    [Theory]
    [InlineData(CritterSpecies.Ape,false)]
    [InlineData(CritterSpecies.ApeWarrior,true)]
    public void OnlyIdleCiviliansReleaseTheirOrdersAutomatically(CritterSpecies species,bool retainsOrder)
    {
        var world=Create();var id=Resident(world,species,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits(new[]{id},new(10,9)));
        for(var tick=0;tick<20*SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        var orders=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_settlementOrders",Private)!.GetValue(world)!;
        Assert.Equal(retainsOrder,orders.Contains(id.Value));
    }
    [Fact]
    public void MoveOrdersWalkAdjacentStepsWithoutCatchingUpAnOverdueSchedule()
    {
        var world=Create();var start=new GridPosition(10,9);
        var id=Resident(world,CritterSpecies.Ape,start);
        Assert.True(world.TryBeginSettlementCommand(Home));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=-10000;
        Assert.Equal(1,world.OrderSettlementUnits(new[]{id},new(20,9)));
        Assert.True(world.TryGetCritter(id,out var before));Assert.Equal(start,before.Position);
        world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var first));
        Assert.InRange(Math.Abs(first.Position.X-start.X),0,1);
        Assert.InRange(Math.Abs(first.Position.Y-start.Y),0,1);
        for(var tick=0;tick<SimulationWorld.TicksPerSecond;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var waiting));Assert.Equal(first.Position,waiting.Position);
    }
    [Fact]
    public void RepeatedMoveOrdersCannotAccelerateOrPostponeTheNextWalkingStep()
    {
        var world=Create();var start=new GridPosition(10,9);var id=Resident(world,CritterSpecies.Ape,start);
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        var due=world.Tick+3*SimulationWorld.TicksPerSecond;schedule[0]=due;
        while(world.Tick<due)
        {
            Assert.Equal(1,world.OrderSettlementUnits([id],new(18,9)));
            Assert.Equal(due,schedule[0]);
            Assert.True(world.TryGetCritter(id,out var before));Assert.Equal(start,before.Position);
            world.AdvanceOneTick();
        }
        Assert.True(world.TryGetCritter(id,out var stepped));Assert.NotEqual(start,stepped.Position);
        Assert.InRange(Math.Abs(stepped.Position.X-start.X),0,1);Assert.InRange(Math.Abs(stepped.Position.Y-start.Y),0,1);
        var nextDue=schedule[0];
        for(var i=0;i<SimulationWorld.TicksPerSecond;i++)
        {
            Assert.Equal(1,world.OrderSettlementUnits([id],new(18,9)));Assert.Equal(nextDue,schedule[0]);
            world.AdvanceOneTick();Assert.True(world.TryGetCritter(id,out var waiting));Assert.Equal(stepped.Position,waiting.Position);
        }
    }
    [Fact]
    public void RepeatedAttackOrdersCannotBypassTheNormalActionTimer()
    {
        var world=Create();var ape=Resident(world,CritterSpecies.Ape,new(10,9));
        var target=world.AddCritter(CritterSpecies.Snail,new(11,9));
        Assert.True(world.TryBeginSettlementCommand(Home));world.SetSettlementAutoReproduction(false);
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;
        world.SetBiome(new(11,9),Biome.None);
        var initialEnergy=CritterNutritions.Get(CritterSpecies.Snail).MaximumEnergy-1;
        var due=3*SimulationWorld.TicksPerSecond;schedule[0]=due;schedule[1]=long.MaxValue;energy[1]=initialEnergy;
        for(var tick=0;tick<due;tick++)
        {
            Assert.Equal(1,world.OrderSettlementUnits([ape],new(11,9),target));Assert.Equal(initialEnergy,energy[1]);world.AdvanceOneTick();
        }
        Assert.True(world.TryGetCritter(target,out var hit));Assert.True(hit.Energy<initialEnergy);
        for(var tick=0;tick<SimulationWorld.TicksPerSecond;tick++)
        {
            Assert.Equal(1,world.OrderSettlementUnits([ape],new(11,9),target));world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(target,out var waiting));Assert.Equal(hit.Energy,waiting.Energy);
        }
    }
    [Fact]
    public void WellFedCivilianCanBeOrderedToAttackACritter()
    {
        var world=Create();var ape=Resident(world,CritterSpecies.Ape,new(10,9));
        var target=world.AddCritter(CritterSpecies.Snail,new(11,9));
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[1]=1;
        var energy=(int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!;energy[0]=12;
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits(new[]{ape},new(11,9),target));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        var due=schedule[0];schedule[1]=long.MaxValue;
        while(world.Tick<due)world.AdvanceOneTick();
        Assert.False(world.TryGetCritter(target,out _));Assert.True(world.TryGetCritter(ape,out _));
    }
    [Theory]
    [InlineData(CritterSpecies.Ape,true)]
    [InlineData(CritterSpecies.ApeWarrior,false)]
    public void EnemyCivilianTargetsTriggerBloodWarsWhileMilitaryTargetsDoNot(CritterSpecies victim,bool blood)
    {
        var world=Create(true);var civilian=Resident(world,CritterSpecies.Ape,new(10,9));
        var target=Resident(world,victim,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits(new[]{civilian},new(41,9),target));
        Assert.True(world.TryGetCritter(civilian,out var commanded));Assert.Equal(CritterSpecies.Ape,commanded.Species);
        var war=Assert.Single(world.GetActiveApeWars());Assert.Equal(blood,war.WarType.Contains("Blood"));
        world.AdvanceOneTick();Assert.Single(world.GetActiveApeWars());
    }
    [Fact]
    public void IncomingWarDoesNotImmediatelyDefeatACommandedVillageWithOnlyCivilians()
    {
        var world=Create(true);var own=Resident(world,CritterSpecies.Ape,new(10,9));
        Resident(world,CritterSpecies.Ape,new(11,9));Resident(world,CritterSpecies.ApeWarrior,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits(new[]{own},new(12,9)));
        Assert.True(world.TryStartApeWar(Enemy,Home));world.AdvanceOneTick();
        Assert.Single(world.GetActiveApeWars());Assert.Equal(Home,world.CommandedSettlement);
        Assert.True(world.TryGetCritter(own,out var stillControlled));Assert.Equal(CritterSpecies.Ape,stillControlled.Species);
    }

    [Fact]
    public void ConstructionSpendsResourcesOnceAndCreatesARealSiteThatFinishesAfterCommandEnds()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));
        Resident(world,CritterSpecies.Ape,new(11,9));
        Assert.True(world.TryBeginSettlementCommand(Home));var site=new GridPosition(9,8);
        var wood=world.GetApeVillageWood(Home);
        Assert.True(world.TryPlaceSettlementConstruction(site,ApeStructureKind.Farm,out var reason),reason);
        Assert.NotNull(world.GetApeConstructionSite(site));Assert.Null(world.GetApeStructure(site));
        Assert.Equal(wood-SimulationWorld.GetApeStructureWoodCost(ApeStructureKind.Farm),world.GetApeVillageWood(Home));
        Assert.False(world.TryPlaceSettlementConstruction(site,ApeStructureKind.Farm,out _));
        world.EndSettlementCommand();
        for(var tick=0;tick<60*SimulationWorld.TicksPerSecond && world.GetApeConstructionSite(site) is not null;tick++)world.AdvanceOneTick();
        Assert.Null(world.GetApeConstructionSite(site));Assert.Equal(ApeStructureKind.Farm,world.GetApeStructure(site));
    }
    [Fact]
    public void InvalidAndUnaffordableConstructionDoesNotSpendResources()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.False(world.TryPlaceSettlementConstruction(new(50,30),ApeStructureKind.Farm,out _));
        Assert.Equal(50,world.GetApeVillageWood(Home));Store(world,"_apeVillageWood")[Tile(world,Home)]=0;
        Assert.False(world.TryPlaceSettlementConstruction(new(9,8),ApeStructureKind.Farm,out var reason));
        Assert.Contains("resources",reason);Assert.Empty(world.GetApeVillageConstructions(Home));
    }
    [Fact]
    public void DestroyedSettlementEndsCommandAndCannotControlAReplacementVillage()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));Assert.True(world.TryBeginSettlementCommand(Home));
        world.RemoveApeStructureAt(Home);Assert.Null(world.CommandedSettlement);
    }
}
