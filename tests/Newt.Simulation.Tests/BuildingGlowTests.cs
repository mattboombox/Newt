using Newt.Game;

namespace Newt.Simulation.Tests;

public sealed class BuildingGlowTests
{
    [Theory]
    [InlineData("teleporter", 186, 235, 160, 255, true)]
    [InlineData("teleporter", 196, 238, 174, 255, true)]
    [InlineData("teleporter", 112, 126, 136, 255, false)]
    [InlineData("custodian-fabricator", 158, 219, 235, 255, true)]
    [InlineData("custodian-fabricator", 191, 231, 243, 255, true)]
    [InlineData("custodian-fabricator", 112, 126, 136, 255, false)]
    [InlineData("teleporter", 186, 235, 160, 0, false)]
    [InlineData("custodian-fabricator", 158, 219, 235, 0, false)]
    [InlineData("village-center", 186, 235, 160, 255, false)]
    public void OnlyTheColoredBuildingCoresGlow(string sprite, byte r, byte g, byte b, byte a, bool expected) =>
        Assert.Equal(expected, BuildingGlow.IsEmissive(sprite, r, g, b, a));
}
