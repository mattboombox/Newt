# World generation

> Historical background: generation and starter rules have evolved. Use [current rules](context/design-rules.md) and source/tests for current behavior.

New worlds are generated from a size preset, a 64-bit seed, and a target land
fraction. Identical options produce identical terrain.

Generated maps initialize every tile at full natural nutrition. Full tiles remain
full when growing rivers, lakes, or climate changes increase capacity; previously
consumed nutrition still regenerates normally. Reading the Nutrient View early
does not leave newly formed lakes with partially filled nutrition.

## Current algorithm

1. Build a small number of broad, overlapping continental masses. Each mass uses
   several offset lobes so it has peninsulas and irregular edges rather than a
   single oval outline.
2. Walk a few semi-random volcanic chains across those foundations. Continental
   lobes stay comparatively low while the volcanic shields are narrow and steep,
   producing concentrated regional ridges without shrinking the landmass. A
   tightly focused summit boost raises and cools their cores without widening
   the shields, creating more snow-covered peaks. Chains remain anchored to the
   continental foundation so tiny offshore islands do not become bare summits.
3. Add several fixed-scale bands of smooth seeded elevation noise for bays,
   valleys, broken coastlines, and varied continental interiors, plus fine-scale
   relief that gives shores sharper inlets and projections. Larger presets add
   more continents and ranges instead of stretching these features.
4. Select an elevation threshold that approximates the requested land fraction.
   Procedural maps inspect their connected landmasses and add short, proportionate
   ranges to substantial secondary islands that lack mountains. These use curved
   chains of overlapping, rotated shields with noise-distorted outlines and varied
   widths and summit heights, matching the mainland's geological features. Inland depth limits
   the peaks and foothills, preserving shore elevations and leaving tiny islets alone.
   Continents, Pangaea, and Archipelago share this pass across map shapes.
   Pangaea allows more mountain coverage on secondary continents and places up to
   six separate ranges according to landmass size, preferring unused inland sites.
   Before climate, rivers, and springs are generated, narrow only large mountain
   masses. Existing small ranges retain their slopes; larger ranges keep several
   mountain tiles around each crest and descend through graded foothills instead
   of isolated one-tile peaks. Ridge detection first smooths small-scale noise;
   continuous slope curves and three smoothing passes round off peaks and junctions.
   This shared pass applies to every shape and
   terrain type, including imported Earth, Moon, and Mars relief. Lowlands, ocean
   depths, and habitat walls retain their elevations.
5. Find the largest connected below-sea-level basin and place the world's primary
   saltwater seed at its deepest tile. Disconnected basins covering at least one
   percent of the map, with a 64-tile minimum, receive secondary saltwater seeds.
   Smaller enclosed depressions remain eligible freshwater lakes.
6. Build a seeded temperature field from latitude and elevation.
7. Classify physical landforms and saltwater coastlines.
8. Build moisture from saltwater distance, freshwater, elevation, and seeded
   regional variation.
9. Classify biomes and choose the visible lowland surface.
10. Seed one active volcano if a suitable mountain tile is available.
11. Start animated springs with a size-based budget of 12–48 sources. Prioritize one
    source in two-thirds of connected snowy mountain ranges, capped at two-thirds
    of the budget. Prefer other mountains for half the remaining slots, then use
    random land sources with a shared nine-tile minimum spacing across map shapes.
    This is roughly half the former Ringworld source density. Snowy ranges may
    bypass source spacing so nearby
    ranges can each have a river; all source choices share this budget.

Elevation remains part of world state after generation. It is stored as a signed
absolute value against the original zero datum and compared with the mutable sea
level to determine submersion. Hovering a tile displays this
value together with normalized temperature, moisture, and its biome. Latitude
does not choose terrain directly; it affects temperature. Extreme cold produces
the Arctic biome on land and sea ice over saltwater without erasing landform.

The ancient shield-chain pass creates the initial geological history. A starting
volcano can continue changing elevation after generation. Each newly spawned
volcano raises a compact mountain shoulder around its vent and a lower skirt of
hills. That footprint remains after dormancy or
extinction, allowing successive adjacent volcanoes to grow natural-looking ridges.

Natural spring selection is seeded and requests twenty-four sources on a Micro world,
fifty-six on Small, and up to ninety-six on Standard and larger worlds. Fewer are used when the generated
land does not contain enough suitably spaced candidates. These springs use
the same tile-by-tile travel animation as springs created with `F`.

## Presets

