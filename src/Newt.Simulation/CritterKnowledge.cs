namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    private readonly long[] _historicalCritterCounts = new long[Enum.GetValues<CritterSpecies>().Length];
    private readonly long[] _historicalSpeciesCounts = new long[Enum.GetValues<CritterSpecies>().Length];
    // A change of job or travel form must not count the same individual twice.
    private readonly Dictionary<int, ulong> _recordedCritterForms = [];

    public long GetHistoricalCritterCount(CritterSpecies species) => _historicalCritterCounts[(int)species];
    public long GetHistoricalSpeciesCount(CritterSpecies species) => _historicalSpeciesCounts[(int)CritterKinds.SpeciesOf(species)];
    public int GetBiologicalSpeciesCount(CritterSpecies species)
    {
        var count = 0;
        foreach (var form in CritterKinds.Members(species)) count += _speciesCounts[(int)form];
        return count;
    }

    private void RecordCritterExistence(CritterId id, CritterSpecies species)
    {
        var bit = 1UL << (int)species;
        var forms = _recordedCritterForms.GetValueOrDefault(id.Value);
        if ((forms & bit) != 0) return;
        var kind = CritterKinds.SpeciesOf(species);
        if ((forms & CritterKinds.Mask(kind)) == 0) _historicalSpeciesCounts[(int)kind]++;
        _recordedCritterForms[id.Value] = forms | bit;
        _historicalCritterCounts[(int)species]++;
    }

    public static double GetSpeciesMovementSeconds(CritterSpecies species) =>
        (double)GetMovementIntervalTicks(species) / TicksPerSecond;

    public static bool SpeciesCanEat(CritterSpecies predator, CritterSpecies prey) => CanEat(predator, prey);
}
