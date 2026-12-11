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
            var remainingSlots = 4 - used.Count;
            // Reserve enough remaining slots to guarantee exactly two planetoids.
            var neededPlanetoids = 2 - used.Count(world => world.Shape == WorldMapShape.Planetoid);
            var forcePlanetoid = neededPlanetoids >= remainingSlots;
            var shapes = MenuMapShapes.Where(shape => !forcePlanetoid || shape == WorldMapShape.Planetoid).Where(shape => shape == WorldMapShape.Planetoid
                ? used.Count(world => world.Shape == WorldMapShape.Planetoid) < 2
                : used.All(world => world.Shape != shape)).ToArray();
            var shape = shapes[random.Next(shapes.Length)];
            var types = GetMenuMapTypes(shape)
                .Where(type => type is not (WorldMapType.AllOcean or WorldMapType.DryWorld or WorldMapType.Moon))
                .Where(type => type != WorldMapType.Mars || used.All(world => world.Type != WorldMapType.Mars))
                .Where(type => shape != WorldMapShape.Planetoid ||
                    used.All(world => world.Shape != shape || world.Type != type)).ToArray();
            choices[slot] = (shape, types[random.Next(types.Length)]);
            used.Add(choices[slot]);
        }
        return choices;
    }

    private static WorldPreset StandardSystemPreset(WorldMapShape shape) => SystemSceneGeometry.StandardPreset(shape);

    private static WorldPreset StartingSystemPreset(Random random, WorldMapShape shape) =>
        shape is WorldMapShape.Board or WorldMapShape.Planetoid && random.Next(2) == 0
            ? shape is WorldMapShape.Planetoid ? WorldPreset.PlanetoidSmall : WorldPreset.Small
            : StandardSystemPreset(shape);

    private static (bool Seasons, bool Uniform) StartingClimate(Random random, WorldMapShape shape)
    {
        var choice = random.Next(2) == 0;
        return shape is WorldMapShape.Board or WorldMapShape.Planetoid ? (choice, false) : (false, choice);
    }

    private void RandomizeStartingClimate() =>
        (_generationSeasonsEnabled, _generationUniformClimate) = StartingClimate(Random.Shared, _mapShape);

    private void PopulateStartingSystem()
    {
        var choices = StartingWorldChoices(Random.Shared, _mapShape, _mapType);
        StoreSystemWorld();
        CaptureSystemDeparture(new GameTime());
        foreach (var slot in new[] { 0, 2, 3 })
        {
            (_mapShape, _mapType) = choices[slot];
            _preset = StartingSystemPreset(Random.Shared, _mapShape);
            _seed = CreateRandomSeed();
            RandomizeStartingClimate();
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
        _generationSeasonsEnabled = _world.SeasonsEnabled;
        _generationUniformClimate = _world.UniformClimateTemperature is not null;
        _generationTemperature = TemperatureBand.Temperate;
        _systemTransition = 1;
        _systemCapturePending = false;
        _systemDepartureImage?.Dispose();
        _systemDepartureImage = null;
        _seedText = _seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
