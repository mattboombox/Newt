# Architecture

> Historical background: some topology and numerical descriptions below are outdated. Start with [current architecture](context/architecture.md), [current rules](context/design-rules.md), and source/tests.

## Goals

Newt must simulate large worlds and thousands of critters predictably while
remaining approachable to modify. Performance is a design constraint, not a
cleanup phase.

The architecture serves the autonomous-terrarium promise in
[`vision.md`](vision.md). Player and AI control will issue commands through the
same simulation interfaces so possession and settlement control never create a
second, disconnected set of rules.

## Dependency rule

```text
Newt.Game  --->  Newt.Simulation
                       ^
                       |
Newt.Simulation.Tests -+
```

`Newt.Simulation` never references MonoGame. Rendering observes immutable
snapshots and sends explicit commands into the simulation. Tests and benchmarks
therefore run without opening a window.

## Simulation model

- The simulation advances at 20 fixed ticks per second.
- The MonoGame host converts wall-clock time into whole simulation ticks.
- Randomness belongs to the simulation and is explicitly seeded.
- Critters use stable handles; gameplay code does not retain collection indexes.
- One tile has at most one ordinary critter occupant.
- World X coordinates wrap; Y coordinates do not.
- World generation is a pure deterministic operation over explicit options.

## Data layout

Critter fields begin in parallel, fixed-capacity arrays. The world grid owns an
occupant index for constant-time collision checks. This avoids one heap allocation
and one virtual update call per critter per tick.

Species behavior will be systems operating over these arrays. Composition is
preferred over a deep inheritance hierarchy.

Critter hunger, starvation, and reproduction share one integer energy reserve.
Species define their metabolism, hunger threshold, body size, feeding strategy, and reproduction
cost. This prevents a hunger timer, starvation timer, and meal counter from
drifting into contradictory states. Reproduction spends only surplus energy;
if no adjacent habitat is open, the parent retains that energy for a later tick.

The Events category includes Settler, Plague, and Zombie Plague tools. Left-click a living
Ape to seed an outbreak. Each new outbreak of Plague, Zombie Plague, or Vampire
Plague randomly chooses a remainder of zero or one; apes with matching
`ID % 2` resist that outbreak (about half). Lich-borne zombie plague uses the same
immunity rule. Spread and reanimated zombies retain
the originating outbreak's remainder, while later outbreaks can infect earlier
survivors. Sailors and vampires retain unconditional immunity. Every simulation
second, infected apes expose their eight neighboring
tiles, including horizontal wrap. Newly infected apes cannot spread again in the
same tick. Both strains drain one energy every ten simulation seconds, in addition
to normal metabolism; feeding can prolong survival. Ordinary plague is yellow,
zombie infection purple, and undead apes green. Inspection reports infection or
immunity. Reapplying a strain does not reset its damage timer; zombie plague can
upgrade ordinary plague, but not the reverse.

With natural events enabled, each village with at least 200 assigned residents
(including sailors) has a 1% chance per simulation minute to seed a plague
in one random non-immune resident. Villages with fewer than 200 residents are exempt;
unassigned apes do not count. A village with any already infected resident skips
the outbreak roll. Outbreak strains are 80% ordinary plague, 10% zombie, and 10% vampire.

Zombie-infected apes that die from energy loss or predation rise on their current
tile with the same ID as Undead Apes. Reanimation detaches village membership and
carried food, resets energy to six, and does not also feed the killer. Destructive
terrain tools and disasters remove the body completely and do not reanimate it.
Undead Warriors never transmit plague, even when owned by a lich.
Undead Apes spread zombie plague, including during contact with living apes in combat,
and hunt only living Apes and Ape Sailors within six Manhattan tiles, even when
full. They use land habitat, act every three seconds, and retain ordinary ape
metabolism, but never reproduce, found villages, or collect village food. Immune
apes can still be killed in combat. Undead can be killed and do not rise again.
Sparse disease state uses stable IDs and is removed on death or transformation
out of a living ape species. Spread uses eight occupancy lookups per carrier;
there is no per-ape population search.

Primitive ecological interactions are resolved in a deferred movement commit.
A jellyfish that selects an adjacent plankton reserves that prey for the tick;
the plankton cannot move, and the jellyfish consumes it before entering its tile.
This keeps predation deterministic while critters are stored in compact arrays.
Plankton reproduction has a half-percent default chance to produce a jellyfish.
With life enabled, complete Plankton extinction starts a 15,000-tick recovery timer
that restores one Plankton on an available Ocean tile.
Body size has six ordered levels whose numeric values are also prey food energy:
Tiny 1, Small 2, Medium 3, Big 4, Large 5, and Huge 8. A critter can normally shove
only a smaller blocker into adjacent valid empty habitat. Plankton are the exception:
every critter except a Squid Egg can shove them, including other Plankton. If no
single-tile or four-Plankton-chain shove destination exists, the blocking Plankton
dies and the mover enters its tile. The death provides meal energy only when that
species can legally eat Plankton. For other blockers, if no shove destination exists, the
blocker dies and counts as a meal only when the mover can legally eat that species;
otherwise movement remains blocked. Deliberate hunting always consumes legal prey.

Ambient food is finite per tile. Terrestrial capacity is Jungle 6, Swamp 5,
Forest 4, Grassland, Taiga, and Bog 3, Arid 2, Tundra and Desert 1, and Arctic
0. Ice Sheets over shelf Ocean hold 1; deep-ocean Ice Sheets hold 0. Beaches hold
1 when freezing and 2 otherwise. Shallows hold
6 freezing, 5 cold, 4 temperate, and 3 hot. Deep Ocean is always 0. Ordinary
Ocean holds 3 when cold and 2 otherwise.

Rivers and Freshwater Lakes both replace underlying tile nutrition with a flat
capacity of 3. Since freshwater determines the tile's ecological role, its value
does not stack with the biome and does not vary with temperature. Only Worms,
Fish, and Newts consume freshwater nutrition; Crabs, Therapsids, Apes, Monkeys, Deer, Elk,
and Gazelles may cross supported freshwater habitat but do not graze it. This rule
also prevents those terrestrial feeders from consuming deposited nutrients in freshwater.
Feeding consumes one unit. Regeneration is
computed lazily only when a tile is queried, at `480 / capacity` seconds per unit,
so no world-sized nutrition update runs each tick. Capacity differences are retained
instead of flattening biomes; only the shared regeneration curve is slower. Jungle
therefore needs 80 seconds per unit, slightly longer than the shared 75-second
metabolism, so a continent packed tile-for-tile cannot support the population forever.
Every species starts with one-third of its maximum energy, rounded down with a
minimum of one. Breeding requires full energy and costs half the maximum, rounded
up. Metabolizing critters lose one energy every 75 seconds, except Mega Toads,
whose slow metabolism loses one energy every 150 seconds. Their first metabolism
ticks are staggered across one second by stable critter ID to spread mass-spawn
work without changing random outcomes. Non-breeding and non-metabolizing species
retain explicit exemptions.
When a critter starves, it leaves one deposited nutrient on its tile. Deposited
nutrition is stored as a separate byte per tile, can temporarily exceed the natural
capacity, and remains edible even on terrain whose natural capacity is zero. The
deposit is made during the existing lifecycle pass, so it adds no map-wide scan.
Terrain feeding is part of the critter's normal action, with no separate feeding timer.
Snails eat Swamp and Jungle foliage, not Forest foliage, leaving Forest food for
Mega Slugs and other forest feeders. As an ecology balancing guideline, reduce
diet overlap between ancestors and descendants so stronger evolved forms do not
displace their ancestors purely through competition for the same food.
Terrain-first omnivores flee first, eat available terrain food, approach nearby productive
terrain, and hunt the nearest legal prey only when no terrain food is usable. Pure grazers
stop before hunting, while dedicated hunters skip terrain food. Plankton photosynthesize
without consuming tile nutrition and still drift on the same action.

