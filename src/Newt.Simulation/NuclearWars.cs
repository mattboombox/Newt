namespace Newt.Simulation;

public sealed record NuclearWarMissile(long Id, GridPosition Source, GridPosition Target,
    long LaunchTick, long ImpactTick);

public sealed partial class SimulationWorld
{
    private sealed class NuclearVolley
    {
        public HashSet<int> Sources = [], Targets = [];
    }
    private sealed record NuclearSalvo(int Source, int Target, int SourceVillage, int TargetVillage,
        long LaunchTick, NuclearVolley Volley);
    private sealed record NuclearBomberMission(int Target, int[] Distances);
    private readonly List<NuclearSalvo> _nuclearSalvos = [];
    private readonly List<NuclearWarMissile> _nuclearWarMissiles = [];
    private readonly Dictionary<int, NuclearBomberMission> _nuclearBombers = [];
    private readonly Queue<(GridPosition Position, int? Bomber)> _nuclearBomberExplosions = [];
    private long _nextNuclearMissileId;
    public event Action<NuclearWarMissile>? NuclearWarMissileLaunched;
    public event Action<GridPosition>? NuclearWarDetonated;
    public IReadOnlyList<NuclearWarMissile> NuclearWarMissiles => _nuclearWarMissiles.AsReadOnly();

    // Only the player tool calls this; natural war selection keeps using TryStartApeWar.
    public bool TryStartNuclearWar(GridPosition attacker, GridPosition defender)
    {
        if (!Contains(attacker) || !Contains(defender) || GetLichAt(attacker) >= 0 ||
            GetApeStructureVillage(attacker) is not { } village ||
            !TryStartApeWar(attacker, defender, bloodWar: true)) return false;
        var war = _apeWars.GetValueOrDefault(GetIndex(village)) ??
            _apeWars.GetValueOrDefault(EmpireRoot(GetIndex(village)));
        if (war is null) return false;
        war.Nuclear = true;
        RefreshWarHistory(war);
        var source = war.Attacker;
        var target = war.LichId is { } lich && _critterIndicesById.TryGetValue(lich, out var leader)
            ? GetIndex(_positions[leader]) : war.Defender;
        QueueNuclearSalvo(source, target, Tick);
        // One coin flip for the whole defending settlement, not one per district.
        if (war.LichId is null && !war.WolfDen && NextInt(2) == 0)
            QueueNuclearSalvo(target, source, Tick + 4 * TicksPerSecond);
        AdvanceNuclearWars();
        return true;
    }

    private int[] NuclearDistricts(int village) => _apeStructures
        .Where(pair => pair.Value is ApeStructureKind.MilitaryDistrict &&
            _apeAuxiliaryVillages.GetValueOrDefault(pair.Key, -1) == village)
        .Select(pair => pair.Key).Order().ToArray();

    private static int NuclearTargetPriority(ApeStructureKind kind) => kind switch
    {
        ApeStructureKind.MilitaryDistrict => 0,
        ApeStructureKind.Castle or ApeStructureKind.LudditeTemple => 1,
        ApeStructureKind.Market => 2,
        ApeStructureKind.Library => 3,
        ApeStructureKind.NavalDistrict => 4,
        _ => int.MaxValue,
    };

    private int[] NuclearTargets(int village) => _apeStructures
        .Where(pair => NuclearTargetPriority(pair.Value) != int.MaxValue &&
            _apeAuxiliaryVillages.GetValueOrDefault(pair.Key, -1) == village)
        .OrderBy(pair => NuclearTargetPriority(pair.Value)).ThenBy(pair => pair.Key)
        .Select(pair => pair.Key).ToArray();

    private void QueueNuclearSalvo(int source, int target, long tick)
    {
        var volley = new NuclearVolley();
        if (_barbarianVillageTiles.Contains(source))
        {
            _nuclearSalvos.Add(new(source, target, source, target, tick, volley));
            return;
        }
        // Single-building settlements receive one missile in total.
        var targets = IsWarVillage(target) && !_barbarianVillageTiles.Contains(target)
            ? NuclearTargets(target) : [];
        var sources = NuclearDistricts(source);
        if (sources.Length == 0) sources = [source];
        if (targets.Length == 0)
        {
            if (!IsWarVillage(target) || _barbarianVillageTiles.Contains(target)) sources = [sources[0]];
            targets = [target];
        }
        // Pair launch sites and targets once; surplus districts do not fire.
        for (var i = 0; i < Math.Min(sources.Length, targets.Length); i++)
            _nuclearSalvos.Add(new(sources[i], targets[i], source, target,
                tick + i * Math.Max(1, TicksPerSecond / 4), volley));
    }

