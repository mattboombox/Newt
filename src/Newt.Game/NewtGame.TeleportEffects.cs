using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const float TeleportArrivalSeconds = 0.6f;
    private readonly Dictionary<GridPosition, double> _teleportArrivals = [];
    private readonly List<GridPosition> _expiredTeleportArrivals = [];
    private double _teleportEffectSeconds;

    private void ShowTeleportArrival(GridPosition tile) => _teleportArrivals[tile] = _teleportEffectSeconds;

    private void UpdateTeleportArrivalEffects(float seconds)
    {
        if (_paused || !IsActive) return;
        _teleportEffectSeconds += seconds;
        _expiredTeleportArrivals.Clear();
        foreach (var (tile, bornAt) in _teleportArrivals)
            if (_teleportEffectSeconds - bornAt >= TeleportArrivalSeconds) _expiredTeleportArrivals.Add(tile);
        foreach (var tile in _expiredTeleportArrivals) _teleportArrivals.Remove(tile);
    }

    private bool TryGetTeleportArrival(GridPosition tile, out ImpactWaveSnapshot wave)
    {
        if (_teleportArrivals.TryGetValue(tile, out var bornAt))
        {
            var progress = Math.Clamp((float)(_teleportEffectSeconds - bornAt) / TeleportArrivalSeconds, 0, 1);
            wave = new(tile, progress, 1, 0, WaveKind.TeleportArrival);
            return true;
        }
        wave = default;
        return false;
    }
}
