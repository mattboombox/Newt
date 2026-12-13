using Newt.Game;
namespace Newt.Simulation.Tests;

public sealed class SystemStarSettingsTests
{
    [Fact]
    public void SkySunShrinksInEverySuccessiveOrbitForEveryStarType()
    {
        foreach(var star in Enum.GetValues<SystemStarType>())
        {
            var previous=float.MaxValue;
            for(var slot=SystemStarSettings.EngulfedOrbits(star);slot<SystemStarSettings.OrbitCount;slot++)
            {
                var diameter=SystemSceneGeometry.ImagePixels(SystemSceneGeometry.SunRadius,SystemOrbitGeometry.Radius(slot),2.414f,900);
                var scale=SystemStarSettings.SpritePixelScale(diameter,star);
                Assert.True(scale<previous,$"{star} orbit {slot+1} did not shrink");previous=scale;
            }
        }
    }
    [Fact]
    public void SkySunRetainsStarSizeAndZoomDifferencesEvenWhenSmall()
    {
        foreach(var diameter in new[]{7f,15f,40f})
        {
            var dwarf=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.RedDwarf);
            var yellow=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.Normal);
            var giant=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.RedGiant);
            var blue=SystemStarSettings.SpritePixelScale(diameter,SystemStarType.BlueSupergiant);
            Assert.True(dwarf<yellow && yellow<giant && giant<blue);
            Assert.Equal(yellow*2,SystemStarSettings.SpritePixelScale(diameter*2,SystemStarType.Normal),5);
        }
    }

    [Fact]
    public void StarTypesShiftOrbitTemperaturesAsSpecified()
    {
        Assert.Equal(new[]{TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.Normal));
        Assert.Equal(new[]{TemperatureBand.Scorching,TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.RedGiant));
        Assert.Equal(new[]{TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero,TemperatureBand.Subzero},Temperatures(SystemStarType.RedDwarf));
        Assert.Equal(new[]{TemperatureBand.Scorching,TemperatureBand.Scorching,TemperatureBand.Scorching,TemperatureBand.Hot,TemperatureBand.Temperate,TemperatureBand.Cold,TemperatureBand.Freezing,TemperatureBand.Subzero},Temperatures(SystemStarType.BlueSupergiant));
    }
    [Fact]
    public void GiantsEngulfOnlySpecifiedInnerOrbits()
    {
        Assert.Equal(0,SystemStarSettings.EngulfedOrbits(SystemStarType.Normal));
        Assert.Equal(1,SystemStarSettings.EngulfedOrbits(SystemStarType.RedGiant));
        Assert.Equal(0,SystemStarSettings.EngulfedOrbits(SystemStarType.RedDwarf));
        Assert.Equal(2,SystemStarSettings.EngulfedOrbits(SystemStarType.BlueSupergiant));
    }
    [Fact]
    public void SizeOrdersDwarfNormalGiantSupergiant()
    {
        Assert.True(SystemStarSettings.Size(SystemStarType.RedDwarf)<SystemStarSettings.Size(SystemStarType.Normal));
        Assert.True(SystemStarSettings.Size(SystemStarType.Normal)<SystemStarSettings.Size(SystemStarType.RedGiant));
        Assert.True(SystemStarSettings.Size(SystemStarType.RedGiant)<SystemStarSettings.Size(SystemStarType.BlueSupergiant));
    }
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void UniformClimateShiftsToTheNewOrbitalTemperature(int selection)
    {
        var type=(SystemStarType)selection;
        for(var slot=SystemStarSettings.EngulfedOrbits(type);slot<SystemStarSettings.OrbitCount;slot++)
        {
            var before=SystemStarSettings.Temperature(SystemStarType.Normal,slot);
            var after=SystemStarSettings.Temperature(type,slot);
            var world=new SimulationWorld(8,8,Terrain.Plains){UniformClimateTemperature=SystemStarSettings.UniformTemperature(before),SeasonsEnabled=false};
            var delta=SystemStarSettings.UniformTemperature(after)-SystemStarSettings.UniformTemperature(before);
            if(delta!=0)ClimateSystem.AdjustGlobalTemperature(world,delta);else ClimateSystem.RebuildTemperature(world);
            Assert.Equal(SystemStarSettings.UniformTemperature(after),world.GetTemperature(new(4,4)),5);
        }
    }
    private static TemperatureBand[] Temperatures(SystemStarType type)=>Enumerable.Range(0,SystemStarSettings.OrbitCount).Select(slot=>SystemStarSettings.Temperature(type,slot)).ToArray();
}
