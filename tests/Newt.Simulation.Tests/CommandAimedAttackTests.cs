namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Fact]
    public void RepeatedAimedAttacksUseNormalActionTimingAndSpeciesDamage()
    {
        var world=Create();var attacker=world.AddCritter(CritterSpecies.Deer,new(20,20));
        var target=world.AddCritter(CritterSpecies.Snail,new(21,20));
        Assert.True(world.TryBeginCritterCommand(attacker));
        Assert.False(world.RequestCommandCritterAttack(target));
        Assert.True(world.SetCommandCritterMovement(default(GridPosition)));
        CommandEnergy(world,attacker,6);CommandEnergy(world,target,2);
        world.SetBiome(new(21,20),Biome.None);
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        var metabolism=(long[])typeof(SimulationWorld).GetField("_nextMetabolismTicks",Private)!.GetValue(world)!;
        schedule[0]=20;schedule[1]=long.MaxValue;metabolism[0]=metabolism[1]=long.MaxValue;
        for(var tick=0;tick<20;tick++)
        {
            Assert.True(world.RequestCommandCritterAttack(target));
            Assert.True(world.TryGetCritter(target,out var before));Assert.Equal(2,before.Energy);
            world.AdvanceOneTick();
        }
        Assert.True(world.TryGetCritter(target,out var hit));
        Assert.Equal(2-world.GetCritterCombatDamage(attacker),hit.Energy);
        var due=schedule[0];Assert.Equal(world.Tick+world.GetCritterMovementIntervalTicks(0),due);
        while(world.Tick<due-1)
        {
            Assert.True(world.RequestCommandCritterAttack(target));world.AdvanceOneTick();
            Assert.True(world.TryGetCritter(target,out var waiting));Assert.Equal(hit.Energy,waiting.Energy);
        }
        Assert.True(world.RequestCommandCritterAttack(target));world.AdvanceOneTick();
        Assert.False(world.TryGetCritter(target,out _));
    }

    [Fact]
    public void AimedAttacksDoNotChaseAndDoNotHitReplacementCrittersOrOwnUndead()
    {
        var world=Create();var attacker=world.AddCritter(CritterSpecies.Deer,new(20,20));
        var target=world.AddCritter(CritterSpecies.Snail,new(24,20));
        Assert.True(world.TryBeginCritterCommand(attacker));world.SetCommandCritterMovement(default(GridPosition));
        Assert.True(world.RequestCommandCritterAttack(target));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(attacker,out var stayed));Assert.Equal(new(20,20),stayed.Position);
        Assert.True(world.TryGetCritter(target,out var unhurt));Assert.False(unhurt.IsDamageFlashing);
        var adjacent=world.AddCritter(CritterSpecies.Snail,new(21,20));
        Assert.True(world.RequestCommandCritterAttack(adjacent));world.RemoveCritterAt(new(21,20));
        var replacement=world.AddCritter(CritterSpecies.Snail,new(21,20));
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(replacement,out unhurt));Assert.False(unhurt.IsDamageFlashing);
        world.SetCommandCritterMovement(null);Assert.False(world.RequestCommandCritterAttack(replacement));
        var lich=world.AddCritter(CritterSpecies.Lich,new(40,20));
        Assert.True(world.TryBeginCritterCommand(lich));world.SetCommandCritterMovement(default(GridPosition));
        Assert.False(world.RequestCommandCritterAttack(world.GetLichEscort(lich)[0]));
    }

    [Theory]
    [InlineData(CritterSpecies.Deer,CritterSpecies.Snail)]
    [InlineData(CritterSpecies.ApeWarrior,CritterSpecies.Ape)]
    public void DirectWalkingUsesNormalShovingRules(CritterSpecies species,CritterSpecies blockerSpecies)
    {
        var world=Create();var mover=world.AddCritter(species,new(20,20));
        var blocker=world.AddCritter(blockerSpecies,new(21,20));
        Assert.True(world.TryBeginCritterCommand(mover));world.SetCommandCritterMovement(new(1,0));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=world.Tick;schedule[1]=long.MaxValue;
        CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(mover,out var moved));Assert.Equal(new(21,20),moved.Position);
        Assert.True(world.TryGetCritter(blocker,out var shoved));Assert.NotEqual(moved.Position,shoved.Position);
        Assert.True(world.TryGetCritterAt(shoved.Position,out var occupant));Assert.Equal(blocker,occupant.Id);
    }

    [Fact]
    public void StopCancelsAnAimedAttackWithoutChangingItsDeadline()
    {
        var world=Create();var id=world.AddCritter(CritterSpecies.Deer,new(20,20));
        var target=world.AddCritter(CritterSpecies.Snail,new(21,20));
        Assert.True(world.TryBeginCritterCommand(id));world.SetCommandCritterMovement(default(GridPosition));
        Assert.True(world.RequestCommandCritterAttack(target));world.StopSettlementUnits([id]);
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=world.Tick;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(target,out var unhurt));Assert.False(unhurt.IsDamageFlashing);
    }

    [Fact]
    public void DirectSwimmersCanShovePlanktonOnTheirNormalTurn()
    {
        var world=new SimulationWorld(24,16,Terrain.Ocean,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        var id=world.AddCritter(CritterSpecies.Fish,new(10,8));
        var blocker=world.AddCritter(CritterSpecies.Plankton,new(11,8));
        Assert.True(world.TryBeginCritterCommand(id));world.SetCommandCritterMovement(new(1,0));
        var schedule=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        schedule[0]=world.Tick;schedule[1]=long.MaxValue;CommandMoveTurn(world);
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(new(11,8),moved.Position);
        Assert.True(world.TryGetCritter(blocker,out var shoved));Assert.NotEqual(moved.Position,shoved.Position);
    }

    [Fact]
    public void AimedSandwormAttacksKeepTheirNormalSwallowingAndBodyMovement()
    {
        var world=new SimulationWorld(32,16,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Desert);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Sandworm,new(10,8)));
        var id=world.GetCritter(0).Id;
        var prey=world.AddCritter(CritterSpecies.Gazelle,new(10,9));
        Assert.True(world.TryBeginCritterCommand(id));world.SetCommandCritterMovement(default(GridPosition));
        Assert.True(world.RequestCommandCritterAttack(prey));
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Sandworm);tick++)world.AdvanceOneTick();
        Assert.False(world.TryGetCritter(prey,out _));Assert.True(world.TryGetCritter(id,out var moved));
        Assert.Equal(new(10,9),moved.Position);
    }
}
