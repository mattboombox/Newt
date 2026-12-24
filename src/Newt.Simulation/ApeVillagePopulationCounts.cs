namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    public int GetApeVillageUnemployedCount(GridPosition village)
    {
        if (!Contains(village)) return 0;
        var home = GetIndex(village);
        return GetVillageResidents(home).Count(pair =>
            _critterIndicesById.TryGetValue(pair.Key, out var index) && IsUnemployedResidentApe(index));
    }

    private readonly Dictionary<int, (int Residents, int Sustaining, int Dogs)> _apePopulationCounts = [];
    private readonly Dictionary<int, (int Home, CritterSpecies Species)> _apePopulationMembers = [];
    private long _apePopulationCountsTick = -1;
    private int _apePopulationHomeCount = -1;

    private readonly Dictionary<int, List<KeyValuePair<int, int>>> _villageResidents = [];
    private long _villageResidentsTick = -1;
    private int _villageResidentsHomeCount = -1;

    private IReadOnlyList<KeyValuePair<int, int>> GetVillageResidents(int village)
    {
        if (_villageResidentsTick != Tick || _villageResidentsHomeCount != _apeVillageHomes.Count)
        {
            // Replace the lists: recruitment may change homes while enumerating an old roster.
            _villageResidents.Clear();
            foreach (var pair in _apeVillageHomes)
            {
                if (!_villageResidents.TryGetValue(pair.Value, out var residents))
                    _villageResidents[pair.Value] = residents = [];
                residents.Add(pair);
            }
            _villageResidentsTick = Tick;
            _villageResidentsHomeCount = _apeVillageHomes.Count;
        }
        return _villageResidents.TryGetValue(village, out var result) ? result : Array.Empty<KeyValuePair<int, int>>();
    }

    private (int Residents, int Sustaining, int Dogs) GetCachedApePopulation(int village)
    {
        if (_apePopulationCountsTick != Tick || _apePopulationHomeCount != _apeVillageHomes.Count)
        {
            _apePopulationCounts.Clear();
            _apePopulationMembers.Clear();
            foreach (var (id, home) in _apeVillageHomes)
                if (_critterIndicesById.TryGetValue(id, out var index))
                    AddPopulationMember(id, home, _species[index]);
            _apePopulationCountsTick = Tick;
            _apePopulationHomeCount = _apeVillageHomes.Count;
        }
        return _apePopulationCounts.GetValueOrDefault(village);
    }

    private static (int Residents, int Sustaining) PopulationContribution(CritterSpecies species) =>
        (species is CritterSpecies.Dog ? 0 : 1,
            species is CritterSpecies.Dog or CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor ? 0 : 1);

    private void AddPopulationMember(int id, int home, CritterSpecies species)
    {
        var current = _apePopulationCounts.GetValueOrDefault(home);
        var contribution = PopulationContribution(species);
        _apePopulationCounts[home] = (current.Residents + contribution.Residents, current.Sustaining + contribution.Sustaining,
            current.Dogs + (species is CritterSpecies.Dog ? 1 : 0));
        _apePopulationMembers[id] = (home, species);
    }

    private void RefreshApePopulationMember(int id)
    {
        RefreshBarbarianCatalogMember(id);
        if (_apePopulationCountsTick != Tick) return;
        if (_apePopulationMembers.Remove(id, out var old))
        {
            var current = _apePopulationCounts.GetValueOrDefault(old.Home);
            var contribution = PopulationContribution(old.Species);
            _apePopulationCounts[old.Home] = (current.Residents - contribution.Residents, current.Sustaining - contribution.Sustaining,
                current.Dogs - (old.Species is CritterSpecies.Dog ? 1 : 0));
        }
        if (_apeVillageHomes.TryGetValue(id, out var home) && _critterIndicesById.TryGetValue(id, out var index))
            AddPopulationMember(id, home, _species[index]);
        _apePopulationHomeCount = _apeVillageHomes.Count;
    }

    private void SetApeVillageHome(int id, int home)
    {
        _villageResidentsTick = -1;
        _constructionRosterTick = -1;
        if (!CanJoinApeVillage(id, home)) return;
        var previousHome = _apeVillageHomes.GetValueOrDefault(id, -1);
        if (_apePopulationHomeCount != _apeVillageHomes.Count) _apePopulationCountsTick = -1;
        _apeVillageHomes[id] = home;
        if(_barbarianVillageTiles.Contains(home) && _critterIndicesById.TryGetValue(id,out var appearanceIndex))RegisterAlbinoApe(new(id),_species[appearanceIndex]);
        RefreshApePopulationMember(id);
        EnsureApeShantyHousing(home);
        if (previousHome >= 0 && previousHome != home &&
            (_apeVillageCultureChoicesCompleted.Contains(previousHome) || _apeVillageCultureChoices.ContainsKey(previousHome)) &&
            GetApeVillageResidentCountByTile(previousHome) < ApeCulturePopulationThreshold)
        {
            _apeVillageCultureChoices.Remove(previousHome);
            _apeVillageCultureChoicesCompleted.Remove(previousHome);
        }
    }

    private bool RemoveApeVillageHome(int id, out int home)
    {
        _villageResidentsTick = -1;
        _constructionRosterTick = -1;
        if (_apePopulationHomeCount != _apeVillageHomes.Count) _apePopulationCountsTick = -1;
        if (!_apeVillageHomes.Remove(id, out home)) return false;
        RefreshApePopulationMember(id);
        if ((_apeVillageCultureChoicesCompleted.Contains(home) || _apeVillageCultureChoices.ContainsKey(home)) &&
            GetApeVillageResidentCountByTile(home) < ApeCulturePopulationThreshold)
        {
            _apeVillageCultureChoices.Remove(home);
            _apeVillageCultureChoicesCompleted.Remove(home);
        }
        return true;
    }

    private bool RemoveApeVillageHome(int id) => RemoveApeVillageHome(id, out _);
}
