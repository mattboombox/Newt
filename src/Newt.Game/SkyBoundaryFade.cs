using System.Numerics;

namespace Newt.Game;

/// <summary>A timed sky crossfade triggered by crossing a habitat boundary.</summary>
internal sealed class SkyBoundaryFade
{
    internal const double DurationSeconds = 0.8;
    private bool _initialized, _outside;
    private double _startedAt;
    private (Vector3 Sky, float Space, float Twilight) _from, _current;
    internal Vector3? CurrentSky => _initialized ? _current.Sky : null;

    internal (Vector3 Sky, float Space, float Twilight) Sample(bool outside, Vector3 sky,
        float space, float twilight, double seconds)
    {
        var target = (Sky: sky, Space: space, Twilight: twilight);
        if (!_initialized)
        {
            _initialized = true;
            _outside = outside;
            _from = _current = target;
            _startedAt = seconds - DurationSeconds;
        }
        else if (outside != _outside)
        {
            _outside = outside;
            _from = _current;
            _startedAt = seconds;
        }
        var progress = (float)Math.Clamp((seconds - _startedAt) / DurationSeconds, 0, 1);
        var amount = progress * progress * (3 - 2 * progress);
        _current = (Vector3.Lerp(_from.Sky, target.Sky, amount),
            _from.Space + (target.Space - _from.Space) * amount,
            _from.Twilight + (target.Twilight - _from.Twilight) * amount);
        return _current;
    }
}
