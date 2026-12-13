using Newt.Simulation;

namespace Newt.Simulation.Tests;

public sealed class CylinderShieldTests
{
    [Theory]
    [InlineData(96,64)]
    [InlineData(288,192)]
    [InlineData(576,384)]
    public void CrossAttachmentsHaveWallTilesAtBothEndsAndLeaveOtherTilesOpen(int width,int height)
    {
        var world=new SimulationWorld(width,height,Terrain.Plains,42){Body=WorldBody.ONeillCylinder};
        TerrainClassifier.ApplyMegaWalls(world);
        foreach(var y in new[]{1,height-2})
        {
            for(var arm=0;arm<4;arm++)
            {
                var tile=new GridPosition(arm*width/4,y);
                Assert.True(CylinderShieldLayout.IsSupportTile(world,tile));
                Assert.Equal(Terrain.MegaWall,world.GetTerrain(tile));
            }
            Assert.Equal(Terrain.Plains,world.GetTerrain(new(width/8,y)));
        }
        Assert.Equal(Terrain.Plains,world.GetTerrain(new(0,height/2)));
        TerrainClassifier.RebuildAll(world);
        Assert.Equal(Terrain.MegaWall,world.GetTerrain(new(0,1)));
    }
}
