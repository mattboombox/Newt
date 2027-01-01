
using Newt.Simulation;

namespace Newt.Game;

internal static class Critterpedia
{
    internal static readonly CritterSpecies[] Species = CritterKinds.All;
    internal static readonly CritterSpecies[] Entries = Species;
    internal static CritterSpecies BaseSpecies(CritterSpecies species) => CritterKinds.SpeciesOf(species);
    internal static CritterSpecies? Parent(CritterSpecies species)
    {
        species = BaseSpecies(species);
        if (IsUndead(species)) return species switch
        {
            CritterSpecies.UndeadApe => null,
            _ => CritterSpecies.UndeadApe,
        };
        if (CritterEvolution.TryGetDevolvedSpecies(species, out var parent)) return parent;
        return species switch
        {
            CritterSpecies.Dog => CritterSpecies.Wolf,
            CritterSpecies.Sandworm => CritterSpecies.EarthWorm,
            _ => null,
        };
    }

    internal static CritterSpecies? SpriteSpecies(string filename)
    {
        var name = Path.GetFileNameWithoutExtension(filename).ToLowerInvariant();
        if (name == "ape" || name.StartsWith("ape-") || name.StartsWith("sick-ape")) return CritterSpecies.Ape;
        if (name.StartsWith("vampire")) return CritterSpecies.Vampire;
        if (name.StartsWith("undead-wolf-dog") || name.StartsWith("undead-dog")) return CritterSpecies.UndeadDog;
        if (name.StartsWith("undead-wolf")) return CritterSpecies.UndeadWolf;
        if (name.StartsWith("undead-ape") || name.StartsWith("undead-warrior")) return CritterSpecies.UndeadApe;
        if (name.StartsWith("wolf-dog")) return CritterSpecies.Dog;
        if (name == "ancient-custodian") return CritterSpecies.Custodian;
        if (name == "sea-worm") return CritterSpecies.Worm;
        if (name == "sand-worm-head") return CritterSpecies.Sandworm;
        if (name.StartsWith("sand-worm-")) return null; // Body pieces are not appearances.
        var compact = name.Replace("-", "").Replace("_", "");
        foreach (var species in Enum.GetValues<CritterSpecies>())
            if (string.Equals(species.ToString(), compact, StringComparison.OrdinalIgnoreCase)) return BaseSpecies(species);
        return null;
    }

    internal static bool IsUndead(CritterSpecies species) => species is CritterSpecies.UndeadApe or
        CritterSpecies.UndeadWarrior or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolf or
        CritterSpecies.UndeadWolfDog or CritterSpecies.UndeadBeast or CritterSpecies.Lich or CritterSpecies.Vampire;

    internal readonly record struct Node(CritterSpecies Species, int Depth, float Row);
    internal static readonly Node[] Nodes = BuildTree();

    private static Node[] BuildTree()
    {
        var nodes = new List<Node>();
        var row = 0;
        foreach (var root in Entries.Where(s => Parent(s) is null).OrderBy(IsUndead))
        {
            if (nodes.Count > 0) row += 2;
            Visit(root, 0);
        }
        return nodes.ToArray();

        float Visit(CritterSpecies species, int depth)
        {
            var children = Entries.Where(s => Parent(s) == species).ToArray();
            float y;
            if (children.Length == 0) y = row++;
            else
            {
                var first = Visit(children[0], depth + 1);
                var last = first;
                foreach (var child in children.Skip(1)) last = Visit(child, depth + 1);
                y = (first + last) / 2;
            }
            nodes.Add(new(species, depth, y));
            return y;
        }
    }

