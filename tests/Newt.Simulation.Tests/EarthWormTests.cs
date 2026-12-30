using System.Reflection;
using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class EarthWormTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static object Invoke(SimulationWorld world,string method,params object?[] args)=>
        typeof(SimulationWorld).GetMethod(method,Private)!.Invoke(world,args)!;
    private static SimulationWorld World(int width=12,int height=5)
    {
        var world=new SimulationWorld(width,height,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        return world;
    }

    [Fact]
    public void FeedingDoesNotPreventBurrowingAndTheHopPublishesItsRealEndpoints()
    {
        var world=World(32,5);var start=new GridPosition(10,2);world.SetBiome(start,Biome.Swamp);
        var id=world.AddCritter(CritterSpecies.EarthWorm,start);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=1;
        var count=0;var magical=0;GridPosition from=default,to=default;
        world.EarthWormBurrowed+=(worm,a,b)=>{Assert.Equal(id,worm);count++;from=a;to=b;};
        world.CritterTeleported+=_=>magical++;
        var nutrition=world.GetTileNutrition(start);
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(id,out var moved));
        Assert.NotEqual(start,moved.Position);Assert.Equal(2,moved.Energy);
        Assert.Equal(nutrition-1,world.GetTileNutrition(start));
        Assert.Equal(1,count);Assert.Equal(start,from);Assert.Equal(moved.Position,to);Assert.Equal(0,magical);
    }

    [Fact]
    public void CanBurrowTwelveSoilTilesButCannotCrossTheRangeBoundary()
    {
        var world=new SimulationWorld(40,3,Terrain.Mountain,42);
        for(var x=2;x<=15;x++){world.SetTerrain(new(x,1),Terrain.Plains);world.SetBiome(new(x,1),Biome.Grassland);}
        for(var x=3;x<=13;x++)world.AddCritter(CritterSpecies.Deer,new(x,1));
        var worm=world.AddCritter(CritterSpecies.EarthWorm,new(2,1));
        var index=Enumerable.Range(0,world.CritterCount).Single(i=>world.GetCritter(i).Id==worm);
        world.SetBiome(new(14,1),Biome.Jungle);world.SetBiome(new(15,1),Biome.Jungle);
        Invoke(world,"TryMoveEarthWorm",index,null);
        Assert.True(world.TryGetCritter(worm,out var moved));Assert.Equal(new GridPosition(14,1),moved.Position);
    }

    [Fact]
    public void EverySeaWormPredatorCanAlsoEatEarthWorms()
    {
        foreach(var species in Enum.GetValues<CritterSpecies>())
            if(SimulationWorld.CanEat(species,CritterSpecies.Worm))Assert.True(SimulationWorld.CanEat(species,CritterSpecies.EarthWorm));
    }

    [Theory]
    [InlineData(Biome.Swamp,true)]
    [InlineData(Biome.Bog,true)]
    [InlineData(Biome.Jungle,true)]
    [InlineData(Biome.Grassland,false)]
    [InlineData(Biome.Taiga,false)]
    [InlineData(Biome.Forest,true)]
    [InlineData(Biome.Desert,false)]
    [InlineData(Biome.Savannah,false)]
    [InlineData(Biome.Arid,false)]
    public void ForagesOnlyItsWetlandJungleAndForestBiomes(Biome biome,bool feeds)
    {
        var world=World();var tile=new GridPosition(5,2);world.SetBiome(tile,biome);
        var id=world.AddCritter(CritterSpecies.EarthWorm,tile);
        ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=1;
        var nutrition=world.GetTileNutrition(tile);
        Assert.Equal(feeds,(bool)Invoke(world,"TryFeedFromTerrain",0));
        Assert.True(world.TryGetCritter(id,out var worm));Assert.Equal(feeds?2:1,worm.Energy);
        Assert.Equal(nutrition-(feeds?1:0),world.GetTileNutrition(tile));
    }

    [Fact]
    public void BurrowsAcrossConnectedSoilBeneathOccupantsWithoutMovingOrEatingThem()
    {
        var world=new SimulationWorld(10,3,Terrain.Mountain,42);
        for(var x=2;x<=5;x++){world.SetTerrain(new(x,1),Terrain.Plains);world.SetBiome(new(x,1),Biome.Grassland);}
        var id=world.AddCritter(CritterSpecies.EarthWorm,new(2,1));
        var first=world.AddCritter(CritterSpecies.Deer,new(3,1));
        var second=world.AddCritter(CritterSpecies.Deer,new(4,1));
        world.SetBiome(new(5,1),Biome.Jungle);
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(new(5,1),moved.Position);
        Assert.True(world.TryGetCritter(first,out var a));Assert.Equal(new(3,1),a.Position);
        Assert.True(world.TryGetCritter(second,out var b));Assert.Equal(new(4,1),b.Position);
        Assert.False(world.IsOccupied(new(2,1)));Assert.Equal(3,world.CritterCount);
    }

    [Theory]
    [InlineData(Terrain.Mountain)]
    [InlineData(Terrain.MegaWall)]
    [InlineData(Terrain.Ocean)]
    [InlineData(Terrain.Ice)]
    public void BurrowsCannotCrossWaterWallsOrFrozenAndRockyBarriers(Terrain barrier)
    {
        var world=new SimulationWorld(10,3,Terrain.Mountain,42);
        var start=new GridPosition(2,1);world.SetTerrain(start,Terrain.Plains);world.SetBiome(start,Biome.Grassland);
        world.SetTerrain(new(3,1),barrier);world.SetTerrain(new(4,1),Terrain.Plains);world.SetBiome(new(4,1),Biome.Grassland);world.SetBiome(new(4,1),Biome.Jungle);
        var id=world.AddCritter(CritterSpecies.EarthWorm,start);Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(id,out var stayed));Assert.Equal(start,stayed.Position);
        // The player spawn tool intentionally ignores habitat. Natural births do not.
        if(barrier is not Terrain.Ice)
            Assert.Throws<InvalidOperationException>(()=>world.AddCritter(CritterSpecies.EarthWorm,new(3,1)));
    }

    [Fact]
    public void BurrowRespectsPlanetoidSeamsAndReservedEmergenceTiles()
    {
        var world=new SimulationWorld(72,48,Terrain.Mountain,42){Body=WorldBody.Planetoid};
        var start=new GridPosition(23,12);var next=PlanetoidLayout.Offset(start,1,0,24);
        world.SetTerrain(start,Terrain.Plains);world.SetBiome(start,Biome.Grassland);world.SetTerrain(next,Terrain.Plains);world.SetBiome(next,Biome.Grassland);world.SetBiome(next,Biome.Bog);
        var id=world.AddCritter(CritterSpecies.EarthWorm,start);
        Invoke(world,"TryMoveEarthWorm",0,new HashSet<GridPosition>{next});
        Assert.True(world.TryGetCritter(id,out var held));Assert.Equal(start,held.Position);
        Invoke(world,"TryMoveEarthWorm",0,null);
        Assert.True(world.TryGetCritter(id,out var moved));Assert.Equal(next,moved.Position);
    }

    [Fact]
    public void SeaWormsNeverConvertToSandwormsEvenWhenPlacedOnDesert()
    {
        var world=World();var tile=new GridPosition(5,2);
        world.SetBiome(tile,Biome.Desert);world.SetBiome(new(6,2),Biome.Desert);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Worm,tile));var id=world.GetCritter(0).Id;
        for(var attempt=0;attempt<1000;attempt++)Assert.False((bool)Invoke(world,"TryConvertDesertWorm",0));
        for(var tick=0;tick<SimulationWorld.GetMovementIntervalTicks(CritterSpecies.Worm);tick++)world.AdvanceOneTick();
        Assert.True(world.TryGetCritter(id,out var sea));Assert.Equal(CritterSpecies.Worm,sea.Species);
        Assert.Equal(0,world.GetCritterCount(CritterSpecies.Sandworm));
    }

    [Fact]
    public void EarthWormsCanBeBornNaturallyFromSeaWormsOnNearbyLand()
    {
        var born=0;
        for(ulong seed=1;seed<=30;seed++)
        {
            var world=new SimulationWorld(3,1,Terrain.Mountain,seed){SeasonsEnabled=false,NaturalEventsEnabled=false};
            world.SetTerrain(new(0,0),Terrain.Shallows);world.SetTerrain(new(1,0),Terrain.Plains);world.SetBiome(new(1,0),Biome.Grassland);world.SetBiome(new(1,0),Biome.Jungle);
            world.AddCritter(CritterSpecies.Worm,new(0,0));
            ((int[])typeof(SimulationWorld).GetField("_energy",Private)!.GetValue(world)!)[0]=CritterNutritions.Get(CritterSpecies.Worm).MaximumEnergy;
            world.AdjustEvolutionChance(CritterEvolution.MaximumChanceSteps);
            Invoke(world,"AdvanceCritterLifecycles");
            born+=world.GetCritterCount(CritterSpecies.EarthWorm);
        }
        Assert.True(born>0);
        Assert.Equal(CritterSpecies.Worm,Critterpedia.Parent(CritterSpecies.EarthWorm));
        Assert.Equal(CritterSpecies.EarthWorm,Critterpedia.Parent(CritterSpecies.Sandworm));
        Assert.Equal(CritterSpecies.Worm,Critterpedia.SpriteSpecies("sea-worm.png"));
        Assert.Equal(CritterSpecies.EarthWorm,Critterpedia.SpriteSpecies("earth-worm.png"));
    }

    [Theory]
    [InlineData(CritterSpecies.Wolf,true)]
    [InlineData(CritterSpecies.Ape,true)]
    [InlineData(CritterSpecies.Monkey,true)]
    [InlineData(CritterSpecies.Fish,true)]
    [InlineData(CritterSpecies.Jellyfish,true)]
    [InlineData(CritterSpecies.Nautilus,true)]
    [InlineData(CritterSpecies.MegaSpider,true)]
    [InlineData(CritterSpecies.MegaToad,true)]
    [InlineData(CritterSpecies.Therapsid,true)]
    [InlineData(CritterSpecies.Deer,false)]
    [InlineData(CritterSpecies.Custodian,false)]
    [InlineData(CritterSpecies.Vampire,false)]
    [InlineData(CritterSpecies.Lich,false)]
    [InlineData(CritterSpecies.BaleenWhale,false)]
    public void OrdinaryPredatorsEatEarthWormsWhileSpecialistDietsRemainSpecialized(CritterSpecies predator,bool eats)
        =>Assert.Equal(eats,SimulationWorld.CanEat(predator,CritterSpecies.EarthWorm));

    [Theory]
    [InlineData(CritterSpecies.Wolf,false)]
    [InlineData(CritterSpecies.Ape,false)]
    [InlineData(CritterSpecies.Monkey,false)]
    [InlineData(CritterSpecies.Therapsid,false)]
    [InlineData(CritterSpecies.Fish,true)]
    [InlineData(CritterSpecies.Nautilus,true)]
    public void PredatorEncountersActuallyConsumeEarthWormsAndGainTheirEnergy(CritterSpecies species,bool aquatic)
    {
        var world=World();var from=new GridPosition(5,2);var to=new GridPosition(6,2);
        if(aquatic)world.SetTerrain(from,Terrain.Shallows);
        var predator=world.AddCritter(species,from);var worm=world.AddCritter(CritterSpecies.EarthWorm,to);
        var energy=world.GetCritter(0).Energy;
        world.CommitEncounter(from,to);
        Assert.False(world.TryGetCritter(worm,out _));Assert.True(world.TryGetCritter(predator,out var fed));
        Assert.Equal(energy+1,fed.Energy);
        if(aquatic)Assert.Equal(from,fed.Position); // Shoreline feeding does not put fish on land.
    }

    [Fact]
    public void TherapsidSelectsAnAdjacentEarthWormAsFood()
    {
        var world=World();world.AddCritter(CritterSpecies.Therapsid,new(5,2));
        var target=new GridPosition(6,2);world.AddCritter(CritterSpecies.EarthWorm,target);
        Assert.Equal(target,(GridPosition?)Invoke(world,"TryMoveTherapsid",0,null));
    }
}
