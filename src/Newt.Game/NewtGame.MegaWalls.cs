using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SimulationWorld? _megaWallHeightWorld;
    private bool _megaWallHeightsDirty = true;
    private (float SeaLevel, bool Oceans) _megaWallWaterSettings;
    private Dictionary<GridPosition, float> _megaWallHeights = [];

    private bool MegaWallHeightAffected(GridPosition? changed)
    {
        if (changed is not { } tile || _megaWallHeightWorld != _world) return true;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var neighbor = _world.Body is WorldBody.Planetoid
                ? PlanetoidLayout.Offset(tile, dx, dy, PlanetoidLayout.FaceSize(_world.Width))
                : new GridPosition(_world.Body is WorldBody.Nexus ? tile.X + dx
                    : ThreeDGeometry.WrapTile(tile.X + dx, _world.Width), tile.Y + dy);
            if (_world.Contains(neighbor) && (_megaWallHeights.ContainsKey(neighbor) ||
                _world.GetTerrain(neighbor) is Terrain.MegaWall)) return true;
        }
        return false;
    }

    private void RefreshMegaWallHeights()
    {
        var water = (_world.SeaLevel, _world.HasOceans);
        if (!_megaWallHeightsDirty && _megaWallHeightWorld == _world && _megaWallWaterSettings == water) return;
        var previous = _megaWallHeightWorld == _world ? _megaWallHeights : [];
        _megaWallHeightWorld = _world;
        _megaWallWaterSettings = water;
        _megaWallHeights = ThreeDGeometry.MegaWallHeights(_world);
        if (_chunkWorld3D == _world)
        {
            foreach (var (tile, height) in _megaWallHeights)
                if (!previous.TryGetValue(tile, out var old) || Math.Abs(height - old) > 0.0001f)
                    InvalidateTerrainChunks3D(tile);
            foreach (var tile in previous.Keys)
                if (!_megaWallHeights.ContainsKey(tile)) InvalidateTerrainChunks3D(tile);
        }
        _megaWallHeightsDirty = false;
    }
}
