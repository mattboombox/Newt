using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class StonePaletteTests
{
    [Fact]
    public void AutomaticPalettesNeverChooseMixedAndEveryFixedPaletteRemainsAvailable()
    {
        var generated=Enumerable.Range(0,10000).Select(seed=>StonePalettes.FromSeed((ulong)seed)).ToArray();
        Assert.DoesNotContain(StonePalette.Mixed,generated);
        Assert.DoesNotContain(StonePalette.BlackGlass,generated);
        Assert.Equal(StonePalettes.Count,generated.Distinct().Count());
        var random=new Random(42);
        var randomized=Enumerable.Range(0,10000).Select(_=>StonePalettes.Pick(random)).ToArray();
        Assert.DoesNotContain(StonePalette.Mixed,randomized);
        Assert.DoesNotContain(StonePalette.BlackGlass,randomized);
        Assert.Equal(StonePalettes.Count,randomized.Distinct().Count());
    }
    [Fact]
    public void LegacyMixedBecomesSlateAndPaletteCyclingSkipsIt()
    {
        var world=WorldGenerator.Generate(new(WorldPreset.Micro,42,StoneColor:StonePalette.Mixed,MixedStoneSeed:1234));
        Assert.Equal(StonePalette.Slate,world.StoneColor);
        var original=StoneColors.Sample(world,new(20,20));
        world.SetMixedStoneSeed(9876);Assert.Equal(original,StoneColors.Sample(world,new(20,20)));
        Assert.Equal(StonePalettes.All[0],StonePalettes.Cycle(StonePalettes.All[^1],1));
        Assert.Equal(StonePalettes.All[^1],StonePalettes.Cycle(StonePalettes.All[0],-1));
        Assert.DoesNotContain(StonePalette.Mixed,StonePalettes.All);
    }

    [Fact]
    public void RetiredBlackGlassUsesCharcoalAndCannotBeSelected()
    {
        Assert.DoesNotContain(StonePalette.BlackGlass, StonePalettes.All);
        Assert.Equal(StonePalette.Charcoal, StonePalettes.Normalize(StonePalette.BlackGlass));
        Assert.Equal("Charcoal", StoneColors.Name(StonePalette.BlackGlass));
        var world = new SimulationWorld(24, 16, Terrain.Plains, 42) { StoneColor = StonePalette.BlackGlass };
        Assert.Equal(StonePalette.Charcoal, world.StoneColor);
        world.SetAtmosphereColor(StonePalette.BlackGlass);
        Assert.Equal(StonePalette.Charcoal, world.AtmosphereColor);
        var original = StoneColors.Sample(world, new(4, 4));
        world.StoneColor = StonePalette.Charcoal;
        Assert.Equal(original, StoneColors.Sample(world, new(4, 4)));
        Assert.Equal(StonePalette.SilverGneiss, StonePalettes.Cycle(StonePalette.ChalkWhite, 1));
        Assert.Equal(StonePalette.ChalkWhite, StonePalettes.Cycle(StonePalette.SilverGneiss, -1));
    }

    [Fact]
    public void OriginalPaletteNumbersRemainStableAndAllPalettesCanGenerate()
    {
        Assert.Equal(1,(int)StonePalette.Charcoal);Assert.Equal(2,(int)StonePalette.Slate);
        Assert.Equal(5,(int)StonePalette.DustyPink);Assert.Equal(17,(int)StonePalette.OliveAsh);
        Assert.Equal(16,StonePalettes.Count);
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
        foreach(var palette in StonePalettes.All)
        {
            world.StoneColor=palette;
            var samples=Enumerable.Range(0,96).SelectMany(y=>Enumerable.Range(0,144).Select(x=>StoneColors.Sample(world,new(x,y)))).ToArray();
            Assert.True(samples.Distinct().Count()>100);
            averages.Add(((int)samples.Average(c=>c.R),(int)samples.Average(c=>c.G),(int)samples.Average(c=>c.B)));
            var a=StoneColors.Sample(world,new(70,40));var b=StoneColors.Sample(world,new(71,40));
            Assert.InRange(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B),0,45);
        }
        Assert.Equal(StonePalettes.Count,averages.Count);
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
        foreach(var palette in StonePalettes.All)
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
