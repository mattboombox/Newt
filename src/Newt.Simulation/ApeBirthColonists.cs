namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private bool TryFundNewbornApeSettler(int index, int village)
    {
        var food = _apeVillageFood.GetValueOrDefault(village);
        if (food < ApeSettlerFoodCost) return false;
        var target = FindDistantApeVillageSite(village);
        if (target < 0) return false;
        var id = _critterIds[index].Value;
        RememberApeColonistTechnologies(id, village);
        _apeVillageFood[village] = food - ApeSettlerFoodCost;
        _energy[index] = ApeSettlerInitialEnergy;
        _apeSettlerTargets[id] = (village, target);
        return true;
    }
}
