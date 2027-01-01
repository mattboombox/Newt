using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private AlphaTestEffect? _ghostEffect3D;
    private readonly Dictionary<string, Texture2D> _playerGhostSprites = new(StringComparer.OrdinalIgnoreCase);
    private Texture2D? _playerGhostSprite;
    private float _thirdPersonDistance = 4f;
    private const float MinimumThirdPersonDistance = 1f;
    private const float MaximumThirdPersonDistance = 40f;

    private void LoadRemainingPlayerGhostSprites()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "Content", "Sprites", "Critters");
        if (!Directory.Exists(directory)) return;
        foreach (var path in Directory.EnumerateFiles(directory, "*.png").Order(StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(path);
            if (name.StartsWith("sand-worm-", StringComparison.OrdinalIgnoreCase) ||
                _playerGhostSprites.ContainsKey(name)) continue;
            if (LoadCritterTexture(name) is { } sprite)
                _playerGhostSprites.Add(name, sprite);
        }
    }

    private void RandomizePlayerGhostSprite()
    {
        // Cosmetic randomness never advances the simulation RNG. Avoid an
        // immediate repeat when another loaded critter sprite is available.
        var choices = _playerGhostSprites.Values.Where(sprite => sprite != _playerGhostSprite).ToArray();
        if (choices.Length > 0)
            _playerGhostSprite = choices[Random.Shared.Next(choices.Length)];
    }

    private Vector3 PlayerCameraPosition3D()
    {
        var cameraX = PlayerCameraX3D;
        if (_playerView is not PlayerView.ThirdPerson)
            return KeepCameraAboveInnerFloor(WorldPoint3D(new Vector3(cameraX, _firstPersonEyeHeight, _focus3D.Y)));
        var (east, up, south) = SurfaceFrame3D(cameraX, _focus3D.Y);
        // The walker's eye eases up after a step. Keep the lower chase target
        // above the new ground/deck during that transition too.
        var targetHeight = _worldExteriorArrival?_firstPersonEyeHeight:Math.Max(_firstPersonEyeHeight - FirstPersonEyeOffset +
            SpriteScale3D * WalkingSpriteScale3D * 0.55f, WalkingSurfaceHeight(_focus3D) + 0.15f);
        var target = WorldPoint3D(new Vector3(cameraX, targetHeight, _focus3D.Y));
        return KeepCameraAboveInnerFloor(Framework(ThreeDGeometry.ThirdPersonCameraPosition(Numerics(target),
            Numerics(CameraLookDirection3D(east, up, south)), _thirdPersonDistance, point =>
            {
                var local = LocalPoint3D(Framework(point));
                var x = (int)MathF.Floor(local.X);
                var y = (int)MathF.Floor(local.Z);
                if (ThreeDGeometry.PlayerOutsideHabitat(_world, local.X, local.Z)) return false;
                if (((!IsPlanetoid3D && !IsRing3D) || _worldExteriorArrival) && local.Y < -0.1f) return false;
                var tile = MapTile3D(x, y);
                if(IsGasNavigationTile(tile))return local.Y<TileHeight3D(tile)+.15f;
                if (!ContainsTile3D(x, y))
                {
                    // Open Nexus airspace has no terrain to obstruct the chase camera.
                    return _world.Body != WorldBody.Nexus ||
                        !NexusLayout.ContainsAirspace(_world, new GridPosition(x, y));
                }
                if (ThreeDGeometry.PlayerUsesOpenAirMovement(_world, tile)) return false;
                const float clearance = 0.15f;
                if (InsideTunnel3D(local, clearance)) return false;
                if (local.Y < TileHeight3D(tile) + clearance) return true;
                // Water is transparent; ice and bridge decks obstruct the camera
                // on either side, including while the shared walker swims below.
                if (WaterElevation3D(tile) is not { } water) return false;
                var surface = ThreeDGeometry.ColumnHeight(water);
                return (IsIce3D(tile) || _world.HasRoadBridge(tile)) &&
                    Math.Abs(local.Y - surface) < clearance;
            })));
    }

    private Vector3 KeepCameraAboveInnerFloor(Vector3 point)
    {
        if((!IsRing3D && !_world.IsShellWorld && _world.Body is not WorldBody.Nexus) ||
            _worldExteriorArrival || _playerBelowWorld || _playerTunnelRoute.Length>0)return point;
        var local=LocalPoint3D(point);
        if(ThreeDGeometry.PlayerOutsideHabitat(_world,local.X,local.Z))return point;
        var tile=MapTile3D((int)MathF.Floor(local.X),(int)MathF.Floor(local.Z));
        if(!ContainsTile3D(tile.X,tile.Y) || ThreeDGeometry.PlayerUsesOpenAirMovement(_world,tile))return point;
        if(InsideTunnel3D(local,.15f))return point;
        var minimum=TileHeight3D(tile)+.15f;
        if(local.Y>=minimum)return point;
        local.Y=minimum;
        return WorldPoint3D(local,tile);
    }

    private Vector3 PlayerGhostCenter3D()
    {
        var feet = _worldExteriorArrival?_firstPersonEyeHeight:Math.Max(WalkingSurfaceHeight(_focus3D) + 0.025f,
            _firstPersonEyeHeight - FirstPersonEyeOffset + 0.025f);
        var cameraX = PlayerCameraX3D;
        var position = WorldPoint3D(new Vector3(cameraX, feet, _focus3D.Y));
        var halfSize = SpriteScale3D * WalkingSpriteScale3D * 0.5f;
        return position + SurfaceUp3D(cameraX, _focus3D.Y) * halfSize;
    }

    private void DrawPlayerGhost3D(Matrix view, Matrix projection)
    {
        if(CommandCritterWalkingCamera)return;
        if (_playerView is not PlayerView.ThirdPerson || _playerGhostSprite is not { } sprite) return;
        // This is visual camera state only: it never occupies a simulation tile
        // or participates in collision, hunger, combat, or critter movement.
        var camera = Matrix.Invert(view);
        var halfSize = SpriteScale3D * WalkingSpriteScale3D * 0.5f;
        var center = PlayerGhostCenter3D();
        var right = camera.Right * halfSize;
        var up = camera.Up * halfSize;
        // Fade when an obstruction pushes the chase camera into the avatar.
        var opacity = 0.72f * Math.Clamp(Vector3.Distance(camera.Translation, center) / 0.8f, 0, 1);
        var a = new VertexPositionColorTexture(center - right + up, Color.White, new Vector2(0, 0));
        var b = new VertexPositionColorTexture(center + right + up, Color.White, new Vector2(1, 0));
        var c = new VertexPositionColorTexture(center + right - up, Color.White, new Vector2(1, 1));
        var d = new VertexPositionColorTexture(center - right - up, Color.White, new Vector2(0, 1));
        VertexPositionColorTexture[] vertices = [a, b, c, a, c, d];
        _ghostEffect3D ??= new AlphaTestEffect(GraphicsDevice)
        {
            VertexColorEnabled = true,
            DiffuseColor = new Vector3(0.2f, 0.5f, 1f),
            AlphaFunction = CompareFunction.Greater,
            ReferenceAlpha = 0,
        };
        _ghostEffect3D.Texture = sprite;
        _ghostEffect3D.View = view;
        _ghostEffect3D.Projection = projection;
        _ghostEffect3D.Alpha = opacity;
        GraphicsDevice.BlendState = BlendState.NonPremultiplied;
        // Water/ice renders afterward and must respect visible ghost pixels in
        // front of it. Discard empty sprite texels before writing depth, keeping
        // the background transparent and allowing closer sheets to cover swimmers.
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
        foreach (var pass in _ghostEffect3D.CurrentTechnique.Passes)
        {
            pass.Apply();
            GraphicsDevice.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, 2);
        }
        GraphicsDevice.BlendState = BlendState.Opaque;
        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        DrawWorldFlightFlames(view,projection,center,halfSize);
    }
}
