using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private static readonly (int Width, int Height)[] ScreenShotResolutions =
    [
        (1280, 720), (1920, 1080), (2560, 1440), (3840, 1240),
        (3840, 2160), (5120, 2880), (7680, 4320),
    ];
    private int _screenShotResolutionIndex = 3;
    private bool _screenShotRequested, _capturingScreenShot;
    private string _screenShotStatus = "L save PNG; R / +/- size";
    private string? _lastScreenShotPath;

    private string ScreenShotHint
    {
        get
        {
            var size = ScreenShotResolutions[_screenShotResolutionIndex];
            return $"{size.Width} x {size.Height}";
        }
    }

    private void ChangeScreenShotResolution(int change)
    {
        _screenShotResolutionIndex = Math.Clamp(_screenShotResolutionIndex + change, 0, ScreenShotResolutions.Length - 1);
        _screenShotStatus = "L save PNG; R / +/- size";
    }

    private void RequestScreenShot()
    {
        // Match H's clean, full-window view; H brings the HUD back afterward.
        _hudHidden = true;
        _toolMenuOpen = false;
        _viewMenuOpen = false;
        _screenShotRequested = true;
    }

    private void CaptureScreenShot(GameTime gameTime)
    {
        _screenShotRequested = false;
        _lastScreenShotPath = null;
        var size = ScreenShotResolutions[_screenShotResolutionIndex];
        var renderTargets = GraphicsDevice.GetRenderTargets();
        var viewport = GraphicsDevice.Viewport;
        var cameraX = _cameraX;
        var cameraY = _cameraY;
        var centerX = _cameraX + (viewport.Width / 2f - MapOffsetX) / TileSize;
        var centerY = _cameraY + (MapViewportHeight / 2f - MapOffsetY) / TileSize;
        try
        {
            using var target = new RenderTarget2D(GraphicsDevice, size.Width, size.Height, false,
                SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _capturingScreenShot = true;
            _hudHidden = true;
            GraphicsDevice.SetRenderTarget(target);
            GraphicsDevice.Viewport = new Viewport(0, 0, size.Width, size.Height);
            if (!_view3D)
            {
                _cameraX = ConstrainCameraX((int)MathF.Round(centerX - (size.Width / 2f - MapBaseOffsetX) / TileSize));
                _cameraY = ConstrainCameraY((int)MathF.Round(centerY - (size.Height / 2f - MapBaseOffsetY) / TileSize));
            }
            DrawFrame(gameTime);
            // Unbind before readback. The PNG contains rendered world pixels only.
            GraphicsDevice.SetRenderTargets(renderTargets);
            GraphicsDevice.Viewport = viewport;
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desktop)) desktop = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            var directory = Path.Combine(desktop, "Newt Screenshots");
            Directory.CreateDirectory(directory);
            var stem = $"Newt-{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}-{size.Width}x{size.Height}";
            var path = Path.Combine(directory, stem + ".png");
            for (var suffix = 2; File.Exists(path); suffix++) path = Path.Combine(directory, $"{stem}-{suffix}.png");
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
                target.SaveAsPng(stream, size.Width, size.Height);
            _lastScreenShotPath = path;
            _screenShotStatus = $"Saved {size.Width} x {size.Height}; H: HUD";
            Window.Title = $"Newt - Saved {Path.GetFileName(path)}";
        }
        catch (Exception error)
        {
            _screenShotStatus = "Capture failed: " + error.Message;
            Window.Title = "Newt - " + _screenShotStatus;
            _hudHidden = false;
            System.Diagnostics.Debug.WriteLine(error);
        }
        finally
        {
            GraphicsDevice.SetRenderTargets(renderTargets);
            GraphicsDevice.Viewport = viewport;
            _cameraX = cameraX;
            _cameraY = cameraY;
            _capturingScreenShot = false;
        }
    }
}
