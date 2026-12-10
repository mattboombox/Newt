using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static (WorldMapShape Shape, WorldMapType Type)[] StartingWorldChoices(
        Random random, WorldMapShape startingShape, WorldMapType startingType)
    {
        var choices = new (WorldMapShape Shape, WorldMapType Type)[4];
        choices[1] = (startingShape, startingType);
        var used = new List<(WorldMapShape Shape, WorldMapType Type)> { choices[1] };
        foreach (var slot in new[] { 0, 2, 3 })
        {
            var shapes = MenuMapShapes.Where(shape => shape == WorldMapShape.Planetoid
                ? used.Count(world => world.Shape == WorldMapShape.Planetoid) < 2
                : used.All(world => world.Shape != shape)).ToArray();
            var shape = shapes[random.Next(shapes.Length)];
            var types = GetMenuMapTypes(shape)
                .Where(type => type is not (WorldMapType.AllOcean or WorldMapType.DryWorld))
                .Where(type => shape != WorldMapShape.Planetoid ||
                    used.All(world => world.Shape != shape || world.Type != type)).ToArray();
            choices[slot] = (shape, types[random.Next(types.Length)]);
            used.Add(choices[slot]);
        }
        return choices;
    }

    private static WorldPreset StandardSystemPreset(WorldMapShape shape) => shape switch
    {
        WorldMapShape.Planetoid => WorldPreset.PlanetoidStandard,
        WorldMapShape.RingWorld => WorldPreset.Ring,
        WorldMapShape.ONeillCylinder => WorldPreset.ONeillCylinder,
        WorldMapShape.Nexus => WorldPreset.Nexus,
        _ => WorldPreset.Standard,
    };

    private void PopulateStartingSystem()
    {
        var choices = StartingWorldChoices(Random.Shared, _mapShape, _mapType);
        StoreSystemWorld();
        CaptureSystemDeparture(new GameTime());
        foreach (var slot in new[] { 0, 2, 3 })
        {
            (_mapShape, _mapType) = choices[slot];
            _preset = StandardSystemPreset(_mapShape);
            _seed = CreateRandomSeed();
            _generationSeasonsEnabled = true;
            _generationTemperature = slot switch
            {
                0 => TemperatureBand.Hot,
                2 => TemperatureBand.Cold,
                _ => TemperatureBand.Freezing,
            };
            _systemActiveSlot = slot;
            GenerateWorld();
            StoreSystemWorld();
            CaptureSystemDeparture(new GameTime());
        }
        EnterSystemWorld(1);
        _generationSeasonsEnabled = true;
        _generationTemperature = TemperatureBand.Temperate;
        _systemTransition = 1;
        _systemCapturePending = false;
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _seedText = _seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