    internal static string Traits(CritterSpecies species) => species switch
    {
        CritterSpecies.Plankton => "Photosynthetic; foundation of the aquatic food web.",
        CritterSpecies.Jellyfish => "Drifting aquatic hunter; feeds mainly on plankton.",
        CritterSpecies.Worm => "Feeds on aquatic detritus and plankton; can produce fish, nautiluses or terrestrial earth worms.",
        CritterSpecies.EarthWorm => "Burrows through soil, then crawls between digs; feeds in swamp, bog, jungle and forest. Rarely becomes a sandworm in desert or arid.",
        CritterSpecies.Trilobite => "Deep-water detritus feeder; flees nearby predators.",
        CritterSpecies.Nautilus => "Combines aquatic foraging with plankton hunting.",
        CritterSpecies.Fish => "Lives in shallows and freshwater; forages and hunts plankton.",
        CritterSpecies.Newt => "Uses freshwater and wetland habitats; an ancestor of terrestrial life.",
        CritterSpecies.Snail => "Slow wetland and forest grazer; can evolve into a mega slug.",
        CritterSpecies.MegaSlug => "Large foliage feeder in wetlands and forests.",
        CritterSpecies.Crab => "Forages beaches and shallows; vulnerable to adjacent predators.",
        CritterSpecies.SeaScorpion => "Aquatic and shoreline hunter; eats carcasses and can strike small adjacent prey.",
        CritterSpecies.SquidEgg => "Immobile egg; hatches when prey approaches.",
        CritterSpecies.Squid => "Lays ambush eggs; hunts in water and shallows.",
        CritterSpecies.MegaSpider => "Builds webs and stores captured prey.",
        CritterSpecies.MegaToad => "Ambush hunter; can eat its own kind.",
        CritterSpecies.Therapsid => "Twice the usual evolution chance.",
        CritterSpecies.Monkey => "Forages foliage and snatches adjacent harmless prey; does not pursue distant prey.",
        CritterSpecies.Goat => "Can cross mountains and snowy mountains; grazes bare mountains.",
        CritterSpecies.Deer => "Grazes grassland, forest and savannah; flees predators.",
        CritterSpecies.Elk => "Feeds strictly in grassland, tundra and taiga.",
        CritterSpecies.Gazelle => "Grazes grassland, savannah and arid terrain.",
        CritterSpecies.Wolf => "Uses dens; hunts terrestrial prey and avoids mega toads.",
        CritterSpecies.Sandworm => "Moves through desert and arid, at half speed in arid. Can survive one minute outside its habitat. Grows after five meals; no energy upkeep.",
        CritterSpecies.Custodian => "Requires no food; hunts undead and sick apes; can travel on gas giants.",
        CritterSpecies.Vampire => "Gains energy by damaging living apes; can establish a lair.",
        CritterSpecies.Lich => "Commands undead and maintains a necropolis.",
        CritterSpecies.UndeadApe or CritterSpecies.UndeadDog or CritterSpecies.UndeadWolf or CritterSpecies.UndeadWolfDog => "Undead; spreads zombie plague to living prey.",
        CritterSpecies.UndeadWarrior or CritterSpecies.UndeadBeast => "Undead combatant associated with a necropolis.",
        CritterSpecies.ApeBomber => "Barbarian Nuker; detonates on arrival or death during nuclear war.",
        CritterSpecies.ApeFarmer => "Works farms and supplies village food.",
        CritterSpecies.ApeLumberjack => "Harvests wood and constructs buildings.",
        CritterSpecies.ApeTrader or CritterSpecies.ApeTraderSailor => "Trades between settlements; changes travel form when sailing.",
        CritterSpecies.ApeScholar => "Works in libraries; supported by village food.",
        CritterSpecies.ApeWarrior or CritterSpecies.ApeRoyalGuard => "Defends settlements and participates in wars.",
        CritterSpecies.ToothedWhale => "Marine hunter; leaves a nutrient-rich carcass on death.",
        CritterSpecies.BaleenWhale => "Filters plankton; leaves a nutrient-rich carcass on death.",
        _ when PopulationCounts.IsApe(species) => "Part of ape civilization; can belong to settlements.",
        _ => "Movement, feeding and reproduction depend on suitable habitat and available food.",
    };
}
