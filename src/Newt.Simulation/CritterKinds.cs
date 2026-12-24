namespace Newt.Simulation;

/// <summary>Biological catalog entries shared by life stages and civilization jobs.</summary>
public static class CritterKinds
{
    public static CritterSpecies SpeciesOf(CritterSpecies species) => species switch
    {
        CritterSpecies.ApeSailor or CritterSpecies.ApeWarrior or CritterSpecies.ApeChieftain or
        CritterSpecies.ApeScholar or CritterSpecies.ApeFarmer or CritterSpecies.ApeLumberjack or
        CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor or CritterSpecies.ApeLudditePriest or
        CritterSpecies.ApeBomber or CritterSpecies.ApeKing or CritterSpecies.ApeQueen or CritterSpecies.ApeBishop or
        CritterSpecies.ApeRoyalGuard => CritterSpecies.Ape,
        CritterSpecies.UndeadWarrior => CritterSpecies.UndeadApe,
        CritterSpecies.UndeadWolfDog => CritterSpecies.UndeadDog,
        CritterSpecies.SquidEgg => CritterSpecies.Squid,
        _ => species,
    };

    public static readonly CritterSpecies[] All = Enum.GetValues<CritterSpecies>().Select(SpeciesOf).Distinct().ToArray();
    private static readonly CritterSpecies[][] Forms = Enum.GetValues<CritterSpecies>()
        .Select(kind => Enum.GetValues<CritterSpecies>().Where(s => SpeciesOf(s) == kind).ToArray()).ToArray();
    private static readonly ulong[] Masks = Forms.Select(forms => forms.Aggregate(0UL, (mask, s) => mask | (1UL << (int)s))).ToArray();
    internal static IReadOnlyList<CritterSpecies> Members(CritterSpecies kind) => Forms[(int)SpeciesOf(kind)];
    internal static ulong Mask(CritterSpecies kind) => Masks[(int)SpeciesOf(kind)];
}
