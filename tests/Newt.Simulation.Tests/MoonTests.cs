using Newt.Game;
using System.Numerics;
namespace Newt.Simulation.Tests;

public sealed class MoonTests
{
    [Fact]
    public void StandardPlanetsHaveExclusiveQuarterMoonAndFifthRingOdds()
    {
        var random=new Random(191);
        var samples=Enumerable.Range(0,20000).Select(_=>MoonOrbitGeometry.StandardSatellites(random)).ToArray();
        Assert.InRange(samples.Count(sample=>sample.Moon),4700,5300);
        Assert.InRange(samples.Count(sample=>sample.Rings),3700,4300);
        Assert.DoesNotContain(samples,sample=>sample.Moon && sample.Rings);
    }
    [Fact]
    public void RingsHaveSpecifiedOddsAndStayInsideAllMoonOrbits()
    {
        var random=new Random(719);
        Assert.InRange(Enumerable.Range(0,30000).Count(_=>MoonOrbitGeometry.GenerateRings(random,true)),9700,10300);
        Assert.InRange(Enumerable.Range(0,30000).Count(_=>MoonOrbitGeometry.GenerateRings(random,false)),5700,6300);
        foreach(var preset in new[]{WorldPreset.PlanetoidStandard,WorldPreset.PlanetoidLarge,WorldPreset.PlanetoidHuge})
        {
            var parentRadius=SystemSceneGeometry.WorldRadius*SystemSceneGeometry.WorldImageScale(WorldMapShape.Planetoid,preset);
            var moonRadius=SystemSceneGeometry.WorldRadius*SystemSceneGeometry.WorldImageScale(WorldMapShape.Planetoid,WorldPreset.PlanetoidStandard);
            for(var order=0;order<MoonOrbitGeometry.Capacity(WorldMapShape.Planetoid,preset);order++)
                Assert.True(MoonOrbitGeometry.Radius(parentRadius,moonRadius,order)-moonRadius>MoonOrbitGeometry.RingOuterRadius(parentRadius));
        }
    }
    [Fact]
    public void ParentSizeLimitsMoonsAndSmallWorldsCannotHostThem()
    {
        Assert.Equal(0,MoonOrbitGeometry.Capacity(WorldMapShape.Planetoid,WorldPreset.PlanetoidSmall));
        Assert.Equal(1,MoonOrbitGeometry.Capacity(WorldMapShape.Planetoid,WorldPreset.PlanetoidStandard));
        Assert.Equal(2,MoonOrbitGeometry.Capacity(WorldMapShape.Planetoid,WorldPreset.PlanetoidLarge));
        Assert.Equal(3,MoonOrbitGeometry.Capacity(WorldMapShape.Planetoid,WorldPreset.PlanetoidHuge));
        Assert.Equal(0,MoonOrbitGeometry.Capacity(WorldMapShape.RingWorld,WorldPreset.Ring));
    }
    [Fact]
    public void RockyMoonsAreRareAndStarterMoonsRequireASafeParentOrbit()
    {
        var random=new Random(47);
        Assert.InRange(Enumerable.Range(0,10000).Count(_=>MoonOrbitGeometry.GenerateRockyMoon(random)),2300,2700);
        var selected=Enumerable.Range(0,1000).Select(_=>MoonOrbitGeometry.ChooseStarterMoonParent(random,[2,4,6],[3,4,5])).ToArray();
        Assert.All(selected,parent=>Assert.True(parent is -1 or 4));
        Assert.Contains(4,selected);Assert.Contains(-1,selected);
        Assert.Equal(-1,MoonOrbitGeometry.ChooseStarterMoonParent(random,[1,2],[4,5]));
    }
    [Fact]
    public void GiantMoonCountsFavorOneAndTwoWithRareThreeAndRespectCapacity()
    {
        var random=new Random(42);
        var counts=Enumerable.Range(0,120000).Select(_=>MoonOrbitGeometry.GiantMoonCount(random,3)).ToArray();
        Assert.InRange(counts.Count(count=>count==0),29000,31000);
        Assert.InRange(counts.Count(count=>count==1),39000,41000);
        Assert.InRange(counts.Count(count=>count==2),39000,41000);
        Assert.InRange(counts.Count(count=>count==3),9500,10500);
        Assert.All(Enumerable.Range(0,1000).Select(_=>MoonOrbitGeometry.GiantMoonCount(random,2)),count=>Assert.InRange(count,0,2));
    }
    [Fact]
    public void MoonOrbitsTrackTheirParentAndClearBothBodies()
    {
        var radius=MoonOrbitGeometry.Radius(0.5f,0.1f,0);
        Assert.True(radius>0.6f);
        Assert.True(MoonOrbitGeometry.Radius(0.5f,0.1f,1)>radius);
        var parent=new Vector3(3,4,5);
        var position=MoonOrbitGeometry.Position(parent,radius,0.7f);
        Assert.Equal(position+Vector3.One,MoonOrbitGeometry.Position(parent+Vector3.One,radius,0.7f));
        Assert.True(Vector3.Distance(parent,position)>=radius-0.0001f);
    }
    [Fact]
    public void ParentFieldProtectsMoonWithoutStackingAndCanBeRemoved()
    {
        var world=new SimulationWorld(24,20,Terrain.Plains,42){Atmosphere=AtmosphereKind.None};
        world.ConfigureRadiation(100,MagneticShielding.None);
        world.AddNuclearContamination(new(8,8),7);
        world.SetExternalMagneticShielding(MagneticShielding.Strong);
        Assert.Equal(MagneticShielding.None,world.Shielding);
        Assert.Equal(MagneticShielding.Strong,world.EffectiveMagneticShielding);
        Assert.Equal(69,world.BackgroundRadiation);
        world.ConfigureRadiation(world.StellarRadiation,MagneticShielding.Weak);
        Assert.Equal(69,world.BackgroundRadiation);
        world.SetExternalMagneticShielding(MagneticShielding.None);
        Assert.Equal(84,world.BackgroundRadiation);
        Assert.Equal(7,world.GetNuclearContamination(new(8,8)));
    }
    [Fact]
    public void InheritedFieldIsAppliedDuringGeneration()
    {
        var world=WorldGenerator.Generate(new(new WorldPreset("Moon",96,64),42,Shape:WorldMapShape.Planetoid,
            Atmosphere:AtmosphereKind.None,Shielding:MagneticShielding.None,StellarExposure:100,ExternalShielding:MagneticShielding.Strong));
        Assert.Equal(MagneticShielding.Strong,world.EffectiveMagneticShielding);
        Assert.Equal(69,world.BackgroundRadiation);
    }
}