    private void AdvanceNuclearWars()
    {
        foreach (var salvo in _nuclearSalvos.Where(s => s.LaunchTick <= Tick).ToArray())
        {
            _nuclearSalvos.Remove(salvo);
            if (!IsWarVillage(salvo.SourceVillage)) continue;
            if (_barbarianVillageTiles.Contains(salvo.SourceVillage))
            {
                SpawnNuclearBomber(salvo.SourceVillage, salvo.TargetVillage);
                continue;
            }
            var sourceTile = _apeStructures.GetValueOrDefault(salvo.Source) is ApeStructureKind.MilitaryDistrict
                ? salvo.Source : salvo.SourceVillage;
            var targetTile = salvo.Target != salvo.TargetVillage &&
                (!_apeStructures.TryGetValue(salvo.Target, out var targetKind) ||
                    NuclearTargetPriority(targetKind) == int.MaxValue ||
                    _apeAuxiliaryVillages.GetValueOrDefault(salvo.Target, -1) != salvo.TargetVillage)
                ? salvo.TargetVillage : salvo.Target;
            // Several destroyed districts can fall back to the same center.
            // Keep that fallback to one launch and one hit per volley as well.
            if (salvo.Volley.Sources.Contains(sourceTile) || salvo.Volley.Targets.Contains(targetTile)) continue;
            salvo.Volley.Sources.Add(sourceTile);
            salvo.Volley.Targets.Add(targetTile);
            var source = GetPosition(sourceTile);
            var target = GetPosition(targetTile);
            var distance = Math.Abs(source.X - target.X) + Math.Abs(source.Y - target.Y);
            var flightTicks = Math.Max(6 * TicksPerSecond, distance * TicksPerSecond / 24);
            var missile = new NuclearWarMissile(++_nextNuclearMissileId, source, target, Tick, Tick + flightTicks);
            _nuclearWarMissiles.Add(missile);
            NuclearWarMissileLaunched?.Invoke(missile);
        }
        foreach (var missile in _nuclearWarMissiles.Where(m => m.ImpactTick <= Tick).ToArray())
        {
            _nuclearWarMissiles.Remove(missile);
            DetonateWarNuke(missile.Target);
        }
        // Death callbacks only enqueue: impacts may kill other bombers and must not
        // recursively mutate the packed critter arrays while a death is in progress.
        while (_nuclearBomberExplosions.TryDequeue(out var explosion))
        {
            if (explosion.Bomber is { } id && _critterIndicesById.TryGetValue(id, out var index))
                RemoveCritterAtIndex(index);
            DetonateWarNuke(explosion.Position);
        }
    }

    private void DetonateWarNuke(GridPosition position)
    {
        Impacts.CreateNuclearImpact(this, position, 1);
        NuclearWarDetonated?.Invoke(position);
    }

    private void SpawnNuclearBomber(int village, int target)
    {
        var distances = BuildWarDistances(target);
        var nearby = BuildWarDistances([village], maxDistance: 6);
        var spawn = Enumerable.Range(0, _terrain.Length)
            .Where(tile => nearby[tile] >= 0 && _occupancy[tile] < 0 && distances[tile] >= 0 &&
                CanLiveOn(CritterSpecies.ApeBomber, tile))
            .OrderBy(tile => nearby[tile]).ThenBy(tile => tile).FirstOrDefault(-1);
        if (spawn < 0) return;
        AddCritterUnchecked(CritterSpecies.ApeBomber, GetPosition(spawn), spawn);
        var id = _critterIds[_occupancy[spawn]].Value;
        SetApeVillageHome(id, village);
        _nuclearBombers[id] = new(target, distances);
        if (_apeWars.TryGetValue(village, out var war))
        {
            if (WarAttackingVillage(war, village))
            {
                war.AttackingWarriors.Add(id);
                war.AttackingParticipants?.Add(id);
                war.RecruitedAttackers.Add(id);
            }
            else war.DefendingWarriors.Add(id);
        }
    }

    private GridPosition? TryMoveNuclearBomber(int index)
    {
        var id = _critterIds[index].Value;
        var mission = _nuclearBombers[id];
        var current = GetIndex(_positions[index]);
        if (mission.Distances[current] is >= 0 and <= 1)
        {
            _nuclearBombers.Remove(id);
            _detonatedBombers.Add(id);
            _nuclearBomberExplosions.Enqueue((_positions[index], id));
            return null;
        }
        var next = WarTravelNeighbors(current).Where(tile => _occupancy[tile] < 0 &&
                CanCritterLiveOn(index, tile) && mission.Distances[tile] >= 0 &&
                (mission.Distances[current] < 0 || mission.Distances[tile] < mission.Distances[current]))
            .OrderBy(tile => mission.Distances[tile]).ThenBy(tile => tile).FirstOrDefault(-1);
        if (next < 0)
            foreach (var tile in WarTravelNeighbors(current).Where(tile => CanCritterLiveOn(index, tile) &&
                mission.Distances[tile] >= 0 && mission.Distances[tile] < mission.Distances[current]))
            {
                if (_occupancy[tile] < 0) continue;
                if (TrySwapPastMovementBlocker(index, tile, null)) return null;
                if (TryShoveMovementBlocker(index, tile, null)) { next = tile; break; }
            }
        if (next >= 0) MoveCritter(index, next, GetPosition(next), activateTeleporter: false);
        return null;
    }

    private void QueueNuclearBomberDeath(int index)
    {
        var id = _critterIds[index].Value;
        if (!_nuclearBombers.Remove(id)) return;
        _detonatedBombers.Add(id);
        _nuclearBomberExplosions.Enqueue((_positions[index], null));
    }
}
