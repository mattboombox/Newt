using System.Diagnostics;
using System.Globalization;
using Microsoft.Xna.Framework.Graphics;
using Newt.Simulation;

namespace Newt.Game;

public sealed partial class NewtGame
{
    private sealed record CritterpediaVariant(Texture2D? Sprite, string Name, string File);
    private readonly Dictionary<CritterSpecies, List<CritterpediaVariant>> _critterpediaVariants = [];
    private readonly Dictionary<CritterSpecies, int> _critterpediaVariantIndices = [];
    private readonly Dictionary<CritterSpecies, double> _critterpediaNextAppearance = [];
    private readonly Dictionary<string, CritterId> _critterpediaAppearanceTargets = new(StringComparer.OrdinalIgnoreCase);
    private SimulationWorld? _critterpediaAppearanceTargetWorld;
    private readonly Dictionary<Texture2D, string> _critterpediaSpriteFiles = [];
    private readonly HashSet<string> _critterpediaSeenSprites = new(StringComparer.OrdinalIgnoreCase);
    private int _critterpediaSurveyIndex;
    private SimulationWorld? _critterpediaSurveyWorld;
    private static double CritterpediaClock => (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    private List<CritterpediaVariant> CritterpediaVariants(CritterSpecies species)
    {
        species = CritterKinds.SpeciesOf(species);
        if (_critterpediaVariants.TryGetValue(species, out var cached)) return cached;
        var normal = species == CritterSpecies.Sandworm ? _sandwormHead : _critterSprites.GetValueOrDefault(species);
        var variants = new List<CritterpediaVariant>();
        if (normal is not null && _critterpediaSpriteFiles.TryGetValue(normal, out var normalFile))
            variants.Add(new(normal, "Normal", normalFile));
        // This registry already includes all supplied critter PNGs, including
        // unused headband combinations, without loading duplicate textures.
        foreach (var (file, sprite) in _playerGhostSprites.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            if (Critterpedia.SpriteSpecies(file) == species && !variants.Any(v => v.File.Equals(file, StringComparison.OrdinalIgnoreCase)))
                variants.Add(new(sprite, CritterpediaVariantName(file, species), file));
        if (variants.Count == 0) variants.Add(new(normal, "Normal", ""));
        _critterpediaVariants[species] = variants;
        return variants;
    }

    private static string CritterpediaVariantName(string filename, CritterSpecies species)
    {
        var name = Path.GetFileNameWithoutExtension(filename).ToLowerInvariant();
        if (species == CritterSpecies.Ape && name.StartsWith("ape-")) name = name[4..];
        if (species == CritterSpecies.Vampire && name.StartsWith("vampire-")) name = name[8..];
        name = name.Replace("colonist", "settler").Replace('-', ' ').Replace('_', ' ');
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);
    }

    private bool CritterpediaVariantSeen(CritterpediaVariant variant) =>
        variant.File.Length > 0 && _critterpediaSeenSprites.Contains(variant.File);

    private CritterpediaVariant CritterpediaAppearance(CritterSpecies species)
    {
        var variants = CritterpediaVariants(species);
        return variants[_critterpediaVariantIndices.GetValueOrDefault(species) % variants.Count];
    }

    private CritterpediaVariant AnimatedCritterpediaAppearance(CritterSpecies species, double now)
    {
        var variants = CritterpediaVariants(species);
        var current = _critterpediaVariantIndices.GetValueOrDefault(species) % variants.Count;
        if (now >= _critterpediaNextAppearance.GetValueOrDefault(species) || !CritterpediaVariantSeen(variants[current]))
        {
            // Only roll among appearances encountered in the actual world.
            var choices = Enumerable.Range(0, variants.Count).Where(i => i != current && CritterpediaVariantSeen(variants[i])).ToArray();
            if (choices.Length > 0) current = choices[Random.Shared.Next(choices.Length)];
            _critterpediaVariantIndices[species] = current;
            _critterpediaNextAppearance[species] = now + 5 + Random.Shared.NextDouble() * 3;
        }
        return variants[current];
    }

    private void CycleCritterpediaAppearance(CritterSpecies species)
    {
        if (!_discoveredCritters.Contains(species)) return;
        var variants = CritterpediaVariants(species);
        var current = _critterpediaVariantIndices.GetValueOrDefault(species);
        for (var step = 1; step <= variants.Count; step++)
        {
            var next = (current + step) % variants.Count;
            if (!CritterpediaVariantSeen(variants[next])) continue;
            SelectCritterpediaAppearance(species, next);
            break;
        }
    }

    private void SelectCritterpediaAppearance(CritterSpecies species, int index)
    {
        if (!CritterpediaVariantSeen(CritterpediaVariants(species)[index])) return;
        _critterpediaVariantIndices[species] = index;
        _critterpediaNextAppearance[species] = CritterpediaClock + 8;
    }

    private void LocateCritterpediaAppearance(CritterSpecies species, int index)
    {
        var variant = CritterpediaVariants(species)[index];
        if (IsWalkingCamera || !CritterpediaVariantSeen(variant)) return;
        if (_critterpediaAppearanceTargetWorld != _world)
        {
            _critterpediaAppearanceTargetWorld = _world;
            _critterpediaAppearanceTargets.Clear();
        }
        var target = PopulationCounts.FindCritter(_world, species, PopulationCounts.Selection.BiologicalSpecies,
            previous: _critterpediaAppearanceTargets.GetValueOrDefault(variant.File), appearanceMatch: Matches);
        if (target is not { } critter) { _critterpediaAppearanceTargets.Remove(variant.File); return; }
        _critterpediaAppearanceTargets[variant.File] = critter.Id;
        MoveCameraFromChart(critter.Position);

        bool Matches(CritterSnapshot candidate)
        {
            if (candidate.IsHeld) return false;
            var sprite = GetCritterDrawSprites(candidate).Sprite;
            return sprite is not null && _critterpediaSpriteFiles.TryGetValue(sprite, out var file) &&
                file.Equals(variant.File, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void ObserveCritterpediaSprite(CritterSpecies species, Texture2D? sprite)
    {
        if (_systemViewOpen || _galaxyViewOpen || _systemGenerationSteps is not null ||
            _capturingSystemPreview || _capturingScreenShot || _drawingSystemDeparture || sprite is null) return;
        if (!_critterpediaSpriteFiles.TryGetValue(sprite, out var file)) return;
        var kind = CritterKinds.SpeciesOf(species);
        if (Critterpedia.SpriteSpecies(file) != kind) return;
        _critterpediaSeenSprites.Add(file);
        _discoveredCritters.Add(kind);
    }

    private void SurveyCritterpediaAppearances()
    {
        if (_world is null || _systemViewOpen || _galaxyViewOpen || _systemGenerationSteps is not null) return;
        if (_critterpediaSurveyWorld != _world) { _critterpediaSurveyWorld = _world; _critterpediaSurveyIndex = 0; }
        // Visible critters register through their normal rendering path. Survey
        // offscreen individuals in bounded batches rather than scanning a large
        // ape population every frame just for encyclopedia discovery.
        var budget = Math.Min(64, _world.CritterCount);
        for (var n = 0; n < budget; n++)
        {
            if (_critterpediaSurveyIndex >= _world.CritterCount) _critterpediaSurveyIndex = 0;
            var critter = _world.GetCritter(_critterpediaSurveyIndex++);
            if (!critter.IsHeld) GetCritterDrawSprites(critter);
        }
    }
}
