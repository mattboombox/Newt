using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class FarmPriorityTests
{
    internal static void AddStarterFarms(SimulationWorld world,GridPosition home)
    {
        while(world.GetApeVillageFarmCount(home)<2)
        {
            var placed=false;
            for(var y=Math.Max(0,home.Y-2);y<=Math.Min(world.Height-1,home.Y+2) && !placed;y++)
            for(var x=Math.Max(0,home.X-2);x<=Math.Min(world.Width-1,home.X+2) && !placed;x++)
            {
                var site=new GridPosition(x,y);
                if(world.IsOccupied(site) || world.GetApeStructure(site) is not null)continue;
                world.SetBiome(site,Biome.Grassland);
                if(!world.TryPlaceApeBuilding(site,ApeStructureKind.Farm))continue;
                var farmer=world.AddCritter(CritterSpecies.Ape,site);
                Assert.True(world.TryAssignApeToVillage(farmer,home));
                typeof(SimulationWorld).GetMethod("AssignApeFarmer",Private)!.Invoke(world,[farmer.Value,Tile(world,site)]);
                placed=true;
            }
            Assert.True(placed,"Two starter farms need legal connected sites");
        }
    }
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly GridPosition Home=new(10,10);
    private static int Tile(SimulationWorld world,GridPosition tile)=>tile.Y*world.Width+tile.X;
    private static SimulationWorld Create()
    {
        var world=new SimulationWorld(40,30,Terrain.Plains,17){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Savannah);
        Assert.True(world.TrySpawnTestApeVillage(Home));
        return world;
    }
    [Fact]
    public void GrowingVillageCompletesItsTwoStarterFarmsBeforeFirstLumberCamp()
    {
        var world=Create();
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        for(var tick=0;tick<6*60*SimulationWorld.TicksPerSecond;tick++)
        {
            world.AdvanceOneTick();
            if(!world.GetApeVillageProductionBuildings(Home).Any(p=>world.GetApeStructure(p) is ApeStructureKind.LumberCamp))continue;
            Assert.True(world.GetApeVillageFarmCount(Home)>=2);return;
        }
        Assert.Fail("A growing village should reach its first lumber camp after the starter farms");
    }
    [Fact]
    public void SecondStarterFarmIsPlannedEvenWithEnoughFoodAndTradeMoney()
    {
        var world=Create();var owner=Tile(world,Home);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryBuildApeFoodDistrict",Private)!.Invoke(world,[owner])!);
        var food=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageFood",Private)!.GetValue(world)!;
        var wealth=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageWealth",Private)!.GetValue(world)!;
        food[owner]=world.GetApeVillageFoodCapacity(Home);wealth[owner]=100;
        typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world,60L*SimulationWorld.TicksPerSecond);
        Assert.Equal(ApeStructureKind.Farm,world.GetVillageResourceTargets(Home).PlannedBuilding);
        Assert.True(world.TryPurchaseApeStructure(owner,ApeStructureKind.Farm));
        Assert.Equal(2,world.GetApeVillageFarmCount(Home));
    }
    [Theory]
    [InlineData(ApeStructureKind.Farm,Biome.Savannah)]
    [InlineData(ApeStructureKind.RicePaddy,Biome.Swamp)]
    [InlineData(ApeStructureKind.Orchard,Biome.Forest)]
    [InlineData(ApeStructureKind.Aquaculture,Biome.None)]
    public void FarmerEatsOwnWorkTileNutritionForEveryFoodDistrict(ApeStructureKind kind,Biome biome)
    {
        var world=Create();var site=new GridPosition(11,11);
        if(kind is ApeStructureKind.Aquaculture)world.SetTerrain(site,Terrain.Shallows);
        world.SetBiome(site,biome);
        typeof(SimulationWorld).GetMethod("BuildApeStructureAt",Private)!.Invoke(world,[Tile(world,Home),Tile(world,site),kind]);
        var id=world.AddCritter(CritterSpecies.Ape,site);Assert.True(world.TryAssignApeToVillage(id,Home));
        typeof(SimulationWorld).GetMethod("AssignApeFarmer",Private)!.Invoke(world,[id.Value,Tile(world,site)]);
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==id);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[index]=1;
        var food=world.GetTileNutrition(site);Assert.True(food>0);
        typeof(SimulationWorld).GetMethod("TryMoveApe",Private)!.Invoke(world,[index,null]);
        Assert.True(world.TryGetCritter(id,out var farmer));Assert.Equal(2,farmer.Energy);Assert.Equal(site,farmer.Position);
        Assert.Equal(food-1,world.GetTileNutrition(site));
    }
    [Theory]
    [InlineData(Biome.Grassland,ApeStructureKind.Farm)]
    [InlineData(Biome.Swamp,ApeStructureKind.RicePaddy)]
    public void AutomaticFoodBuildingChoosesHighestOutputKindAndSite(Biome best,ApeStructureKind kind)
    {
        var world=Create();var bestSite=new GridPosition(11,11);world.SetBiome(bestSite,best);
        Assert.True((bool)typeof(SimulationWorld).GetMethod("TryBuildApeFoodDistrict",Private)!.Invoke(world,[Tile(world,Home)])!);
        Assert.Equal(kind,world.GetApeStructure(bestSite));
        Assert.Equal(4,world.GetPlayerBuildingBaseOutputPerMinute(ApeStructureKind.Farm,bestSite));
    }
    [Fact]
    public void LumberRecoveryWaitsForTwoCompletedFoodDistricts()
    {
        var world=Create();var owner=Tile(world,Home);
        var food=(Dictionary<int,int>)typeof(SimulationWorld).GetField("_apeVillageFood",Private)!.GetValue(world)!;food[owner]=10;
        var recover=typeof(SimulationWorld).GetMethod("TryRecoverMissingApeLumberCamp",Private)!;
        recover.Invoke(world,[owner,2]);Assert.Empty(world.GetApeVillageProductionBuildings(Home));
        var first=new GridPosition(11,11);Assert.True(world.TryPlaceApeBuilding(first,ApeStructureKind.Farm));
        recover.Invoke(world,[owner,2]);Assert.DoesNotContain(world.GetApeVillageProductionBuildings(Home),p=>world.GetApeStructure(p) is ApeStructureKind.LumberCamp);
        var second=new GridPosition(12,11);Assert.True(world.TryPlaceApeBuilding(second,ApeStructureKind.Farm));
        // Staff both farms and leave a civilian available for the camp.
        for(var i=0;i<3;i++)
        {
            var ape=world.AddCritter(CritterSpecies.Ape,new(20+i,20));Assert.True(world.TryAssignApeToVillage(ape,Home));
            if(i<2)typeof(SimulationWorld).GetMethod("AssignApeFarmer",Private)!.Invoke(world,[ape.Value,Tile(world,i==0?first:second)]);
        }
        recover.Invoke(world,[owner,world.GetApeVillageResidentCount(Home)]);
        Assert.Contains(world.GetApeVillageProductionBuildings(Home),p=>world.GetApeStructure(p) is ApeStructureKind.LumberCamp);
    }
}
