using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _distantCameraTracking;
    private double _distantCameraStartTicks;

    private (Matrix View, Matrix Projection) StabilizeDistantCamera((Matrix View, Matrix Projection) matrices)
    {
        if (_drawingSystemDeparture || _capturingSystemPreview) return matrices;
        var blend = MathHelper.SmoothStep(0, 1, Math.Clamp((_distance3D / MaximumDistance3D - 0.5f) / 0.2f, 0, 1));
        var habitat=_mapShape is WorldMapShape.RingWorld or WorldMapShape.ONeillCylinder;
        if (!_systemSkyFrameValid || (!_dayNightCycleEnabled && !habitat) || IsWalkingCamera || !_view3D || blend <= 0)
        {
            _distantCameraTracking = false;
            return matrices;
        }
        var ticks = _world.Tick + _accumulator / SimulationStep;
        if (!_distantCameraTracking)
        {
            _distantCameraStartTicks = ticks;
            _distantCameraTracking = true;
        }
        const int cycle = DayNightCycleSeconds3D * SimulationWorld.TicksPerSecond;
        var angle = (float)((ticks - _distantCameraStartTicks) / cycle) * MathHelper.TwoPi;
        var axis=habitat?Vector3.Normalize(_systemSolarSouth):_systemSunRotationAxis;
        var rotation = Matrix.CreateFromAxisAngle(axis, angle * blend);
        var camera = Matrix.Invert(matrices.View);
        var center = SystemWorldSphere().Center;
        var eye = center + Vector3.Transform(camera.Translation - center, rotation);
        var forward = Vector3.TransformNormal(camera.Forward, rotation);
        var up = Vector3.TransformNormal(camera.Up, rotation);
        return (Matrix.CreateLookAt(eye, eye + forward, up), matrices.Projection);
    }
}