Critter evolution is represented as a parent/child tree. The current primitive
branches are Plankton -> Jellyfish; Plankton -> Worm -> Fish -> Newt -> Mega Toad
or Therapsid -> Monkey -> Ape, Deer -> Elk or Gazelle, Wolf, or Toothed Whale -> Baleen Whale;
Plankton -> Worm -> Nautilus -> Squid; and Plankton -> Trilobite -> Crab or Sea Scorpion.
Manual Evolve
events select an available child branch; de-evolution follows the species' unique
parent without replacing or moving the critter. Each world stores an evolution
chance from 0 to 100 percent in exact half-percent steps; reproduction rolls that
chance before selecting a birth tile, so an evolved offspring's own habitat rules
are used for placement. Therapsid offspring use twice the configured world chance,
capped at 100 percent, because Therapsids support four important descendant branches.
Terminal species reproduce as themselves.

Critters move to any of the eight surrounding tiles. This lets amphibians follow
diagonally connected river and lake corridors through otherwise impassable
Mountain terrain. Shoreline feeding and most reproduction adjacency remain cardinal;
Fish may place offspring in all eight neighboring tiles so diagonal Rivers work.
Hunter perception continues to use Manhattan distance.

Every species may occupy an Ice Sheet: aquatic critters are interpreted as moving
beneath the ice, while terrestrial critters travel on top. A terrain change that
leaves a critter outside its normal habitat no longer removes it immediately.
Stranded critters do not feed, reproduce, hunt, or willingly enter invalid terrain
from valid habitat. Instead, they move at one quarter of their normal cadence and
take bounded recovery steps toward the nearest open valid tile within sixteen
tiles, wandering slowly until habitat comes within range.

Adjacent-only prey rules restrict eligibility, never target priority. Active
hunters select the nearest eligible prey and break equal-distance ties randomly,
regardless of species or adjacency restrictions. Collision predators likewise
have no species-specific priority for adjacent prey.

Worms now use the same survival behavior as Trilobites: they occupy Deep Ocean,
Ocean, Shallows, Beach, and sea ice; move every six seconds; seek food within five
Manhattan tiles; flee visible predators within three tiles; and share the same
seven-energy stomach and reproduction economy. They no longer use freshwater as
habitat. Worms retain their own evolution branches and predator relationships.
Both species can shove a chain of up to four Plankton through a dense bloom.
Trilobites occupy this broad saltwater range and graze terrain nutrition in
Ocean, Shallows, and Beaches. Deep Ocean remains transit-only because it has no
terrain nutrition. Worms, Trilobites, Nautiluses, Crabs, and Fish can also feed on
the existing nutrition beneath shelf-ocean Ice Sheets. Their simple eyes detect predators
within three Manhattan tiles, prompting the trilobite to take the open eight-way
step that maximizes its distance from the nearest threat.
Sea Scorpions are active aquatic hunters descended from Trilobites. Every four
seconds they pursue Fish, Crabs, Newts, Squid, Therapsids, Monkeys,
Apes, Wolves, Ape Sailors, Deer, Elk, and Gazelles within a Manhattan radius of
four, while Worms, Trilobites, and Nautiluses are eligible only when already adjacent. They can cross Deep Ocean, Ocean, Shallows, and Beach, giving them a
narrow shoreline overlap with crabs, newts, and grazers without allowing inland pursuit.
Jellyfish remain collision predators that consume Plankton and adjacent Crabs; Worms and Fish
are excluded from their diet to protect those lineages. Neither
Sea Scorpions nor Squid hunt them, preserving Jellyfish control of Plankton. Adult
crabs can roam across ordinary Ocean, Shallows, Beach, Ice Sheets, and non-Arctic land while
Deep Ocean remains impassable. Every active predator except Fish may consume Crabs only on adjacent
encounters rather than pursuing them at range, including strikes across habitat boundaries.
Newts cannot consume Crabs. On their normal movement action, Crabs consume detritus from
Beaches, Shallows, and land in Swamp or Jungle biomes without freshwater. They remain there while building breeding energy
and reproduce at seven energy for a cost of four,
leaving the parent safely fed. Hungry Crabs detect suitable food within five Manhattan tiles
and move back toward it. Rivers and Freshwater Lakes remain traversable but provide no
natural or deposited food for Crabs, even over Swamp or Jungle biomes.
Reproduction and offspring placement may occur anywhere Crabs can live.

Fish are terrain-first omnivores. Every two seconds, a fish searches
within a Manhattan radius of six, examining at most 84
tiles, then takes one greedy eight-way step. It never runs A*. Missing, blocked, or
out-of-range prey returns the fish to ordinary wandering. Initial fish movement
is staggered across the two-second interval to spread large-cohort perception
cost across simulation ticks. Shallows, Rivers, and Freshwater Lakes provide terrain
food. Fish eat or approach that food before hunting Plankton, their only animal prey.
Fish can enter Rivers and Freshwater Lakes, including freshwater Mountain corridors.
A Fish can shove a smaller Worm aside while travelling, but an immovable Worm blocks
the route without being harmed. Fish also shove Newts into nearby valid habitat so
Newts do not seal narrow River routes. Crabs, Worms, and Newts are never converted into food.
Fish scan five Manhattan tiles for any species capable of eating them before
they hunt. Sea Scorpions, Squid, Mega Toads, and Therapsids therefore make Fish choose the
open eight-way move that maximizes distance from the nearest threat. Detecting
a predator suppresses hunting even when no escape tile is available.

Nautiluses are slow shelled hunters evolved from Worms. Every six seconds they
eat available terrain food in Ocean or Shallows before pursuing the nearest
Plankton within a Manhattan radius of five. Like Trilobites, they roam Ocean and
Deep Ocean, return from depleted Shallows toward adjacent shelf-ocean terrain, and flee
visible predators within three tiles. Deep Ocean is transit and hunting habitat only.
Jellyfish cannot eat Nautiluses. Sea Scorpions, Squid, and Toothed Whales can consume them only on
adjacent encounters; Mega Toads can still attempt to swallow
Nautiluses encountered in Shallows. Nautiluses evolve into Squid, which
hunt fish, trilobites, crabs, newts, Sea Scorpions, Deer, Elk, and Gazelles every
three seconds within a Manhattan radius of five; Worms are eligible only when
already adjacent.
Squid reproduction lays a Squid Egg rather than a live offspring. Eggs drift
with the same random movement and five-second interval as Plankton, then hatch
in place when eligible Squid prey comes within two Manhattan tiles or immediately
upon drifting into Shallows.

Squid and Sea Scorpions are mutual predators. Their encounters use combat
instead of instant predation: each attack makes an even deterministic roll to
choose which participant loses one energy. Combat repeats as they continue to
hunt; at zero energy the loser dies and the winner receives its food energy.
Other predator-prey encounters remain immediate.

Newts are land dwellers that gain terrain food while standing in rivers or
unfrozen freshwater lakes, from a cardinally adjacent shore tile, or by modestly
grazing foliage while standing in swamps, jungles, and bogs. Newts feed on their normal
five-second action and wait within feeding range while nutrition remains.
Outside feeding range they scan only an eight-tile Manhattan neighborhood and
take one greedy step toward a tile that still has nutrition available.

