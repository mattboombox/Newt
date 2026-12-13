using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class StonePaletteTests
{
    [Fact]
    public void HalfOfAutomaticPalettesAreMixedAndOtherChoicesRemainAvailable()
    {
        var generated=Enumerable.Range(0,10000).Select(seed=>StonePalettes.FromSeed((ulong)seed)).ToArray();
        Assert.InRange(generated.Count(p=>p is StonePalette.Mixed),4500,5500);
        Assert.Equal(StonePalettes.Count,generated.Distinct().Count());
        var random=new Random(42);
        var randomized=Enumerable.Range(0,10000).Select(_=>StonePalettes.Pick(random)).ToArray();
        Assert.InRange(randomized.Count(p=>p is StonePalette.Mixed),4500,5500);
        Assert.Equal(StonePalettes.Count,randomized.Distinct().Count());
    }

    [Fact]
    public void MixedUsesFourDistinctRealPalettesAndCanDrawFromEveryPalette()
    {
        var world=new SimulationWorld(144,96,Terrain.Plains,42);
        var used=new HashSet<StonePalette>();
        for(ulong roll=0;roll<200;roll++)
        {
            world.SetMixedStoneSeed(roll);
            Assert.Equal(4,world.MixedStoneColors.Count);
            Assert.Equal(4,world.MixedStoneColors.Distinct().Count());
            Assert.DoesNotContain(StonePalette.Mixed,world.MixedStoneColors);
            used.UnionWith(world.MixedStoneColors);
        }
        Assert.Equal(StonePalettes.Count-1,used.Count);
    }
    [Fact]
    public void MixedAssortmentAndRenderingPersistUntilExplicitlyRerolled()
    {
        var world=new SimulationWorld(144,96,Terrain.Plains,42);
        world.SetMixedStoneSeed(1234);
        var assortment=world.MixedStoneColors.ToArray();var tile=new GridPosition(60,40);
        var color=StoneColors.Sample(world,tile);
        world.GlobalTemperatureOffset=0.75f;world.Shielding=MagneticShielding.None;
        Assert.Equal(assortment,world.MixedStoneColors);Assert.Equal(color,StoneColors.Sample(world,tile));
        world.SetMixedStoneSeed(9876);
        Assert.NotEqual(assortment,world.MixedStoneColors.ToArray());Assert.NotEqual(color,StoneColors.Sample(world,tile));
        world.SetMixedStoneSeed(1234);
        Assert.Equal(assortment,world.MixedStoneColors);Assert.Equal(color,StoneColors.Sample(world,tile));
    }
    [Fact]
    public void GenerationAndTerrainEditsRetainExplicitMixedSeed()
    {
        var options=new WorldGenerationOptions(WorldPreset.Micro,42,Shape:WorldMapShape.Board,
            StoneColor:StonePalette.Mixed,MixedStoneSeed:1234);
        var world=WorldGenerator.Generate(options);var chosen=world.MixedStoneColors.ToArray();
        Assert.Equal(1234UL,world.MixedStoneSeed);
        world.BeginMapTypeTransition(options);
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Equal(1234UL,world.MixedStoneSeed);Assert.Equal(chosen,world.MixedStoneColors);
    }

    [Fact]
    public void OriginalPaletteNumbersRemainStableAndAllPalettesCanGenerate()
    {
        Assert.Equal(new[]{StonePalette.Mixed,StonePalette.Charcoal,StonePalette.Slate,StonePalette.WarmGray,
            StonePalette.Cream,StonePalette.DustyPink},StonePalettes.All.Take(6));
        Assert.Equal(18,StonePalettes.Count);
        for(var seed=0;seed<StonePalettes.Count;seed++)
        {
            var world=WorldGenerator.Generate(new WorldGenerationOptions(WorldPreset.Micro,(ulong)seed,StoneColor:StonePalettes.All[seed]));
            Assert.Equal(StonePalettes.All[seed],world.StoneColor);
        }
    }

    [Fact]
    public void PalettesAreDistinctAndContainCoherentVariation()
    {
        var world=new SimulationWorld(144,96,Terrain.Plains,42);
        var averages=new HashSet<(int,int,int)>();
        foreach(var palette in Enum.GetValues<StonePalette>())
        {
            world.StoneColor=palette;
            var samples=Enumerable.Range(0,96).SelectMany(y=>Enumerable.Range(0,144).Select(x=>StoneColors.Sample(world,new(x,y)))).ToArray();
            Assert.True(samples.Distinct().Count()>100);
            averages.Add(((int)samples.Average(c=>c.R),(int)samples.Average(c=>c.G),(int)samples.Average(c=>c.B)));
            var a=StoneColors.Sample(world,new(70,40));var b=StoneColors.Sample(world,new(71,40));
            Assert.InRange(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B),0,45);
        }
        Assert.Equal(Enum.GetValues<StonePalette>().Length,averages.Count);
    }
    [Theory]
    [InlineData(WorldBody.Terrarium)]
    [InlineData(WorldBody.Planetoid)]
    public void StoneColorIsStableAcrossClimateChangesAndMapSeams(WorldBody body)
    {
        var world=new SimulationWorld(144,96,Terrain.Plains,42){Body=body,StoneColor=StonePalette.Mixed};
        foreach(var palette in StonePalettes.All)
        {
            world.StoneColor=palette;
            var tile=new GridPosition(47,24);var original=StoneColors.Sample(world,tile);
            world.GlobalTemperatureOffset=0.25f;world.Atmosphere=AtmosphereKind.None;
            Assert.Equal(original,StoneColors.Sample(world,tile));
            var neighbor=world.OffsetTile(tile,new(1,0));var adjacent=StoneColors.Sample(world,neighbor);
            Assert.True(Math.Abs(original.R-adjacent.R)+Math.Abs(original.G-adjacent.G)+Math.Abs(original.B-adjacent.B)<=100,$"{palette}: adjacent color difference {Math.Abs(original.R-adjacent.R)+Math.Abs(original.G-adjacent.G)+Math.Abs(original.B-adjacent.B)}");
            if(body is WorldBody.Terrarium)
            {
                // Neighboring tiles can straddle a mineral vein. Compare the actual
                // periodic formation at identical coordinates to detect map seams.
                var seamA=StoneColors.SampleFormation(world,new(0,24));
                var seamB=StoneColors.SampleFormation(world,new(world.Width,24));
                Assert.InRange(Math.Abs(seamA.R-seamB.R)+Math.Abs(seamA.G-seamB.G)+Math.Abs(seamA.B-seamB.B),0,2);
                var west=StoneColors.Sample(world,new(0,24));var east=StoneColors.Sample(world,new(143,24));
                Assert.True(Math.Abs(west.R-east.R)+Math.Abs(west.G-east.G)+Math.Abs(west.B-east.B)<=100,$"{palette}: wrapped color difference {Math.Abs(west.R-east.R)+Math.Abs(west.G-east.G)+Math.Abs(west.B-east.B)}");
            }
        }
    }
    [Theory]
    [InlineData(TemperatureBand.Hot)]
    [InlineData(TemperatureBand.Subzero)]
    public void AnyTemperatureCanUseAnyPalette(TemperatureBand temperature)
    {
        foreach(var palette in Enum.GetValues<StonePalette>())
        {
            var world=WorldGenerator.Generate(new WorldGenerationOptions(WorldPreset.Micro,42,Temperature:temperature,StoneColor:palette));
            Assert.Equal(palette,world.StoneColor);
        }
    }
    [Fact]
    public void EditingPalettePreservesWorldAndCritterIdentity()
    {
        var options=new WorldGenerationOptions(WorldPreset.Micro,42,Shape:WorldMapShape.Board,StoneColor:StonePalette.Charcoal);
        var world=WorldGenerator.Generate(options);
        Assert.True(world.TrySpawnCritter(CritterSpecies.Custodian,new(4,4)));
        var critter=Enumerable.Range(0,world.CritterCount).Select(world.GetCritter).Single(c=>c.Position==new GridPosition(4,4));
        world.BeginMapTypeTransition(options with{StoneColor=StonePalette.Cream});
        while(world.IsMapTypeTransitioning)world.AdvanceMapTypeTransition();
        Assert.Equal(StonePalette.Cream,world.StoneColor);
        Assert.True(world.TryGetCritter(critter.Id,out var after));Assert.Equal(critter.Position,after.Position);
    }
}
