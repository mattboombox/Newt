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
    public void StarterPrefersSafeTemperateThenColdOtherwiseNeedsCylinder()
    {
        Assert.Equal(TemperatureBand.Temperate,SystemStarSettings.Temperature(SystemStarType.Normal,SystemStarSettings.StartingOrbit(SystemStarType.Normal)));
        foreach(var dwarf in new[]{SystemStarType.RedDwarf,SystemStarType.WhiteDwarf,SystemStarType.BrownDwarf})
        {
            Assert.False(SystemStarSettings.RequiresEngineeredStarter(dwarf));
            Assert.Equal(TemperatureBand.Cold,SystemStarSettings.Temperature(dwarf,SystemStarSettings.StartingOrbit(dwarf)));
        }
        Assert.True(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.NeutronStar));
        Assert.True(SystemStarSettings.RequiresEngineeredStarter(SystemStarType.BlueSupergiant));
        foreach(var a in SystemStarSettings.SmallStars)foreach(var b in SystemStarSettings.SmallStars)
        {
            if(SystemStarSettings.RequiresEngineeredStarter(a,true,b))continue;
            var slot=SystemStarSettings.StartingOrbit(a,true,b);
            var baseline=RadiationSystem.Background(SystemStarSettings.Exposure(a,slot,true,b),MagneticShielding.Strong,AtmosphereKind.Normal);
            Assert.True((baseline*132+50)/100<10);
        }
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
}
