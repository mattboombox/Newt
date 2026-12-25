namespace Newt.Game;

internal sealed class ZoomKeyRepeat(double delay, double interval)
{
    private int _direction;
    private double _remaining;

    internal int Advance(bool minus, bool plus, double elapsedSeconds)
    {
        var direction = minus == plus ? 0 : minus ? -1 : 1;
        if (direction != _direction)
        {
            _direction = direction;
            _remaining = delay;
            return direction;
        }
        if (direction == 0) return 0;
        _remaining -= elapsedSeconds;
        if (_remaining > 0) return 0;
        // Preserve fractional frame time without replaying a backlog after a stall.
        _remaining = Math.Max(0, _remaining + interval);
        return direction;
    }
}
