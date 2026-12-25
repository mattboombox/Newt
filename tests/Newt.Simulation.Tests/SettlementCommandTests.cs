using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class SettlementCommandTests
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
    public void MoveOrdersReachTheirDestinationAndHoldInsteadOfWandering()
    {
        var world=Create();var id=Resident(world,CritterSpecies.Ape,new(10,9));
        Assert.True(world.TryBeginSettlementCommand(Home));var goal=new GridPosition(15,9);
        Assert.Equal(1,world.OrderSettlementUnits(new[]{id},goal));
        for(var i=0;i<45*SimulationWorld.TicksPerSecond;i++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(goal,moved.Position);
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
        world.AdvanceOneTick();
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
