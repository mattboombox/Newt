namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Theory]
    [InlineData(CritterSpecies.Deer)]
    [InlineData(CritterSpecies.Custodian)]
    [InlineData(CritterSpecies.Lich)]
    public void IndividualKillsRestoreEnergyRegardlessOfDietWithoutLeavingAnotherMeal(CritterSpecies species)
    {
        var world=Create();
        var prey=world.AddCritter(CritterSpecies.Snail,new(21,20));
        var killer=world.AddCritter(species,new(20,20));
        Assert.False(SimulationWorld.CanEat(species,CritterSpecies.Snail));
        Assert.True(world.TryBeginCritterCommand(killer));
        CommandEnergy(world,killer,1);CommandEnergy(world,prey,1);
        var before=world.GetTileNutrition(new(21,20));
        typeof(SimulationWorld).GetMethod("SettlementCommandCombat",Private)!.Invoke(world,[1,0]);
        Assert.False(world.TryGetCritter(prey,out _));
        Assert.True(world.TryGetCritter(killer,out var fed));
        Assert.Equal(Math.Min(fed.MaximumEnergy,1+CritterNutritions.Get(CritterSpecies.Snail).FoodEnergy),fed.Energy);
        Assert.Equal(before,world.GetTileNutrition(new(21,20)));
        Assert.DoesNotContain(world.FrozenCritterRemains,body=>body.Id==prey);
    }

    [Fact]
    public void DirectWalkingUsesTheSameCadenceAsFreeCameraOrdersAndRepeatedInputCannotAccelerateIt()
    {
        var direct=new SimulationWorld(64,40,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var ordered=new SimulationWorld(64,40,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var start=new GridPosition(20,20);
        var walker=direct.AddCritter(CritterSpecies.Deer,start);
        var other=ordered.AddCritter(CritterSpecies.Deer,start);
        Assert.True(direct.TryBeginCritterCommand(walker));Assert.True(ordered.TryBeginCritterCommand(other));
        FillEnergy(direct);FillEnergy(ordered);
        Assert.True(direct.SetCommandCritterMovement(new(1,0)));
        // Spawn phases are randomized; compare the same initial movement deadline.
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(direct)!)[0]=60;
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(ordered)!)[0]=60;
        for(var tick=0;tick<4*SimulationWorld.TicksPerSecond*3;tick++)
        {
            Assert.True(direct.SetCommandCritterMovement(new(1,0)));
            Assert.True(ordered.TryGetCritter(other,out var current));
            Assert.Equal(1,ordered.OrderSettlementUnits([other],new(current.Position.X+1,current.Position.Y)));
            direct.AdvanceOneTick();ordered.AdvanceOneTick();
            Assert.True(direct.TryGetCritter(walker,out var a));Assert.True(ordered.TryGetCritter(other,out var b));
            // Route planning can delay an RTS step, but neither input may shorten the action timer.
            var directDue=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(direct)!;
            var orderedDue=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(ordered)!;
            Assert.Equal(orderedDue[0],directDue[0]);
            Assert.InRange(a.Position.X-start.X,0,1+(int)(direct.Tick/SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Deer)));
        }
    }

    [Fact]
    public void DirectMovementHoldsOnReleaseAndRespectsTerrainAndOccupancy()
    {
        var world=Create();var id=world.AddCritter(CritterSpecies.Deer,new(20,20));
        Assert.True(world.TryBeginCritterCommand(id));
        world.SetTerrain(new(21,20),Terrain.Mountain);
        Assert.True(world.SetCommandCritterMovement(new(1,0)));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out var blocked));Assert.Equal(new(20,20),blocked.Position);
        world.SetTerrain(new(21,20),Terrain.Plains);
        var blocker=world.AddCritter(CritterSpecies.Deer,new(21,20));
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out blocked));Assert.Equal(new(20,20),blocked.Position);
        world.RemoveCritterAt(new(21,20));
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(new(21,20),moved.Position);
        Assert.True(world.SetCommandCritterMovement(default(GridPosition)));
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out var held));Assert.Equal(moved.Position,held.Position);
        Assert.False(world.SetCommandCritterMovement(new(2,0)));
        world.EndSettlementCommand();Assert.False(world.SetCommandCritterMovement(new(1,0)));
    }

    [Fact]
    public void DirectWalkingCrossesPlanetoidSeamsUsingTheSameNeighborsAsRoutes()
    {
        var world=new SimulationWorld(72,48,Terrain.Plains,42){Body=WorldBody.Planetoid,SeasonsEnabled=false,NaturalEventsEnabled=false};
        var start=new GridPosition(23,12);
        var next=PlanetoidLayout.Offset(start,1,0,24);
        var id=world.AddCritter(CritterSpecies.Deer,start);
        Assert.True(world.TryBeginCritterCommand(id));Assert.True(world.SetCommandCritterMovement(new(1,0)));
        ((long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!)[0]=world.Tick;
        CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(next,moved.Position);
    }

    [Fact]
    public void CommandedResidentWalkingDoesNotUseTheUnemployedWanderingSlowdown()
    {
        var world=Create();var id=Resident(world,CritterSpecies.Ape,new(10,9));FillEnergy(world);
        Assert.True(world.TryBeginCritterCommand(id));
        Assert.True(world.SetCommandCritterMovement(new(1,0)));
        Assert.Equal(SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape),world.GetCritterMovementIntervalTicks(0));
        world.SetCommandCritterMovement(null);
        Assert.Equal(1,world.OrderSettlementUnits([id],new(11,9)));
        Assert.Equal(SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Ape),world.GetCritterMovementIntervalTicks(0));
    }

    [Fact]
    public void KillRewardCapsAtMaximumAndUncommandedDietRulesStayUnchanged()
    {
        foreach(var commanded in new[]{false,true})
        {
            var world=Create();var killer=world.AddCritter(CritterSpecies.Deer,new(20,20));
            var prey=world.AddCritter(CritterSpecies.Snail,new(21,20));
            if(commanded)Assert.True(world.TryBeginCritterCommand(killer));
            CommandEnergy(world,killer,7);CommandEnergy(world,prey,1);
            var nutrition=world.GetTileNutrition(new(21,20));
            typeof(SimulationWorld).GetMethod("SettlementCommandCombat",Private)!.Invoke(world,[0,1]);
            Assert.True(world.TryGetCritter(killer,out var after));
            Assert.Equal(commanded?after.MaximumEnergy:7,after.Energy);
            Assert.Equal(nutrition+(commanded?0:CritterNutritions.GetCarcassFoodEnergy(CritterSpecies.Snail)),world.GetTileNutrition(new(21,20)));
        }
    }

    [Fact]
    public void DirectSandwormWalkingKeepsItsBodyContiguousAndHoldsOnRelease()
    {
        var world=new SimulationWorld(32,16,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Desert);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Sandworm,new(10,8)));
        var id=world.GetCritter(0).Id;
        Assert.True(world.TryBeginCritterCommand(id));Assert.True(world.SetCommandCritterMovement(new(0,1)));
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Sandworm);tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(new(10,9),moved.Position);
        Assert.True(world.TryGetSandwormSegment(moved.Position,out var segment));Assert.Equal(2,segment.Length);
        world.SetCommandCritterMovement(default(GridPosition));
        for(var tick=0;tick<30;tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var stopped));Assert.Equal(moved.Position,stopped.Position);
    }
}