Press `M` to open the new-world menu. World size and map shape are selected
independently. The current shapes are Continents, Pangaea, Archipelago, Water World,
Ring World, and Earth. Earth supports every regular size by resampling the embedded
1280 × 642 NOAA relief grid; Standard (320 × 192) is the default while
Huge retains the full source detail. Ring World offers Standard (1280 × 44),
Large (2560 × 44), and Mega (5120 × 44), at 1×, 2×, and 4× the length with the same width.
Moon and Mars are also available as map shapes at every Earth size: Micro,
Small, Standard, Large, and Huge. Their embedded 2560 × 1280 elevation
grids are derived from NASA LOLA and MOLA 5760 × 2880 products and resampled
using the same cell-centered sampling as Earth. Both use
ordinary terrain colors and climates. Earth, Moon, and Mars start with seasons
enabled at the neutral equinox position and use the ordinary seasonal cycle.
Normal ocean seeding fills the
largest below-sea-level basin and other large disconnected basins; natural
springs use the usual rules.
Source URLs, units, conversion details, and checksums are recorded in
[planetary relief data](planetary-relief.md). The assets can be rebuilt with
`tools/build_planetary_relief.py` (NumPy and Pillow required).
Standard has four teleporters and one Custodian fabricator supporting five drones.
Mega has eight evenly spaced teleporters and two fabricators supporting ten drones;
each fabricator replaces one lost drone per minute, and damaged drones repair at
the nearest fabricator.
Each game launch chooses a fresh initial seed. Select the
Seed row and type digits to replace it, or use Backspace and the left/right arrows
to edit it. Reusing the displayed seed keeps world generation deterministic.

Continents retains the balanced 38% land layout. Pangaea concentrates roughly
48% land into one dominant, heavily lobed supercontinent. Archipelago lowers land
to roughly 22% and scatters many small island groups through open ocean. Water World
keeps every tile submerged while retaining varied bathymetry and polar sea ice.

| Key | Preset | Dimensions |
| --- | --- | --- |
| 1 | Micro | 80 × 48 |
| 2 | Small | 160 × 96 |
| 3 | Standard (default) | 320 × 192 |
| 4 | Large | 640 × 311 |
| 5 | Huge (stress test) | 1280 × 642 |
| 6 | Ring World | 1280 × 44 |
| | Ring World Large | 2560 × 44 |
| | Ring World Mega | 5120 × 44 |
| 7 | Earth | 1280 × 642 |

Ring World is an artificial megastructure conservatory rather than a planet.
Its terrain is a narrow central strip cut from a landscape at least 192 tiles
tall, preserving ordinary terrain proportions instead of compressing features
into the ring's 44-tile height. Land coverage and ocean depth are calibrated
after cropping, using the playable strip.
Every large disconnected below-sea-level basin receives a saltwater source, while
small enclosed depressions remain available for freshwater lakes. The primary
source remains movable with OceanSeed; the other ocean sources remain fixed.
The OceanSeed tool can also add sources with right-click without moving the primary.
Oversized freshwater basins (more than 1,500 tiles) add a source automatically at
their lowest point if it is at or below sea level. Right-click an existing oversized
lake with OceanSeed to convert it by the same rule; this measurement excludes rivers.

Its climate varies along the ring instead of by latitude. Repeating engineered
hot, cold, wet, and dry longitudinal sections create distinct conservatory
regions. Both Standard and Mega repeat the climate set twice. Each set spans 640
tiles on Standard and 1280 tiles on Mega, doubling Mega's zone lengths. Planetary seasons are permanently
disabled for this preset. Cold climate troughs drop below the sea-ice threshold,
allowing submerged tiles in both repeating climate sets to form Ice Sheets.

Continuous steel-colored Mega Wall tiles run along its top and bottom
edges. Their structural elevation is `1.10`, just above the maximum sea level
of `1.0`. Mountains can reach `2.0`, and terrain-changing events cannot
permanently erode the walls.

### Nexus

Nexus is a rounded ten-petal megastructure available under Map Shape, with
Standard (384 × 384) and Mega (768 × 768) sizes. Clockwise from the north arm,
the temperature zones are three freezing, three cold, two temperate, and two hot.
The two remainder petals use cooler bands because the center is always hot.
Temperature blends smoothly over the full span between neighboring petal centers.
The inner region is hot, favoring an inner desert wherever natural moisture is low.
Moisture has no Nexus-specific bands or bias: rivers, lakes, coasts, elevation,
and natural variation use the ordinary moisture calculation. Seasons remain
disabled, as on Ring World; global temperature and moisture tools still work.
Each petal independently generates continental masses, volcanic mountain chains,
and layered terrain noise using its own seed and local feature scale, so terrain
does not continue across the gaps. Land coverage is measured inside the petals,
allowing their own oceans, coasts, hills, mountains, natural volcanoes, and springs
without changing the flower boundary or temperature pattern. The hot inner region
blends gradually outward into the outer petal temperatures.

Seeded terrain around the central opening blends smoothly into the petal roots.
Each arm has one teleporter, for ten total.
A continuous Mega Wall follows the entire
flower perimeter and is restored by terrain rebuilds. Space outside the structure
is inaccessible and is not rendered as playable terrain.

Standard has one Custodian fabricator at the north arm's wall tip and five drones.
Mega has two fabricators at the north and opposite south tips and ten drones.
Custodians can repair destroyed Nexus teleporters. A periodic maintenance check restores
missing branch teleporters, using a nearby tile in the same branch if the old site is blocked.

