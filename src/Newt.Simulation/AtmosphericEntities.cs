namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private sealed class OccupancyMap(SimulationWorld world)
    {
        private readonly Dictionary<int,int> _sparse=[];
        public int this[int tile]
        {
            get=>world.IsGasGiant?_sparse.GetValueOrDefault(tile,-1):world._occupants[tile];
            set { if(!world.IsGasGiant)world._occupants[tile]=value;else if(value<0)_sparse.Remove(tile);else _sparse[tile]=value; }
        }
    }
    private void EnsureAtmosphericCritterCapacity()
    {
        if(!IsGasGiant || _count<_species.Length)return;
        var capacity=Math.Max(16,_count*2);
        Array.Resize(ref _critterIds,capacity);
        Array.Resize(ref _species,capacity);
        Array.Resize(ref _positions,capacity);
        Array.Resize(ref _nextMovementTicks,capacity);
        Array.Resize(ref _slowApeMovementScheduled,capacity);
        Array.Resize(ref _energy,capacity);
        Array.Resize(ref _nextMetabolismTicks,capacity);
        Array.Resize(ref _preyTargets,capacity);
        Array.Resize(ref _damageFlashUntilTicks,capacity);
        Array.Resize(ref _sicknessDamageFlashes,capacity);
        Array.Resize(ref _radiationDamageFlashes,capacity);
        Array.Resize(ref _radiationExposureTicks,capacity);
        Array.Resize(ref _atmosphereExposureTicks,capacity);
        Array.Resize(ref _atmosphereDamageFlashes,capacity);
    }
    private GridPosition? RandomAtmosphericArrival()
    {
        var start=NextInt(Width*Height);
        for(var offset=0;offset<=_count+_teleporters.Count+_terraformBuildings.Count;offset++)
        {
            var tile=(start+offset)%(Width*Height);
            var position=GetPosition(tile);
            if(_occupancy[tile]<0 && !_teleporters.Contains(tile) && !_terraformBuildings.ContainsKey(position))return position;
        }
        return null;
    }
    private void AdvanceAtmosphericCritters()
    {
        for(var index=0;index<_count;index++)
        {
            if(Tick<_nextMovementTicks[index] || IsCritterHeld(_critterIds[index]) || IsCritterFrozen(_critterIds[index]) || IsCritterRaging(_critterIds[index]) || IsCritterAfraid(_critterIds[index]))continue;
            _nextMovementTicks[index]=Tick+GetCritterMovementIntervalTicks(index);
            if(TryMoveSettlementUnit(index,null))continue;
            var origin=_positions[index];
            var start=NextInt(MovementDirections.Length);
            for(var step=0;step<MovementDirections.Length;step++)
            {
                var next=OffsetTile(origin,MovementDirections[(start+step)%MovementDirections.Length]);
                if(Contains(next) && _occupancy[GetIndex(next)]<0){MoveCritter(index,GetIndex(next),next);break;}
            }
        }
    }
    private IEnumerable<int> SpellCandidateTiles(GridPosition center,float radius)
    {
        if(!IsGasGiant){for(var tile=0;tile<_terrain.Length;tile++)yield return tile;yield break;}
        var seen=new HashSet<int>();
        var extent=(int)MathF.Ceiling((radius+2)*2);
        for(var dy=-extent;dy<=extent;dy++)for(var dx=-extent;dx<=extent;dx++)
        {
            var position=OffsetTile(center,new(dx,dy));
            if(Contains(position) && seen.Add(GetIndex(position)))yield return GetIndex(position);
        }
    }
    internal void ApplyAtmosphericBlast(ImpactWaveActivity wave)
    {
        // Only occupied cells need testing; atmospheric worlds never allocate a ground grid.
        var positions=_positions.Take(_count).Concat(_teleporters.Select(GetPosition)).Concat(_terraformBuildings.Keys).Distinct().ToArray();
        foreach(var position in positions)
        {
            if(Impacts.DistortedDistance(this,wave.Center,position)>wave.CurrentRadius+Impacts.ShockFrontThickness)continue;
            RemoveCritterAt(position);RemoveTeleporterAt(position);RemoveTerraformBuilding(position);
        }
    }
}
