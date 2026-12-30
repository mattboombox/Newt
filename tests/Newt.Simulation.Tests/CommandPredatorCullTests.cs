namespace Newt.Simulation.Tests;

public sealed partial class SettlementCommandTests
{
    [Fact]
    public void CommandedArmyCanReachAndDamageAnOffshoreWhale()
    {
        var world=Create();var army=Resident(world,CritterSpecies.ApeWarrior,new(10,10));
        for(var y=0;y<world.Height;y++)for(var x=12;x<world.Width;x++)world.SetTerrain(new(x,y),Terrain.Ocean);
        // Beyond the local cull radius: explicit attack still has to work.
        var target=new GridPosition(26,10);var whale=world.AddCritter(CritterSpecies.ToothedWhale,target);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=100;
        var deadlines=(long[])typeof(SimulationWorld).GetField("_nextMovementTicks",Private)!.GetValue(world)!;
        deadlines[Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==whale)]=long.MaxValue;
        var energy=world.GetCritter(1).Energy;
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits([army],target,whale));
        var damaged=false;var previousEnergy=energy;
        for(var tick=0;tick<90*SimulationWorld.TicksPerSecond;tick++)
        {
            world.AdvanceOneTick();
            if(!world.TryGetCritter(whale,out var current) || current.Energy<previousEnergy){damaged=true;break;}
            previousEnergy=current.Energy;
        }
        Assert.True(damaged);
    }

    [Fact]
    public void CommandAutoBuildDefaultsOffAndCanResumeAutomaticConstruction()
    {
        var world=Create();Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.False(world.SettlementAutoBuild);
        Assert.False(world.TryBuildApeStructure(Tile(world,Home),ApeStructureKind.Shanty));
        world.SetSettlementAutoBuild(true);Assert.True(world.SettlementAutoBuild);
        Assert.True(world.TryBuildApeStructure(Tile(world,Home),ApeStructureKind.Shanty));
        world.SetSettlementAutoBuild(false);
        Assert.False(world.TryBuildApeStructure(Tile(world,Home),ApeStructureKind.Shanty));
        world.EndSettlementCommand();Assert.True(world.SettlementAutoBuild);
        Assert.True(world.TryBeginSettlementCommand(Home));Assert.False(world.SettlementAutoBuild);
    }
    [Fact]
    public void CommandToolChoosesOwnedVillageForAnApeButKeepsHomelessCrittersIndividual()
    {
        var world=Create();var ape=Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginCommandAt(new(10,9)));Assert.Equal(Home,world.CommandedSettlement);
        Assert.Null(world.CommandedCritter);
        var outsider=world.AddCritter(CritterSpecies.Ape,new(20,20));
        Assert.True(world.TryBeginCommandAt(new(20,20)));Assert.Equal(outsider,world.CommandedCritter);
        Assert.Null(world.CommandedSettlement);Assert.True(world.TryGetCritter(ape,out _));
    }

    [Fact]
    public void CommandedCivilianCanOrderDenCullWithoutAutomaticConscription()
    {
        var world=Create();var ape=Resident(world,CritterSpecies.Ape,new(10,9));Resident(world,CritterSpecies.Ape,new(11,9));
        var den=new GridPosition(15,10);Assert.True(world.TryPlaceWolfDen(den));
        var wolf=world.AddCritter(CritterSpecies.Wolf,new(16,10));Store(world,"_wolfDenHomes")[wolf.Value]=Tile(world,den);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits([ape],den));
        Assert.Equal("Predator Cull",Assert.Single(world.GetActiveApeWars()).WarType);
        world.AdvanceApeWars();
        Assert.Equal(2,world.GetCritterCount(CritterSpecies.Ape));Assert.Equal(0,world.GetCritterCount(CritterSpecies.ApeWarrior));
        Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));
        AdvanceTrainingTicks(world,SimulationWorld.TicksPerSecond);world.AdvanceApeWars();
        var campaign=Assert.Single(world.GetActiveApeWars());
        Assert.Contains(world.GetApeWarParticipants(campaign.Id,true),c=>c.Species is CritterSpecies.ApeWarrior);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhaleCullTargetsNearbyWhalesAndUsesOnlyManualRecruitsWhenCommanded(bool commanded)
    {
        var world=Create();for(var i=0;i<5;i++)Resident(world,CritterSpecies.Ape,new(10+i,9));
        var nearby=new[]{new GridPosition(14,12),new GridPosition(15,12)};
        foreach(var tile in nearby.Append(new GridPosition(35,12)))world.SetTerrain(tile,Terrain.Ocean);
        var whales=nearby.Select(tile=>world.AddCritter(CritterSpecies.ToothedWhale,tile)).ToArray();
        var distant=world.AddCritter(CritterSpecies.ToothedWhale,new(35,12));
        if(commanded){Assert.True(world.TryBeginSettlementCommand(Home));Assert.True(world.TryQueueSettlementTraining(SettlementRecruitKind.Conscript,Home,out _));}
        Assert.True(world.TryStartPredatorCull(Home,nearby[0]));
        var war=Assert.Single(world.GetActiveApeWars());Assert.Equal("Predator Cull",war.WarType);
        Assert.False(world.IsWolfDenAtWar(nearby[0]));Assert.Equal("Toothed Whales",world.GetPredatorCullName(nearby[0]));
        Assert.Equal(nearby[0],world.GetWarToolParticipant(nearby[1]));
        var defenders=world.GetApeWarParticipants(war.Id,false);
        Assert.All(whales,id=>Assert.Contains(defenders,c=>c.Id==id));Assert.DoesNotContain(defenders,c=>c.Id==distant);
        world.AdvanceApeWars();
        Assert.Equal(commanded?1:5,world.GetCritterCount(CritterSpecies.ApeWarrior));
        foreach(var id in whales){Assert.True(world.TryGetCritter(id,out var whale));world.RemoveCritterAt(whale.Position);}
        world.AdvanceApeWars();Assert.Empty(world.GetActiveApeWars());Assert.True(world.TryGetCritter(distant,out _));
    }

    [Fact]
    public void WebAttackStartsCullAndClearsWebAfterItsSpidersDie()
    {
        var world=Create();var warrior=Resident(world,CritterSpecies.ApeWarrior,new(10,9));
        var tile=new GridPosition(15,10);var spider=world.AddCritter(CritterSpecies.MegaSpider,tile);
        Assert.True(world.TryCreateMegaSpiderWeb(spider,tile));
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits([warrior],tile,spider));
        var war=Assert.Single(world.GetActiveApeWars());Assert.Equal("Spider Web",war.Defender);
        Assert.Contains(world.GetApeWarParticipants(war.Id,false),c=>c.Id==spider);
        world.RemoveCritterAt(tile);world.AdvanceApeWars();
        Assert.Empty(world.GetActiveApeWars());Assert.Null(world.GetMegaSpiderWebFood(tile));
    }

    [Fact]
    public void AttackOnAnEnemyBuildingStartsWarWithoutBuyingConscripts()
    {
        var world=Create(true);var ape=Resident(world,CritterSpecies.Ape,new(10,9));Resident(world,CritterSpecies.Ape,new(11,9));
        Resident(world,CritterSpecies.Ape,new(41,9),Enemy);
        Assert.True(world.TryBeginSettlementCommand(Home));
        Assert.Equal(1,world.OrderSettlementUnits([ape],Enemy));
        Assert.Single(world.GetActiveApeWars());
        Assert.True(world.TryGetCritter(ape,out var civilian));Assert.Equal(CritterSpecies.Ape,civilian.Species);
        Assert.Equal(50,world.GetApeVillageWood(Home));Assert.Equal(50,world.GetApeVillageWealth(Home));
    }
}
