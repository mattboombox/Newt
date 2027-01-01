namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public const int GenerationWarmupSeconds=5;

    /// <summary>Run a new world before displaying it, then finish its initial biome updates.</summary>
    public void WarmUpGeneration(Action<float>? progress=null)
    {
        var ticks=GenerationWarmupSeconds*TicksPerSecond;
        if(IsGasGiant){for(var tick=0;tick<ticks;tick++){AdvanceOneTick();progress?.Invoke((tick+1)/(float)ticks);}return;}
        var gradual=_gradualClimateBiomes;
        _gradualClimateBiomes=false;
        ClearClimateBiomeChanges();
        try
        {
            for(var tick=0;tick<ticks;tick++){AdvanceOneTick();progress?.Invoke((tick+1)/(float)ticks);}
            // River paths and their moisture have changed during the warm-up.
            // Finish the initial climate immediately; later edits still spread normally.
            _gradualClimateBiomes=false;
            ClearClimateBiomeChanges();
            ClimateSystem.RebuildMoistureAndBiomes(this);
            InitializeFullTileNutrition();
        }
        finally { _gradualClimateBiomes=gradual; }
    }
}
