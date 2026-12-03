using System.Reflection;
using Newt.Simulation;

namespace Newt.Simulation.Tests;

internal static class ConstructionTestSetup
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    internal static CritterId EnsureLumberjack(SimulationWorld world, GridPosition village)
    {
        var existing = Enumerable.Range(0, world.CritterCount).Select(world.GetCritter)
            .Where(critter => critter.Species is CritterSpecies.ApeLumberjack && world.GetApeHomeVillage(critter.Id) == village).ToArray();
        if (existing.Length > 0) return existing[0].Id;
        var site = Enumerable.Range(0, world.Width * world.Height).Select(tile => new GridPosition(tile % world.Width, tile / world.Width))
            .Where(tile => !world.IsOccupied(tile) && world.GetApeStructure(tile) is null && world.GetTerrain(tile) is Terrain.Plains &&
                world.GetSurfaceWater(tile) is SurfaceWaterKind.None)
            .OrderBy(tile => Math.Abs(tile.X - village.X) + Math.Abs(tile.Y - village.Y)).First();
        var worker = world.AddCritter(CritterSpecies.ApeLumberjack, site);
        Assert.True(world.TryAssignApeToVillage(worker, village));
        return worker;
    }

    internal static void Finish(SimulationWorld world, GridPosition village)
    {
        for (var tick = 0; tick < 1000 && world.GetApeVillageConstruction(village) is not null; tick++)
        {
            typeof(SimulationWorld).GetProperty(nameof(world.Tick))!.SetValue(world, world.Tick + 1);
            typeof(SimulationWorld).GetMethod("AdvanceApeConstructionJobs", Private)!.Invoke(world, null);
            for (var index = 0; index < world.CritterCount; index++)
                if (world.GetCritter(index).Species is CritterSpecies.ApeLumberjack)
                    typeof(SimulationWorld).GetMethod("TryMoveApe", Private)!.Invoke(world, [index, null]);
        }
        Assert.Null(world.GetApeVillageConstruction(village));
    }
}
