namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private bool IsAdvancingWarDefender(ApeWar war, int id)
    {
        RefreshDefendingArmyDeployment(war);
        return war.AdvancingDefenders.Contains(id);
    }

    private void RefreshDefendingArmyDeployment(ApeWar war)
    {
        var period = (Tick + war.Id % TicksPerSecond) / TicksPerSecond;
        if (war.DefenderDeploymentPeriod == period && war.DefenderDeploymentRosterCount == war.DefendingWarriors.Count) return;
        war.DefenderDeploymentPeriod = period;
        war.DefenderDeploymentRosterCount = war.DefendingWarriors.Count;
        var eligible = war.DefendingWarriors.Where(id =>
        {
            if (!IsSurvivingWarrior(id) || !_apeVillageHomes.TryGetValue(id, out var home) ||
                !WarDefendingVillage(war, home)) return false;
            var index = _critterIndicesById[id];
            // Royal guards retain their existing monarch escort duty.
            return _species[index] is not CritterSpecies.ApeRoyalGuard ||
                !TryGetVillageChieftain(home, out var monarch) ||
                _species[monarch] is not (CritterSpecies.ApeKing or CritterSpecies.ApeQueen);
        }).OrderByDescending(id => id).ToArray();
        var survivors = eligible.ToHashSet();
        war.AdvancingDefenders.RemoveWhere(id => !survivors.Contains(id));
        // Preserve assignments when the roster is unchanged, and leave odd extras home.
        var target = eligible.Length / 2;
        foreach (var id in war.AdvancingDefenders.OrderBy(id => id).Take(Math.Max(0, war.AdvancingDefenders.Count - target)).ToArray())
            war.AdvancingDefenders.Remove(id);
        foreach (var id in eligible)
        {
            if (war.AdvancingDefenders.Count >= target) break;
            war.AdvancingDefenders.Add(id);
        }
        // Patrol spacing must only include the defenders actually staying home.
        war.DefenderRingPeriod = -1;
    }
}
