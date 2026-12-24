using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Input;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SoundEffect? _radiationClickSound;
    private double _radiationClickSeconds;
    private double _radiationClickIntervalScale=1;
    private readonly Random _radiationAudioRandom=new();

    private void LoadRadiationClickSound()
    {
        // A short, dry noise impulse, like a Geiger counter.
        const int sampleRate=22050;
        var samples=new byte[440*2];
        var random=new Random(731);
        for(var i=0;i<samples.Length/2;i++)
        {
            var envelope=Math.Exp(-i/42d);
            var sample=(short)((random.NextDouble()*2-1)*short.MaxValue*envelope*0.65);
            samples[i*2]=(byte)(sample&255);
            samples[i*2+1]=(byte)(sample>>8);
        }
        try { _radiationClickSound=new SoundEffect(samples,sampleRate,AudioChannels.Mono); }
        catch(NoAudioHardwareException) { }
    }

    private bool AdvanceRadiationClick(double seconds,int radiation)
    {
        if(radiation<=0) { _radiationClickSeconds=0;_radiationClickIntervalScale=1;return false; }
        var interval=_radiationClickIntervalScale/(0.5+Math.Clamp(radiation,0,100)*0.195);
        _radiationClickSeconds+=Math.Min(seconds,0.1);
        if(_radiationClickSeconds<interval)return false;
        // Never queue missed clicks after a slow frame or returning to the game.
        _radiationClickSeconds=0;
        _radiationClickIntervalScale=0.3+_radiationAudioRandom.NextDouble()*1.4;
        return true;
    }

    private void UpdateRadiationAudio(GameTime time)
    {
        var radiation=0;
        var mouse=Mouse.GetState();
        var overUi=mouse.Y>=MapViewportHeight || IsPointerOverMapViewChart(mouse) ||
            IsPointerOverWarCharts(mouse) ||
            (_toolMenuOpen && (ToolCategoryMenuBounds.Contains(mouse.Position) || ToolChoiceMenuBounds.Contains(mouse.Position))) ||
            IsPointerOverCritterpedia(mouse) ||
            (PopulationChartVisible && _populationUiBounds.Contains(mouse.Position)) ||
            (MarketHistoryVisible && _marketHistoryUiBounds.Contains(mouse.Position)) ||
            (WarHistoryVisible && _warHistoryUiBounds.Contains(mouse.Position)) ||
            (_controlsWindowOpen && _controlsUiBounds.Contains(mouse.Position)) ||
            (_viewMenuOpen && ViewMenuBounds.Contains(mouse.Position));
        if(IsActive && !_systemViewOpen && !_setupMenuOpen && !FoldingPlanetoid &&
            _mapView is MapView.Radiation && !overUi && ScreenToWorld(mouse.X,mouse.Y) is {} tile)
            radiation=_world.GetRadiation(tile);
        if(!AdvanceRadiationClick(time.ElapsedGameTime.TotalSeconds,radiation))return;
        var volume=0.26f+(float)_radiationAudioRandom.NextDouble()*0.16f;
        var pitch=-0.12f+(float)_radiationAudioRandom.NextDouble()*0.24f;
        try { _radiationClickSound?.Play(volume,pitch,0); }
        catch(NoAudioHardwareException) { }
    }
}
