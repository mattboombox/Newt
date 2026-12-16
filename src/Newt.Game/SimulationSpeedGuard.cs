namespace Newt.Game;

/// <summary>Finds a sustainable simulation rate from measured work and frame pressure.</summary>
internal sealed class SimulationSpeedGuard
{
    internal static readonly double[] Rates = [0.25, 0.5, 1, 2, 4, 8, 16, 32];
    internal const double MaximumRate = 32;
    private const double SampleSeconds = 1, RecoverySeconds = 2, CpuFraction = 0.7;
    private int _selectedIndex = 2;
    private bool _enabled = true;
    private double _windowSeconds, _simulationSeconds, _slowSeconds, _healthySeconds, _tickSeconds;
    private int _ticks, _frames, _budgetOverruns;
    private bool _budgetLimited;

    internal bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Reset();
        }
    }

    internal bool AutomaticallyReduced => Enabled && Rates[_selectedIndex] < MaximumRate;
    internal double GetRate(double manualRate, int critterCount = int.MaxValue) => Enabled
        ? Math.Min(Rates[_selectedIndex], critterCount == 0 ? 1 : MaximumRate)
        : manualRate;

    internal static double UpdateBudgetSeconds(double targetFrameSeconds) =>
        Math.Clamp(targetFrameSeconds, 0.004, 0.025);

    internal void ObserveFrame(double wallSeconds, double simulationSeconds, int completedTicks,
        double simulationStepSeconds, bool budgetLimited = false, bool runningSlowly = false,
        double targetFrameSeconds = 1d / 60)
    {
        if (!Enabled || !double.IsFinite(wallSeconds) || wallSeconds <= 0 ||
            !double.IsFinite(simulationSeconds) || simulationSeconds < 0 || completedTicks < 0 ||
            !double.IsFinite(simulationStepSeconds) || simulationStepSeconds <= 0 ||
            !double.IsFinite(targetFrameSeconds) || targetFrameSeconds <= 0) return;
        // Long suspensions/loading gaps are not representative of steady performance.
        if (wallSeconds > 0.5) { ClearWindow(); _healthySeconds = 0; return; }
        _windowSeconds += wallSeconds;
        _simulationSeconds += simulationSeconds;
        _ticks += completedTicks;
        _frames++;
        if (runningSlowly) _slowSeconds += wallSeconds;
        _budgetLimited |= budgetLimited;
        if (budgetLimited)
        {
            _healthySeconds = 0;
            if (++_budgetOverruns >= 3)
            {
                _selectedIndex = Math.Max(0, _selectedIndex - 1);
                _budgetOverruns = 0;
            }
        }
        if (_windowSeconds < SampleSeconds) return;
        if (_ticks > 0)
        {
            var measured = _simulationSeconds / _ticks;
            _tickSeconds = _tickSeconds > 0 ? (_tickSeconds + measured) * 0.5 : measured;
        }
        if (_tickSeconds <= 0) { ClearWindow(); return; }
        var capacity = CpuFraction * simulationStepSeconds / _tickSeconds;
        var desired = 0;
        while (desired + 1 < Rates.Length && Rates[desired + 1] <= capacity) desired++;
        var averageFrameSeconds = _windowSeconds / _frames;
        var pressured = _slowSeconds / _windowSeconds > 0.6 && averageFrameSeconds > targetFrameSeconds * 2 ||
            averageFrameSeconds > targetFrameSeconds * 2.25;
        // Rendering alone can miss the frame target. Stop probing upward then,
        // but only cut speed for frame pressure when simulation is significant.
        if (pressured && _simulationSeconds / _windowSeconds >= 0.1)
            desired = Math.Min(desired, Math.Max(0, _selectedIndex - 1));
        if (desired < _selectedIndex)
        {
            _selectedIndex = desired;
            _healthySeconds = 0;
        }
        else if (!pressured && !_budgetLimited && _selectedIndex + 1 < Rates.Length &&
            capacity >= Rates[_selectedIndex + 1] * 1.05)
        {
            _healthySeconds += _windowSeconds;
            if (_healthySeconds >= RecoverySeconds)
            {
                _selectedIndex++;
                _healthySeconds = 0;
            }
        }
        else _healthySeconds = 0;
        ClearWindow();
    }

    private void ClearWindow()
    {
        _windowSeconds = _simulationSeconds = _slowSeconds = 0;
        _ticks = _frames = 0;
        _budgetOverruns = 0;
        _budgetLimited = false;
    }

    internal void Reset()
    {
        _selectedIndex = 2;
        _tickSeconds = _healthySeconds = 0;
        ClearWindow();
    }
}
