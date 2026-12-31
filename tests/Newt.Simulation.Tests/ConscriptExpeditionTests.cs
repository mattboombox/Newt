namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    private static void CheckConscriptExpeditions(SimulationWorld world,long tick)
    {
        typeof(SimulationWorld).GetProperty("Tick")!.SetValue(world,tick);
        typeof(SimulationWorld).GetMethod("AdvanceConscriptExpeditions",Private)!.Invoke(world,null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PeacefulConscriptsAllJoinNearbyCullAndReturnToCivilianLife(bool offshore)
    {
        var world=Create();var units=new List<CritterId>();
        for(var i=0;i<5;i++)units.Add(Resident(world,CritterSpecies.ApeWarrior,new(10+i,9)));
        var civilian=Resident(world,CritterSpecies.Ape,new(15,9));
        ((Dictionary<int,int>)typeof(SimulationWorld).GetField("_warriorCombatKills",Private)!.GetValue(world)!)[units[0].Value]=5;
        var professional=Resident(world,CritterSpecies.ApeWarrior,new(16,9));
        ((HashSet<int>)typeof(SimulationWorld).GetField("_barracksWarriors",Private)!.GetValue(world)!).Add(professional.Value);
        var den=new GridPosition(18,10);Assert.True(world.TryPlaceWolfDen(den));
        var wolf=world.AddCritter(CritterSpecies.Wolf,new(19,10));Store(world,"_wolfDenHomes")[wolf.Value]=Tile(world,den);
        var wood=world.GetApeVillageWood(Home);var wealth=world.GetApeVillageWealth(Home);
        CheckConscriptExpeditions(world,0);
        CheckConscriptExpeditions(world,SimulationWorld.ConscriptPeaceTimeoutTicks-200);Assert.Empty(world.GetActiveApeWars());
        CheckConscriptExpeditions(world,SimulationWorld.ConscriptPeaceTimeoutTicks);
        var war=Assert.Single(world.GetActiveApeWars());
        foreach(var id in units)Assert.Contains(world.GetApeWarParticipants(war.Id,true),c=>c.Id==id);
        Assert.True(world.TryGetCritter(civilian,out var ordinary));Assert.Equal(CritterSpecies.Ape,ordinary.Species);
        Assert.Equal(wood,world.GetApeVillageWood(Home));Assert.Equal(wealth,world.GetApeVillageWealth(Home));
        if(offshore)world.SetTerrain(new(10,9),Terrain.Ocean);
        world.RemoveCritterAt(new(19,10));world.AdvanceApeWars();Assert.Empty(world.GetActiveApeWars());
        if(offshore)
        {
            Assert.True(world.TryGetCritter(units[0],out var sailing));Assert.Equal(CritterSpecies.ApeWarrior,sailing.Species);
            world.SetTerrain(sailing.Position,Terrain.Plains);
            typeof(SimulationWorld).GetMethod("TryReturnWarSailor",Private)!.Invoke(world,[0,null]);
        }
        foreach(var id in units){Assert.True(world.TryGetCritter(id,out var returned));Assert.Equal(CritterSpecies.Ape,returned.Species);}
        Assert.True(world.TryGetCritter(professional,out var soldier));Assert.Equal(CritterSpecies.ApeWarrior,soldier.Species);
    }

    [Fact]
    public void CommandedVillagesDoNotStartIdleConscriptExpeditions()
    {
        var world=Create();Resident(world,CritterSpecies.ApeWarrior,new(10,9));
        Assert.True(world.TryPlaceWolfDen(new(15,10)));Assert.True(world.TryBeginSettlementCommand(Home));
        CheckConscriptExpeditions(world,0);CheckConscriptExpeditions(world,SimulationWorld.ConscriptPeaceTimeoutTicks);
        Assert.Empty(world.GetActiveApeWars());
    }

    [Fact]
    public void PeacefulConscriptsWithoutCampaignTargetsReturnToWork()
    {
        var world=Create();var id=Resident(world,CritterSpecies.ApeWarrior,new(10,9));
        CheckConscriptExpeditions(world,0);
        CheckConscriptExpeditions(world,SimulationWorld.ConscriptPeaceTimeoutTicks);
        Assert.Empty(world.GetActiveApeWars());
        Assert.True(world.TryGetCritter(id,out var returned));
        Assert.Equal(CritterSpecies.Ape,returned.Species);
        Assert.False(world.IsApeConscript(id));
    }

    [Fact]
    public void IdleConscriptsCanRaidABarbarianCampButNotAPeacefulVillage()
    {
        var world=Create();var id=Resident(world,CritterSpecies.ApeWarrior,new(10,9));
        var camp=new GridPosition(40,8);Assert.True(world.TrySpawnBarbarianApeVillage(camp));
        CheckConscriptExpeditions(world,0);CheckConscriptExpeditions(world,SimulationWorld.ConscriptPeaceTimeoutTicks);
        var war=Assert.Single(world.GetActiveApeWars());
        Assert.Contains(world.GetApeWarParticipants(war.Id,true),c=>c.Id==id);
        var peaceful=Create();Resident(peaceful,CritterSpecies.ApeWarrior,new(10,9));
        Assert.True(peaceful.TrySpawnTestApeVillage(camp));
        CheckConscriptExpeditions(peaceful,0);CheckConscriptExpeditions(peaceful,SimulationWorld.ConscriptPeaceTimeoutTicks);
        Assert.Empty(peaceful.GetActiveApeWars());
    }
}