Predators have lifetime birth limits derived deterministically from stable critter IDs:
living apes receive 1–3 successful births and other predators receive 2–5. Non-predators
remain unlimited. Successful births consume the budget; blocked births and preparatory
structures do not. Changing an ape's profession does not reset its lifetime count.
Exhausted parents no longer prioritize breeding or receive growth-only meals.
The critter hover HUD shows Fertility remaining/limit between energy and damage;
unlimited breeders omit this field and non-reproducing species show zero.

All reproducing species retain at least two energy after paying their birth
cost. Plankton, Worms, and Trilobites therefore wait for one additional stored
energy before reproducing instead of dropping to one energy immediately after
birth.
This bounded scan performs at most 145 tile checks every five seconds and never
runs general pathfinding. Newts no longer make a map-wide migration toward
freshwater, preventing distant populations from converging on the same food tiles.
Rivers and lakes act as habitat corridors through Mountain tiles, including
Arctic Snowy Mountains, for amphibians that can otherwise enter that kind of
freshwater. Dry Mountain tiles remain impassable, and frozen lakes still provide
no food to Newts.

Mega Toads are the first amphibian predator. They use a bounded Manhattan
perception radius of three and greedy eight-way movement to hunt the nearest legal prey,
including Deer, Elk, and Gazelles, without general pathfinding or meal preference tiers.
Coastal predation keeps deep-feeding trilobites vulnerable whenever
they wander into Shallows. Mega Toads inherit the Newt's ordinary land range
and may also enter shallows and freshwater lakes, but open and deep ocean are
invalid habitat. Reproduction has no additional freshwater or terrain gate;
offspring only need an adjacent tile in which they can survive.

Mega Spiders evolve from Sea Scorpions into huge land predators that can also
occupy Shallows. They hunt every other critter species with a six-tile perception
radius, but never cannibalize. Attacks on other predators use ordinary 50/50 combat
instead of instant predation; a Mega Spider win deals three energy damage. A target
already caught in the owner's Web is stored without a combat roll. Their first
reproduction event creates one passable Web on their tile or
a neighboring valid land/Shallows tile instead of producing offspring. A
non-spider entering a Web cannot move until released or collected; its owner
returns, converts the trapped critter's body size into stored food, and consumes
one stored unit on each metabolism interval. Later reproduction is ordinary
while the Web exists. Removing the Web makes the owner's next reproduction build
a replacement, while removing or evolving the owner removes its now-orphaned Web
immediately. Lava, stone, and invalid terrain changes also destroy Webs.

Wolves are a fast third branch from Therapsids. They scan five tiles and move every
2.5 seconds while hunting broad terrestrial prey, including Deer, Elk, and
Gazelles. Therapsids are held as last-resort targets. Wolves never pursue Mega
Toads, but Mega Toads do hunt Wolves; a Toad-initiated encounter still uses the
mutual-predator 50/50 roll rather than instant predation, with the winner dealing
four energy damage.

Wolf reproduction is structure-mediated. On first reaching reproduction energy,
a Wolf reserves the nearest suitable Hill within eight tiles, falling back to its
current tile when no Hill is available, and travels there before spending energy.
New Wolf Dens must be at least five surface-distance tiles from existing dens and
reserved new den sites, including across wrapped map edges. Joining an existing den
still uses its normal capacity rules. This spacing applies to manual placement and
pack overflow as well as reproduction site searches.
The resulting passable Wolf Den stores one charge per reproduction, capped at
five charges. If a Wolf reproduces at a den already holding five charges, it
produces an adjacent Wolf offspring instead and leaves all five charges intact.
Ordinary wolf
prey moving onto or beside a charged den consumes at most one charge and spawns
one Wolf on the den or an adjacent valid tile. A blocked den retains its charge.
Stored charges also decay passively at one charge every two simulation minutes.
An empty unassociated den is removed, preventing dens from persisting indefinitely
on preyless islands. Meteor excavation and ejecta, tsunami erosion, and lava deposits
also remove dens immediately.
The presentation exposes structures through a dedicated, cycleable Building Tools
category. Player-placed Wolf Dens begin with one charge and use the same simulation state,
rendering, inspection, triggering, and destruction rules as wolf-built dens. A Wolf
spawned from a den remains associated with it; once a den has zero charges and its
last associated or inbound Wolf is gone, the empty den is removed automatically.
The Other category's Pick Up tool takes a critter off the map on the first click
and places that same critter on a suitable empty tile on the next click. Held
critters remain alive with unchanged energy and fertility; movement, reproduction,
hunger, and plague drain are suspended. Invalid drops keep the critter held.
The cursor draws the normal critter sprite hanging from a short damped spring and
pendulum, reacting to horizontal and vertical mouse movement even while paused.
Sandworms can be picked up by any body segment and require space for their body
when placed. Placement resets movement/metabolism delays so holding creates no
catch-up damage. Turning off life safely clears held critters as well.

The Other category includes a global Jump Start action that enables life and fills
every empty Ocean tile with one Plankton without replacing existing critters.
The `[` key toggles a live population overlay built from the world's per-species counters.
The condensed Apes total and its history include every ape role, all factions
(including barbarians and pirates), traders, and undead apes/warriors. Detailed
ape rows separate barbarian residents from other apes without counting anyone
twice. Dogs belonging to barbarian camps remain in the Dogs row, including its
history, and never inflate the Ape Barbarian total. Sick Apes is a subset of
the ape total rather than an additional population.
Only nonzero species populations are rendered, with a responsive multi-column layout for
short windows. Each row includes a colored five-second-sample sparkline retaining
roughly seven and a half minutes of history; the simulation continues updating beneath it.
An additional yellow Sick Apes row counts living Apes and Ape Sailors infected by
either plague strain, excluding Undead Apes. It is a subset of the existing species
totals, not an additional population. The row remains visible at zero while living
apes or recent sickness history exist, and its history resets with a new world.

Monkeys, Deer, Elk, and Gazelles scan five tiles for any species whose diet includes them
and prioritize a step that increases their distance from the nearest threat.
Predation transfers food energy equal to the prey species' body-size value; the
predator's own maximum still caps the result. Mega Toads cap at 11 energy, matching
Wolves and Mega Spiders so ordinary prey meals can reach breeding energy.

Newts scan within a Manhattan radius of four for Mega Toads before waiting at a
feeding site, seeking nearby available food, or wandering.
When threatened, they take the available eight-way step that maximizes distance
from the nearest detected Toad; detecting a threat suppresses shoreline waiting
even when every escape step is blocked.
Reproduction has no species-specific terrain requirement. Parents still need an
open adjacent tile that is valid habitat for the offspring.

