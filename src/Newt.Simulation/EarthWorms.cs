namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private const int EarthWormBurrowRange=12;
    public const int EarthWormBurrowCooldownTicks=35*TicksPerSecond;
    private readonly Dictionary<int,long> _earthWormNextBurrowTicks=[];
    public event Action<CritterId,GridPosition,GridPosition>? EarthWormBurrowed;
    private readonly Queue<(int Tile,int Distance)> _earthWormBurrowQueue=[];
    private readonly HashSet<int> _earthWormBurrowVisited=[];

    private bool IsEarthWormTile(int tile)=>_surfaceCovers[tile] is SurfaceCover.None &&
        _surfaceWater[tile] is SurfaceWaterKind.None &&
        _terrain[tile] is Terrain.Beach or Terrain.Lowlands or Terrain.Canyon or Terrain.Trench or
            Terrain.Plains or Terrain.Hills or Terrain.Highlands;

    private bool IsEarthWormWaterTile(int tile)=>_surfaceCovers[tile] is SurfaceCover.None &&
        _terrain[tile] is not (Terrain.Glacier or Terrain.Ice) &&
        _biomes[tile] is not (Biome.Arctic or Biome.FrozenLake) &&
        GetMovementTerrain(GetPosition(tile)) is not (Terrain.Ice or Terrain.MegaWall or Terrain.Mountain) &&
        (_terrain[tile] is Terrain.DeepOcean or Terrain.Ocean or Terrain.Shallows ||
            _surfaceWater[tile] is SurfaceWaterKind.River or SurfaceWaterKind.FreshwaterLake);

    // Bare land with no biome is exposed stone; unbiomed beaches remain sand.
    private bool IsEarthWormDiggableSoil(int tile)=>IsEarthWormTile(tile) &&
        _biomes[tile] is not (Biome.Arctic or Biome.FrozenLake) &&
        (_biomes[tile] is not Biome.None || _terrain[tile] is Terrain.Beach);

    private bool IsEarthWormFeedingTile(int tile)=>IsEarthWormTile(tile) &&
        _biomes[tile] is Biome.Swamp or Biome.Bog or Biome.Jungle or Biome.Forest;

    private static bool IsEarthWormPredator(CritterSpecies predator)=>CanEat(predator,CritterSpecies.Worm) || predator is
        CritterSpecies.Jellyfish or CritterSpecies.Fish or CritterSpecies.Nautilus or CritterSpecies.SeaScorpion or
        CritterSpecies.Squid or CritterSpecies.MegaSpider or CritterSpecies.MegaToad or CritterSpecies.Therapsid or
        CritterSpecies.Monkey or CritterSpecies.Ape or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or
        CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard or CritterSpecies.ApeBomber or
        CritterSpecies.ApeChieftain or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or
        CritterSpecies.Dog or CritterSpecies.Wolf or CritterSpecies.ToothedWhale;

    private GridPosition? TryMoveEarthWorm(int index,IReadOnlySet<GridPosition>? reserved)=>TryBurrowEarthWorm(index,reserved,null);

    private GridPosition? TryBurrowEarthWorm(int index,IReadOnlySet<GridPosition>? reserved,int? preferredTile)
    {
        TryFeedFromTerrain(index);
        var origin=GetIndex(_positions[index]);
        // Finish a deposited meal before wandering again. A full worm waits
        // here for normal hunger/reproduction rather than wasting the remains.
        if(preferredTile is null && HasDepositedTileNutrition(CritterSpecies.EarthWorm,origin) &&
            FindEnvironmentalFoodTile(CritterSpecies.EarthWorm,origin)==origin)return null;
        var startsInWater=IsEarthWormWaterTile(origin);
        if((!startsInWater && !IsEarthWormDiggableSoil(origin)) ||
            Tick<_earthWormNextBurrowTicks.GetValueOrDefault(_critterIds[index].Value))
        {TryCrawlEarthWorm(index,reserved,preferredTile);return null;}
        _earthWormBurrowQueue.Clear();_earthWormBurrowVisited.Clear();
        _earthWormBurrowQueue.Enqueue((origin,0));_earthWormBurrowVisited.Add(origin);
        var chosen=-1;var best=0;var matches=0;
        while(_earthWormBurrowQueue.TryDequeue(out var current))
        {
            if(current.Distance>=EarthWormBurrowRange)continue;
            foreach(var direction in CardinalDirections)
            {
                var next=OffsetTile(GetPosition(current.Tile),direction);
                if(!Contains(next))continue;
                var tile=GetIndex(next);
                var soil=IsEarthWormDiggableSoil(tile) && CanLiveOn(CritterSpecies.EarthWorm,tile);
                // Underwater births may tunnel through the bed to shore. Once
                // the route reaches soil it cannot turn back into open water.
                var water=startsInWater && IsEarthWormWaterTile(current.Tile) && IsEarthWormWaterTile(tile);
                if((!soil && !water) || !_earthWormBurrowVisited.Add(tile))continue;
                _earthWormBurrowQueue.Enqueue((tile,current.Distance+1));
                if(!soil)continue; // Water is transit only, never an emergence tile.
                // Burrowing may pass beneath occupants, but emergence needs a free tile.
                if(_occupancy[tile]>=0 || reserved?.Contains(next) is true)continue;
                var priority=tile==preferredTile?4:HasDepositedTileNutrition(CritterSpecies.EarthWorm,tile)?3:
                    _energy[index]<CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy &&
                    IsEarthWormFeedingTile(tile) && HasNaturalTileNutrition(tile)?2:1;
                if(priority<best)continue;
                if(priority>best){best=priority;matches=0;}
                if(NextInt(++matches)==0)chosen=tile;
            }
        }
        if(chosen>=0)
        {
            var id=_critterIds[index];var from=GetPosition(origin);var to=GetPosition(chosen);
            if(MoveCritter(index,chosen,to,activateTeleporter:false))
            {
                _earthWormNextBurrowTicks[id.Value]=Tick+EarthWormBurrowCooldownTicks;
                EarthWormBurrowed?.Invoke(id,from,to);
            }
        }
        return null;
    }

    private void TryCrawlEarthWorm(int index,IReadOnlySet<GridPosition>? reserved,int? preferredTile)
    {
        var origin=_positions[index];var chosen=-1;var best=0;var matches=0;
        foreach(var direction in MovementDirections)
        {
            if(!TryGetPathNeighbor(origin,direction,out var tile) || !IsEarthWormTile(tile) ||
                !CanCritterLiveOn(index,tile) || _occupancy[tile]>=0 || reserved?.Contains(GetPosition(tile)) is true)continue;
            var priority=tile==preferredTile?4:HasDepositedTileNutrition(CritterSpecies.EarthWorm,tile)?3:
                _energy[index]<CritterNutritions.Get(CritterSpecies.EarthWorm).MaximumEnergy &&
                IsEarthWormFeedingTile(tile) && HasNaturalTileNutrition(tile)?2:1;
            if(priority<best)continue;
            if(priority>best){best=priority;matches=0;}
            if(NextInt(++matches)==0)chosen=tile;
        }
        if(chosen>=0)MoveCritter(index,chosen,GetPosition(chosen),activateTeleporter:false);
    }
}
