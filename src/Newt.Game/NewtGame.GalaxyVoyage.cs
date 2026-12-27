using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private enum GalaxyVoyagePhase { None, PlanetToSystem, SystemToGalaxy, Crossing, LoadingDestination, GalaxyToSystem }
    private GalaxyVoyagePhase _galaxyVoyagePhase;
    private bool GalaxyVoyageActive => _galaxyVoyagePhase is not GalaxyVoyagePhase.None;
    private float NeighborVoyageOpacity => _galaxyVoyagePhase switch
    {
        GalaxyVoyagePhase.SystemToGalaxy => 1-VoyageEase(_galaxyVoyageAge/0.12f),
        GalaxyVoyagePhase.Crossing or GalaxyVoyagePhase.LoadingDestination => 0,
        GalaxyVoyagePhase.GalaxyToSystem => VoyageEase((_galaxyVoyageAge/_galaxyVoyageArrivalDuration-0.65f)/0.25f),
        _ => 1
    };
    private float _galaxyVoyageAge;
    private bool _galaxyVoyageExitOnly;
    private int _galaxyVoyageSource, _galaxyVoyageDestination;
    private Vector3 _galaxyVoyageDepartureFocus;
    private float _galaxyVoyageDepartureZoom;
    private float _galaxyVoyageArrivalDuration=SystemSceneGeometry.CameraTravelSeconds,_galaxyVoyageArrivalZoom=0.9f,_galaxyVoyageArrivalEndZoom=0.35f;
    private Vector3 _galaxyVoyageArrivalFocus;
    private RenderTarget2D? _galaxyVoyageSystemFrame, _galaxyVoyageGalaxyFrame;

    private void BeginGalaxyVoyage(int destination)
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        if(GalaxyVoyageActive || _systemGenerationSteps is not null || destination==_currentGalaxySystem)return;
        EnsureGalaxy();_galaxyVoyageExitOnly=false;
        _galaxyVoyageSource=_currentGalaxySystem;_galaxyVoyageDestination=destination;
        _galaxyVoyageArrivalDuration=SystemSceneGeometry.CameraTravelSeconds;_galaxyVoyageArrivalZoom=0.9f;_galaxyVoyageArrivalEndZoom=0.35f;
        _galaxyVoyageArrivalFocus=_galaxySystems![destination].Position;
        var leavingSystemView=_systemViewOpen;
        _systemCameraZoom=1;
        OpenSystemView();
        _galaxyVoyageDepartureFocus=_systemFocusCenter;
        _galaxyVoyageDepartureZoom=_systemCameraZoom;
        AlignGalaxyCameraToSystem();
        _galaxySelectedSystem=-1;
        _galaxyVoyagePhase=leavingSystemView?GalaxyVoyagePhase.SystemToGalaxy:GalaxyVoyagePhase.PlanetToSystem;_galaxyVoyageAge=0;
        _accumulator=TimeSpan.Zero;
    }

    private void BeginGalaxySystemZoom(int destination)
    {
        if(SettlementCommandActive)EndSettlementCommandMode();
        if(GalaxyVoyageActive || _systemGenerationSteps is not null)return;
        _galaxyVoyageSource=_currentGalaxySystem;_galaxyVoyageDestination=destination;
        _galaxyVoyageExitOnly=false;
        _galaxyVoyageArrivalDuration=SystemSceneGeometry.CameraTravelSeconds;_galaxyVoyageArrivalZoom=_galaxyZoom;
        _galaxyVoyageArrivalEndZoom=Math.Min(0.12f/GalaxyExtent,Math.Max(0.001f/GalaxyExtent,_galaxyZoom*0.4f));
        _galaxyVoyageArrivalFocus=_galaxyFocusCenter;
        _galaxyVoyagePhase=GalaxyVoyagePhase.LoadingDestination;_galaxyVoyageAge=0;
        OpenGalaxySystem(destination);
    }

    private void BeginSystemToGalaxyZoom()
    {
        if(GalaxyVoyageActive || _systemGenerationSteps is not null)return;
        EnsureGalaxy();StoreGalaxySystem();
        AlignGalaxyCameraToSystem();
        _galaxyVoyageSource=_galaxyVoyageDestination=_currentGalaxySystem;
        _galaxyVoyageDepartureFocus=_systemFocusCenter;_galaxyVoyageDepartureZoom=_systemCameraZoom;
        _galaxyVoyageExitOnly=true;_galaxyVoyageAge=0;_galaxyVoyagePhase=GalaxyVoyagePhase.SystemToGalaxy;
        _systemGalaxyWheelUnits=0;
    }

    private void ReleaseGalaxyVoyageFrames()
    {
        _galaxyVoyageSystemFrame?.Dispose();_galaxyVoyageSystemFrame=null;
        _galaxyVoyageGalaxyFrame?.Dispose();_galaxyVoyageGalaxyFrame=null;
    }

    private static float VoyageEase(float value) => MathHelper.SmoothStep(0,1,Math.Clamp(value,0,1));

    private void AdvanceGalaxyVoyage(float seconds)
    {
        if(!GalaxyVoyageActive)return;
        if(_galaxyVoyagePhase is GalaxyVoyagePhase.LoadingDestination)
        {
            if(_systemGenerationSteps is not null)return;
            _systemCameraZoom=9;_systemTransition=1;_systemOrbitLineFade=0;_systemFocusSlot=-1;_systemFocusCenter=Vector3.Zero;
            _galaxyVoyagePhase=GalaxyVoyagePhase.GalaxyToSystem;_galaxyVoyageAge=0;
            return;
        }
        _galaxyVoyageAge+=Math.Max(0,seconds);
        var duration=SystemSceneGeometry.CameraTravelSeconds;
        var progress=Math.Clamp(_galaxyVoyageAge/duration,0,1);var eased=VoyageEase(progress);
        var source=_galaxySystems![_galaxyVoyageSource].Position;
        var destination=_galaxySystems[_galaxyVoyageDestination].Position;
        switch(_galaxyVoyagePhase)
        {
            case GalaxyVoyagePhase.PlanetToSystem:
                _systemTransition=eased;_systemOrbitLineFade=VoyageEase((progress-0.8f)/0.2f);
                break;
            case GalaxyVoyagePhase.SystemToGalaxy:
                _systemOrbitLineFade=1-VoyageEase(progress/0.45f);
                _systemCameraZoom=MathHelper.Lerp(_galaxyVoyageDepartureZoom,9,eased);
                _systemFocusCenter=Vector3.Lerp(_galaxyVoyageDepartureFocus,Vector3.Zero,eased);
                _galaxyFocusCenter=source;
                _galaxyZoom=_galaxyVoyageExitOnly
                    ?MathHelper.Lerp(GalaxyDepartureZoom*0.4f,GalaxyDepartureZoom,eased)
                    :MathHelper.Lerp(0.5f,1.15f,eased);
                break;
            case GalaxyVoyagePhase.Crossing:
                _galaxyFocusCenter=Vector3.Lerp(source,destination,eased);
                _galaxyZoom=MathHelper.Lerp(1.15f,0.9f,eased);
                break;
            case GalaxyVoyagePhase.GalaxyToSystem:
                _galaxyFocusCenter=Vector3.Lerp(_galaxyVoyageArrivalFocus,destination,eased);
                _galaxyZoom=MathHelper.Lerp(_galaxyVoyageArrivalZoom,_galaxyVoyageArrivalEndZoom,eased);
                _systemOrbitLineFade=VoyageEase((progress-0.65f)/0.35f);
                _systemCameraZoom=MathHelper.Lerp(9,1,eased);
                break;
        }
        if(progress<1)return;
        _galaxyVoyageAge=0;
        switch(_galaxyVoyagePhase)
        {
            case GalaxyVoyagePhase.PlanetToSystem:
                _systemTransition=1;_galaxyVoyagePhase=GalaxyVoyagePhase.SystemToGalaxy;break;
            case GalaxyVoyagePhase.SystemToGalaxy:
                if(_galaxyVoyageExitOnly)
                {
                    _galaxyVoyageExitOnly=false;_galaxyVoyagePhase=GalaxyVoyagePhase.None;
                    OpenGalaxyView();_galaxyZoom=GalaxyDepartureZoom;_waitingForInputRelease=true;
                    ReleaseGalaxyVoyageFrames();
                }
                else {_galaxyViewOpen=true;_galaxyVoyagePhase=GalaxyVoyagePhase.Crossing;}
                break;
            case GalaxyVoyagePhase.Crossing:
                OpenGalaxySystem(_galaxyVoyageDestination);
                _galaxyVoyagePhase=GalaxyVoyagePhase.LoadingDestination;break;
            case GalaxyVoyagePhase.GalaxyToSystem:
                _systemViewOpen=true;_galaxyViewOpen=false;_systemCameraZoom=1;
                _galaxyVoyagePhase=GalaxyVoyagePhase.None;_waitingForInputRelease=true;
                ReleaseGalaxyVoyageFrames();
                break;
        }
    }

    private void DrawGalaxyVoyage(GameTime time)
    {
        switch(_galaxyVoyagePhase)
        {
            case GalaxyVoyagePhase.PlanetToSystem: DrawSystemView(time);break;
            case GalaxyVoyagePhase.Crossing:
            case GalaxyVoyagePhase.LoadingDestination: DrawGalaxyView();break;
            case GalaxyVoyagePhase.SystemToGalaxy:
                DrawGalaxyVoyageBlend(time,VoyageEase((_galaxyVoyageAge/SystemSceneGeometry.CameraTravelSeconds-0.5f)/0.5f));break;
            case GalaxyVoyagePhase.GalaxyToSystem:
                DrawGalaxyVoyageBlend(time,1-VoyageEase(_galaxyVoyageAge/_galaxyVoyageArrivalDuration/0.65f));break;
        }
        var title=_galaxyVoyagePhase switch
        {
            GalaxyVoyagePhase.PlanetToSystem=>"LEAVING WORLD",
            GalaxyVoyagePhase.SystemToGalaxy=>"LEAVING STAR SYSTEM",
            GalaxyVoyagePhase.Crossing=>"INTERSTELLAR VOYAGE",
            GalaxyVoyagePhase.LoadingDestination=>"APPROACHING DESTINATION",
            _=>"ENTERING STAR SYSTEM",
        };
        _spriteBatch!.Begin(samplerState:SamplerState.PointClamp);
        var bounds=new Rectangle((GraphicsDevice.Viewport.Width-320)/2,GraphicsDevice.Viewport.Height-74,320,58);
        DrawUiPanel(bounds);
        _spriteBatch.DrawString(_hudFont!,title,new Vector2(bounds.X+14,bounds.Y+10),UiAccent);
        _spriteBatch.DrawString(_hudFont!,(_galaxyVoyageSource==_galaxyVoyageDestination?$"System {_galaxyVoyageDestination+1}":$"System {_galaxyVoyageSource+1} > System {_galaxyVoyageDestination+1}"),new Vector2(bounds.X+14,bounds.Y+31),UiText);
        _spriteBatch.End();
    }

    private void DrawGalaxyVoyageBlend(GameTime time,float galaxyOpacity)
    {
        var viewport=GraphicsDevice.Viewport;var targets=GraphicsDevice.GetRenderTargets();var galaxyOpen=_galaxyViewOpen;
        if(_galaxyVoyageSystemFrame is null || _galaxyVoyageSystemFrame.Width!=viewport.Width || _galaxyVoyageSystemFrame.Height!=viewport.Height)
        {
            _galaxyVoyageSystemFrame?.Dispose();_galaxyVoyageGalaxyFrame?.Dispose();
            _galaxyVoyageSystemFrame=new(GraphicsDevice,viewport.Width,viewport.Height,false,SurfaceFormat.Color,DepthFormat.Depth24Stencil8);
            _galaxyVoyageGalaxyFrame=new(GraphicsDevice,viewport.Width,viewport.Height,false,SurfaceFormat.Color,DepthFormat.Depth24Stencil8);
        }
        try
        {
            _galaxyViewOpen=false;GraphicsDevice.SetRenderTarget(_galaxyVoyageSystemFrame);DrawSystemView(time);
            _galaxyViewOpen=true;GraphicsDevice.SetRenderTarget(_galaxyVoyageGalaxyFrame);DrawGalaxyView();
        }
        finally {_galaxyViewOpen=galaxyOpen;GraphicsDevice.SetRenderTargets(targets);GraphicsDevice.Viewport=viewport;}
        GraphicsDevice.Clear(Color.Black);
        _spriteBatch!.Begin(samplerState:SamplerState.LinearClamp);
        _spriteBatch.Draw(_galaxyVoyageSystemFrame,viewport.Bounds,Color.White);
        _spriteBatch.Draw(_galaxyVoyageGalaxyFrame!,viewport.Bounds,Color.White*galaxyOpacity);
        _spriteBatch.End();
    }
}