Therapsids form the terrestrial amniote branch from Newts and evolve into
Monkeys, Deer, Wolves, or Toothed Whales; they store up to 11 energy, must reach
11 to breed, and spend six energy per reproduction. Their ordinary starting
reserve is three energy.
Deer continue into Elk or Gazelle. Deer and Gazelles
move every three seconds, while Elk move every six seconds. Gazelles graze Arid
and Grassland foliage plus Desert nutrition, but not Forest. Therapsids hunt only Fish within
a Manhattan radius of four; Monkeys and larger animals are not prey.
Their six-second movement interval gives terrestrial prey more time to escape.
Below breeding energy they remain on, or seek within four tiles, available Jungle,
Swamp, Bog, or Arid foliage. Forest nutrition is reserved for other
ecological niches. They eat one available terrain nutrient
on their normal six-second action; Therapsids resume hunting when no supported forage is available.
Deer feed only on Grassland and Forest, Elk only on Grassland, Tundra, and Taiga,
and Gazelles only on Grassland, Arid, and Desert. These restrictions apply to both natural
and deposited tile nutrition.
From shore, a Therapsid can strike an immediately adjacent Fish
in a Freshwater Lake and eat it without entering the lake itself.
Mega Toads and Wolves can hunt Therapsids, and the Therapsid uses the same 50/50
combat roll as every other combatant. Therapsids still do not include either
species in their hunting diet, so they defend themselves without pursuing them.
A Therapsid win deals one energy damage. Toothed Whales deal five, Wolves and
Mega Toads four, Sea Scorpions, Squid, and Mega Spiders three. Both Sea
Scorpions and Squid hunt Therapsids where their habitats overlap. Ordinary Apes
remain at one damage; Dogs remain at three.
Toothed Whales are the marine Therapsid branch. They inhabit Deep Ocean, Ocean,
and Shallows, move every four seconds, and scan seven Manhattan tiles for
animal-eating marine prey: Sea Scorpions, Squid, and Ape Sailors.
Fish and Nautiluses are never prey, including adjacent encounters.
They also consume feeder Crabs only when adjacent, following the universal Crab rule.
Large land animals are eligible only while standing in Shallows; the whale will not
pursue them on land or in deeper water. Toothed Whales ignore Jellyfish, Plankton,
Worms, Squid Eggs, and smaller land animals.
Below 20 energy, Toothed Whales are hungry and prioritize nearby prey that
cannot fight, interrupting remembered combat targets to replenish their reserves.
When no such food is available, they continue their normal hunting behavior.
While pursuing prey, both whale species check adjacent target attacks before shoving
blockers and shove only along a step toward their target, avoiding diversions in
Plankton-filled oceans.
Ordinary food hunters pursue prey only while strictly below two-thirds of maximum
energy. Both whale species hunt whenever below full energy so they can reach their
breeding threshold; Toothed Whales prioritize safe food below two-thirds energy.
Tile feeders continue eating
available nutrients whenever below full energy. The critter UI shows energy and
behavior without separate hunting or reproduction status fields. Village feeding, military defense, and supernatural attacks
retain their separate rules.
Baleen Whales evolve from Toothed Whales and reuse their saltwater habitat, huge
body size, energy economy, and four-second movement interval. Their perception
radius is twenty-four tiles. Their diet contains only Plankton, which give them one energy each.
The winner of a mutual-predator combat roll deals its combat damage, limited only
by the loser's remaining energy; newborn starting energy does not cap hits.
The loser exposes a deterministic half-second damage-flash state. The presentation renders that critter white for
the duration without changing combat timing or movement.
Every naturally born critter records its parent's species for a deterministic
thirty-second reproduction truce. During that window neither the offspring nor
members of its parent's species can prey upon the other. This applies equally to
same-species births and mutants while leaving unrelated predators unaffected.
Declared war enemies bypass reproduction truces, so newborn protection cannot prevent
army combat while movement repeatedly selects the protected enemy as its target.
Mega Toad cannibalism remains enabled after that truce, but only on adjacent
encounters rather than through active pursuit. They also hunt Fish
where their habitats overlap, including Rivers and unfrozen Freshwater Lakes.
Reproduction requires eleven energy and costs six, leaving a threshold-level
parent at five energy. A newborn starts at three, while eating another Mega
Toad restores eight energy, capped at eleven.

Monkeys eat available Swamp, Jungle, Forest, or Bog foliage on their normal
five-second action. Their reproduction threshold is
eight energy with a cost of four. A Monkey below breeding energy remains on
Swamp, Jungle, Forest, or Bog foliage to keep feeding, while a hungry Monkey adjacent to
one of those biomes moves toward it. Wolves and Mega Toads may eat Monkeys only
when adjacent, including diagonal neighbors and neighbors across the horizontal
map seam. Monkeys receive no special target priority and are not pursued at range.
When no tile food is available, Monkeys strictly below two-thirds energy spot and
pursue Snails and Crabs within four tiles. They do not hunt Newts. Other hunters
retain their adjacency restrictions for Snails and Crabs.
Jellyfish always consume Plankton they drift into, even at full energy, rather
than shoving it. They remain directionless drifters and always hunt on contact.

Boat-using apes that die in saltwater or freshwater lakes leave a flat shipwreck
on the tile. Barbarian boats use the pirate wreck; other boats, including traders,
colonists, vampire colonists, royal boats, and warrior boats, use the ordinary wreck.
Wrecks persist for the same two simulated years as ruins and do not block movement.

Barbarian apes combine land and sailor habitats, allowing them to enter saltwater,
rivers, and lakes while retaining their species, energy, and village membership.
In water they use the pirate sprite, or pirate-chieftain sprite for chiefs; on
land and beaches they use their barbarian sprites. All barbarian ape roles use
the same broad hunting diet, including marine prey, while still avoiding whales
and their own village members. Camps and ordinary villages share the same
stored-food growth feeding and half-capacity hunting rules.

Apes extend the Monkey branch and use the land habitat while hunting every species
except Plankton and Worms outside their own civilization that enters shared terrain. As an emergency
exception, assigned land Apes hunt Worms while their home village has no stored food. They also forage directly
from productive Swamp and Jungle foliage, moving onto adjacent wetland food when hungry.
Village and camp residents hunt and forage while their home stores are at or
below half food capacity; above half they avoid wildlife while roaming.
Rival-faction combat remains independent of this food rule. Unassigned Apes continue hunting so
they can gather enough energy to found a village.
Their first reproduction
is settlement-mediated: the Ape searches within 28 tiles for a village site adjacent
to an unoccupied Grassland, Arid, or Beach tile. The founding event creates only the Village,
consumes the reproduction cost, and produces no offspring. New villages must be more
than twelve tiles apart. Rivers reject Village and land-district construction,
allowing waterways to remain natural borders while freshwater Harbors provide the exception.

Ordinary Apes take Fish only when already adjacent instead of chasing faster Fish
through Shallows. Ape Sailors move on the same two-second interval as Fish and remain
the civilization's active marine hunters. Their eight-direction movement follows
diagonal Rivers into Freshwater Lakes, including freshwater corridors through
Mountains and across horizontal map wrap.

