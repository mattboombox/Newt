using System.Reflection;

namespace Newt.Simulation.Tests;

public sealed class EarthWormWaterTests
{
    private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly GridPosition Start=new(2,1),Shore=new(6,1);
    private static SimulationWorld Channel()=>new(20,3,Terrain.Mountain,42){SeasonsEnabled=false,NaturalEventsEnabled=false};
    private static CritterId Spawn(SimulationWorld world)
    {Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,Start));return world.GetCritter(0).Id;}
    private static void Burrow(SimulationWorld world,IReadOnlySet<GridPosition>? reserved=null)=>
        typeof(SimulationWorld).GetMethod("TryMoveEarthWorm",Private)!.Invoke(world,[0,reserved]);

    [Fact]
    public void UnderwaterWormBurrowsThroughOccupiedSeabedToShoreAndNeverReturnsToWater()
    {
        var world=Channel();for(var x=2;x<=5;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
        world.SetTerrain(Shore,Terrain.Beach);var worm=Spawn(world);
        var sea=world.AddCritter(CritterSpecies.Worm,new(3,1));var events=0;
        world.EarthWormBurrowed+=(id,from,to)=>{Assert.Equal(worm,id);Assert.Equal(Start,from);Assert.Equal(Shore,to);events++;};
        Burrow(world);Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(Shore,escaped.Position);
        Assert.True(world.TryGetCritter(sea,out var untouched));Assert.Equal(new GridPosition(3,1),untouched.Position);
        Burrow(world);Assert.True(world.TryGetCritter(worm,out var stayed));Assert.Equal(Shore,stayed.Position);Assert.Equal(1,events);
    }

    [Fact]
    public void AWaterOriginCannotUseSoilAsASteppingStoneBackIntoAnotherPool()
    {
        var world=Channel();world.SetTerrain(Start,Terrain.Ocean);world.SetTerrain(new(3,1),Terrain.Plains);world.SetBiome(new(3,1),Biome.Grassland);
        world.SetTerrain(new(4,1),Terrain.Ocean);world.SetTerrain(new(5,1),Terrain.Plains);world.SetBiome(new(5,1),Biome.Grassland);world.SetBiome(new(5,1),Biome.Jungle);
        var worm=Spawn(world);Burrow(world);
        Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(new GridPosition(3,1),escaped.Position);
    }

    [Theory]
    [InlineData(SurfaceWaterKind.River)]
    [InlineData(SurfaceWaterKind.FreshwaterLake)]
    public void FreshwaterEscapeIsAlsoOneWay(SurfaceWaterKind water)
    {
        var world=Channel();for(var x=2;x<=5;x++){world.SetTerrain(new(x,1),Terrain.Plains);world.SetBiome(new(x,1),Biome.Grassland);world.SetTemperature(new(x,1),0.5f);world.SetSurfaceWater(new(x,1),water);}
        world.SetTerrain(Shore,Terrain.Plains);world.SetBiome(Shore,Biome.Grassland);var worm=Spawn(world);Burrow(world);Burrow(world);
        Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(Shore,escaped.Position);
    }

    [Theory]
    [InlineData(Terrain.Ice)]
    [InlineData(Terrain.Mountain)]
    [InlineData(Terrain.MegaWall)]
    public void WaterEscapeCannotTunnelThroughSolidOrFrozenBarriers(Terrain barrier)
    {
        var world=Channel();world.SetTerrain(Start,Terrain.Ocean);world.SetTerrain(new(3,1),barrier);
        world.SetTerrain(new(4,1),Terrain.Plains);world.SetBiome(new(4,1),Biome.Grassland);var worm=Spawn(world);Burrow(world);
        Assert.True(world.TryGetCritter(worm,out var stayed));Assert.Equal(Start,stayed.Position);
    }

    [Fact]
    public void WaterIsTransitOnlyAndReservationsStillProtectTheEmergenceTile()
    {
        var world=Channel();for(var x=2;x<=5;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
        var worm=Spawn(world);Burrow(world);Assert.True(world.TryGetCritter(worm,out var first));Assert.Equal(Start,first.Position);
        world.SetTerrain(Shore,Terrain.Plains);world.SetBiome(Shore,Biome.Grassland);Burrow(world,new HashSet<GridPosition>{Shore});
        Assert.True(world.TryGetCritter(worm,out var reserved));Assert.Equal(Start,reserved.Position);
        Burrow(world);Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(Shore,escaped.Position);
    }

    [Fact]
    public void WaterEscapeKeepsTheTwelveTileRangeLimit()
    {
        var world=new SimulationWorld(40,3,Terrain.Mountain,42);
        for(var x=2;x<=14;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
        world.SetTerrain(new(15,1),Terrain.Plains);world.SetBiome(new(15,1),Biome.Grassland);var worm=Spawn(world);Burrow(world);
        Assert.True(world.TryGetCritter(worm,out var stayed));Assert.Equal(Start,stayed.Position);
        world.SetTerrain(new(14,1),Terrain.Plains);world.SetBiome(new(14,1),Biome.Grassland);Burrow(world);
        Assert.True(world.TryGetCritter(worm,out var escaped));Assert.True(escaped.Position.X>=14);
    }

    [Fact]
    public void WaterEscapeCrossesPlanetoidFaceSeams()
    {
        var world=new SimulationWorld(72,48,Terrain.Mountain,42){Body=WorldBody.Planetoid};
        var start=new GridPosition(23,12);var shore=PlanetoidLayout.Offset(start,1,0,24);
        world.SetTerrain(start,Terrain.Ocean);world.SetTerrain(shore,Terrain.Plains);world.SetBiome(shore,Biome.Grassland);
        Assert.True(world.TrySpawnCritter(CritterSpecies.EarthWorm,start));var worm=world.GetCritter(0).Id;
        Burrow(world);Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(shore,escaped.Position);
    }

    [Fact]
    public void UnderwaterBurrowsUseTheNormalScheduleAndCommandedWormsCanEscapeToo()
    {
        foreach(var commanded in new[]{false,true})
        {
            var world=Channel();for(var x=2;x<=5;x++)world.SetTerrain(new(x,1),Terrain.Ocean);
            var worm=Spawn(world);
            if(commanded){world.SetTerrain(Shore,Terrain.Plains);world.SetBiome(Shore,Biome.Grassland);Assert.True(world.TryBeginCritterCommand(worm));Assert.Equal(1,world.OrderSettlementUnits([worm],Shore));}
            var interval=SimulationWorld.GetMovementIntervalTicks(CritterSpecies.EarthWorm);
            for(var tick=0;tick<interval;tick++)world.AdvanceOneTick();
            if(!commanded)
            {
                Assert.True(world.TryGetCritter(worm,out var waiting));Assert.Equal(Start,waiting.Position);
                world.SetTerrain(Shore,Terrain.Plains);world.SetBiome(Shore,Biome.Grassland);
                for(var tick=0;tick<interval;tick++)world.AdvanceOneTick();
            }
            Assert.True(world.TryGetCritter(worm,out var escaped));Assert.Equal(Shore,escaped.Position);
        }
    }

    [Theory]
    [InlineData(Biome.Desert)]
    [InlineData(Biome.Arid)]
    public void DryBiomeTransformationHasTheFivePercentChance(Biome biome)
    {
        var converted=0;
        for(ulong seed=1;seed<=2000;seed++)
        {
            var world=new SimulationWorld(2,1,Terrain.Plains,seed);
        for(var y=0;y<world.Height;y++)for(var x=0;x<world.Width;x++)world.SetBiome(new(x,y),Biome.Grassland);
            world.SetBiome(new(0,0),biome);world.SetBiome(new(1,0),biome);
            world.AddCritter(CritterSpecies.EarthWorm,new(0,0));
            if((bool)typeof(SimulationWorld).GetMethod("TryConvertDesertWorm",Private)!.Invoke(world,[0])!)converted++;
        }
        Assert.InRange(converted,65,140);
    }
}
