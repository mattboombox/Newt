using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

internal static class WarTestSetup
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    // Movement and combat fixtures need affordable armies, including later arrivals.
    // Affordability tests call TryStartApeWar directly and set their own budgets.
    internal static void Fund(SimulationWorld world)
    {
        var homes = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageHomes", Private)!.GetValue(world)!;
        foreach (var group in homes.GroupBy(pair => pair.Value))
        {
            var village = new GridPosition(group.Key % world.Width, group.Key / world.Width);
            Fund(world, village, group.Count() + 16);
        }
    }

    internal static void Fund(SimulationWorld world, GridPosition village, int recruits)
    {
        var tile = village.Y * world.Width + village.X;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWood", Private)!.GetValue(world)!;
        var wealth = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWealth", Private)!.GetValue(world)!;
        wood[tile] = Math.Max(wood.GetValueOrDefault(tile), recruits * SimulationWorld.WarRecruitmentWoodCost);
        wealth[tile] = Math.Max(wealth.GetValueOrDefault(tile), recruits * SimulationWorld.WarRecruitmentWealthCost);
    }

    internal static bool TryStartFundedVillageWar(SimulationWorld world, int village)
    {
        Fund(world);
        return world.TryStartVillageWar(village);
    }

    internal static bool StartFundedWar(SimulationWorld world, GridPosition attackerBuilding,
        GridPosition defenderBuilding, bool bloodWar = false)
    {
        Fund(world);
        return world.TryStartApeWar(attackerBuilding, defenderBuilding, bloodWar);
    }
}

internal static class TraderTestSetup
{
    internal static void Fund(SimulationWorld world, GridPosition village, int units)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var tile = village.Y * world.Width + village.X;
        var wood = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWood", flags)!.GetValue(world)!;
        var wealth = (Dictionary<int, int>)typeof(SimulationWorld)
            .GetField("_apeVillageWealth", flags)!.GetValue(world)!;
        wood[tile] = Math.Max(wood.GetValueOrDefault(tile), units * SimulationWorld.ApeTraderRecruitmentWoodCost);
        wealth[tile] = Math.Max(wealth.GetValueOrDefault(tile), units * SimulationWorld.ApeTraderRecruitmentWealthCost);
    }
}
