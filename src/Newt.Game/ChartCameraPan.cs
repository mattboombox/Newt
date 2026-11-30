using System.Numerics;
using Newt.Simulation;

namespace Newt.Game;

internal sealed class ChartCameraPan
{
    internal const float Duration = 0.65f;
    private readonly Vector2 _start, _target;
    private readonly int _planetWidth;
    private readonly Vector3 _up, _axis;
    private readonly float _angle;
    private float _age;

    internal ChartCameraPan(Vector2 start, Vector2 target, float wrapWidth = 0, int planetWidth = 0)
    {
        _start = start;
        _target = target;
        _planetWidth = planetWidth;
        if (planetWidth > 0)
        {
            _up = PlanetoidGeometry.Frame(start.X, start.Y, planetWidth).Up;
            var endUp = PlanetoidGeometry.Frame(target.X, target.Y, planetWidth).Up;
            _angle = MathF.Acos(Math.Clamp(Vector3.Dot(_up, endUp), -1, 1));
            var axis = Vector3.Cross(_up, endUp);
            if (axis.LengthSquared() < 0.000001f)
            {
                axis = Vector3.Cross(_up, Vector3.UnitY);
                if (axis.LengthSquared() < 0.000001f) axis = Vector3.Cross(_up, Vector3.UnitX);
            }
            _axis = Vector3.Normalize(axis);
        }
        else if (wrapWidth > 0)
        {
            var delta = target.X - start.X;
            delta -= MathF.Round(delta / wrapWidth) * wrapWidth;
            _target = new(start.X + delta, target.Y);
        }
    }

    internal bool Finished => _age >= Duration;

    internal Vector2 Advance(float seconds)
    {
        _age = Math.Min(Duration, _age + Math.Max(0, seconds));
        var t = _age / Duration;
        var eased = t * t * (3 - 2 * t);
        if (_planetWidth == 0) return Vector2.Lerp(_start, _target, eased);
        if (Finished) return _target;
        var up = Vector3.Transform(_up, Quaternion.CreateFromAxisAngle(_axis, _angle * eased));
        return PlanetoidLayout.AtlasPosition(up, PlanetoidLayout.FaceSize(_planetWidth));
    }
}
