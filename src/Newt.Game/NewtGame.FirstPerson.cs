using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private enum PlayerView { FreeCamera, FirstPerson, ThirdPerson }
    private PlayerView _playerView;
    private bool IsWalkingCamera => _playerView is not PlayerView.FreeCamera;
    private bool _firstPersonMouseReady;
    private float _firstPersonEyeHeight;
    private float _firstPersonFallVelocity;
    private bool _firstPersonUnderIce;
    private bool _firstPersonFlying;
    private float _worldFlightAcceleration;
    private bool _firstPersonCrossing;
    private bool _playerBelowWorld;
    private bool _worldExteriorArrival;
    private float PlayerWorldHeight => _firstPersonEyeHeight + (_world.Body is WorldBody.Nexus ? NexusLift3D(_focus3D.X, _focus3D.Y) : 0);
    private float _shellCameraTurnRemaining;
    private Matrix _shellCameraTurnStart=Matrix.Identity;
    private float _ringCameraTurnRemaining;
    private float _ringCameraTurnStartOffset;
    private const float RingCameraTurnDuration = 0.4f;
    private const float FirstPersonEyeOffset = SpriteScale3D * WalkingSpriteScale3D * 0.85f;
    private const float FirstPersonRenderDistance = 96f;
    private const float FirstPersonMaximumFlightHeight = 32f;

    private float PlayerCameraX3D => _focus3D.X + MathHelper.SmoothStep(0, _ringCameraTurnStartOffset,
        _ringCameraTurnRemaining / RingCameraTurnDuration);

    private float WalkingSurfaceHeight(Vector2 position)
    {
        if (_playerBelowWorld) return _firstPersonEyeHeight - FirstPersonEyeOffset;
        if (ThreeDGeometry.PlayerOutsideHabitat(_world, position.X, position.Y))
            return _firstPersonEyeHeight - FirstPersonEyeOffset;
        var tile = MapTile3D((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
        // Open air has no floor; mega walls use their visible top as solid ground.
        if (ThreeDGeometry.PlayerUsesOpenAirMovement(_world, tile))
            return _firstPersonEyeHeight - FirstPersonEyeOffset;
        if (_playerTunnelRoute.Length > 0)
            return _firstPersonEyeHeight - FirstPersonEyeOffset;
        var ground = TileHeight3D(tile);
        // Solid ice and bridge decks support the walker above the water.
        if (!_firstPersonUnderIce && IsIce3D(tile) && WaterElevation3D(tile) is { } surface)
            ground = Math.Max(ground, ThreeDGeometry.ColumnHeight(surface) + 0.035f);
        if (_world.HasRoadBridge(tile))
            ground = ThreeDGeometry.RoadHeight(ground, WaterElevation3D(tile), shallowsBridge: true);
        return ground;
    }

    private float? FirstPersonWaterSurface(Vector2 position)
    {
        if (_playerBelowWorld || ThreeDGeometry.PlayerOutsideHabitat(_world, position.X, position.Y)) return null;
        var tile = MapTile3D((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y));
        if (_world.Body == WorldBody.Nexus && !NexusLayout.Contains(_world, tile)) return null;
        if ((IsIce3D(tile) && !_firstPersonUnderIce) || _world.HasRoadBridge(tile) || WaterElevation3D(tile) is not { } water)
            return null;
        var surface = ThreeDGeometry.ColumnHeight(water);
        return surface > TileHeight3D(tile) ? surface : null;
    }

    private float InitialFirstPersonEyeHeight(Vector2 position)
    {
        _playerBelowWorld = false;
        _worldExteriorArrival=false;
        _worldArrivalActive=false;
        _worldLaunchVelocity=Vector3.Zero;_worldLaunchVelocityReady=false;
        _firstPersonUnderIce = false;
        _firstPersonFlying = false;
        _worldFlightAcceleration=0;
        _firstPersonFallVelocity = 0;
        _firstPersonCrossing = false;
        _ringCameraTurnRemaining = 0;
        _shellCameraTurnRemaining=0;
        return Math.Max(WalkingSurfaceHeight(position) + FirstPersonEyeOffset,
            FirstPersonWaterSurface(position) is { } water ? water + FirstPersonEyeOffset * 0.75f : float.MinValue);
    }

    private void PlacePlayerOnMap3D()
    {
        _playerTunnelRoute = [];
        WrapCamera3D();
        var spawn = ThreeDGeometry.PlayerSpawnPosition(_world, new(_focus3D.X, _focus3D.Y));
        _focus3D = new Vector2(spawn.X, spawn.Y);
        _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
    }

    private void EnterFirstPerson()
    {
        if(SettlementCommandActive && _world.CommandedCritter is null)return;
        _playerCursorFree = false;
        RandomizePlayerGhostSprite();
        _playerView = PlayerView.FirstPerson;
        // Entering first person explicitly resumes camera control. Population
        // charts remain informational; the help panel releases mouse capture.
        _controlsWindowOpen = false;
        _firstPersonMouseReady = false;
        _distance3D = 6;
        _pitch3D = 0;
        _inspectedCritterId = default;
        if(CommandCritterWalkingCamera)InitializeCommandCritterCamera();
        else PlacePlayerOnMap3D();
        IsMouseVisible = false;
        ResetToolRepeat();
    }

    private void HandleFirstPerson(KeyboardState keyboard, MouseState mouse, float seconds, bool allowMouseInput = true)
    {
        if (_setupMenuOpen || _controlsWindowOpen)
        {
            _worldFlightAcceleration=0;
            _flightThrustPower=0;
            if(CommandCritterWalkingCamera)_world.SetCommandCritterMovement(default(GridPosition));
            IsMouseVisible = true;
            _firstPersonMouseReady = false;
            return;
        }
        // A chart beneath the centered cursor or the selected tool must not
        // override the player's middle-click capture choice.
        allowMouseInput = PlayerMouseCaptured;
        IsMouseVisible = !allowMouseInput;
        seconds = Math.Clamp(seconds, 0, 0.1f);
        _surfaceFlightFrameStart=PlayerFlightHead3D();_surfaceFlightFrameSeconds=seconds;
        _ringCameraTurnRemaining = Math.Max(0, _ringCameraTurnRemaining - seconds);
        _shellCameraTurnRemaining=Math.Max(0,_shellCameraTurnRemaining-seconds);
        if(!keyboard.IsKeyDown(Keys.Space))_firstPersonCrossing=false;
        var centerX = GraphicsDevice.Viewport.Width / 2;
        var centerY = MapViewportHeight / 2;
        if (allowMouseInput && _firstPersonMouseReady)
        {
            _yaw3D -= (mouse.X - centerX) * 0.003f * ViewMouseSensitivityScale3D;
            _pitch3D += (mouse.Y - centerY) * 0.003f * ViewMouseSensitivityScale3D;
        }
        var rotation = seconds * 1.5f;
        if (keyboard.IsKeyDown(Keys.Left)) _yaw3D += rotation;
        if (keyboard.IsKeyDown(Keys.Right)) _yaw3D -= rotation;
        if (keyboard.IsKeyDown(Keys.Up)) _pitch3D -= rotation;
        if (keyboard.IsKeyDown(Keys.Down)) _pitch3D += rotation;
        _yaw3D = MathHelper.WrapAngle(_yaw3D);
        _pitch3D = Math.Clamp(_pitch3D, -MathHelper.PiOver2 + 0.02f, MathHelper.PiOver2 - 0.02f);
        if (allowMouseInput) Mouse.SetPosition(centerX, centerY);
        _firstPersonMouseReady = allowMouseInput;
        if(CommandCritterWalkingCamera)
        {
            HandleCommandCritterWalking(keyboard,seconds);
            return;
        }
        if (AdvancePlayerTunnelTravel(seconds)) return;
        var forward = (keyboard.IsKeyDown(Keys.W) ? 1 : 0) - (keyboard.IsKeyDown(Keys.S) ? 1 : 0);
        var right = (keyboard.IsKeyDown(Keys.D) ? 1 : 0) - (keyboard.IsKeyDown(Keys.A) ? 1 : 0);
        var running = keyboard.IsKeyDown(Keys.LeftShift);
        _flightBoosting=running;
        var descending=keyboard.IsKeyDown(Keys.LeftControl);
        _flightVisualSeconds+=seconds;
        _flightThrustPower=forward!=0 || right!=0 || keyboard.IsKeyDown(Keys.Space) || descending?(running?1.5f:1):0;
        var flameStep=ThreeDGeometry.WalkingStep(_yaw3D,forward,right,.1f,false);
        _worldFlightThrustInput=new Vector3(flameStep.X,keyboard.IsKeyDown(Keys.Space)? .35f:descending?-.35f:0,flameStep.Y);
        _flightBrakePower=_flightRollPower=0;
        BeginAirborneWorldMomentum(keyboard);
        if(AdvanceWorldFlightMomentum(seconds,keyboard)){AdvanceFlightFlameFade(seconds);return;}
        AdvanceFlightFlameFade(seconds);
        var flightWater=FirstPersonWaterSurface(_focus3D);
        var airborne=_firstPersonFlying && (_playerBelowWorld || ThreeDGeometry.PlayerOutsideHabitat(_world,_focus3D.X,_focus3D.Y) ||
            _firstPersonEyeHeight>WalkingSurfaceHeight(_focus3D)+FirstPersonEyeOffset+.5f &&
            (flightWater is null || _firstPersonEyeHeight>flightWater+FirstPersonEyeOffset+.5f));
        _worldFlightAcceleration=ThreeDGeometry.AdvanceWorldFlightAcceleration(_worldFlightAcceleration,airborne,
            forward!=0 || right!=0 || keyboard.IsKeyDown(Keys.Space) || descending,seconds);
        var flightSpeed=ThreeDGeometry.WorldFlightSpeedScale(_worldFlightAcceleration);
        var step = ThreeDGeometry.WalkingStep(_yaw3D, forward, right, seconds, running)*flightSpeed;
        var previous = _focus3D;
        var previousTile = MapTile3D((int)MathF.Floor(previous.X), (int)MathF.Floor(previous.Y));
        var walkingOnIce = IsIce3D(previousTile) && !_firstPersonUnderIce &&
            WaterElevation3D(previousTile) is { } previousWater &&
            _firstPersonEyeHeight >= ThreeDGeometry.ColumnHeight(previousWater) + 0.035f;
        var previousYaw = _yaw3D;
        // Small steps catch a tunnel mouth even when running across a tile in one frame.
        var steps = Math.Max(1, (int)MathF.Ceiling(step.Length() / 0.2f));
        for (var part = 0; part < steps; part++)
        {
            var from = MapTile3D((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
            var walkingEyeHeight = WalkingSurfaceHeight(_focus3D) + FirstPersonEyeOffset;
            var movement = ThreeDGeometry.WalkingStep(_yaw3D, forward, right, seconds / steps, running)*flightSpeed;
            var previousLift = _world.Body is WorldBody.Nexus ? NexusLift3D(_focus3D.X, _focus3D.Y) : 0;
            MoveCameraOnMap3D(new Vector2(movement.X, movement.Y));
            WrapCamera3D();
            if (_world.Body is WorldBody.Nexus)
                _firstPersonEyeHeight += previousLift - NexusLift3D(_focus3D.X, _focus3D.Y);
            if (ThreeDGeometry.PlayerOutsideHabitat(_world, _focus3D.X, _focus3D.Y)) continue;
            if (_playerBelowWorld || !IsPlanetoid3D && _firstPersonEyeHeight < -0.1f) continue;
            var to = MapTile3D((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
            if (ThreeDGeometry.PlayerTunnelTravel(_world, from, to, _firstPersonEyeHeight,
                walkingEyeHeight, _firstPersonFlying, _yaw3D) is null) continue;
            if (StartPlayerTunnelTravel(from, to)) return;
        }
        var destination = new GridPosition((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
        var canEnter = _world.GasGiantHost is not null || _world.IsShellWorld || !IsPlanetoid3D || ContainsTile3D(destination.X, destination.Y);
        if (!canEnter)
            _focus3D = previous;
        if (AdvancePlayerHabitatFall(seconds, keyboard.IsKeyDown(Keys.Space), running,descending)) return;
        var nextTile = MapTile3D((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
        if (IsIce3D(nextTile) && WaterElevation3D(nextTile) is { } iceWater)
        {
            var entry = ThreeDGeometry.FirstPersonIceEntry(_firstPersonEyeHeight, TileHeight3D(nextTile),
                ThreeDGeometry.ColumnHeight(iceWater), walkingOnIce, _firstPersonUnderIce);
            if (entry is ThreeDGeometry.IceEntry.Blocked)
            {
                if (_world.Body is WorldBody.Nexus)
                    _firstPersonEyeHeight += NexusLift3D(_focus3D.X, _focus3D.Y) - NexusLift3D(previous.X, previous.Y);
                _focus3D = previous;
                _yaw3D = previousYaw;
            }
            else
                _firstPersonUnderIce = entry is ThreeDGeometry.IceEntry.Below;
        }
        else
            _firstPersonUnderIce = false;
        var playerTile = new GridPosition((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
        if (!_firstPersonFlying && _world.FindTeleporterArrival(playerTile) is { } arrival &&
            ContainsTile3D(arrival.X, arrival.Y))
        {
            _focus3D = new Vector2(arrival.X + 0.5f, arrival.Y + 0.5f);
            _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
            ShowTeleportArrival(arrival);
        }
        var ground = WalkingSurfaceHeight(_focus3D);
        var currentTile = MapTile3D((int)MathF.Floor(_focus3D.X), (int)MathF.Floor(_focus3D.Y));
        if (_world.GetTerrain(currentTile) is Terrain.MegaWall &&
            !ThreeDGeometry.PlayerUsesOpenAirMovement(_world, currentTile))
            _firstPersonEyeHeight = Math.Max(_firstPersonEyeHeight, ground + FirstPersonEyeOffset);
        float? ceiling = _firstPersonUnderIce && WaterElevation3D(currentTile) is { } iceSurface
            ? ThreeDGeometry.ColumnHeight(iceSurface) - 0.06f : null;
        var waterSurface = FirstPersonWaterSurface(_focus3D);
        var rising = keyboard.IsKeyDown(Keys.Space);
        var controlledDescent=descending && airborne && !rising;
        if (!rising)
            _firstPersonCrossing = false;
        var flightCeiling = _world.IsShellWorld?ShellGeometry.FlightCeiling(_world.Width):IsRing3D
            ? ThreeDGeometry.RingFlightCeiling(_world.Width)
            : ThreeDGeometry.PlayerSystemFlightHeight - (_world.Body is WorldBody.Nexus ? NexusLift3D(_focus3D.X, _focus3D.Y) : 0);
        var previousHeight = _firstPersonEyeHeight;
        float? fallingDistance = null;
        var landingHeight = Math.Max(ground + FirstPersonEyeOffset,
            waterSurface is { } water ? water + FirstPersonEyeOffset * 0.75f : float.MinValue);
        if (!rising && !controlledDescent && ceiling is null && previousHeight > landingHeight + 0.001f)
        {
            var fall = ThreeDGeometry.AdvancePlayerFall(_firstPersonFallVelocity, seconds,ThreeDGeometry.PlayerGravityScale(_world));
            fallingDistance = fall.Distance;
            _firstPersonFallVelocity = fall.Velocity;
        }
        else _firstPersonFallVelocity = 0;
        (_firstPersonEyeHeight, _firstPersonFlying) = ThreeDGeometry.FirstPersonFlightHeight(
            _firstPersonEyeHeight, ground, waterSurface, _firstPersonFlying,
            rising && !_firstPersonCrossing, _firstPersonCrossing && _firstPersonFlying,
            seconds, flightCeiling, FirstPersonEyeOffset, ceiling, boosted: running, fallingDistance: fallingDistance,
            flightSpeedScale:flightSpeed,controlledDescent:controlledDescent);
        if (!_firstPersonFlying)
        {
            if(previousHeight>landingHeight+.01f && _firstPersonFallVelocity>=12 && waterSurface is null)
                ShowPlayerFlightImpact(_firstPersonFallVelocity);
            _firstPersonFallVelocity = 0;
        }
        TryCrossShellCenter(previousHeight,rising);
        if (IsRing3D && rising && !_firstPersonCrossing && _firstPersonFlying &&
            ThreeDGeometry.RingFlightCrossing(_focus3D.X, _world.Width, previousHeight,
                _firstPersonEyeHeight) is { } oppositeX)
        {
            // Start from the current visual frame and turn around the axis to the new side.
            _ringCameraTurnStartOffset = PlayerCameraX3D - _focus3D.X - _world.Width / 2f;
            _ringCameraTurnRemaining = RingCameraTurnDuration;
            _focus3D.X = oppositeX;
            _firstPersonEyeHeight = flightCeiling;
            _firstPersonCrossing = true;
        }
        if(seconds>0)
        {
            var up=SurfaceUp3D(_focus3D.X,_focus3D.Y);
            var verticalSpeed=_firstPersonFlying
                ?rising && !_firstPersonCrossing?ThreeDGeometry.WorldFlightThrustSpeed(running,flightSpeed)
                    :controlledDescent?-ThreeDGeometry.WorldFlightThrustSpeed(running,flightSpeed):-_firstPersonFallVelocity
                :0;
            _worldLaunchVelocity=Framework(ThreeDGeometry.CaptureWorldLaunchVelocity(Numerics(_surfaceFlightFrameStart),
                Numerics(PlayerFlightHead3D()),Numerics(up),verticalSpeed,seconds,step.Length()/seconds));
            _worldLaunchVelocityReady=true;
        }
        CheckPlayerSystemHeight();
    }

    private bool AdvancePlayerHabitatFall(float seconds, bool rising, bool running,bool descending)
    {
        var outside = ThreeDGeometry.PlayerOutsideHabitat(_world, _focus3D.X, _focus3D.Y);
        if ((!IsPlanetoid3D || _world.IsShellWorld) && _firstPersonEyeHeight < -0.1f) _playerBelowWorld = true;
        if (!outside && !_playerBelowWorld) return false;
        _firstPersonUnderIce = false;
        _firstPersonFlying = true;
        var previousHeight=_firstPersonEyeHeight;
        if(_worldExteriorArrival)
        {
            _firstPersonFallVelocity=0;
            _firstPersonEyeHeight=ThreeDGeometry.AdvanceExteriorArrivalHeight(_firstPersonEyeHeight,
                rising,descending,seconds,running,ThreeDGeometry.WorldFlightSpeedScale(_worldFlightAcceleration));
            if(_firstPersonEyeHeight>=.2f)_worldExteriorArrival=false;
        }
        else if (rising && !(_world.IsShellWorld && _firstPersonCrossing))
        {
            _firstPersonFallVelocity = 0;
            _firstPersonEyeHeight = ThreeDGeometry.PlayerOpenAirHeight(_firstPersonEyeHeight, true, seconds, float.MaxValue, running,
                ThreeDGeometry.WorldFlightSpeedScale(_worldFlightAcceleration));
        }
        else if(descending && !rising)
        {
            _firstPersonFallVelocity=0;
            _firstPersonEyeHeight-=ThreeDGeometry.WorldFlightThrustSpeed(running,
                ThreeDGeometry.WorldFlightSpeedScale(_worldFlightAcceleration))*seconds;
        }
        else
        {
            var fall = ThreeDGeometry.AdvancePlayerFall(_firstPersonFallVelocity, seconds,ThreeDGeometry.PlayerGravityScale(_world));
            _firstPersonFallVelocity = fall.Velocity;
            _firstPersonEyeHeight -= _world.IsShellWorld && rising && _firstPersonCrossing?6*seconds:fall.Distance;
        }
        TryCrossShellCenter(previousHeight,rising);
        // Only rising well into the underside restores the player above it.
        // Passing beneath a tile or a petal never snaps them onto its surface.
        if (_playerBelowWorld && !outside && rising && _firstPersonEyeHeight >= 0.2f)
        {
            _playerBelowWorld = false;
            _firstPersonEyeHeight = InitialFirstPersonEyeHeight(_focus3D);
            return true;
        }
        CheckPlayerSystemHeight();
        return true;
    }

    private void CheckPlayerSystemHeight()
    {
        if (ThreeDGeometry.PlayerLeavesCylinder(_world,_focus3D.Y,_firstPersonEyeHeight) ||
            PlayerWorldHeight <= ThreeDGeometry.PlayerSystemFallHeight || PlayerWorldHeight >= ThreeDGeometry.PlayerSystemFlightHeight - 0.001f)
        {
            if(IsWalkingCamera)BeginSystemFlight();
            else OpenSystemView();
        }
    }

    private (Matrix View, Matrix Projection) FirstPersonMatrices3D()
    {
        var eye = PlayerCameraPosition3D();
        var (east, up, south) = SurfaceFrame3D(PlayerCameraX3D, _focus3D.Y);
        var forward = CameraLookDirection3D(east, up, south);
        var cameraUp = east * (-MathF.Sin(_yaw3D) * MathF.Sin(_pitch3D)) + up * MathF.Cos(_pitch3D) -
            south * (MathF.Cos(_yaw3D) * MathF.Sin(_pitch3D));
        var far = _world.IsShellWorld?PlanetoidGeometry.Radius(_world.Width)*2.2f+32:IsRing3D ? Math.Max(396, RingGeometry.Radius(_world.Width) * 2.2f)
            : FirstPersonRenderDistance;
        if(_world.FloatingPlatforms is not null)far=Math.Max(far,Math.Max(_world.Width,_world.Height)*2);
        if (Math.Abs(_firstPersonEyeHeight) > 32)
            far = Math.Max(far, Math.Abs(_firstPersonEyeHeight) + SystemWorldSphere().Radius * 2 + 32);
        var chaseOffset = _playerView is PlayerView.ThirdPerson ? _thirdPersonDistance : 0f;
        if (IsPlanetoid3D)
            chaseOffset += Math.Max(0, _firstPersonEyeHeight - 14f);
        var playerView=Matrix.CreateLookAt(eye,eye+forward,cameraUp);
        if(_world.IsShellWorld && _shellCameraTurnRemaining>0)
        {
            var amount=MathHelper.SmoothStep(0,1,1-_shellCameraTurnRemaining/RingCameraTurnDuration);
            var targetCamera=Matrix.Invert(playerView);
            var rotation=Quaternion.Slerp(Quaternion.CreateFromRotationMatrix(_shellCameraTurnStart),Quaternion.CreateFromRotationMatrix(targetCamera),amount);
            var blendedEye=Vector3.Lerp(_shellCameraTurnStart.Translation,targetCamera.Translation,amount);
            playerView=Matrix.CreateLookAt(blendedEye,blendedEye+Vector3.Transform(Vector3.Forward,rotation),Vector3.Transform(Vector3.Up,rotation));
        }
        return (playerView,
            Matrix.CreatePerspectiveFieldOfView(ViewFieldOfView3D, Viewport3D().AspectRatio, 0.03f,
                RenderDistance3D(far, chaseOffset)));
    }

    private void DrawFirstPersonUnderwaterTint()
    {
        if (_playerBelowWorld || ThreeDGeometry.PlayerOutsideHabitat(_world, _focus3D.X, _focus3D.Y)) return;
        if (MapViewActive || !IsWalkingCamera || _spriteBatch is null || _pixel is null) return;
        var eye = PlayerCameraPosition3D();
        var localEye = LocalPoint3D(eye);
        var tile = MapTile3D((int)MathF.Floor(localEye.X), (int)MathF.Floor(localEye.Z));
        var elevation = WaterElevation3D(tile);
        var opacity = ThreeDGeometry.UnderwaterTintOpacity(localEye.Y,
            elevation is { } water ? ThreeDGeometry.ColumnHeight(water) : null);
        if (opacity <= 0) return;
        // Tint the world view, including underwater objects; draw the interface afterward.
        _spriteBatch.Draw(_pixel, new Rectangle(0, 0, GraphicsDevice.Viewport.Width, MapViewportHeight),
            new Color(20, 85, 125) * opacity);
    }

    private void DrawFirstPersonCrosshair()
    {
        if (!IsWalkingCamera || _setupMenuOpen || _controlsWindowOpen ||
            _capturingScreenShot || CurrentTool is WorldTool.ScreenShot) return;
        var x = GraphicsDevice.Viewport.Width / 2;
        var y = MapViewportHeight / 2;
        _spriteBatch!.Draw(_pixel, new Rectangle(x - 4, y, 9, 1), Color.White * 0.8f);
        _spriteBatch.Draw(_pixel, new Rectangle(x, y - 4, 1, 9), Color.White * 0.8f);
    }
}