Village centers cannot be founded in Shallows, including by colonists and manual spawning;
Apes may still travel through Shallows. Villages begin with capacity for five residents.
At five residents they build a Grassland or Arid Farm, Swamp or Jungle Rice Paddy,
Forest Orchard, or Shallows or Freshwater Lake
Aquaculture when possible, otherwise a Harbor
on a saltwater Shallows tile. Harbor sites may connect diagonally to
the village or its districts. All districts can connect diagonally, in automatic
construction and player placement. Village merging also recognizes diagonal contact.
Automatic expansion, initial auxiliary sites, player placement, and merging all
require a legal movement connection: a mountain beside either side of a diagonal
blocks that corner, subject to the same freshwater-corridor exceptions as movement.
Grassland Farms, Rice Paddies, and Orchards produce four food per minute (one every fifteen seconds);
Arid Farms produce two per minute (one every thirty seconds). Aquaculture scales with
its tile's natural nutrition capacity: capacities three, four, five, and six produce
two, three, four, and five food per minute respectively. Freshwater Lakes produce two
per minute. Rates use nutrition capacity rather than the remaining edible nutrition.
Hovering a production district reports its current food or wood output per simulated minute.
An assigned Ape's kill is
conserved rather than counted twice: meal energy first raises the hunter toward its
reproduction threshold, and only the unused remainder becomes carried settlement
food. Residents return that remainder to the Village or any connected district.
This lets hungry Apes keep hunting until they can reproduce instead of turning every
meal into a return trip.
Return trips track the closest distance reached. If an Ape spends thirty seconds
without getting closerâ€”such as when an equal-sized crowd blocks every stepâ€”the
carried food transfers automatically and the Ape resumes ordinary behavior. Genuine
long trips do not time out while they continue making progress.
Whenever an assigned land Ape becomes hungry on a metabolism tick, it may
consume one stored food from its home village remotely. This communication has no
distance requirement, so residents do not starve merely because hunting carried them
far from the settlement; unassigned Apes cannot draw from village stores.
At its population cap, a village alternates connected Residential Districts with
additional biome-appropriate food districts. Construction strongly favors sites within
four tiles of the Village, keeping settlements compact while allowing occasional outward
growth. A Residential District costs five food
and adds three capacity; Farms, Rice Paddies, Orchards, and Aquaculture remain free to establish but
require open connected Grassland or Arid, Swamp, Forest, and Shallows or Freshwater Lake tiles respectively. If no planned
food district has a valid site, the village may fall back to housing. Expansion choice,
construction cost, and placement remain separate so future building kinds can join the
plan without rewriting village advancement.

Villages store food up to a base pantry of five plus ten for each Farm, Rice Paddy,
Orchard, or Aquaculture district. Every newly founded village begins with twenty wood and can store at most thirty. A Lumber Camp may
be built for three food and no wood on a connected Jungle, Forest, Taiga, Swamp, Grassland, or Arid tile,
including biome-compatible Beaches. If a normal village has at least two residents,
no Lumber Camp, and less than two wood, it can rebuild one emergency camp without
the food cost or normal five-resident threshold. Normal construction-site rules
and lumberjack recruitment still apply; existing camps prevent extra free camps.
Assigned lumberjacks return to their exact Lumber Camp tile and remain there like
farmers on food districts, depositing any carried food instead of leaving to hunt.
It produces one wood every ten, fourteen, eighteen,
twenty-four, thirty-six, or thirty-six seconds respectively, making Grassland and Arid camps the
equally lowest-yield options.
The first
food district is free; later food districts cost two wood. Residential Districts cost
five food and four wood, while Harbors and Military Districts cost six wood. A Harbor includes its first
boat and therefore its first Sailor; later Sailors cost two wood each.
Food districts persist when seasons temporarily change their biome, but stop producing
until Grassland or Arid returns for Farms, Swamp for Rice Paddies, Forest for Orchards,
or a Shallows or Freshwater Lake site returns for Aquaculture. A food district that stays
inactive for more than two simulated years becomes a ruin. An unstaffed food district
becomes a ruin after half a simulated year instead.
A lone eligible resident can take an existing farm immediately, even if the village
has never had multiple residents. Residential Districts beyond
the number needed for the current population begin an underuse timer; if still unused after
two simulated minutes, they become ruins, replacing the former annual removal of housing
only when excess capacity exceeded thirty.

Villages with at least one hundred residents have a 1% chance per simulation minute
to spend 25 stored food and send an Ape settler to a valid distant village site.
The minute check runs independently of staggered village management, so large
villages receive every scheduled roll. Settlers start with ordinary Ape starting
energy plus the 25 food provisions, matching barbarian camp settlers. Settlers
are not residents of their source village, ignore predators while traveling, and cross
all non-Mountain land and water terrain, including sea ice and Stone, without using
village food stores. Their route search detours around Mountain barriers while keeping
Mountains impassable. They can push through blocking Plankton chains and displace Newts
into nearby valid habitat, while Mountains,
Lava, and Mega Walls remain impassable. Colonists are labeled separately
and use a lighter Ape color until they found and join their new village. Founding
resets the traveler's energy to ordinary Ape starting energy and starts with only
the founder. Regular villages immediately use lone-resident farm assignment;
barbarian colonies retain their camp roles. No companion apes are added or require
extra founding space. Subsequent population growth uses reproduction.
A lone civilian in a regular village can build its first food district if a site and resources are available.
When a village drops to one resident, an eligible survivor takes over an active food district
immediately and can build one first if the village has the resources and a suitable site.
The Settler tool in Events manually sends one from a clicked Village, requiring and
spending exactly 25 food. Colonists from villages and camps start with ordinary Ape
starting energy plus 25 provisions (29 total); surplus food stays in the settlement.
Clicking a valid non-Village
tile instead dispatches from the nearest Village to found at that exact destination.
Occupied destination tiles remain valid for both automatic colonies and the tool;
the colonist can found from beside the tile without removing its occupant.
Colonists choose random safe land without requiring a nearby food district. They
compute a complete terrain route immediately, without sharing the workers' pathfinding
allowance, and keep it through temporary traffic rather than
sidestepping back and forth. Ape and vampire settlers can shove or swap past even
military blockers, with Sandworms retaining their immunity. Tool-launched colonists keep
their assigned destination: low energy does not trigger early settlement, and an
invalid or blocked destination is retried instead of replaced. Automatic colonists
retain emergency settlement and site replacement behavior.
Colonies from regular villages become regular villages 75% of the time and barbarian
camps 25% of the time. Colonies from barbarian camps have a 50/50 split.
Camp reproduction uses the normal birth energy cost and lifetime fertility budget.
Camps admit at most 15 resident apes: the camp provides five places and each of at most
two free Shanties provides five more. Village Shanties still provide three places.
Shanties shelter residents without raising the displayed population cap; permanent
housing replaces Shanties with lumberjack construction sites. Destroyed or surplus Shanties leave ruins; cancelled upgrades also leave ruins.
At 15 residents, an additional birth is an independent Ape. If 25 food and a valid
settler destination are available, that newborn becomes a funded settler and the
camp spends exactly 25 food. Otherwise it scatters away for 30 simulation seconds;
the full camp also attempts a raid, respecting existing war and peace cooldowns.
Overflow apes can never rejoin their founding settlement, even after vacancies open,
and no newcomer can join a full camp. Other villages and non-full camps may admit them.
The origin camp does not attack its own independent overflow offspring. Existing
oversized camps release excess residents through the same rules on their next update.
When a village birth would require another Shanty, it uses the same newborn
colonist funding rule as camp overflow: 25 food and a valid destination make the
newborn a colonist. Otherwise the newborn joins its village and gets Shanty
housing normally. Existing housing is filled before this extra colonist trigger.
This rule is independent of the ordinary timed village settler event.
Camps at peace also attempt ordinary settler launches whenever at least 25 stored
food is available, without a population threshold, random roll, or launch cooldown.
Failed destination or spawn searches leave stores unchanged. Regular villages retain
their existing population threshold and minute-based settler roll.
Inspection shows the destination X and Y coordinates while the Ape remains a colonist.
On founding, the settler retains up to 12 energy and deposits any excess as village
food. This founding deposit may overflow capacity; later deliveries cannot add
more food until stores fall below capacity.
Vampire settlers can choose any village, including barbarian villages and their
origin lair's hunting village. Resident vampires save up to 25 food from damage
dealt while hunting apes; a launch spends all 25 and supplies the same 29 energy
as an ape settler. Natural expansion still requires a full lair and a 1% roll
each simulation minute, with at most one traveling settler per lair.
Climate coastline rebuilding validates Harbors only after coastline classification finishes,
so the temporary landform stage cannot demolish them.

