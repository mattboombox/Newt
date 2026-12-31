using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private bool _systemGenerationVisitStarter;
    private PlayerView _systemGenerationPlayerView;
    private bool _systemGenerationCursorFree;
    private bool HandleWorldRegenerationShortcut(KeyboardState keyboard,double seconds)
    {
        if(SettlementCommandActive)
        {if(WasPressed(keyboard,Keys.N))_commandStatus="End Command before regenerating";return false;}
        if(!WasPressed(keyboard,Keys.N))return false;
        RegenerateVisitedGalaxyWorld();
        return true;
    }

    private IEnumerator<string>? _systemGenerationSteps;
    private int _systemGenerationStep;
    private string _systemGenerationLabel="";
    private bool _systemGenerationNeedsDraw,_systemGenerationFinished;
    private int SystemGenerationStageCount=>GenerationWorldCount*2+2;

    private void AdvanceSystemRegeneration()
    {
        if(_systemGenerationSteps is null || _systemGenerationNeedsDraw)return;
        if(_systemGenerationFinished)
        {
            _systemGenerationSteps.Dispose();_systemGenerationSteps=null;
            if (_galaxyGeneratingSystem)
            {
                _galaxyGeneratingSystem = false;
                FinishGalaxyArrival();
            }
            if (_galaxySystems is not null) StoreGalaxySystem();
            if (_galaxyRegenerating) { _galaxyRegenerating=false; OpenGalaxyView(); }
            _waitingForInputRelease=true;
            if(_systemFlightActive)_waitingForInputRelease=false;
            _lastPerformanceUpdateTimestamp=0;
            ResetSpeedGuard();
            return;
        }
        // Every stage gets a presented frame before its work starts. Catch-up
        // updates therefore cannot skip the progress screen between worlds.
        var more=_systemGenerationSteps.MoveNext();
        _systemGenerationStep=Math.Min(SystemGenerationStageCount,_systemGenerationStep+1);
        _systemGenerationFinished=!more;
        _systemGenerationLabel=more?_systemGenerationSteps.Current:"Ready";
        _systemGenerationNeedsDraw=true;
    }

    private void DrawSystemGenerationProgress(GameTime time)
    {
        if(_spriteBatch is null || _pixel is null || _hudFont is null)return;
        if(_galaxyFlightArrivalPending && _spaceshipDepartureWasGalaxy &&
            _spaceshipDepartureView is PlayerView.FirstPerson)
        {
            // Hold the departing sky while the destination is generated. The
            // crossfade starts only once its live system scene is ready.
            if(_spaceshipCapturePending)CaptureSpaceshipDeparture();
            GraphicsDevice.Clear(Color.Black);
            if(_spaceshipDepartureFrame is { } departure)
            {
                _spriteBatch.Begin(samplerState:SamplerState.PointClamp);
                _spriteBatch.Draw(departure,GraphicsDevice.Viewport.Bounds,Color.White);
                _spriteBatch.End();
            }
            _systemGenerationNeedsDraw=false;
            return;
        }
        // Draw the canonical overview while the active world is being replaced.
        // Completed worlds appear as their previews become available.
        var viewState=(_systemViewOpen,_systemTransition,_systemVisitingSlot,_systemActiveSlot,_systemCapturePending,_systemSkyFrameValid,_systemOrbitLineFade);
        try
        {
            _systemViewOpen=true;_systemTransition=1;_systemVisitingSlot=-1;
            _systemActiveSlot=-1;_systemCapturePending=false;_systemSkyFrameValid=false;_systemOrbitLineFade=1;
            if (_galaxyRegenerating || _galaxyVoyagePhase is GalaxyVoyagePhase.LoadingDestination) DrawGalaxyView();
            else DrawSystemView(time);
        }
        finally
        {
            (_systemViewOpen,_systemTransition,_systemVisitingSlot,_systemActiveSlot,_systemCapturePending,_systemSkyFrameValid,_systemOrbitLineFade)=viewState;
        }
        var width=Math.Min(500,GraphicsDevice.Viewport.Width-24);
        var panel=new Rectangle((GraphicsDevice.Viewport.Width-width)/2,Math.Max(12,GraphicsDevice.Viewport.Height-162),width,146);
        var progress=_systemGenerationStep/(float)SystemGenerationStageCount;
        _spriteBatch.Begin(samplerState:SamplerState.PointClamp);
        DrawUiPanel(panel);
        _spriteBatch.DrawString(_hudFont,(_galaxyRegenerating ? "GENERATING GALAXY" : "GENERATING SYSTEM"),new Vector2(panel.X+16,panel.Y+14),UiAccent);
        _spriteBatch.DrawString(_hudFont,_systemGenerationLabel,new Vector2(panel.X+16,panel.Y+46),UiText);
        var bar=new Rectangle(panel.X+16,panel.Y+80,panel.Width-32,18);
        _spriteBatch.Draw(_pixel,bar,UiMuted);
        _spriteBatch.Draw(_pixel,new Rectangle(bar.X+1,bar.Y+1,bar.Width-2,bar.Height-2),UiButton);
        var fill=(int)((bar.Width-2)*progress);
        if(fill>0)_spriteBatch.Draw(_pixel,new Rectangle(bar.X+1,bar.Y+1,fill,bar.Height-2),UiAccent);
        _spriteBatch.DrawString(_hudFont,$"{progress:P0}",new Vector2(panel.X+16,panel.Y+110),UiMuted);
        _spriteBatch.End();
        _systemGenerationNeedsDraw=false;
    }
}
