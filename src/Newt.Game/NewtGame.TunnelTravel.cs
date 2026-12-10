using Microsoft.Xna.Framework;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private GridPosition[] _playerTunnelRoute = [];
    private RoadTunnelEntrance _playerTunnelMouth;
    private float _playerTunnelDistance;
    private Vector2 _playerTunnelStartOffset;
    private float _playerTunnelYawFrame;

    private bool StartPlayerTunnelTravel(GridPosition from, GridPosition mountain)
    {
        if (_tunnelRoofProfile.Length == 0) return false;
        var mouth = _world.GetRoadTunnelEntrances(mountain).FirstOrDefault(entry => entry.Road == from);
        var route = ThreeDGeometry.TunnelRoute(_world, mouth);
        if (route.Length < 3) return false;
        var direction = ThreeDGeometry.DirectionToNeighbor(_world, mountain, from);
        var center = new Vector2(mountain.X + 0.5f, mountain.Y + 0.5f);
        var into = new Vector2(-direction.X, -direction.Y);
        var along = Vector2.Dot(_focus3D - center, into);
        var across = direction.X != 0 ? _focus3D.Y - mountain.Y : _focus3D.X - mountain.X;
        var column = Math.Clamp((int)(across * _tunnelRoofProfile.Length), 0, _tunnelRoofProfile.Length - 1);
        if (_tunnelRoofProfile[column] < FirstPersonEyeOffset + 0.1f) return false;
        _playerTunnelRoute = route;
        _playerTunnelMouth = mouth;
        _playerTunnelDistance = 1 + along;
        _playerTunnelStartOffset = _focus3D - (center + into * along);
        _playerTunnelYawFrame = MathF.Atan2(-into.X, -into.Y);
        _firstPersonFlying = false;
        _firstPersonUnderIce = false;
        _firstPersonFallVelocity = 0;
        return true;
    }

    private bool AdvancePlayerTunnelTravel(float seconds)
    {
        if (_playerTunnelRoute.Length == 0) return false;
        var route = _playerTunnelRoute;
        if (_world.GetRoadTunnelExit(_playerTunnelMouth.Road, _playerTunnelMouth.Mountain) != _playerTunnelMouth.Exit)
        {
            // A destroyed tunnel releases the walker onto the current terrain.
            _playerTunnelRoute = [];
            _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
            return false;
        }
        _playerTunnelDistance = Math.Min(route.Length - 1, _playerTunnelDistance + seconds * 3.5f);
        var index = Math.Min(route.Length - 2, (int)_playerTunnelDistance);
        var fraction = _playerTunnelDistance - index;
        var forward = ThreeDGeometry.DirectionToNeighbor(_world, route[index], route[index + 1]);
        GridPosition tile;
        Vector2 offset;
        if (fraction <= 0.5f)
        {
            tile = route[index];
            offset = new Vector2(forward.X, forward.Y) * fraction;
        }
        else
        {
            tile = route[index + 1];
            var backward = ThreeDGeometry.DirectionToNeighbor(_world, tile, route[index]);
            offset = new Vector2(backward.X, backward.Y) * (1 - fraction);
            forward = new(-backward.X, -backward.Y);
        }
        // Rebase on the next face at seams; world-space movement stays continuous.
        _focus3D = new Vector2(tile.X + 0.5f, tile.Y + 0.5f) + offset +
            _playerTunnelStartOffset * Math.Clamp((1 - _playerTunnelDistance) * 2, 0, 1);
        var yawFrame = MathF.Atan2(-forward.X, -forward.Y);
        _yaw3D = MathHelper.WrapAngle(_yaw3D + MathHelper.WrapAngle(yawFrame - _playerTunnelYawFrame));
        _playerTunnelYawFrame = yawFrame;
        _firstPersonEyeHeight = ThreeDGeometry.TunnelFloor(_world, _playerTunnelMouth,
            _playerTunnelDistance / (route.Length - 1)) + FirstPersonEyeOffset;
        if (_playerTunnelDistance >= route.Length - 1)
        {
            _playerTunnelRoute = [];
            _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
        }
        return true;
    }
}
