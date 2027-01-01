using Microsoft.Xna.Framework.Audio;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private SoundEffect? _impactSound;
    private double _nextImpactSound;
    private void PlayImpactSound(float volume=.65f)
    {
        // Bound simultaneous explosions during wars and fragment showers.
        var now=System.Diagnostics.Stopwatch.GetTimestamp()/(double)System.Diagnostics.Stopwatch.Frequency;
        if(now<_nextImpactSound)return;
        _nextImpactSound=now+.08;
        try { _impactSound?.Play(Math.Clamp(volume,0,1),0,0); }
        catch(NoAudioHardwareException) { }
    }
}