## Prototype controls

### Monarchy culture

Select **Monarchy Culture** in Culture tools and left-click an uncultured ape
village at peace. The tool bypasses the natural culture population threshold,
but the village needs space for a castle and its recruits. Monarchy can also
develop through the existing natural culture checks.

The castle replaces the chieftain with one randomly selected king or queen,
recruits one bishop with the same idle behavior as a Luddite priest, and maintains
four royal guards. The guards follow and protect their village's monarch; lost
staff are replaced while the village is at peace. Monarchy allows normal research.
Removing the castle removes the culture and restores ordinary ape roles.

Kings, queens, and royal guards use their own sprites, including sailor variants
and veteran royal guards. Bishops use their own sprite. The castle
is drawn as a gray building with three crenellations.

The game starts in Critter Tools with Plankton selected.

- `M`: open or close the world setup menu; use arrows and Enter to generate. On
  the Seed row, type digits to replace the seed and use Backspace to edit it.
- `N`: increment the seed and generate a new world.
- `Q` / `E`: cycle backward or forward through tools in the current category.
- `R`: cycle tool categories.
- Events / Colonist: click a Village to choose a valid destination automatically,
  or click a valid distant tile to send a colonist there from the nearest Village.
- Press `[` to toggle the live population chart. The window lists only species
  whose current count is above zero.
- Other / Inspect: left click a critter to show its full entity details and keep
  the camera centered on it. Right click stops following. Inspection also clears
  automatically if the followed critter dies.
- Other / Normal View, Temperature View, Elevation View, Moisture View, and Nutrient View:
  select a view to override map colors in 2D or 3D. `F` cycles Normal, Temperature,
  Elevation, Moisture, and Nutrient in 2D/free camera, or while a view tool is selected.
  In walking cameras, `F` retains its perspective shortcut with other tools.
  With a view tool selected, left click the map or the view name in the tool HUD
  to cycle forward; right click the map cycles backward. Clicking the spectrum
  also cycles forward. Other tools can edit the world while an overlay remains on.
  The bottom-right spectrum matches the war chart styling and marks the hovered
  tile's exact value. Temperature runs from blue (0, cold) through cyan, yellow,
  and red to magenta (1, hot climate), then white (1.2, lava). Moisture runs from white (0, dry) to dark blue
  (1, moist). Elevation uses charcoal, green, gold, and pale cream from -1 to 2,
  with a labeled zero. Artwork and lighting are suppressed in overlays so surface
  colors match the spectrum. Choose Normal View to restore the usual map.
  Nutrient View shows available tile nutrition, including food deposits, on a
  soft off-white at zero through lavender to dark purple at 12+ nutrients.
  An unlabeled line marks six, the maximum natural nutrition. Extra food deposits
  above six continue darkening; rivers and lakes retain their nutrient colors.
  Hovering shows the current count / tile capacity. Colors update as food is
  consumed or regenerates.
  In all four data views, river channels appear black and lakes have black
  shoreline outlines. River banks and lake interiors retain the selected view's
  colors. These markings also apply to frozen water.
  All four data views trace sea-to-land coastlines in black, including frozen seas.
  Water and ice surface sheets are invisible in data views: the underlying terrain
  carries the colors instead. Nutrient View draws critters in grayscale at 60%
  opacity so nutrition colors remain visible beneath them, including underwater.
- Terrain Tools: Elevation, River, Volcano, Stone, and Lava. Stone temporarily
  covers one tile without changing elevation before the biome reclaims it;
  Lava covers one tile and deposits `+0.03` elevation. Right click clears
  either cover.
  Lava tiles have an effective simulation temperature of 1.2 (Hot), even after
  climate rebuilds; removing the cover restores the underlying climate temperature.
  Freshwater replaces the land biome: river tiles use River, lakes use Lake,
  and ice-covered lakes use Frozen Lake. Lakes freeze and thaw with temperature;
  removing freshwater restores the biome appropriate to the tile's current climate.
  Lakes retain three nutrition. Rivers use the higher of three or the underlying
  climate biome's nutrition, while retaining the River biome and existing feeding rules.
  Rivers on mountains retain the base three nutrition without the biome increase.
  Tile inspection shows a colored preview beside the tile name, including river
  channels and lake or frozen-lake colors, without a separate Fresh Water row.
  Building inspection lists roads or bridges beneath the primary building with
  their map artwork; road-only tiles also show their infrastructure preview.
  River bridges cross a single water tile in a straight cardinal direction;
  roads cannot run along rivers or form junctions on the water. Lake and shallows
  bridges retain their existing two-tile limit. Road diagonals cannot squeeze
  past a mountain on either side, while river flow keeps its diagonal routes.
  The road planner can instead build straight tunnels through one to five
  mountain tiles, using the same per-tile routing cost as lake bridges. Dark
  openings with gray arches mark both mountain faces in 2D, 3D, and building
  inspection. Traders and other critters move directly between the road ends;
  they never occupy a tunnel's mountain tiles, and an occupied exit blocks entry.
  Right-click a tunnel with the Road tool to remove it. Changes that break a
  tunnel invalidate its passage and trigger normal road-network repair.
