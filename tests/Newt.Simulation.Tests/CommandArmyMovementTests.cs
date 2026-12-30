namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Fact]
    public void CommandedCivilianCanPassAnIdleFriendlyApeInANarrowPassage()
    {
        var world=Create();var mover=Resident(world,CritterSpecies.Ape,new(10,12));
        var blocker=Resident(world,CritterSpecies.Ape,new(11,12));
        var deadlines=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        deadlines[Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==blocker)]=long.MaxValue;
        for(var x=9;x<=17;x++){world.SetTerrain(new(x,11),Terrain.MegaWall);world.SetTerrain(new(x,13),Terrain.MegaWall);}
        world.SetTerrain(new(9,12),Terrain.MegaWall);world.SetTerrain(new(17,12),Terrain.MegaWall);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits([mover],new(15,12)));
        AdvanceTrainingTicks(world,20*SimulationWorld.TicksPerSecond);
        Assert.True(world.TryGetCritter(mover,out var moved));Assert.Equal(new GridPosition(15,12),moved.Position);
        Assert.True(world.TryGetCritter(blocker,out var shoved));Assert.NotEqual(moved.Position,shoved.Position);
        Assert.True(world.TryGetCritterAt(shoved.Position,out var occupant));Assert.Equal(blocker,occupant.Id);
    }
    [Fact]
    public void PackedCommandedArmyWalksToItsFormationWithoutLosingOccupants()
    {
        var world=Create();var ids=new List<CritterId>();
        for(var y=10;y<13;y++)for(var x=10;x<14;x++)ids.Add(Resident(world,CritterSpecies.ApeWarrior,new(x,y)));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(ids.Count,world.OrderSettlementUnits(ids,new(22,12)));
        AdvanceTrainingTicks(world,40*SimulationWorld.TicksPerSecond);
        foreach(var id in ids)
        {
            Assert.True(world.TryGetCritter(id,out var unit));
            Assert.True(unit.Position.X>=19,$"{id} stuck at {unit.Position}");
            Assert.True(world.TryGetCritterAt(unit.Position,out var occupant));Assert.Equal(id,occupant.Id);
        }
    }

    [Fact]
    public void CommandedMilitaryFormationCanCrossWaterWithoutLosingItsRoute()
    {
        var world=Create();var ids=new List<CritterId>();
        for(var y=0;y<world.Height;y++)for(var x=16;x<=19;x++)world.SetTerrain(new(x,y),Terrain.Ocean);
        for(var y=10;y<12;y++)for(var x=10;x<13;x++)ids.Add(Resident(world,CritterSpecies.ApeWarrior,new(x,y)));
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.Equal(ids.Count,world.OrderSettlementUnits(ids,new(25,12)));
        AdvanceTrainingTicks(world,40*SimulationWorld.TicksPerSecond);
        foreach(var id in ids){Assert.True(world.TryGetCritter(id,out var unit));Assert.True(unit.Position.X>19,$"Stuck at {unit.Position}");}
    }
}
