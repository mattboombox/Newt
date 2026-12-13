using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class RadiationEvolutionTests
{
    [Fact]
    public void BonusStartsAboveTenGrowsWithRadiationAndRespectsLimits()
    {
        Assert.Equal(1,CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Monkey,1,10));
        Assert.True(CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Monkey,1,11)>1);
        var previous=1;
        for(var radiation=11;radiation<=100;radiation++)
        {
            var chance=CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Monkey,1,radiation);
            Assert.True(chance>=previous);previous=chance;
        }
        Assert.Equal(21,previous);
        Assert.Equal(0,CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Monkey,0,100));
        Assert.Equal(200,CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Therapsid,190,100));
        Assert.Equal(42,CritterEvolution.GetOffspringEvolutionChanceSteps(CritterSpecies.Therapsid,1,100));
    }
    [Fact]
    public void ActualReproductionUsesRadiationOnTheParentsTile()
    {
        var safeBirths=0;var radioactiveBirths=0;
        for(ulong seed=1;seed<=200;seed++)
        {
            safeBirths+=Birth(seed,0)?1:0;
            radioactiveBirths+=Birth(seed,100)?1:0;
        }
        Assert.True(radioactiveBirths>safeBirths+10,$"Safe {safeBirths}, irradiated {radioactiveBirths}");
        static bool Birth(ulong seed,int radiation)
        {
            var world=new SimulationWorld(4,4,Terrain.Plains,seed){SeasonsEnabled=false};
            NaturalEvents.SetEnabled(world,false);
            for(var y=0;y<4;y++)for(var x=0;x<4;x++)world.SetBiome(new(x,y),Biome.Forest);
            world.AddCritter(CritterSpecies.Monkey,new(1,1));
            world.AddNuclearContamination(new(1,1),radiation);
            var energy=(int[])typeof(SimulationWorld).GetField("_energy",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(world)!;
            energy[0]=CritterNutritions.Get(CritterSpecies.Monkey).ReproductionThreshold;
            typeof(SimulationWorld).GetMethod("AdvanceCritterLifecycles",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(world,null);
            Assert.Equal(2,world.CritterCount);
            return world.GetCritter(1).Species is CritterSpecies.Ape;
        }
    }
}