- Critter Tools: left click an empty valid habitat tile to spawn the selected
  Plankton, Jellyfish, Worm, Trilobite, Sea Scorpion, Nautilus, Squid, Squid Egg,
  Fish, Newt, Mega Toad, Therapsid, Monkey, Ape, Deer, Elk, Gazelle, Wolf, Crab,
  Toothed Whale, or Baleen Whale. The Plankton tool retains its stricter Deep Ocean
  requirement.
- Primitive evolution currently branches from Plankton to Jellyfish, Worm, or
  Trilobite. Worms continue to Fish or Nautilus, Nautilus to Squid, and Fish to
  Newt. Newts branch to Mega Toad or Therapsid, Therapsids branch to Monkey,
  Deer, Wolf, or Toothed Whale, Toothed Whales continue to Baleen Whales, and
  Monkeys continue to Ape; Deer continue to Elk or Gazelle.
  Every natural offspring receives a thirty-second truce with its parent's
  species. The protection works in both directions, so mutant children cannot
  immediately eat their parents and parents cannot immediately eat mutants.
  Therapsid offspring use twice the configured evolution chance, capped at 100%,
  to support their Monkey, Deer, Wolf, and Toothed Whale descendant branches.
  Ambient feeding draws from finite tile nutrition. Land capacity is Jungle 6,
  Swamp 5, Forest 4, Grassland/Taiga/Bog 3, Arid 2, Tundra 1, and
  Desert 1, Arctic 0. Ice Sheets over shelf Ocean hold 1, while deep-ocean Ice Sheets
  hold 0. Beaches are 1 freezing and 2 otherwise; Shallows are
  6 freezing, 5 cold, 4 temperate, and 3 hot; Deep Ocean is 0; Ocean is 3 cold and
  2 otherwise. Rivers and Lakes both replace the underlying tile with a flat
  capacity of 3, independent of biome and temperature. Only Worms, Fish,
  and Newts consume this freshwater nutrition; Crabs and terrestrial foliage feeders may
  cross supported freshwater tiles but cannot graze natural or deposited food there.
  Tiles regenerate one unit
  every `480 / capacity` seconds. Even Jungle takes 80 seconds per unit, so dense
  terrain-feeder populations consume nutrients faster than occupied tiles recover. Nutrition updates
  lazily when queried, and hungry critters leave depleted feeding tiles instead of
  remaining indefinitely in dense stationary clusters. A critter that starves deposits
  one edible nutrient on its tile, including terrain with zero natural capacity; this
  uses a separate byte per tile and requires no additional world scan. Plankton photosynthesize,
  so their ambient feeding neither checks nor consumes tile nutrition. Complete
  Plankton extinction recovers one Ocean Plankton after 15,000 ticks while life is enabled.
  Trilobites continue to Crab or Sea Scorpion. Worms share Trilobite survival behavior:
  they move every six seconds, inhabit marine water and Beaches, seek feeding terrain
  within five Manhattan tiles, and flee predators detected within three. They graze
  detritus in Ocean, Shallows, Beaches, and Ice Sheets over shelf Ocean, carry up
  to seven energy, and reproduce at seven energy for a cost of four. Squid and Sea Scorpions consume
  Worms only when adjacent, preserving most of the Fish and Nautilus branches.
  jellyfish consume only plankton on contact and leave worms and fish alone; fish consume or seek
  available terrain food first, then pursue Plankton as their only animal prey.
  Fish forage on their normal action in Rivers, Freshwater Lakes, and
  all Shallows, seek those tiles when hungry, remain while building
  breeding energy, place offspring across diagonal River connections, and do not hunt Newts. Fish and Mega Toads
  can shove blocking Newts into adjacent valid empty habitat.
  Fish flee nearby Sea Scorpions, Squid, and Mega Toads before hunting. Crabs may
  travel through ordinary Ocean, Shallows, Beaches, and non-Arctic land, but not
  Deep Ocean. They feed during normal actions on Beaches, Shallows, and land in
  Swamp or Jungle biomes without freshwater, detect feeding terrain within five Manhattan tiles,
  move back toward it when hungry, and reproduce throughout valid habitat,
  creating a rapidly renewing feeder population. Newts cannot eat Crabs. Every active predator except Fish consumes
  Crabs only on adjacent encounters and does not pursue them at range, including
  strikes across habitat boundaries. Cold and freezing Beaches and Ice Sheets remain valid crab habitat,
  while other Arctic terrain does not. Trilobites graze terrain nutrition in Deep Ocean
  and Shallows, including Ice Sheets over Deep Ocean, while ordinary Ocean remains transit-only, and flee predators detected
  within three Manhattan tiles. Larger critters can shove smaller blockers into adjacent open
  habitat rather than losing their movement step; Worms and Trilobites can push
  through chains of up to four Plankton in dense blooms. Active Plankton hunters still eat them.
  Slow shelled Nautiluses eat terrain food in Ocean or Shallows before hunting nearby Plankton,
  flee visible predators, and are protected from Jellyfish. Sea Scorpions and Squid
  consume Nautiluses only on adjacent encounters.
  Squid hunt fish, trilobites, crabs, newts, Sea Scorpions, Therapsids, Deer, Elk, and Gazelles
  in shared saltwater habitat. They consume Worms and Nautiluses only when already adjacent.
  They lay drifting eggs that move like Plankton and hatch when Squid prey comes
  within two tiles or when they enter Shallows. Squid and Sea Scorpions resolve mutual attacks with a 50/50
  roll; either species deals three energy damage when it wins. Sea Scorpions
  move every four seconds and hunt Fish, Crabs, Newts, Squid,
  Therapsids, Monkeys, Apes, Wolves, Ape Sailors, Deer, Elk, and Gazelles
  across saltwater and Beaches; they consume Worms, Trilobites, and Nautiluses only when adjacent, while
  Mega Toads hunt trilobites, fish, crabs, Monkeys, Deer, Elk, and Gazelles,
  choosing the nearest legal prey without species preference tiers. Therapsids hunt only Fish,
  including strikes against that prey in adjacent lakes, and move every
  six seconds, and use available Jungle, Swamp, or Arid forage within four tiles while
  below breeding energy. They eat terrain food on their normal action and hunt when
  no usable forage is available. They do not hunt Mega Toads or Wolves, but defend
  themselves with the standard 50% chance to win when either predator attacks.
  A Therapsid win deals one energy damage. Toothed Whales deal five damage,
  Wolves and Mega Toads four, Sea Scorpions, Squid, and Mega Spiders three.
  Ordinary Apes remain one-damage combatants; Dogs remain at three.
  Monkeys hunt Snails and Crabs within four tiles when below two-thirds energy and no tile food is available,
  feed and remain on Swamp, Jungle, Forest, or Bog foliage until ready to breed,
  and reproduce at eight energy for a cost of four. Deer evolve as a second
  Therapsid branch, move every three seconds, and graze Grasslands but not Forests; slower, more
  reproduction-intensive Elk evolve from Deer and can graze Grasslands, Tundra,
  and Taiga while moving every six seconds. Gazelles also evolve from Deer, move
  every three seconds, and graze Arid and Grassland
  biomes, but not Forests or Deserts.
  Deer remain valid inhabitants of Swamps and Jungles even though those wetland
  biomes do not feed them. Deer feed only on Grassland and Forest, Elk only on
  Grassland, Tundra, and Taiga, and Gazelles only on Grassland and Arid. These
  restrictions apply to natural and deposited nutrition alike.
  Deer, Elk, and Gazelles use the same open, habitable offspring placement rule
  as other ordinary species.
  Apes evolve from Monkeys, hunt all non-Plankton, non-Worm critters outside their own civilization in
  shared habitat, with assigned land Apes also hunting Worms when their home village has zero stored food.
  They forage from Swamp and Jungle foliage and must found or join a
  village before producing offspring. Assigned Apes stop hunting while their home
  village is above half food capacity; unassigned Apes continue hunting normally.
  Villages and barbarian camps above half food capacity fully feed a randomly
  selected eligible breeding ape or dog, rechecking stores after each meal until
  at or below half. Unaffordable partial meals are saved. Feasts are disabled.
  A founder spends its first reproduction event creating only a Village beside
  an available Grassland, Arid, or Beach district site. Rivers block placement of Villages
  and land districts, while Harbors are the sole exception. At five residents the village
  adds a Grassland or Arid Farm, Swamp Rice Paddy, Forest Orchard, or Shallows or
  Freshwater Lake Aquaculture when possible, otherwise
  a Harbor on a Beach or freshwater tile. Assigned Apes apply each kill's food energy to themselves until reaching reproduction
  energy, then carry only the remaining portion back to the Village or a connected district;
  a return that makes no progress for thirty seconds transfers its carried food
  automatically, preventing resident crowds from trapping food-bearing Apes forever;
  hungry assigned land Apes can consume one stored food from that village
  on a metabolism tick regardless of distance, so they do not need to return home to eat;
  capped villages alternate five-food Residential Districts with additional
  biome-appropriate food districts, falling back to housing when no connected
  Grassland, Arid, Swamp, Forest, or Shallows site remains. Grassland Farms, Rice Paddies, and
  Orchards produce four food per minute; Arid Farms produce two per minute
  and use a drier ochre palette. Aquaculture works in Shallows and Freshwater
  Lakes, producing two to five food per minute as natural tile nutrition capacity rises
  from three to six (two per minute in Freshwater Lakes), and is rendered as a teal water pen. Hovering
  a production district reports its food or wood output per simulated minute.
  Construction strongly favors sites within
  four tiles of the Village. A Residential District increases capacity
  by three. Housing beyond the amount needed by the current population becomes a ruin
  after two simulated minutes of continuous underuse. Each village may add a Harbor later if its connected building network
  reaches an open Beach, River, or Freshwater Lake tile; freshwater Harbors must
  border dry land, including diagonally. Harbor construction can also connect
  diagonally to the village building network. Harbors recruit without changing total population,
  allowing one Sailor per five residents up to four at twenty residents. Sailors
  have 12 maximum energy and replenish by hunting and the shared village feeding rules.
  They move in all eight directions through Beach, saltwater, Rivers, and Freshwater
  Lakes, including diagonal freshwater Mountain corridors and horizontal map wrap. They
  reproduce at full energy, hunt all implemented sea life except Plankton and Worms, and return their catches
  to a connected Harbor. A village may
  support one Harbor and one Lumber Camp initially, plus another of each for every 150 residents.
  Villages can build one Military District at 20 residents and another at each multiple of 50.
  Each district converts up to four civilian Apes into
  non-reproducing Ape Warriors without changing village population. Warriors hunt the species that
  prey on ordinary Apes and deal three energy damage on a successful combat roll. A Military District
  costs six wood; its first Warrior is free and later Warriors cost two wood. Infection immediately
  converts a Warrior into a regular sick Ape, preserving its identity and village membership. Villages
  remain more than twelve tiles apart.
  Village food storage is capped at five plus ten per Farm, Rice Paddy, Orchard, or Aquaculture district.
  Food districts unstaffed for more than half a simulated year become ruins;
  staffed but inactive districts retain the two-year timeout. When a village
  loses every resident, its Village and all connected buildings become unowned ruins.
  Ruins are non-operational, can be replaced by compatible Ape construction, and decay
  completely after two simulated years if they remain undisturbed.
  Every newly founded village starts with twenty of a maximum thirty wood. A three-food Lumber Camp
  can harvest connected Jungle every ten seconds, Forest every fourteen, Taiga every
  eighteen, or Swamp every twenty-four; low-yield Grassland and Arid camps produce every
  thirty-six seconds, including on biome-compatible Beaches. The first
  food district is free; later ones cost two wood.
  Residential Districts cost five food and four wood, Harbors and Military Districts cost six wood, and each
  Sailor after the Harbor's included first boat costs two wood.
  Seasonal biome changes leave Farms, Rice Paddies, Orchards, and Aquaculture standing but pause
  their production until Grassland or Arid returns for Farms, Swamp for Rice Paddies,
  Forest for Orchards, or Shallows or Freshwater Lakes for Aquaculture; districts inactive for over two
  simulated years become ruins. Housing that remains unneeded for two simulated minutes
  also becomes ruins. Coastline refreshes preserve
  Harbors through intermediate Beach reclassification.
  Villages with at least one hundred residents can rarely spend one hundred stored food to
  send an unaffiliated Ape settler with 100 energy to a valid distant village site. Settlers
  ignore predators and cross all non-Mountain land and water terrain, including sea ice
  and Stone, routing around Mountain barriers when a passable route exists. They push
  through blocking Plankton chains and shove Newts into nearby valid
  habitat; Mountains, Lava, and Ring World
  walls remain impassable. Their label and lighter Ape color persist
  until they found and join a new village. Founding resets the colonist to ordinary Ape
  starting energy and leaves one founder. Regular village founders immediately
  take an available farming role, building their first food district when possible;
  barbarian colonies keep camp roles. Later growth uses normal reproduction.
  Clicking a Village with the Colonist tool
  chooses a distant site automatically; clicking a valid non-Village tile sends one
  there from the nearest Village. Inspection shows its destination X and Y coordinates.
  A Sailor left as a village's only resident for sixty simulated seconds without taking over a food district converts into
  a same-ID colonist and seeks a valid distant site, leaving the old settlement as ruins.
  If no destination exists, it remains a Sailor and retries sixty seconds later.
  Terrestrial critters can traverse exposed Lowlands, Canyons, and Trenches.
  Wolves form a third Therapsid branch. They move every 2.5 seconds with the
  broad terrestrial diet, including Deer, Elk, and Gazelles. They engage
  Therapsids as ordinary vulnerable prey and never hunt Mega Toads, though
  a Toad that hunts a Wolf still initiates combat. Wolves and Mega Toads may eat
  adjacent Monkeys, including diagonal and horizontally wrapped neighbors, without
  prioritizing them or pursuing them at range. A Wolf's first reproduction
  selects a den site, preferring nearby Hills, and the Wolf must return there for
  every later reproduction. Reproduction stores up to five charges instead of immediately
  producing pups; once the den is full, later reproduction creates an adjacent Wolf
  while preserving all five charges. One charge creates one Wolf when ordinary prey
  moves beside the den. Stored charges decay by one every two simulation minutes,
  and an empty unassociated den disappears. Meteors, tsunami waves, and lava destroy
  dens and their stored charges immediately.
  Toothed Whales form the fourth Therapsid branch. They inhabit Deep Ocean, Ocean,
  and Shallows, move every four seconds, and scan seven tiles for animal-eating
  marine prey: Sea Scorpions, Squid, and Ape Sailors. Fish and Nautiluses are
  never prey, including adjacent encounters. They also
  consume adjacent feeder Crabs. Large land animals become prey only while standing
  in Shallows; whales ignore them on land or in deeper water. They do not eat
  Jellyfish, Plankton, Worms, Squid Eggs, or smaller land animals.
  Baleen Whales evolve from Toothed Whales with the same body size, energy,
  metabolism, reproduction, movement timing, and saltwater habitat. They eat only
  Plankton, gaining one energy per meal, and search twenty-four tiles away.
  Building Tools can be cycled like Critter Tools; the Wolf Den entry places a
  den with one charge on left click and removes one with right click.
  Other / Jump Start enables life and fills every unoccupied Deep Ocean tile with
  one Plankton, preserving any critters already occupying those tiles.
  The `[` key toggles a live, non-pausing window of extant species counts;
  each count has a colored population-history sparkline, and species disappear
  from the list when their population reaches zero.
  Monkeys, Deer, Elk, and Gazelles flee any
  nearby species capable of eating them. Six body-size levels determine both
  displacement and prey energy: Tiny 1, Small 2, Medium 3, Big 4, Large 5, and Huge 8.
  Every critter except Squid Eggs can shove Plankton, while other displacement still
  requires the mover to be larger than the blocker. If a Plankton cannot be moved
  directly or through a chain of four, the shove kills it; only legal Plankton eaters
  gain meal energy from that death.
  A lethal displacement counts as a meal only when the mover can legally eat the blocker.
  Newts flee nearby Toads. Reproduction has no species-specific terrain gate.
  Mega Toad reproduction requires eleven energy and costs six. A new offspring
  starts at three energy and its threshold-level parent retains five. Cannibalism
  is limited to adjacent encounters and restores eight energy, capped at eleven.
  Newts live on land and feed in swamps, jungles, rivers, and freshwater lakes.
  They seek only nearby tiles with nutrition remaining and do not make a map-wide
  freshwater migration after birth or evolution. Mega
  Toads hunt fish and newts locally. Toads can enter land, shallows, and
  freshwater lakes, but not open ocean.
  Mega Spiders evolve from Sea Scorpions as huge land predators that also use
  Shallows. They hunt all other critters but never each other. Other predators
  fight them with the standard 50/50 combat roll instead of being eaten outright;
  Web-caught prey remains a guaranteed stored catch. Their first reproduction builds a single Web
  instead of offspring; later reproduction is normal while that Web survives.
  Passing non-spiders become stuck, prompting the owner to return and cache them
  as food that offsets later metabolism. Orphaned and terrain-invalid Webs vanish.