Harbors recruit ordinary residents into Ape Sailors at thirty-second intervals without
changing total village population or the recruit's stable identity. With one Harbor, the village quota
is one Sailor at five residents, two at ten, three at fifteen, and four at twenty or
more; each additional Harbor raises the ceiling by four. Sailors share the ordinary
Ape's maximum energy of 12, starting energy of four, and reproduction cost of six.
Recruitment preserves existing energy. Sailors gain energy by hunting and the same
village maintenance and above-half growth feeding as other resident apes.
They keep catches until their own reserve reaches 12 and carry surplus food home.
Plague and combat feeding restrictions still apply. Sailors reproduce at full energy. If a
Sailor remains the only village resident for sixty simulated seconds without taking over a food district, it becomes a same-ID Ape
colonist with normal settler travel energy and departs for a valid distant site. Its former settlement
becomes ruins immediately. When no destination exists, the Sailor remains and retries after another
sixty seconds. Sailors
occupy Beach, saltwater, Rivers, and Freshwater Lakes, hunt every implemented sea species except Plankton and Worms, and
return their catches through a connected Harbor. Each Harbor supports up to four Sailors;
a village can support one Harbor and one Lumber Camp initially, then one additional building
of each kind per 150 residents.

A village saves wood for an eligible Military District before routine food/housing
expansion. Destroyed Markets and Libraries queue a replacement after one simulation
minute. Destroying a Temple or Castle strips the village of its culture and demotes
its cultural roles. Cultural buildings do not automatically rebuild; the village
can regain a culture through player tools. At 250 residents a village draws
from Luddite and Monarchy with equal chances, independently of natural
events. Adopting a culture has a 50% chance to start a civil war with that culture
on the defending side. Defending defeat strips the culture without another
automatic culture draw while population stays
at or above 250. Falling below 250 resets the milestone; returning to 250 makes
a fresh draw that may keep or replace the current culture.
Replacement libraries do not require the village to reach 200
residents again. Markets and libraries use normal resource and site rules, retry
when blocked, and reserve their budget before routine expansion once due. Recovery
never creates a second copy and is discarded when its village is destroyed.
A village attempts military construction before other optional purchases.
Emergency food construction remains available, and saving does not block expansion
when there is no legal military construction site.
A village can build its first Military District at 20 residents, then another at 50 and every
50 residents after that. Like a Harbor, it converts
ordinary residents at thirty-second intervals without changing population or stable identity,
and each district supports four Ape Warriors. The first Warrior supplied by each district is
free; subsequent Warriors cost two wood. Warriors without an escort or war assignment form
village defense squads of up to four. They follow their squad leader and converge on a shared
target within the village's claim radius, including Wolves and Toothed Whales. Warriors deal
four energy damage on each successful combat roll. If either plague infects a Warrior,
it immediately becomes a regular sick Ape while retaining its village membership.

Ordinary Ape Warriors proactively attack barbarian Apes within their existing perception
radius. Eligible barbarians take priority over wildlife, with the nearest barbarian chosen
first, and this defense takes priority over returning home to reproduce. Other peaceful
Ape roles retain their existing targeting behavior.

Village, Farm, Harbor, Military District, Residential
District, and Ruin tiles are simulation-owned structures exposed to rendering and inspection;
destructive terrain and surface-cover changes remove invalid structures.
An eligible village that originally founded beside a food
biome may add a Harbor later once its connected district network reaches an open
saltwater Shallows tile and the settlement has at least five residents. Harbors can only
occupy Shallows without River or Freshwater Lake water; Beach, Ocean, and Deep Ocean are
invalid. Terrain revalidation also removes Harbors whose tiles no longer qualify.
When a village loses its final living resident, the Village and every connected district
become unowned ruins. Ruins are non-operational and add no population or storage capacity.
Any Ape settlement may build directly over an unoccupied ruin when the tile otherwise suits
the new structure. Ruins that remain undisturbed decay away after two simulated years.

Ordinary Ape villages automatically merge when any of their buildings touch, including
diagonals and horizontal world wrapping. Barbarian camps and ruins do not participate.
The oldest village identity survives; residents, Dogs, districts, and researched technologies
transfer to it. Food and wood combine up to the resulting storage capacities. Extra village
centers and Libraries become Residential Districts (or ruins if housing cannot occupy the
tile), extra Chieftains become Warriors, and Scholars above the two-per-village limit become
ordinary Apes. Return routes and growth timers are reset to use the merged settlement.
`ApeVillageMergingEnabled` defaults to true; disable this temporary consolidation rule when
diplomacy and war are introduced. Adjacency is checked around village updates only after
structure changes, and chains of touching villages merge in one pass.

Deer, Elk, and Gazelles use the same reproduction placement rule as other
ordinary species; only the chosen offspring tile must be open and habitable.
All terrestrial species may traverse exposed Lowlands, Canyons, and Trenches;
elevation below ordinary Plains does not impose a movement restriction.

Critters have monotonically assigned stable IDs backed by an ID-to-compact-index
map. Array compaction after a death updates that map instead of changing identity.
The Inspect tool can therefore follow one critter in constant time; if its ID
disappears, inspection and camera following end immediately.

Life recovery does not create geological cover for every barren world tile.
Biome.None is the shared stone state for lifeless terrain, meteor ejecta, and
cooled lava. Geological stone cover is retained only as recovery metadata for
the latter disturbances. Biome-less ordinary land uses stone presentation, while a sorted recovery queue
stores only the one-time reclamation schedule after Life is re-enabled. This
avoids scanning an entire maximum-size world on every tick. Due tiles independently
reclassify from their current temperature and moisture over 18 to 45 seconds.

## Intended update order

1. Apply queued player and world commands.
2. Advance environmental systems.
3. Update needs and lifecycle state.
4. Build movement and interaction intents.
5. Resolve conflicts deterministically.
6. Commit births, deaths, and movement.
7. Publish diagnostics and presentation state.

The bootstrap currently commits movement directly. Intent generation and conflict
resolution must replace direct mutation before interactions are introduced.

Village wars are started with Events / War: click the attacking village or one
of its buildings, then the defending village or one of its buildings. Right-click
cancels selection. Both settlements levy 90% of ordinary unemployed Apes (rounded
up), using the existing Warrior species. Workers retain their roles. Existing
warriors and chiefs participate; the attacker marches and the defender intercepts
near its settlement. War routes include land and sailor-accessible water and permit
one war per village at a time. Warriors may sail in peacetime to pursue pirates and protect sailors; chiefs may enter water during war,
retaining their combat roles and using their sailor sprites while afloat (including
veteran warriors). Ordinary sailors retain their peacetime sea hunting role.
For temporary war visualization, attacking warriors use red sprites and defending
warriors use blue sprites, with matching sailor and veteran variants on water.
Chiefs retain their existing distinct sprites.
When war ends, military units at sea seek reachable land before losing water
access; levies afloat defer demobilization until landing.

