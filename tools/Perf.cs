#:property PublishAot=false
#:property TieredCompilation=false
// dotnet run --file tools/Perf.cs -c Release -- <simulation-dll-path>
// Compare the same executable against preserved before/after simulation assemblies.
using System.Diagnostics;
using System.Reflection;

var assembly = Assembly.LoadFrom(Path.GetFullPath(args[0]));
var type = assembly.GetType("Newt.Simulation.SimulationWorld")!;
var terrain = assembly.GetType("Newt.Simulation.Terrain")!;
var species = assembly.GetType("Newt.Simulation.CritterSpecies")!;
var position = assembly.GetType("Newt.Simulation.GridPosition")!;
const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
object Position(int x, int y) => Activator.CreateInstance(position, x, y)!;
object World(int width, int height)
{
    var world = Activator.CreateInstance(type, width, height, Enum.Parse(terrain, "Plains"), 17UL, false)!;
    type.GetProperty("SeasonsEnabled")!.SetValue(world, false);
    assembly.GetType("Newt.Simulation.NaturalEvents")!.GetMethod("SetEnabled")!.Invoke(null, [world, false]);
    return world;
}
void Measure(string label, int turns, Action<int> action)
{
    GC.Collect();
    var bytes = GC.GetAllocatedBytesForCurrentThread();
    var watch = Stopwatch.StartNew();
    for (var i = 0; i < turns; i++) action(i);
    watch.Stop();
    bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
    Console.WriteLine($"{label}: {watch.Elapsed.TotalMilliseconds / turns:F4} ms/turn; {bytes / turns:N0} bytes/turn");
}
foreach (var spacing in new[] { 1, 5 })
{
    var world = World(128, 64);
    type.GetMethod("AddCritter")!.Invoke(world, [Enum.Parse(species, "ApeWarrior"), Position(64, 32)]);
    var warType = type.GetNestedType("ApeWar", BindingFlags.NonPublic)!;
    var war = Activator.CreateInstance(warType, flags, null, [0, 1, new int[128 * 64], false], null)!;
    warType.GetField("Id")!.SetValue(war, 1L);
    var detour = type.GetMethod("TryStartWarArmyDetour", flags)!;
    Func<int, int> distance = _ => 10; // Vacant but no route advances: a stalled front.
    object?[] call = [0, war, distance, null];
    for (var i = 0; i < 100; i++) detour.Invoke(world, call);
    Measure($"Blocked army (attempt every {spacing} ticks)", 3000, i =>
    {
        type.GetProperty("Tick")!.SetValue(world, (long)(i + 1) * spacing);
        if ((bool)detour.Invoke(world, call)!) throw new Exception("Unexpected advancing route.");
    });
}
{
    var world = World(320, 192);
    var add = type.GetMethod("AddCritter")!;
    var deer = Enum.Parse(species, "Deer");
    for (var i = 0; i < 2000; i++) add.Invoke(world, [deer, Position(10 + i % 280, 10 + i / 280)]);
    var advance = type.GetMethod("AdvanceOneTick")!;
    for (var i = 0; i < 60; i++) advance.Invoke(world, null);
    Measure("Whole world (2,000 deer initially)", 200, _ => advance.Invoke(world, null));
    // Stable replay checksum: catches changed creature timing/order rather than merely faster code.
    ulong hash = 14695981039346656037;
    var count = (int)type.GetProperty("CritterCount")!.GetValue(world)!;
    foreach (var field in new[] { "_positions", "_species", "_energy", "_nextMovementTicks", "_nextMetabolismTicks" })
    {
        var values = (Array)type.GetField(field, flags)!.GetValue(world)!;
        for (var i = 0; i < count; i++)
            foreach (var c in values.GetValue(i)!.ToString()!) hash = (hash ^ c) * 1099511628211;
    }
    Console.WriteLine($"Replay: {count} critters, checksum {hash:X16}");
}
