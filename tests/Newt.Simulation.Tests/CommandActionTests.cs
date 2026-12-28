namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Fact]
    public void FeedingASelectedUndeadTargetsThatUnitWithoutChangingItsLich()
    {
        var world=Create();var lich=world.AddCritter(CritterSpecies.Lich,new(20,20));
        var unit=world.AddCritter(CritterSpecies.UndeadApe,new(30,20));
        typeof(SimulationWorld).GetMethod("SetLichArmyOwner",Private)!.Invoke(world,[unit.Value,lich.Value]);
        var stranger=world.AddCritter(CritterSpecies.UndeadApe,new(40,20));
        Assert.True(world.TryBeginCritterCommand(lich));CommandEnergy(world,unit,1);
        Assert.False(world.TryFeedCommandUnit(stranger,out _));
        Assert.True(world.TryFeedCommandUnit(unit,out _));Assert.Equal(lich,world.CommandedCritter);
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==unit);
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[index]=world.Tick;
        CommandMoveTurn(world);
        Assert.False((bool)typeof(SimulationWorld).GetField("_commandFeedingRequested",Private)!.GetValue(world)!);
        Assert.Equal("No suitable food nearby",world.CommandFeedingStatus);
        Assert.True(world.TryGetCritter(lich,out var leader));Assert.Equal(40,leader.Energy);
    }
    [Theory]
    [InlineData(CritterSpecies.Lich)]
    [InlineData(CritterSpecies.Custodian)]
    [InlineData(CritterSpecies.UndeadWarrior)]
    [InlineData(CritterSpecies.UndeadBeast)]
    [InlineData(CritterSpecies.SquidEgg)]
    [InlineData(CritterSpecies.Sandworm)]
    public void NonFeedingCrittersCannotRequestAnEnergyMeal(CritterSpecies species)
    {
        Assert.False(SimulationWorld.SupportsCommandFeeding(species));
        if(species is CritterSpecies.Sandworm)return; // Its segmented movement has its own swallowing/growth rules.
        var world=Create();world.SetTerrain(new(20,20),Terrain.Ice);
        var id=world.AddCritter(species,new(20,20));Assert.True(world.TryBeginCritterCommand(id));
        CommandEnergy(world,id,1);var food=world.GetApeVillageFood(Home);
        Assert.False(world.TryCommandFeed(out _));Assert.Equal("",world.CommandFeedingStatus);
        Assert.True(world.TryGetCritter(id,out var unchanged));Assert.Equal(1,unchanged.Energy);
        Assert.Equal(food,world.GetApeVillageFood(Home));
    }
    [Fact]
    public void LichSelectionIncludesItsEntireUndeadGroupAndExcludesOtherArmies()
    {
        var world=Create();var lich=world.AddCritter(CritterSpecies.Lich,new(20,20));
        var own=world.GetLichEscort(lich);Assert.Equal(4,own.Length);
        var enemy=world.AddCritter(CritterSpecies.Lich,new(40,20));var foreign=world.GetLichEscort(enemy);
        Assert.True(world.TryBeginCritterCommand(lich));
        var selection=world.PrioritizeSettlementSelection(own.Concat(foreign).Append(lich).Append(enemy));
        Assert.Equal(5,selection.Length);Assert.Contains(lich,selection);
        Assert.All(own,id=>Assert.Contains(id,selection));Assert.All(foreign,id=>Assert.False(world.CanCommandSettlementUnit(id)));
        Assert.True(world.TryGetCritter(own[0],out var before));
        Assert.Equal(1,world.OrderSettlementUnits([own[0]],new(25,25)));
        Assert.True(world.TryGetCritter(own[0],out var ordered));Assert.Equal(before.Position,ordered.Position);
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==own[0]);
        for(var tick=0;tick<world.GetCritterMovementIntervalTicks(index)+1;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(own[0],out var moved));Assert.NotEqual(before.Position,moved.Position);
        Assert.Equal(0,world.OrderSettlementUnits([own[0]],moved.Position,lich));
        Assert.True(world.TryGetCritter(enemy,out var target));
        Assert.Equal(1,world.OrderSettlementUnits([own[0]],target.Position,enemy));
        world.StopSettlementUnits([own[0]]);world.EndSettlementCommand();
        Assert.All(own,id=>Assert.False(world.CanCommandSettlementUnit(id)));
    }
    private static void CommandEnergy(SimulationWorld world,CritterId id,int energy)
    {
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==id);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[index]=energy;
    }
    private static void CommandMoveTurn(SimulationWorld world)=>typeof(SimulationWorld)
        .GetMethod("AdvanceCritterMovements",Private)!.Invoke(world,null);
    [Fact]
    public void FeedUsesTerrainNutritionAndNormalTurnWithoutLosingMoveOrder()
    {
        var world=Create();var deer=world.AddCritter(CritterSpecies.Deer,new(20,20));
        Assert.True(world.TryBeginCritterCommand(deer));CommandEnergy(world,deer,4);
        Assert.Equal(1,world.OrderSettlementUnits([deer],new(25,20)));
        var nutrition=world.GetTileNutrition(new(20,20));
        Assert.True(world.TryCommandFeed(out _));Assert.True(world.TryCommandFeed(out _));
        CommandMoveTurn(world);Assert.True(world.TryGetCritter(deer,out var before));Assert.Equal(4,before.Energy);
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[0]=world.Tick;
        CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(deer,out var fed));Assert.Equal(5,fed.Energy);Assert.Equal(new(20,20),fed.Position);
        Assert.Equal(nutrition-1,world.GetTileNutrition(fed.Position));
        CommandMoveTurn(world);Assert.True(world.TryGetCritter(deer,out var unchanged));Assert.Equal(fed.Energy,unchanged.Energy);
        for(var tick=0;tick<world.GetCritterMovementIntervalTicks(0)+1;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(deer,out var moving));Assert.NotEqual(fed.Position,moving.Position);
    }
    [Fact]
    public void FeedCanFinishPredatorEnergyAboveAutomaticHuntingThreshold()
    {
        var world=Create();var wolf=world.AddCritter(CritterSpecies.Wolf,new(20,20));
        var deer=world.AddCritter(CritterSpecies.Deer,new(21,20));
        Assert.True(world.TryBeginCritterCommand(wolf));CommandEnergy(world,wolf,10);
        CommandEnergy(world,deer,1);
        for(var attempt=0;attempt<20 && world.TryGetCritter(deer,out _);attempt++)
        {
            Assert.True(world.TryCommandFeed(out _));
            ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[0]=world.Tick;
            CommandMoveTurn(world);
        }
        Assert.False(world.TryGetCritter(deer,out _));Assert.True(world.TryGetCritter(wolf,out var fed));Assert.Equal(fed.MaximumEnergy,fed.Energy);
    }
    [Fact]
    public void CommandedLichSummonsExistingUndeadOnlyOnRequestWithNormalCooldown()
    {
        var world=Create();var lich=world.AddCritter(CritterSpecies.Lich,new(20,20));var count=world.CritterCount;
        Assert.True(world.TryBeginCritterCommand(lich));
        var arrivals=0;world.CritterTeleported+=_=>arrivals++;
        world.AdvanceLichEscortRecall();Assert.Equal(0,arrivals);
        Assert.True(world.TryCommandSummonUndead(out _));Assert.Equal(4,arrivals);Assert.Equal(count,world.CritterCount);
        Assert.False(world.TryCommandSummonUndead(out _));
    }
    [Fact]
    public void FeedDoesNotLetVampiresEatInheritedVillageFoodOrCreateFood()
    {
        var world=Create();var vampire=world.AddCritter(CritterSpecies.Vampire,new(20,20));
        typeof(SimulationWorld).GetMethod("SetApeVillageHome",Private)!.Invoke(world,[vampire.Value,Tile(world,Home)]);
        Assert.True(world.TryBeginCritterCommand(vampire));CommandEnergy(world,vampire,1);
        var food=world.GetApeVillageFood(Home);Assert.True(world.TryCommandFeed(out _));
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[0]=world.Tick;
        CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(vampire,out var unfed));Assert.Equal(1,unfed.Energy);
        Assert.Equal(food,world.GetApeVillageFood(Home));Assert.Equal("No suitable food nearby",world.CommandFeedingStatus);
    }
    [Fact]
    public void CommandedLichCanDisableRuinRaisingAndEndRestoresIt()
    {
        var world=Create();var lich=world.AddCritter(CritterSpecies.Lich,new(20,20));var ruin=new GridPosition(21,21);
        typeof(SimulationWorld).GetMethod("AddApeRuin",Private)!.Invoke(world,[Tile(world,ruin)]);
        Assert.True(world.TryBeginCritterCommand(lich));Assert.True(world.CommandRaiseRuins);
        world.SetCommandRaiseRuins(false);Assert.False(world.TryRaiseDeadFromRuin(0));
        Assert.Equal(ApeStructureKind.Ruin,world.GetApeStructure(ruin));
        world.EndSettlementCommand();Assert.True(world.TryRaiseDeadFromRuin(0));
        Assert.Null(world.GetApeStructure(ruin));
    }
    [Fact]
    public void LichHealingRequiresOwnExactNecropolisAndPaysStoredKills()
    {
        var world=Create();var home=new GridPosition(20,20);Assert.True(world.TryPlaceNecropolis(home));
        var lich=world.GetNecropolis(home)!.Lich;Assert.True(world.TryBeginCritterCommand(lich));CommandEnergy(world,lich,10);
        var campaigns=(System.Collections.IDictionary)typeof(SimulationWorld).GetField("_lichCampaigns",Private)!.GetValue(world)!;
        var state=campaigns[lich.Value]!;state.GetType().GetField("Reserve")!.SetValue(state,SimulationWorld.NecropolisHealCost);
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==lich);
        typeof(SimulationWorld).GetMethod("UpdateNecropolisRetreat",Private)!.Invoke(world,[index,state]);
        Assert.True(world.TryGetCritter(lich,out var hurt));Assert.Equal(10,hurt.Energy);
        typeof(SimulationWorld).GetMethod("MoveCritter",Private)!.Invoke(world,[index,Tile(world,new(21,21)),new GridPosition(21,21),false]);
        Assert.False(world.TryCommandHealLich(out _));
        typeof(SimulationWorld).GetMethod("MoveCritter",Private)!.Invoke(world,[index,Tile(world,home),home,false]);
        Assert.True(world.TryCommandHealLich(out _));Assert.Equal(0,world.GetLichNecropolis(lich)!.StoredKills);
        Assert.True(world.TryGetCritter(lich,out var healed));Assert.Equal(healed.MaximumEnergy,healed.Energy);
        Assert.False(world.TryCommandHealLich(out _));
        CommandEnergy(world,lich,10);Assert.False(world.TryCommandHealLich(out _));
    }
}