- Every species may occupy Ice Sheets: aquatic critters are treated as moving
  beneath them and land critters on top. Critters stranded by terrain or climate
  changes survive and move at one quarter speed toward nearby valid habitat. They
  never voluntarily enter invalid terrain from a valid tile.
- Elevation tool: left click raises terrain and right click lowers it.
- Sea-level tool: left click raises the ocean and right click lowers it.
- Ocean-seed tool: click a tile to move the world's single saltwater source.
- Life tool: left click enables critters and ordinary biomes; right click makes
  the current and subsequently generated worlds lifeless. Lifeless worlds keep
  deserts, Arctic snow on every landform, and ice sheets but suppress other living biomes and
  do not seed plankton. Barren land appears as Stone Plains, Stone Hills, Stone
  Lowlands, Stone Canyons, or Stone Trenches. Re-enabling life lets ordinary
  biomes reclaim those surfaces gradually; beaches and mountains are never stone.
  Meteor and volcanic stone is the same biome-less state with a disturbance-specific
  recovery timer.
- Evolution Chance tool: left click adds 0.5 percentage points and right click
  subtracts 0.5, clamped from 0 to 100 percent. This controls whether offspring
  move one step down the evolution tree when they are born.
- Temperature tool: left click warms globally and right click cools globally.
- Moisture tool: left click makes the world wetter and right click makes it drier.