Each side's initial warriors, including levies, form a fixed casualty baseline.
At 90% losses, the war ends and all remaining stored food and wood transfer from
the loser to the winner, without applying storage caps to the payout. Simultaneous
defeat is a draw. Non-veteran levies become ordinary Apes again; standing warriors
remain warriors, subject to veteran priority in military capacity. Movement uses a shared terrain-distance field, refreshed every
30 simulation seconds, with local enemy searches rather than per-soldier global
pathfinding.
Eligible military apes, chiefs, traders, and colonists prefer exchanging tiles with
non-trader civilians from their own village when both can safely occupy the
exchanged tiles. This local check avoids searching for a shove destination and
keeps civilians near their work. Combat enemies, reserved tiles, and trapped apes
cannot use this preferred exchange; traders retain their special passing rules.
Warriors can otherwise shove civilian apes (including workers, scholars, sailors and traders),
but not other warriors or chiefs. If no sidestep is free, they can exchange tiles
with a non-trader blocker when terrain and combat reservations allow it. Enemies
remain combat targets rather than being pushed through. When traffic still blocks
forward movement, settlement war units search at most 512 local tiles and twelve
steps for an open route that makes forward progress. A detour may temporarily
move up to four distance units away from the goal; its remaining steps are retained
to prevent retreat/advance oscillation. Each step rechecks occupancy, terrain,
and combat reservations. Adjacent enemies interrupt the detour immediately, and
war termination clears its cached routes. No shared movement budget can starve
later participants of these local searches.
Attacking settlement armies use roads as broad corridors, including two tiles of
passable land on either side. Actual bridges and mountain tunnels keep their road
edges. The road advantage is modest rather than an eightfold discount plus a second
per-step penalty, so crowding can spread troops across several parallel lanes.
Stable four-ape march groups share two global route options: two groups favor the
road corridor and the next group favors navigable water. Both options consider
all passable routes and remain cached until transport topology changes. Distinct
squads therefore need no independent full-map search.
One radius-16 multi-source combat-front field per attacking army replaces per-critter
13x13 enemy scans and per-enemy radius-64 interception searches. It refreshes once per
simulation second or transport revision and uses surface neighbors across cube seams.
Nearby combat overrides marching routes. Regular village defenders patrol their
village perimeter in a rotating ring, redistribute surviving fighters after casualties,
and engage adjacent enemies instead of building a map-wide chase
field. Their patrol squad assignments are cached for the war. Barbarian defenders
retain their shared advance field toward the attacking army and their existing
hunting and detour behavior. Marching armies prefer less crowded forward tiles.
Detours retain their paths until invalidated, interrupted, or completed.

Assigned farmers stay on their exact farm tile rather than wandering, hunting,
and can travel through ocean, deep ocean, and freshwater lakes without water
exposure damage. On water they use the sailor-farmer sprite and float at the
surface in 3D; on land and ice they retain the ordinary farmer sprite.
They do not return only as far as an adjacent tile. Displaced farmers use their cached
worker route to return, respecting occupied tiles and combat reservations. Once
home they discard the route and use a constant-time movement check. Village feeding,
food production, and reproduction continue normally; invalid assignments fall back
to ordinary ape behavior.

Events / Blood War uses the same attacker-then-defender selection. Attackers use
normal mobilization, while defenders recruit ordinary apes, scholars, and sailors.
Farmers and lumberjacks retain their jobs and keep producing food and wood; they
remain attackable and fight back using their existing role damage. Chiefs retain their role and chief
sprites; traders and sailor traders remain excluded from recruitment. Surviving
non-veteran defending recruits recover their prior roles when the conflict ends.
Veterancy adds two damage per successful hit. On their fifth combat kill, warriors become veterans and immediately refill to
maximum energy; later kills do not repeat the refill. Veterans remain warriors
after ordinary, blood, or civil wars, including after returning from sea. Returning
veterans fill military capacity ahead of non-veterans: excess regular warriors
return to ordinary Ape roles. All surviving veterans are retained even if they
outnumber district capacity, so no civilian veteran sprites are required.
Predator kills also count toward this threshold. Barbarian ordinary apes and
sailor-role pirates can earn the same veterancy and retain their kill totals
when changing between barbarian ape, warrior, and sailor roles. Their veteran
appearance uses `ape-barbarian-veteran.png` ashore and `ape-pirate-veteran.png`
afloat, with matching damage-flash variants. Non-combat prey such as Deer do
not award veteran kill credit; ordinary civilian sailors remain ineligible.
With either war tool, clicking any village already at war (or one of its buildings)
immediately stops that conflict for both sides, regardless of variant or pending
attacker selection. Manual peace transfers no stores and uses normal demobilization,
including allowing units at sea to land before returning levies to ordinary apes.
Normal wars target opposing warriors and chiefs. Blood War attackers instead target
every resident of the defending village, including employed workers and sailors;
defenders still target the invading military. Camp residents, including ordinary
apes, chiefs, sailors, workers, and dogs, count as fighters in their existing roles;
surviving camp fighters prevent civilian surrender even when heavily outnumbered.
Camp dogs also appear in the war participant list. In regular villages, if no defending military remains
and the surviving attacking army outnumbers the remaining defending ape population
by any amount, the village surrenders (also in ordinary settlement wars). Its population becomes villageless
apes and scatters for 30 simulation seconds without feeding, founding settlements,
or reproducing. Otherwise losing the defending army does not end a Blood War:
it ends when no defending residents remain or the attackers lose
90% of their initial warriors (or their village is lost). A shared route field to
surviving defending residents refreshes every simulation second so attackers seek
out residents away from the village as well. Spoils and demobilization follow the
normal war rules.

Surrender and village destruction use the same refugee rules. One tenth of the
displaced apes (rounded down, with a minimum of one for a nonempty group) become
settlers if provisions can be paid. Each costs 25 stored village food, and the
number is capped by affordability; under 25 food creates no settlers. These are
existing refugees, not extra spawned apes. Provisions are reserved before the
winner receives any remaining food. Refugee settlers also scatter first, then
resume normal settler travel; a temporarily unavailable destination can be retried.

Events / Civil War starts with one click on a village or its building. Its current
living ape residents, excluding traders and sailor traders, are randomly split into
fixed red and blue teams differing in size by at most one. Recruits become warriors;
chiefs join a side while retaining their chief role and existing chief/sailor-chief
sprites. Chiefs count toward their team's surviving force and remain combat targets.
Both teams pursue the other, using the existing team and sailor sprites. It ends
when either team has no fighters left or when stopped with any war tool.
At 90% losses for either team's initial force, surviving previously employed
recruits on both sides return to their jobs and leave combat (landing first if
at sea). Recruited unemployed apes, existing warriors, and chiefs keep fighting.
No stores transfer and surviving recruits recover their original roles; existing
warriors remain warriors. A village cannot join another war during its civil war.

Villages can also launch expeditions against wolf dens reachable within 16 travel
steps of their center, through retaliation or the war tool. They recruit
unemployed apes and send their standing military, fight wolves associated with the
target den, and pursue all defending wolves at their current positions. The pack
includes wolves returning to the den and wolves that join during the war. Victory
requires eliminating every defending wolf; only then is the den destroyed.
Stepping onto the den does not win, and destroying it early does not end pursuit
of surviving pack members. Distant or unreachable dens cannot be targeted.
Losing the attacking army still ends the expedition; surviving recruits return
to their ordinary roles, as in other wars. The Defend chart link pans to a random
surviving defending wolf, including after the den itself is destroyed.

