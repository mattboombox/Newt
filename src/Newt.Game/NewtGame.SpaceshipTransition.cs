using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private const float SpaceshipFadeSeconds=.7f;
    private float _spaceshipFadeAge=SpaceshipFadeSeconds;
    private bool _spaceshipCapturePending;
    private bool _spaceshipDepartureWasGalaxy;
    private bool _spaceshipDepartureWasWorld;
    private int _spaceshipDepartureSystemId;
    private RenderTarget2D? _spaceshipDepartureFrame,_spaceshipDestinationFrame;
    private Vector3 _spaceshipDeparturePosition,_spaceshipDepartureVelocity,_spaceshipDepartureForward,_spaceshipDepartureUp;
    private PlayerView _spaceshipDepartureView;
    private float _spaceshipDepartureChase;
    private int _spaceshipDepartureZoom;

    private void BeginSpaceshipCrossfade(bool fromGalaxy=false,bool fromWorld=false)
    {
        CancelSpaceshipCrossfade();
        _spaceshipDepartureWasGalaxy=fromGalaxy;_spaceshipDepartureSystemId=_currentGalaxySystem;
        _spaceshipDepartureWasWorld=fromWorld;
        _spaceshipDeparturePosition=_systemFlightPosition;_spaceshipDepartureVelocity=_systemFlightVelocity;
        _spaceshipDepartureForward=_systemFlightForward;_spaceshipDepartureUp=_systemFlightUp;
        _spaceshipDepartureView=_playerView;_spaceshipDepartureChase=_thirdPersonDistance;
        _spaceshipDepartureZoom=_viewZoomStep3D;
        _spaceshipCapturePending=true;_spaceshipFadeAge=0;
    }
    private void CancelSpaceshipCrossfade()
    {
        _spaceshipCapturePending=false;_spaceshipFadeAge=SpaceshipFadeSeconds;
        _spaceshipDepartureWasGalaxy=false;
        _spaceshipDepartureWasWorld=false;
        _spaceshipDepartureFrame?.Dispose();_spaceshipDepartureFrame=null;
        _spaceshipDestinationFrame?.Dispose();_spaceshipDestinationFrame=null;
    }
    private void CaptureSpaceshipDeparture()
    {
        var targets=GraphicsDevice.GetRenderTargets();var viewport=GraphicsDevice.Viewport;
        var state=(_systemFlightPosition,_systemFlightVelocity,_systemFlightForward,_systemFlightUp,
            _playerView,_thirdPersonDistance,_viewZoomStep3D,_systemFlightActive,_galaxyFlightActive,_galaxyViewOpen,_systemViewOpen,_currentGalaxySystem);
        _spaceshipDepartureFrame?.Dispose();
        _spaceshipDepartureFrame=new RenderTarget2D(GraphicsDevice,viewport.Width,viewport.Height,false,
            SurfaceFormat.Color,DepthFormat.Depth24Stencil8);
        try
        {
            _systemFlightPosition=_spaceshipDeparturePosition;_systemFlightVelocity=_spaceshipDepartureVelocity;
            _systemFlightForward=_spaceshipDepartureForward;_systemFlightUp=_spaceshipDepartureUp;
            _playerView=_spaceshipDepartureView;_thirdPersonDistance=_spaceshipDepartureChase;_viewZoomStep3D=_spaceshipDepartureZoom;
            _systemFlightActive=!_spaceshipDepartureWasGalaxy && !_spaceshipDepartureWasWorld;
            _galaxyFlightActive=_galaxyViewOpen=_spaceshipDepartureWasGalaxy;
            if(_spaceshipDepartureWasWorld)_systemViewOpen=false;
            _currentGalaxySystem=_spaceshipDepartureSystemId;
            GraphicsDevice.SetRenderTarget(_spaceshipDepartureFrame);
            if(_spaceshipDepartureWasWorld)DrawFrame(new GameTime());
            else if(_spaceshipDepartureWasGalaxy)DrawGalaxyFlightScene();else DrawSystemFlightScene(new GameTime());
        }
        finally
        {
            (_systemFlightPosition,_systemFlightVelocity,_systemFlightForward,_systemFlightUp,
                _playerView,_thirdPersonDistance,_viewZoomStep3D,_systemFlightActive,_galaxyFlightActive,_galaxyViewOpen,_systemViewOpen,_currentGalaxySystem)=state;
            GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;
        }
        _spaceshipCapturePending=false;
    }
    private void DrawSpaceshipTransition(GameTime time,bool toGalaxy)
    {
        if(_spaceshipCapturePending)CaptureSpaceshipDeparture();
        if(_spaceshipFadeAge>=SpaceshipFadeSeconds || _spaceshipDepartureFrame is null)
        {
            CancelSpaceshipCrossfade();DrawDestination();return;
        }
        var viewport=GraphicsDevice.Viewport;var targets=GraphicsDevice.GetRenderTargets();
        if(_spaceshipDestinationFrame is null || _spaceshipDestinationFrame.Width!=viewport.Width || _spaceshipDestinationFrame.Height!=viewport.Height)
        {
            _spaceshipDestinationFrame?.Dispose();
            _spaceshipDestinationFrame=new RenderTarget2D(GraphicsDevice,viewport.Width,viewport.Height,false,
                SurfaceFormat.Color,DepthFormat.Depth24Stencil8);
        }
        try
        {
            GraphicsDevice.SetRenderTarget(_spaceshipDestinationFrame);DrawDestination();
        }
        finally{GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;}
        GraphicsDevice.Clear(Color.Black);
        var amount=MathHelper.SmoothStep(0,1,Math.Clamp(_spaceshipFadeAge/SpaceshipFadeSeconds,0,1));
        _spriteBatch!.Begin(blendState:BlendState.AlphaBlend,samplerState:SamplerState.PointClamp);
        _spriteBatch.Draw(_spaceshipDepartureFrame,viewport.Bounds,Color.White);
        // Both captures have opaque black backgrounds. Standard alpha blending
        // therefore fades the old scene out by exactly the new scene's weight.
        _spriteBatch.Draw(_spaceshipDestinationFrame,viewport.Bounds,Color.White*amount);
        _spriteBatch.End();
        void DrawDestination(){if(toGalaxy)DrawGalaxyFlightScene();else DrawSystemFlightScene(time);}
    }
}
