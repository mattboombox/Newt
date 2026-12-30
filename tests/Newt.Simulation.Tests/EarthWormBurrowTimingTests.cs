using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class EarthWormBurrowTimingTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;

    [Fact]
    public void EarthWormEnergyAndBreedingCostsMatchSeaWorms()
    {
        var earth=CritterNutritions.Get(CritterSpecies.EarthWorm);var sea=CritterNutritions.Get(CritterSpecies.Worm);
        Assert.Equal(sea.MaximumEnergy,earth.MaximumEnergy);Assert.Equal(sea.InitialEnergy,earth.InitialEnergy);
        Assert.Equal(sea.ReproductionThreshold,earth.ReproductionThreshold);Assert.Equal(sea.ReproductionCost,earth.ReproductionCost);
    }

    [Fact]
    public void WormsCrawlBetweenBurrowsAndOnlyBurrowsRaiseTheAnimationEvent()
    {
        var world=new SimulationWorld(32,8,Terrain.Plains,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        var worm=world.AddCritter(CritterSpecies.EarthWorm,new(16,4));
        var burrows=new List<long>();world.EarthWormBurrowed+=(_,_,_)=>burrows.Add(world.Tick);
        var crawls=0;
        for(var tick=0;tick<70*SimulationWorld.TicksPerSecond;tick++)
        {
            Assert.True(world.TryGetCritter(worm,out var before));var events=burrows.Count;
            world.AdvanceOneTick();Assert.True(world.TryGetCritter(worm,out var after));
            if(before.Position==after.Position || events!=burrows.Count)continue;
            var dx=Math.Abs(before.Position.X-after.Position.X);dx=Math.Min(dx,world.Width-dx);
            Assert.InRange(dx,0,1);Assert.InRange(Math.Abs(before.Position.Y-after.Position.Y),0,1);crawls++;
        }
        Assert.Equal(2,burrows.Count);Assert.Equal(SimulationWorld.EarthWormBurrowCooldownTicks,burrows[1]-burrows[0]);
        Assert.True(crawls>=4,$"Only {crawls} normal steps between burrows");
    }

    [Fact]
    public void BurrowCooldownIsRemovedWithTheCritterRatherThanItsDenseArraySlot()
    {
        var world=new SimulationWorld(32,5,Terrain.Plains,42);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
        var worm=world.AddCritter(CritterSpecies.EarthWorm,new(16,2));
        typeof(SimulationWorld).GetMethod("TryMoveEarthWorm",Private)!.Invoke(world,[0,null]);
        var cooldowns=(Dictionary<int,long>)typeof(SimulationWorld).GetField("_earthWormNextBurrowTicks",Private)!.GetValue(world)!;
        Assert.True(cooldowns.ContainsKey(worm.Value));
        Assert.True(world.TryGetCritter(worm,out var moved));world.RemoveCritterAt(moved.Position);
        Assert.False(cooldowns.ContainsKey(worm.Value));
    }
}
