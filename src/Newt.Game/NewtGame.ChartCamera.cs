using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private ChartCameraPan? _chartCameraPan;
    private Vector2 _chartCameraFraction;

    private void MoveCameraFromChart(Newt.Simulation.GridPosition tile)
    {
        if (IsWalkingCamera) return;
        _inspectedCritterId = default;
        if (_view3D)
        {
            _chartCameraPan = new(new(_focus3D.X, _focus3D.Y), new(tile.X + 0.5f, tile.Y + 0.5f),
                _world.Body == Newt.Simulation.WorldBody.Nexus || IsPlanetoid3D ? 0 : _world.Width,
                IsPlanetoid3D ? _world.Width : 0);
            return;
        }
        var location = MapLocation2D(tile);
        var target = new System.Numerics.Vector2(
            ConstrainCameraX((int)MathF.Round(location.X + 0.5f -
                (GraphicsDevice.Viewport.Width / 2f - MapBaseOffsetX) / TileSize)),
            ConstrainCameraY((int)MathF.Round(location.Y + 0.5f -
                (MapViewportHeight / 2f - MapBaseOffsetY) / TileSize)));
        _chartCameraPan = new(new(_cameraX + _chartCameraFraction.X, _cameraY + _chartCameraFraction.Y),
            target, WrapsMapX ? MapWidth2D : 0);
    }

    private void CancelChartCameraPan()
    {
        _chartCameraPan = null;
        _chartCameraFraction = Vector2.Zero;
    }

    private void CancelChartCameraPanForInput(KeyboardState keyboard, MouseState mouse, bool pointerBlocked)
    {
        if (_chartCameraPan is null) return;
        if (keyboard.IsKeyDown(Keys.W) || keyboard.IsKeyDown(Keys.A) || keyboard.IsKeyDown(Keys.S) || keyboard.IsKeyDown(Keys.D) ||
            keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.Down) ||
            mouse.MiddleButton == ButtonState.Pressed ||
            !pointerBlocked && mouse.ScrollWheelValue != _previousMouse.ScrollWheelValue)
            CancelChartCameraPan();
    }

    private void UpdateChartCameraPan(float seconds)
    {
        if (_chartCameraPan is not { } pan) return;
        if (IsWalkingCamera || _inspectedCritterId.IsValid)
        {
            CancelChartCameraPan();
            return;
        }
        var position = pan.Advance(seconds);
        if (_view3D)
        {
            if (IsPlanetoid3D)
            {
                var (east, up, south) = (_world.IsShellWorld?ShellGeometry.Frame(_focus3D.X,_focus3D.Y,_world.Width):PlanetoidGeometry.Frame(_focus3D.X, _focus3D.Y, _world.Width));
                var (nextEast, nextUp, nextSouth) = (_world.IsShellWorld?ShellGeometry.Frame(position.X,position.Y,_world.Width):PlanetoidGeometry.Frame(position.X, position.Y, _world.Width));
                var axis = System.Numerics.Vector3.Cross(up, nextUp);
                var heading = -east * MathF.Sin(_yaw3D) - south * MathF.Cos(_yaw3D);
                if (axis.LengthSquared() > 0.00000001f)
                {
                    var rotation = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.Normalize(axis),
                        MathF.Acos(Math.Clamp(System.Numerics.Vector3.Dot(up, nextUp), -1, 1)));
                    heading = System.Numerics.Vector3.Transform(heading, rotation);
                }
                _yaw3D = MathF.Atan2(-System.Numerics.Vector3.Dot(heading, nextEast), -System.Numerics.Vector3.Dot(heading, nextSouth));
            }
            _focus3D = new(position.X, position.Y);
            WrapCamera3D();
        }
        else
        {
            var x = (int)MathF.Floor(position.X);
            var y = (int)MathF.Floor(position.Y);
            _cameraX = ConstrainCameraX(x);
            _cameraY = ConstrainCameraY(y);
            _chartCameraFraction = new(position.X - x, position.Y - y);
        }
        if (pan.Finished) CancelChartCameraPan();
    }
}
