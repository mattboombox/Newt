namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    internal const int VillageRetaliationChancePercent = 1;

    internal bool TryDeclareVillageRetaliationWar(int attacker, int victim)
    {
        if (!LifeEnabled || !IsLivingApe(_species[victim]) || IsBarbarianApe(victim) ||
            !_apeVillageHomes.TryGetValue(_critterIds[victim].Value, out var village) ||
            !IsRoadVillage(village) || _apeWars.ContainsKey(village) ||
            Tick < _villageWarCooldowns.GetValueOrDefault(village)) return false;

        int target;
        if(_species[attacker] is CritterSpecies.ToothedWhale or CritterSpecies.MegaSpider)
            return NextInt(100)<VillageRetaliationChancePercent && TryStartPredatorCull(GetPosition(village),_positions[attacker]);
        if (_species[attacker] is CritterSpecies.Wolf)
        {
            var id = _critterIds[attacker].Value;
            if (!_wolfDenHomes.TryGetValue(id, out target) && !_wolfDenTargets.TryGetValue(id, out target)) return false;
            if (!_wolfDenCharges.ContainsKey(target) ||
                _apeWars.Values.Any(war => war.WolfDen && war.Defender == target)) return false;
        }
        else if (IsLivingApe(_species[attacker]) && IsBarbarianApe(attacker) &&
            _apeVillageHomes.TryGetValue(_critterIds[attacker].Value, out target))
        {
            if (!_barbarianVillageTiles.Contains(target) || _apeWars.ContainsKey(target)) return false;
        }
        else return false;

        return Tick >= _villageWarCooldowns.GetValueOrDefault(target) &&
            NextInt(100) < VillageRetaliationChancePercent &&
            TryStartAutomaticApeWar(GetPosition(village), GetPosition(target));
    }
}