Liches and their associated undead share an ape-kill tally. The player can place a Necropolis with
Building Tools / Necropolis: an empty land tile with room for four adjacent guards
spawns the structure, one lich on it, and exactly four guards with no escorts.
Manual placement starts at zero kills and reserve and bypasses the founding milestone.
Failed placement creates nothing and never replaces existing critters.
At 100 defeated living apes (including raised victims), a lich naturally founds one Necropolis on nearby reachable
land. The founding hundred is a milestone; the spendable reserve starts at zero.
The first four undead warriors garrison posts around it and the next four escort
the lich, including during wars. Existing warriors fill these roles first; any
missing founding guards are supplied without charge. Thereafter, one stored kill
buys one warrior. Each lich has a maximum of 25 living undead warriors, including
guards, escorts, initial troops, recruits, and reanimated warriors. Undead apes
remain unlimited; when one dies at the warrior cap, it dies normally instead of
rising as a warrior. Losses free capacity immediately, and capped recruitment
preserves unspent kills. Peacetime recruitment fills guard and escort vacancies, then saves
the reserve. Converted undead warriors can also fill vacancies.

At peace, a lich with a Necropolis returns to its exact tile and stays there,
and its four escorts take distinct diagonal corner tiles around the structure.
They hold those posts while the lich is centered and resume following when it leaves;
the four garrison guards retain their cardinal posts where terrain permits.
Necropolises appear in the village population chart with their own icon and
separate rows for the lich, owned undead apes, and owned undead warriors. Counts
follow explicit army ownership regardless of location; infected living apes,
unaffiliated undead, and other liches' armies are excluded. Matching zombie-plague
immunity patterns never merge armies. Existing infections retain their original
origin when exposed to another zombie outbreak, descendants inherit that origin,
and orphaned undead are not reassigned when their lich dies. Chart histories use
separate necropolis IDs, and clicking a species row selects only its owned members.
The guards, escorts, and other undead continue acting around it. War movement takes
over while at war. Below one-third energy, the lich retreats even during war. On reaching its
Necropolis or an adjacent tile, it ends a war it initiated with the usual cooldown, even if
it cannot yet afford healing. If the lich is defending, the attacking village's
war continues through its retreat and healing. It spends ten stored kills to heal completely;
without enough kills it waits there. Healing takes priority over recruitment.
With natural events enabled, Necropolises use the village one-percent minute war
check after the five-minute grace period, respect war cooldowns, and target only
reachable normal ape villages within 32 travel steps. Entering a war spends the
available reserve on warriors up to the cap. A lich hit on its Necropolis has a
25% chance per damaging hit to declare war on the attacker's village, even with
natural events disabled, provided neither side is already at war and the lich
is not retreating or below one-third energy. Unaffiliated attackers do not trigger
a declaration. Recruitment spends the
available reserve on warriors up to the cap, retaining any unspent kills. Blocked
spawn attempts keep their kills and retry as space opens. Guards stay home,
escorts protect the lich, and other undead join the attack. Local spawning is
bounded to eight travel steps; role maintenance runs once per second rather than
performing population searches on every movement. The structure is visible in
both views and exposes its kills, reserve, guards, escorts, and status for inspection.
Lich death removes its Necropolis as well as collapsing its existing army;
terrain destruction and impacts can also destroy the structure.

Inter-settlement wars draft all eligible unemployed apes without an army-size cap.
Active ordinary wars, Blood Wars, and barbarian expeditions check once per second
for newly unemployed residents and add them as levies. Employed workers, departing
colonists, and plague-infected apes are not newly drafted by this check. Surviving
levies return to civilian roles at peace under the existing veteran and landing rules.
Civil wars retain their existing team-split and recruitment rules.

With natural events enabled, villages check for random wars once per simulation
minute after an initial five-minute grace period. Eligible villages have a 1%
outbreak roll; each variant has an equal one-in-three selection chance before
population and opponent eligibility checks. Normal
wars require at least 50 living resident apes in each village. Blood wars require
100 in each, and civil wars require 100 in the single village. Traders do not
count toward these thresholds. Inter-village wars require a reachable opponent;
diplomacy is ignored. Every war ending, including manual peace, grants both villages
five simulation minutes of protection from natural wars. Manual tools remain
available regardless of these natural-event thresholds and cooldowns.
Random village outbreaks may target barbarian camps with at least five resident apes;
wolf dens remain excluded. Camps with at least five apes use the same natural-event
timing, 1% minute roll, initial grace period, and postwar cooldown as villages. A successful
camp roll attempts a raid against a reachable village, camp, kingdom, sanctum, or necropolis within
60 tiles. Raids are independent of reproduction and settler launches. A raid sends the
entire camp population and respects both sides' war cooldowns. The war chart labels
these attacks Raid and names camps Barbarian Camp.
A surviving village gets one 20% chance to launch a retaliatory Blood War if its
recruitable unemployed apes number at least twice the raid's original army size.
This response bypasses the fresh peace cooldown. A wolf or barbarian attack
on a village ape has a 1% chance to trigger retaliation against the attacker's
den or camp. Both sides must be out of war and past their war cooldowns; wolf
dens must also be within the existing reachable 16-step expedition range.
Retaliation works even when natural events are disabled. Manual wars remain available.

Monarchy settlements are named Kingdoms and Luddite settlements Sanctums. The
settlement population chart, settlement and district hover cards, ape home and
trader destination labels, and war headings use the current culture-based name.
Uncultured settlements remain Villages and barbarian settlements remain Camps.

War chart Attack and Defend links move the camera to a random living ape on that
side's army without starting inspection or following, matching population clicks;
war and population navigation use a 0.65-second eased camera pan. Wrapped maps
take the short route across the seam, and free 3D planetoid views pan along the
surface. These navigation clicks are disabled in first- and third-person views.
Manual camera controls interrupt a pending pan.
Camp/Village headings focus the settlement. Wolf-den Defend links select a wolf
from the defending pack. A side with no eligible participant falls
back to its settlement or den. Both links use the same blue text and white hover color.
Traders and sailor traders are never recruited for Blood War and do not keep a
defeated village or its Blood War alive. They also do not prevent the existing
lone-sailor colonist departure and abandonment behavior.

Balance rules: Vampire lairs hold four vampires; vampires deal four damage per hit
and hunt while strictly below three-quarters of maximum energy.
Feasts are disabled, including their manual tool and natural full-storage trigger.
Before each lifecycle pass, villages and barbarian camps with stores strictly above
half capacity randomly choose an eligible breeding ape or dog for a complete meal
to its species' reproduction threshold. After each meal stores are checked again;
feeding stops at or below half, or when no complete meal is affordable. A meal may
cross below half, but never spends more food than is stored. No partial meals are
given. Assigned dogs participate only below their settlement's dog cap; sick,
combat-feeding-blocked, stranded, and departing-colonist residents are excluded.
All roles retain ordinary low-energy maintenance feeding, without the former
barbarian growth-feeding exceptions. Hunting, foliage, birth costs, and birth-site
checks retain their distinct roles; housing shortages create Shanties rather than blocking births.
All living ape roles,
including traders and village-less apes, have a 25% dog recruitment chance after
a wolf kill; village dog caps still apply to assigned apes. Roads use A* with the
costs in `road-pathfinding.md`, centralized in `RoadConstructionRules`. Eight-way
walking multiplies biome difficulty by elevation, adds slope cost, and forbids
elevation jumps of two levels or diagonal mountain/water corner cuts. Orthogonal
bridges span one or two river/lake/shallows tiles; tunnels span one to seven mountains.
Both require land endpoints within one elevation level. Ice sheets, lava, and
open ocean are impassable. Stone uses its climate-derived underlying biome.
Existing roads cost 3; reusing an exact bridge or tunnel span also omits its entry
cost. Built spans remain explicit structures and are revalidated after changes.
Shallows bridges use the same gray color as river bridges, and their decks sit
above ice sheets in both views.
