using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class NuclearImpactTests
{
    [Theory]
    [InlineData(WorldMapShape.Planetoid)]
    [InlineData(WorldMapShape.Board)]
    [InlineData(WorldMapShape.RingWorld)]
    [InlineData(WorldMapShape.ONeillCylinder)]
    [InlineData(WorldMapShape.Nexus)]
    public void GroundZeroReceivesPeakFalloutAndHasItsBiomeCleared(WorldMapShape shape)
    {
        var world=WorldGenerator.Generate(new WorldGenerationOptions(new WorldPreset("Test",96,64),42,Shape:shape));
        var center=new GridPosition(20,20);
        world.SetSurfaceCover(center,SurfaceCover.None,0);
        world.SetBiome(center,Biome.Forest);
        Impacts.CreateNuclearImpact(world,center,1);
        Assert.Equal(28,world.GetNuclearContamination(center));
        Assert.Equal(SurfaceCover.Stone,world.GetSurfaceCover(center));
        Assert.Equal(Biome.None,world.GetBiome(center));
        Impacts.CreateNuclearImpact(world,center,1);
        Assert.Equal(56,world.GetNuclearContamination(center));
    }

    [Fact]
    public void YieldScalesBlastWithoutFragmentsAndFalloutIsConcentratedAndPermanent()
    {
        var center=new GridPosition(40,40);
        var small=new SimulationWorld(80,80,Terrain.Plains,42);
        var large=new SimulationWorld(80,80,Terrain.Plains,42);
        NaturalEvents.SetEnabled(small,false);NaturalEvents.SetEnabled(large,false);
        var first=Impacts.CreateNuclearImpact(small,center,1);
        var second=Impacts.CreateNuclearImpact(large,center,10);
        Assert.True(second.ShockRadius>first.ShockRadius);
        Assert.Empty(small.ImpactFragments);Assert.Empty(large.ImpactFragments);
        Assert.Equal(WaveKind.Nuke,small.GetImpactWave(0).Kind);
        Assert.Equal(28,small.GetNuclearContamination(center));
        Assert.InRange(small.GetNuclearContamination(new(43,40)),1,9);
        Assert.Equal(0,small.GetNuclearContamination(new(50,40)));
        var contaminated=0;var wasted=0;
        for(var y=0;y<80;y++)for(var x=0;x<80;x++)
        {
            var radiation=small.GetNuclearContamination(new(x,y));
            if(radiation>0)contaminated++;
            if(radiation>=RadiationSystem.WastelandThreshold)wasted++;
            Assert.True(radiation<RadiationSystem.BarrenThreshold);
        }
        Assert.True(wasted>0 && wasted<contaminated/3);
        for(var tick=0;tick<300;tick++)small.AdvanceOneTick();
        Assert.Equal(28,small.GetNuclearContamination(center));
        Assert.Equal(0,small.ActiveImpactWaveCount);
        Assert.Throws<ArgumentOutOfRangeException>(()=>Impacts.CreateNuclearImpact(small,center,0));
        Assert.Throws<ArgumentOutOfRangeException>(()=>Impacts.CreateNuclearImpact(small,center,11));
    }
}
