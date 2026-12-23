namespace Newt.Simulation;

/// <summary>An immutable view of critter state for rendering and diagnostics.</summary>
public readonly record struct CritterSnapshot(
    CritterId Id,
    CritterSpecies Species,
    GridPosition Position,
    int Energy,
    int MaximumEnergy,
    bool IsHungry,
    bool CanReproduce,
    bool IsDamageFlashing,
    PlagueKind Plague = PlagueKind.None,
    bool IsColonist = false,
    GridPosition? ColonistDestination = null,
    bool IsVeteranWarrior = false,
    int CombatKills = 0,
    bool IsAncientCustodian = false,
    bool IsHunting = false,
    bool IsSicknessDamageFlashing = false)
{
    /// <summary>Successful offspring remaining; null means reproduction is unlimited.</summary>
    public int? BirthsRemaining { get; init; }
    /// <summary>Lifetime offspring limit; null means reproduction is unlimited.</summary>
    public int? BirthLimit { get; init; }
    public bool IsAlbinoApe {get;init;}
    public bool IsNuclearBomber {get;init;}
    public bool IsHeld { get; init; }
    public bool IsRaging { get; init; }
    public bool IsFrozen { get; init; }
    public bool IsFrozenRemains { get; init; }
    public bool IsAfraid { get; init; }
    public bool IsRadiationDamageFlashing { get; init; }
    public bool IsAtmosphereDamageFlashing { get; init; }

    /// <summary>Species immunity to ape plagues.</summary>
    public bool IsPlagueImmune => Plague is not PlagueKind.Mega && Species is CritterSpecies.ApeSailor or CritterSpecies.Vampire;
}