Select Earth in the world menu to generate it at the chosen size. Its elevation and bathymetry
come from a downsampled NOAA ETOPO 2022 ice-surface grid, with sea level preserved.
The source data are public domain under CC0-1.0. Land and ocean heights use separate
display scaling so both mountain ranges and ocean basins remain readable at tile scale.

- Volcano tool: left click spawns a new active volcano on an unoccupied tile.
- Meteor tool: left click strikes the pointed tile. Press `-` or `=` to adjust its
  magnitude from `0.0` through `2.0` in `0.1` steps. The active magnitude appears
  in the HUD. Above `1.0`, the crater and shockwave radii scale linearly, reaching
  twice their `1.0` size at `2.0`. Natural/random meteors cannot use this extended scale.
  Extended impacts retain the `1.0` crater shape and increase impact-melt flow count
  from five at `1.0` to ten at `2.0`, with flow reach also scaling with crater size.
- Evolve event: left click a critter to move it one step down the evolution tree;
  right click moves it one step back toward its ancestor.
- Watershed Shift event: left click dries one naturally generated river system
  and starts a replacement on another eligible mountain. Rivers created with the
  River tool or `F` are player-owned and never dry from this event. Automatic
  Natural Events can also produce watershed shifts.
- River tool: left click starts a spring on any Mountain or Snowy Mountain;
  right click removes the connected river and lake system.

