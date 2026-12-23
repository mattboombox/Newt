namespace Newt.Simulation;

public sealed partial class SimulationWorld
{
    /// <summary>Moves a held critter between worlds only when placement succeeds.</summary>
    public bool TryTransferHeldCritterTo(SimulationWorld destination, CritterId id, GridPosition position, out CritterId placed, bool ignoreEnvironment = false)
    {
        ArgumentNullException.ThrowIfNull(destination);
        placed = default;
        if (ReferenceEquals(this, destination))
        {
            if (!TryPlaceHeldCritter(id, position, ignoreEnvironment)) return false;
            placed = id;
            return true;
        }
        if (!_heldCritters.TryGetValue(id.Value, out var held) || !_critterIndicesById.TryGetValue(id.Value, out var index) ||
            !destination.Contains(position) || !destination.IsGasGiant && destination._count >= destination._species.Length)
            return false;
        var tile = destination.GetIndex(position);
        var species = _species[index];
        if (destination._occupancy[tile] >= 0 || destination._sandwormTiles.ContainsKey(tile) || !ignoreEnvironment && !destination.CanLiveOn(species, tile)) return false;
        var wasSterile=!destination.IsGasGiant && destination.LifeLevel is LifeLevel.Sterile &&
            AtmosphereSettings.HasLiquidWater(destination.Atmosphere);
        if(wasSterile)LifeSystem.SetLevel(destination,LifeLevel.Simple,seedPlankton:false);
        // Preserve ID-derived fertility and immunity without colliding with local IDs.
        while (destination._nextCritterId % 2 != id.Value % 2 ||
            GetCritterBirthLimit(new CritterId(destination._nextCritterId), species) != GetCritterBirthLimit(id, species))
            destination._nextCritterId++;
        var newId = destination.AddCritterUnchecked(species, position, tile, spawnLichArmy: false);
        if(_albinoApes.Contains(id.Value))destination._albinoApes.Add(newId.Value);
        else destination._albinoApes.Remove(newId.Value);
        if(_albinoAppearanceOverrides.TryGetValue(id.Value,out var appearance))destination._albinoAppearanceOverrides[newId.Value]=appearance;
        if(_custodianAppearanceOverrides.TryGetValue(id.Value,out var ancient))destination._custodianAppearanceOverrides[newId.Value]=ancient;
        destination._occupancy[tile] = -1;
        destination._heldCritters[newId.Value] = held;
        if (_sandworms.TryGetValue(id.Value, out var worm))
            destination._sandworms[newId.Value] = new(Enumerable.Repeat(tile, worm.Tiles.Count).ToList(), worm.MealUnits);
        if (!destination.TryPlaceHeldCritter(newId, position, ignoreEnvironment))
        {
            destination._heldCritters.Remove(newId.Value);
            destination.RemoveCritterAtIndex(destination._critterIndicesById[newId.Value], transferring: true);
            if(wasSterile)LifeSystem.SetLevel(destination,LifeLevel.Sterile);
            return false;
        }
        if(wasSterile)destination.EnablePlanktonRecovery();
        if (_critterBirthCounts.TryGetValue(id.Value, out var births)) destination._critterBirthCounts[newId.Value] = births;
        if (_spellRaisedUndead.Contains(id.Value)) destination._spellRaisedUndead.Add(newId.Value);
        if (_undeadBeastOrigins.TryGetValue(id.Value, out var beastOrigin)) destination._undeadBeastOrigins[newId.Value] = beastOrigin;
        if (_fearUntil.TryGetValue(id.Value, out var fearUntil)) destination._fearUntil[newId.Value] = destination.Tick + Math.Max(0, fearUntil - Tick);
        if (_rageUntil.TryGetValue(id.Value, out var rageUntil)) destination._rageUntil[newId.Value] = destination.Tick + Math.Max(0, rageUntil - Tick);
        if (_warriorCombatKills.TryGetValue(id.Value, out var kills)) destination._warriorCombatKills[newId.Value] = kills;
        if (_custodianCreatedTicks.TryGetValue(id.Value, out var created)) destination._custodianCreatedTicks[newId.Value] = destination.Tick - (Tick - created);
        if (_plagues.TryGetValue(id.Value, out var infection))
            destination._plagues[newId.Value] = (infection.Kind, destination.Tick - (Tick - infection.InfectedTick),
                destination.Tick + (held.PlagueDelay ?? PlagueDrainIntervalTicks));
        if (_plagueImmunityRemainders.TryGetValue(id.Value, out var immunity)) destination._plagueImmunityRemainders[newId.Value] = immunity;
        if (_apeColonistTechnologies.TryGetValue(id.Value, out var technology)) destination._apeColonistTechnologies[newId.Value] = technology;
        if (_discardedApeEquipment.Contains(id.Value)) destination._discardedApeEquipment.Add(newId.Value);
        if (_detonatedBombers.Remove(id.Value)) destination._detonatedBombers.Add(newId.Value);
        _heldCritters.Remove(id.Value);
        RemoveCritterAtIndex(index, transferring: true);
        placed = newId;
        return true;
    }
}
