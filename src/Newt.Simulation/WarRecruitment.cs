namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int FreeAttackerWarRecruits = 25;
    public const int AttackerWarRecruitmentWealthCost = 1;

    // Existing soldiers are not recruits. The free allowance is shared across
    // the attacking realm and never resets when a recruit dies or reinforcements arrive.
    private bool TryAdmitWarAttacker(ApeWar war, int id, bool recruit)
    {
        if (!_critterIndicesById.ContainsKey(id)) return false;
        var alreadyParticipating = war.AttackingParticipants?.Contains(id) is true;
        if (!alreadyParticipating && war.AttackerLimit is { } limit &&
            war.AttackingParticipants!.Count(member => _critterIndicesById.ContainsKey(member)) >= limit) return false;
        if (recruit && !war.RecruitedAttackers.Contains(id))
        {
            if (!war.CivilWar && !war.Jihad && war.RecruitedAttackers.Count >= FreeAttackerWarRecruits)
            {
                if (!_apeVillageHomes.TryGetValue(id, out var home) ||
                    _apeVillageWealth.GetValueOrDefault(home) < AttackerWarRecruitmentWealthCost) return false;
                AddApeVillageWealth(home, -AttackerWarRecruitmentWealthCost);
            }
            war.RecruitedAttackers.Add(id);
        }
        war.AttackingParticipants?.Add(id);
        return true;
    }
}