Elevation, SeaLevel, Temperature, Moisture, and Evolution Chance repeat while their mouse button is
held. The first repeat begins after 0.25 seconds and continues every 0.075 seconds.
OceanSeed, Volcano, Meteor, Watershed Shift, Evolve, and River remain single-click tools.
- River in Terrain Tools: click a land tile to create a spring and trace it downhill.
- Arrow keys or `WASD`: move the camera.
- Hold Shift while moving: pan four times faster.
- Mouse wheel: zoom toward or away from the tile beneath the pointer.
  The minimum zoom is one pixel per tile, fitting the full 2560-tile Large Ring
  World across a 2560-pixel-wide display. The starting zoom remains eight pixels per tile.
- `H`: toggle the bottom HUD. When hidden, the map fills the full window.
- Maps smaller than the available viewport are centered horizontally and
  vertically; larger maps retain normal panning and horizontal wrapping.
- Hover a tile: inspect terrain, biome, water, elevation, temperature, moisture,
  and occupancy in the bottom HUD.

When visible, the bottom HUD reserves a fixed-height area below the map. Its World
section shows the preset, dimensions, seed, tick, sea level, ocean seed, climate
offsets. Active Tool shows controls and shortcuts. Tile shows
the complete hovered-tile inspection. Map zoom changes only the map viewport and
clicks inside the HUD never activate world tools.

