namespace Newt.Game;

internal sealed class InactivityAutoSpeed
{
    internal const double TimeoutSeconds=120;
    private double _idleSeconds;
    internal bool Advance(double seconds,bool eligible,bool hasInput)
    {
        if(!eligible || hasInput){_idleSeconds=0;return false;}
        if(!double.IsFinite(seconds) || seconds<=0)return false;
        _idleSeconds=Math.Min(TimeoutSeconds,_idleSeconds+seconds);
        return _idleSeconds>=TimeoutSeconds;
    }
}
