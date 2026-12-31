using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private int _viewZoomStep3D;
    private void HandleWalkingWheelZoom(int wheel)
    {
        if(wheel==0 || !IsWalkingCamera)return;
        if(_playerView is PlayerView.FirstPerson && wheel<0)
        {
            _thirdPersonDistance=Math.Clamp(MinimumThirdPersonDistance*MathF.Pow(.85f,Math.Clamp(wheel/120f,-20,20)),
                MinimumThirdPersonDistance,MaximumThirdPersonDistance);
            SetViewZoom3D(0);TogglePlayerPerspective();return;
        }
        if(_playerView is PlayerView.ThirdPerson)
        {
            _thirdPersonDistance=Math.Clamp(_thirdPersonDistance*MathF.Pow(.85f,Math.Clamp(wheel/120f,-20,20)),
                MinimumThirdPersonDistance,MaximumThirdPersonDistance);
            if(wheel>0 && _thirdPersonDistance<=MinimumThirdPersonDistance+.00001f)
            {SetViewZoom3D(0);TogglePlayerPerspective();}
            return;
        }
    }
    private float ViewMouseSensitivityScale3D => 1f / (1 << _viewZoomStep3D);
    private SoundEffect? _zoomInSound;
    private SoundEffect? _zoomOutSound;

    private float ViewFieldOfView3D => !_view3D && !_systemFlightActive && !_galaxyFlightActive
        ? MathHelper.PiOver4
        : 2 * MathF.Atan(MathF.Tan(MathHelper.PiOver4 / 2) / (1 << _viewZoomStep3D));

    private void CycleViewZoom3D()
    {
        if (!_view3D && !_systemFlightActive && !_galaxyFlightActive) return;
        SetViewZoom3D((_viewZoomStep3D + 1) % 3);
    }

    private void SetViewZoom3D(int step)
    {
        if (step == _viewZoomStep3D) return;
        var sound = step < _viewZoomStep3D ? _zoomOutSound : _zoomInSound;
        _viewZoomStep3D = step;
        try
        {
            sound?.Play(0.65f, 0, 0);
        }
        catch (NoAudioHardwareException)
        {
            // Zoom remains available on machines without an audio device.
        }
    }

    private void LoadZoomSounds()
    {
        try
        {
            using var zoomIn = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Content", "Sounds", "zoom-in.wav"));
            _zoomInSound = SoundEffect.FromStream(zoomIn);
            using var zoomOut = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Content", "Sounds", "zoom-out.wav"));
            _zoomOutSound = SoundEffect.FromStream(zoomOut);
        }
        catch (NoAudioHardwareException)
        {
            _zoomInSound?.Dispose();
            _zoomInSound = null;
            _zoomOutSound = null;
        }
    }
}
