using Newt.Game;
namespace Newt.Simulation.Tests;

public sealed class RadiationSpectrumTests
{
    [Theory]
    [InlineData((int)SystemStarType.Normal,0)]
    [InlineData((int)SystemStarType.RedGiant,0)]
    [InlineData((int)SystemStarType.RedDwarf,10)]
    [InlineData((int)SystemStarType.WhiteDwarf,13)]
    [InlineData((int)SystemStarType.BlueSupergiant,30)]
    [InlineData((int)SystemStarType.NeutronStar,59)]
    public void HostileStarsMeetTemperateSurfaceTargets(int value,int expected)
    {
        var star=(SystemStarType)value;
        var spectrum=SystemStarSettings.Exposure(star,SystemStarSettings.TemperateSlot(star));
        Assert.Equal(expected,RadiationSystem.Background(spectrum,MagneticShielding.Strong,AtmosphereKind.Normal));
    }
    [Fact]
    public void BackgroundPersistsWithoutAnyStellarExposure()
    {
        Assert.Equal(6,RadiationSystem.Background(default(RadiationSpectrum),MagneticShielding.None,AtmosphereKind.None));
        Assert.Equal(4,RadiationSystem.Background(default(RadiationSpectrum),MagneticShielding.Strong,AtmosphereKind.None));
        Assert.Equal(0,RadiationSystem.Background(default(RadiationSpectrum),MagneticShielding.None,AtmosphereKind.Normal));
    }
    [Fact]
    public void FieldDoesNotDeflectPhotonsAndThickAirStillProtectsFromExtremeStars()
    {
        var photons=new RadiationSpectrum(0,1000,0);
        Assert.Equal(RadiationSystem.Transmitted(photons,MagneticShielding.None,AtmosphereKind.Thin),
            RadiationSystem.Transmitted(photons,MagneticShielding.Strong,AtmosphereKind.Thin));
        var neutron=SystemStarSettings.Exposure(SystemStarType.NeutronStar,0);
        Assert.Equal(2,RadiationSystem.Background(neutron,MagneticShielding.None,AtmosphereKind.Thick));
        Assert.Equal(1,RadiationSystem.Background(neutron,MagneticShielding.Strong,AtmosphereKind.Thick));
    }
    [Fact]
    public void MoreProtectionAndGreaterDistanceNeverIncreaseRadiation()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        {
            var previous=int.MaxValue;
            for(var slot=0;slot<SystemStarSettings.OrbitCount;slot++)
            {
                var spectrum=SystemStarSettings.Exposure(star,slot);
                Assert.True(spectrum.Total<=previous);previous=spectrum.Total;
                foreach(var field in Enum.GetValues<MagneticShielding>())
                {
                    var last=int.MaxValue;
                    foreach(var atmosphere in new[]{AtmosphereKind.None,AtmosphereKind.Trace,AtmosphereKind.Thin,AtmosphereKind.Normal,AtmosphereKind.Thick})
                    {
                        var surface=RadiationSystem.Background(spectrum,field,atmosphere);
                        Assert.InRange(surface,0,100);Assert.True(surface<=last);last=surface;
                        Assert.True(surface<=RadiationSystem.Background(spectrum,MagneticShielding.None,atmosphere));
                    }
                }
            }
        }
    }
    [Fact]
    public void BinarySpectraAddBeforeProtectionWithOnlyOneBackground()
    {
        var a=SystemStarSettings.Exposure(SystemStarType.Normal,3);
        var b=SystemStarSettings.Exposure(SystemStarType.NeutronStar,3);
        var pair=SystemStarSettings.Exposure(SystemStarType.Normal,3,true,SystemStarType.NeutronStar);
        Assert.Equal(a+b,pair);
        var field=MagneticShielding.Weak;var air=AtmosphereKind.Thin;
        var expected=(int)Math.Clamp(Math.Round(RadiationSystem.Transmitted(a,field,air)+RadiationSystem.Transmitted(b,field,air)+
            RadiationSystem.TransmittedBackground(field,air),MidpointRounding.AwayFromZero),0,100);
        Assert.Equal(expected,RadiationSystem.Background(pair,field,air));
    }
    [Fact]
    public void StartersAllowHotThroughFreezingWithoutRadiationDamage()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        foreach(var companion in SystemStarSettings.SmallStars)
        foreach(var binary in new[]{false,true})
        {
            if(binary && !SystemStarSettings.AllowsBinary(star))continue;
            var slots=SystemStarSettings.StarterSlots(star,binary,companion);
            Assert.Equal(slots.Length==0,SystemStarSettings.RequiresEngineeredStarter(star,binary,companion));
            foreach(var slot in slots)
            {
                Assert.Contains(SystemStarSettings.Temperature(star,slot,binary,companion),new[]{TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing});
                var baseline=RadiationSystem.Background(SystemStarSettings.Exposure(star,slot,binary,companion),MagneticShielding.Strong,AtmosphereKind.Normal);
                Assert.True((baseline*132+50)/100<=40);
            }
        }
        Assert.Equal(new[]{TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing},
            SystemStarSettings.StarterSlots(SystemStarType.Normal).Select(slot=>SystemStarSettings.Temperature(SystemStarType.Normal,slot)));
        Assert.False(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.BrownDwarf));
        Assert.False(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.NeutronStar));
        Assert.False(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.BlueSupergiant));
        Assert.True(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.BlackHole));
        Assert.DoesNotContain(SystemStarSettings.TemperateSlot(SystemStarType.NeutronStar),SystemStarSettings.StarterSlots(SystemStarType.NeutronStar));
    }
    [Fact]
    public void SpectrumSurvivesGenerationShieldEditsAndTerrainReplacementWithoutClearingFallout()
    {
        var spectrum=SystemStarSettings.Exposure(SystemStarType.NeutronStar,0);
        var options=new WorldGenerationOptions(new WorldPreset("Test",24,20),42,Shape:WorldMapShape.Board,
            StellarExposure:spectrum.Total,StellarSpectrum:spectrum);
        var world=WorldGenerator.Generate(options);
        Assert.Equal(spectrum,world.StellarRadiation);
        world.AddNuclearContamination(new(8,8),15);
        world.ApplyEnvironmentSettings(options with{Shielding=MagneticShielding.Weak});
        Assert.Equal(spectrum,world.StellarRadiation);
        world.BeginMapTypeTransition(options);
        for(var step=0;step<SimulationWorld.MapTypeTransitionSteps;step++)world.AdvanceMapTypeTransition();
        Assert.Equal(spectrum,world.StellarRadiation);
        Assert.Equal(15,world.GetNuclearContamination(new(8,8)));
    }

    [Fact]
    public void ProtectedStarterOrbitsExcludeHeatAndDamagingRadiationButAllowOuterColdOrbits()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        foreach(var companion in SystemStarSettings.SmallStars)
        foreach(var binary in new[]{false,true})
        {
            if(binary && !SystemStarSettings.AllowsBinary(star))continue;
            var slots=SystemStarSettings.ProtectedStarterSlots(star,binary,companion);
            Assert.NotEmpty(slots);
            for(var slot=SystemStarSettings.EngulfedOrbits(star);slot<SystemStarSettings.OrbitCount;slot++)
            {
                var temperature=SystemStarSettings.Temperature(star,slot,binary,companion);
                var baseline=RadiationSystem.Background(SystemStarSettings.Exposure(star,slot,binary,companion),MagneticShielding.Strong,AtmosphereKind.Normal);
                var eligible=temperature is not (TemperatureBand.Scorching or TemperatureBand.Infernal) && (baseline*132+50)/100<=40;
                Assert.Equal(eligible,slots.Contains(slot));
            }
        }
        Assert.Equal(Enumerable.Range(0,10),SystemStarSettings.ProtectedStarterSlots(SystemStarType.BrownDwarf));
        Assert.DoesNotContain(0,SystemStarSettings.ProtectedStarterSlots(SystemStarType.NeutronStar));
        Assert.Contains(9,SystemStarSettings.ProtectedStarterSlots(SystemStarType.NeutronStar));
    }
}