Tile identity combines biome and landform in natural reading order, such as
`Arid Plains` or `Forest Trench`. Mountains omit the biome name and display as
`Mountain`, or `Snowy Mountain` for Arctic peaks. Frozen saltwater displays as
`Ice Sheet`. Elevation is shown separately as a numeric value.
Freshwater lakes on Arctic tiles display as `Frozen Lake` in the water row while
retaining their freshwater identity and numeric depth.
Hovering any freshwater lake tile also shows `Lake size`: its connected tile count
and percentage of the whole map. Only lake tiles connected north, south, east, or
west are counted, including horizontal map wrap and frozen lake tiles. Rivers do
not contribute to the count or join separate lakes; river hover has no lake-size
row. Counts are cached per lake and refreshed when lake tiles change, so hovering
large lakes does not repeat a flood fill every frame. This is an inspection aid;
it does not add ocean seeds or change lake filling.

Beaches use their temperature band rather than the inland biome label: `Freezing
Beach`, `Cold Beach`, `Temperate Beach`, or `Hot Beach`. Their sand palette shifts
from pale frozen shore through muted and temperate sand to warm golden sand.

Meteor impacts excavate an irregular circular basin, raise a stony rim, and lay
thinning ejecta around it. Small impacts form simple bowls. Large impacts develop
flatter, terraced floors and central peaks; the largest add a peak ring. Impact
melt enters the existing animated lava-flow and cooling system instead of
appearing all at once. Higher magnitudes also throw distant fragments that make
smaller secondary craters along a loose downrange corridor.

Each impact launches an expanding, slightly irregular circular shockwave. Its
strength fades with distance and removes critters as its visible front reaches
them. The wave itself does not erase biomes: only the crater, rim, and ejecta are
temporarily stripped to stone, so distant land keeps its biome identity.
River basin searches follow a proven route toward ocean before selecting the
route's highest saddle as the lake surface. This lets large irregular craters fill
past their internal bumps. Each filled depression starts a downstream river at
its spill tile, and that river repeats the process without a channel-length cap
until it reaches ocean or joins another watercourse.
- Escape: exit.

## Planned extensions

- Explicit world climate settings and rain-shadow evaluation.
- Plate-based mountain chains and tectonic boundaries.
- Watershed-scale drainage generation.
- Strategically meaningful mineral and fuel deposits.
- A generation report containing terrain proportions and timing.

See [climate and biomes](climate-and-biomes.md) for the temperature and moisture
fields that classify plains and uplands.

See [geology and hydrology](geology.md) for live elevation changes, springs,
rivers, lakes, and the planned erosion model.

Continents, Pangaea, Archipelago, and Ring World deepen submerged elevations
without changing the land threshold. About three quarters of submerged basin
elevations exceed the deep-ocean threshold before coastal shallows and ice are
classified. Deep Ocean supplies no natural tile nutrition, but Plankton can
photosynthesize across all ocean depths, including beneath sea ice;
Ocean supplies 3 nutrition when cold and 2 otherwise. Earth and All Ocean retain
their existing elevation generation.
