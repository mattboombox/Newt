# Current design rules and decisions

This records the latest accepted direction, not every intermediate request.
Inspect source/tests before changing precise values.

## Galaxies, stars, and travel

- Airborne first/third-person world movement conserves velocity across key
  release and camera turns. Thrust accelerates instead of replacing velocity;
  X brakes smoothly into a gravity-countering hover while held, with visible
  orange jets; releasing it resumes gravity. Solid/water contact ends free
  flight. Ground walking, swimming, tunnels and commanded-critter cadence retain
  their existing controls. Jump/walking momentum carries into airborne flight.
  World flight uses 24 units/s² ordinary horizontal acceleration (96 boosted),
  and vertical propulsion compensates local gravity so every size remains flyable.
  Landing stops airborne velocity. In-world flight has no speed cap, including
  during arrival; system/galactic flight retain their separate speed rules.
  Ground step-ups and floor-following corrections never seed vertical launch
  velocity. Contact clears cached launch momentum. Inertial planetoid movement
  transports heading across cube-face seams, and entering player view preserves
  valid positions on floating habitats rather than relocating them to a center.
  Ordinary Planetoid gravity scales by diameter relative to Standard: Micro 0.25x,
  Small 0.5x, Standard 1x, Large 2x, Huge 4x. Other ordinary finite maps use square
  root of area relative to Standard, clamped to that range. Standard acceleration
  is the existing 40 world units/s². Shells, rings, cylinders, Nexus and floating
  platform habitats always use 1x. Gravity affects the player, not critter timing.
  The world HUD labels gravity beside radiation as Low (below Standard), Normal
  (Standard), High (above Standard) or Crushing (the maximum 4x gravity).

- Flying/falling off a world in first/third person enters System Flight rather
  than the overview. Departure retains heading, places the avatar 1.35 image radii
  from its world center plus chase-camera clearance (minimum 0.02 radii), reducing
  the apparent size jump when the system image replaces terrain, and reduces launch velocity to gentle
  drift capped at one hundred-thousandth of that image's radius per second.
  Departure drift always points outward and held movement keys resume space
  thrust without requiring release. The source world cannot recapture the player
  until they have cleared twice its image radius; the clearance frame still skips it.
  Orbital drift does not act until clear of the departure-world entry area. WASD thrusts,
  with a 0.5-unit/s post-world-exit cap for three seconds after departure,
  followed by an eight-second smooth relaxation to normal limits. Normal space
  acceleration is 0.45 units/s², boosted 3.6 units/s², in both system and galaxy
  flight. Boost tops out at 15 units/s. Releasing Shift retains earned momentum,
  including while holding ordinary thrust; 6 units/s limits ordinary acceleration
  from lower speeds rather than forcibly slowing boosted motion. X braking uses
  smooth exponential deceleration (rate 2/s), also during world entry momentum.
  Space/Left Ctrl move up/down, Q/E roll, Left Shift boosts, X brakes. System and
  galactic flight coast with their existing velocity when idle, without automatic
  orbital capture, slowdown or a player orbital line. Target-lock assistance and
  the gentle world-departure speed limits retain their separate rules.
  Mouse/arrows steer, middle click
  frees/captures the mouse, C retains perspective switching. M/Esc opens the normal
  system map. V also enters first-person flight directly from either system or
  galaxy free camera, preserving the overview eye/heading with zero momentum;
  C then switches to third person, and V returns to the map. Galaxy-map C keeps
  its connection-toggle shortcut. Overview entry beyond the system boundary
  requires outward movement before transitioning to the galaxy.
  Thruster exhaust points opposite active movement thrust, including strafing,
  reverse and vertical/diagonal movement in space and worlds. Third-person space
  braking (X) fires from side nozzles along the velocity being cancelled; plumes
  fade as speed falls and require active braking input. Roll fires opposing side
  jets; forward/reverse/brake exhaust is slightly pitched for visibility, with
  near/far flames layered around the avatar. Flight thrusters have no smoke trails.
  Shift makes translation thrust blue and 65% wider, with one centered plume;
  ordinary thrust uses dual orange plumes. Blue and orange emissions have separate
  fade tails, including when releasing Shift while maintaining ordinary thrust.
  Roll and braking plumes stay orange, and Shift does not change roll/brake speed.
  Automatic camera-lock turning has no thruster animation. Lateral interception
  corrections show orange side jets. These follow actual guidance
  adjustments, fade when the correction ends, and do not change flight physics.
  Side-correction nozzles sit beyond the avatar silhouette, with longer, brighter
  low-power plumes so small automatic adjustments remain visible.
  World marker squares (including starter diamonds) are clearly green for Complex
  life and a softer green for Simple life; sterile worlds retain neutral outlines.
  Flight into an unvisited system holds the departing galaxy sky behind its
  generation progress bar, never substituting the free-camera system scene;
  the fade into the live system starts after generation completes.
  In spaceship mode (system/galactic flight), the wheel adjusts the
  third-person chase distance; Z cycles first-person 1x/2x/4x field of view, without
  changing player position or momentum. Manual M from a world still opens that map directly.
  In world and spaceship modes, fully wheeling into the minimum third-person
  distance enters first person; wheeling outward in first person returns directly
  to close third person, while wheeling inward in first person does nothing. Z remains
  available in world, system and galactic flight.
  Perspective changes preserve avatar position/heading.
  In System/Galactic Flight only, clicking a world/system toggles a heading lock;
  neighboring systems in the system sky can also be locked. With the mouse
  captured, clicks use the central crosshair. Middle click frees the pointer.
  Locking turns smoothly; T acquires the crosshair target while unlocked and
  clears an existing lock. World locks predict orbital motion. Holding W
  with a world lock assists interception by matching orbital velocity and shedding
  sideways momentum within normal acceleration limits. While any destination is
  locked, lateral drift is corrected even without W, preserving closing/receding
  speed and matching an orbiting world's sideways velocity. Manual strafe/vertical
  input overrides that correction on its axis; X takes priority. Automatic-only
  corrections use normal acceleration and orange adjustment jets, without main
  or boost exhaust.
  World-entry collision uses relative swept movement of ship and world.
  Guided W also applies smooth automatic approach braking based on the remaining
  distance to the world-image entry boundary, using velocity relative to the
  orbiting world. It sheds excessive closing/sideways speed but retains gentle
  inward motion, shows brake jets, and works under Shift without boosting braking.
  A/D strafing and Space/Ctrl vertical adjustments can be combined with guided W;
  S reverses manually and X brakes. A white lead circle connected to the targeted
  world shows the same predicted interception point used by heading assistance.
  Q/E retain manual roll controls.
  A neighboring-system lock survives entering Galactic Flight; arrival
  at a world/system or returning to a map clears it. Lock/unlock use distinct
  pitches of an original synthesized beep. The themed flight HUD shows lock name
  and distance beside speed only while locked (neighbor distances use galactic
  units). Locked square/diamond markers have four outward ticks, with an edge
  arrow for off-screen targets. Thrust/brake/roll flames briefly fade on release,
  retaining their last exhaust direction instead of abruptly disappearing.
  Shell-world system images look through a polar opening with a slight tilt to
  reveal the inner terrain while keeping the port prominent. Flying out of a
  world crossfades its departing view into the live system-flight scene over
  0.7 seconds, with flight controls active during the fade.
  Cylinders hand off to System Flight once the avatar is eight units beyond an
  open end or outside the hull, releasing the rotating habitat frame promptly.
  Active world thrust remains visible beyond habitat rims/under the hull, where
  there is no ground clearance to measure; passive falling still has no flames.
  Flying through a populated world image loads it directly in the same perspective,
  approaching the contacted hemisphere on ordinary planetoids. Arrival places the
  avatar outside every world with body-scaled close clearance instead of the
  exit ceiling, reducing the image-to-world apparent size jump. Nexus lift is
  accounted for. Incoming flight velocity is converted into surface coordinates
  and retained, with steering/braking and unrestricted in-world acceleration.
  Solid planets and boards aim inward/downward toward terrain; board positions
  are inset from edges, and spawn height clears the actual local surface.
  Engineered-world arrivals preserve speed and align toward a valid
  deck/hull surface; Nexus entry uses the nearest real platform. Crashes work on
  Nexus, ring, cylinder and shell surfaces. Ring/cylinder arrivals start just outside
  the nearer open side/end, clear its rim and angle onto the inner deck. Shell arrivals
  start outside the nearer polar port and angle past its mega-wall collar toward
  the far inner terrain. Both retain entry speed, use bounded swept substeps to
  stop at first solid contact, and guide gravity along the approach until contact.
  Ordinary shell flight
  falls outward through polar openings; exterior gravity never pulls it back in.
  Mega ring
  entry clearance stays below the automatic space-exit ceiling. First/third-person
  habitat cameras stay above solid floors, excluding real tunnels and openings;
  chase cameras cannot treat the inside of a ring floor as exterior space.
  Gas giant contact produces sound and expanding puffs tinted to its gas layer only, without
  terrain allocation, cratering or simulation impact waves. Dust projects away from solid contacts.
  Surface crossing is
  clamped on impact. Hard landings throw dirt; very fast arrivals cause a small
  meteor impact. Open-water landings throw blue spray at the actual water surface,
  and meteor-strength player impacts also launch a small tsunami there. Landing
  particles use the world viewport so their position stays aligned in chase view.
  Impact material is captured before cratering: translucent clear-blue ice shards,
  white snow/Arctic debris, gray mega-wall fragments with gold sparks, green biome
  fragments, tan Desert/Arid/beach sand, stone-colored rock, and glowing lava bits.
  Mega-wall sparks scatter along independently varied paths as emissive +/* shapes
  with additive halos; visual scatter does not consume simulation random draws.
  Gas puffs expand/rise rather than behaving like solid debris. These variants
  share the existing bounded particle budget and do not change worm-digging effects.
  Hard player impacts (speed 12+) break nearby ocean/lake ice for 30 simulated
  seconds, radius one tile or two at meteor strength (speed 120+). Repeated impacts
  refresh the deadline. Climate rebuilds keep the hole open without changing actual
  water temperature; expiry restores ice only if current climate still freezes it.
  Underlying submerged glaciers remain intact. Topology-aware offsets cross seams;
  terrain replacement clears these temporary openings.
  The exterior chase camera must not treat
  outside hull space as buried terrain. World arrival uses the
  existing local flying/walking controls. Swept collision catches fast passes;
  the departure world cannot recapture the player until they leave its entry area.
  Worlds pause during system/galactic flight as in map views. Crossing beyond the
  outermost system orbit plus a margin enters Galactic Flight with heading, roll,
  perspective and momentum retained. A 0.7-second crossfade fades the departing
  system scene out as the live galaxy scene fades in; flight controls stay active.
  Entering a system uses the reverse crossfade: captured galaxy fades out while
  the live solar system fades in. First-visit loading completes before this fade
  starts, and M/Esc or entering a world cancels any remaining scene transition.
  Flying into a system marker resumes system
  flight near its outer boundary; unvisited systems generate before resuming.
  M/Esc opens the corresponding normal map, and N regenerates the viewed scale.
  Galactic flight has a Connections button and L shortcut. Off hides every link,
  including links from the system just left; normal galaxy-map focus-link behavior
  remains separate. Middle click frees the cursor to use the flight button.
  Cosmetic twin flames trail the third-person avatar, stronger under thrust/boost
  and visible only during player-controlled thrust, never during passive coasting
  alone. In worlds they appear while actively thrusting in flight, including
  controlled descent, with
  the avatar's feet more than two tiles above ground or water; walking, swimming
  and short hops have no thrusters. World flames respect terrain depth and restore
  graphics state. They do not affect simulation fire or heat.
  Sustained in-world airborne movement or controlled vertical flight ramps from 1x to 10x over five
  seconds, resetting on release or landing. Shift remains an additional boost.
  Space ascends; Left Ctrl controls descent with the same acceleration and landing
  limits. Releasing vertical controls restores ordinary gravity without boosting it.
  Walking, swimming, commanded-critter movement and gravity retain normal timing;
  surface traversal still subdivides movement for seams/tunnels. Accelerated
  world departure still applies the gentle system-flight velocity cap.

- In world free camera, right-drag pans in 2D and 3D when the selected tool has
  no right-click action. Existing secondary tool actions and Command take priority;
  menus and walking cameras do not start a drag. Middle-drag still rotates.

- Press or hold minus to zoom out or equals/plus to zoom in, including numpad minus
  and plus. World tools with magnitude or screenshot size controls take priority.
  First person steps through 1x, 2x and 4x. Other cameras use wheel zoom steps.

- Galaxies default to 1,000 systems, also the cap. Shapes include Ring,
  Irregular, and spirals with 2/3/4/6 arms. Spirals share the improved six-arm
  treatment, including a populated center.
  Web is retired from selection/random generation; its old numeric value maps to
  Irregular without shifting the remaining shape identities.
- Non-ring shapes gently concentrate systems toward the center while preserving
  minimum spacing and the outer shape. Ring distributions keep their central gap.
  Every galaxy shape adds a faint blue-violet glow based on local system density,
  including along rings. Density is cached at generation and the glow follows
  the 3D camera projection; no shape or distance-to-center filter applies.
  Galaxy star markers shrink continuously with distance, without a minimum-size
  floor; their click targets retain padding for selection when zoomed out.
- Every galaxy has exactly one reserved supermassive black hole at the center.
  Ordinary black holes can occur elsewhere. The central object is larger, has no
  heat/radiation, consumes its inner two orbit positions, and is excluded from
  ordinary random selection/binaries.
- Connections form a local web rather than a long string. Normally at most three
  connections, with about one sixth of systems eligible for four. Distance limits
  apply across shapes, with necessary connectivity bridges treated specially.
  In galaxy view, C toggles connection lines. They start hidden except for
  links to the focused system. Labels appear only for
  focused/hovered systems.
- In system view, G opens the galaxy and H focuses the current system's starter
  world (including a starter moon), as does the H: Starter button. Systems without
  a surviving starter have no starter button and H does nothing. The Home system /
  Set Home button is removed from system view. In galaxy view, H or the Home button
  focuses the home system without starting travel. Original
  starter systems retain starter status; regenerating the current home system
  also creates a starter world. Other fresh systems need no starter.
- Common stars: red dwarf, yellow, orange, red giant. Exotic: blue supergiant,
  white dwarf, neutron star, black hole. Brown dwarfs are especially rare;
  nebulas have separate weighting in the rare group. Actual probabilities live
  in `SystemStarSettings.cs`, superseding earlier simple rarity proposals.
- Binaries are roughly one third where eligible. Companions can mix common and
  exotic small stars; they are not forced into the primary's rarity group.
  Red giants, blue supergiants, nebulas, and the central black hole are excluded
  from binaries.
- Brown dwarfs are striped/dwarf-sized and have a Freezing innermost orbit.
  Blue supergiants have two innermost available Infernal orbits. Neutron stars
  strongly irradiate. Radiation is spectral with atmosphere/field shielding,
  including background exposure on airless unshielded worlds. UI shows exposure
  rather than the calculation. Do not replace the model with flat subtraction
  without a design request.
- Nebulas have no heat/radiation, visually engulf the first five orbits, and are
  large in world skies/galaxy view. Star apparent size follows size and distance;
  dwarfs/neutron stars are smallest, red giants larger, blue supergiants larger again.
- World clicks focus at the default system angle; galaxy clicks preserve galaxy
  angle. Wheel zoom visits worlds/systems. Leaving a world focuses that world at
  the default system angle; leaving a system centers it closely in galaxy view.
  Do not jump unnecessarily to the star or restore an awkward orientation.
- Connected neighbors only appear as clickable sky/system stars, tinted by host,
  with close pairs for binaries. Voyages travel world → system → galaxy →
  destination → system. Neighbor squares/counts appear in orbital overlays.
- `N` regenerates the viewed world/system/galaxy. Active Command Settlement blocks it.
  System/galaxy loading retains the overview with a themed progress bar. World
  regeneration has its own modal progress panel with real generation phases,
  per-platform work and warmup progress. Fresh simulations generate separately
  from the game thread; UI/render setup and retained-world terrain changes stay
  on that thread. Every stage is drawn before its main-thread work begins.
  Empty orbits keep their
  creation squares but do not show orbit lines.

## Worlds and starters

- Starter systems normally have 4–7 primary worlds within capacity; other systems
  have one through available capacity. Rare boards: at most one per system.
  Natural megastructures: at most one per system. Earth/Mars maps are rare and
  cannot be starters; Marble and gas giants also cannot be starters.
- Initial starters are Standard sized and can be eligible moons. Ordinary starters
  use safe orbital climates, except dark-host artificial-star planetoids retain
  their potentially Subzero orbit temperature. Moisture is Very Low through High, atmosphere Normal,
  life Complex, initial field Strong. Starter regeneration randomizes moisture
  within those limits and shielding among safe choices, keeps Normal air, and
  follows orbit for ordinary-world temperature.
- About one fifth of starter shape selections choose a megastructure; luminous
  hostile hosts can require one. Dark hosts also allow artificial-star planetoids.
  Ring/shell/Nexus/cylinder starters can have engineered
  temperatures from Freezing through Scorching independently of orbit. Do not
  force all of them to Temperate.
- Natural megastructures can rarely be Mega sized; rings/cylinders also have
  intermediate Large sizes. Shell/Nexus choices are Standard or Mega. Regeneration
  and Edit World Randomize preserve size; explicit Size edits can change it.
- Gas giants are surface-free planetoids, always Large/Huge, Thick air, Strong
  field, Sterile. Navigation sits just above the cloud body with units slightly
  embedded. No ordinary elevation, biome, moisture, volcano, or seasonal temperature
  simulation; seasons affect tilt only. They can spawn in Temperate zones too.
- Giant colors favor tan/brown/red/orange when hot and blue/green/purple when cold.
  Ordinary solid worlds may independently have Thick air; they are not giants.
- Edit World's Rings row is now **Additions**. Gas giants can select Floating
  Platforms, mutually exclusive with rings/artificial stars. This is a separate
  engineered terrain habitat above a surface-free gas host: 1–5 seeded circular
  platforms, mega-wall rims, and a connected random bridge network. Platforms
  follow the globe's curvature; bridges follow great-circle arcs. The gas surface
  remains traversable between them. A single platform needs no bridges.
  Each platform has its own Continents/Archipelago/Pangaea/Marble map, moisture
  level and optional temperature override, editable through **Edit platforms**;
  selecting the addition opens that editor to the right of Edit World. Both windows
  remain interactive, including the Regenerate World button. Count selects 1–5
  platforms; natural generation still chooses a seeded random count. The
  Randomize button rerolls count, per-platform maps/moisture/temperatures and shared
  air without changing the world's seed. Starter settings retain Normal air,
  nonzero moisture and Freezing–Scorching temperatures.
  shared Air control applies to all habitats while the gas host remains Thick. A platform
  temperature set to World inherits the ordinary climate; an explicit temperature
  is locally uniform, with shared atmosphere warming and terraforming still applied.
  P1–P5 labels identify them in free
  camera. Changing one platform's settings preserves the seeded arrangement.
  Habitat atmosphere, life and temperature controls are separate from the host's
  permanently Thick/Sterile gas layer. Moisture is applied locally during climate
  rebuilds, and None platforms cannot receive natural spring sources. Bridge
  decks remain dry and walkable; freshwater stays within habitat disks.
  During generation, terrain near bridge mouths eases toward deck elevation over
  a short, size-scaled approach. This grades mountains and deep shoreline terrain
  into the crossing while preserving distant terrain and mega-wall borders;
  climate rebuilds do not repeatedly flatten the approaches.
  Wall heights use the same mountain/water clearance and gradual wall slopes as
  ring worlds, ignoring the neighboring gas navigation cells. Platform backing
  is mega-wall gray and sits 0.6 world units above the gas navigation surface.
  Volcano placement, successor vents, lava flows and lava deposits reject gas
  navigation tiles outside the habitats; stale off-platform vents are removed.
  Habitat clouds use the low Nexus cloud level relative to the platform, with
  their entire cell footprint inside non-wall habitat tiles. Their geometry stays
  attached to the habitat mask while the weather field evolves, preventing wind
  from carrying clouds through the walls; precipitation shares that placement.
  Eligible gas giants without rings or an artificial star have a 1-in-30 natural
  platform chance. Naturally generated platforms have independently rolled maps
  and moisture. The gas host still has zero stored terrain tiles. Its rendered
  cloud body appears below the terrain and in captured system images.
  Eligible planetoid starter rolls have a one-in-ten chance to start on a Large
  gas giant's platforms. Starter habitats keep Complex life, Normal air, Strong
  shielding, procedural starter maps and independent Freezing–Scorching climates.
  They occupy protected starter orbits, retain the starter marker on the habitat
  world, and cannot be replaced by a starter moon, rings or an artificial star.
  Starter regeneration accepts platform additions and reapplies starter limits.
- Meteors/weapons/magic/damage and custodians work on giants. Impacts are atmospheric
  effects without craters, lava, lingering radiation, or cloud holes. Teleporters
  and field generators/dampeners are allowed. HUD says Atmosphere with its color,
  not a missing magenta tile. No ordinary sky above their navigation layer.
- Moons are planetoids, Standard or smaller. Standard parents allow one, Large
  two, Huge three. Ordinary Standard parents have a one-quarter moon chance.
  Giant count weights before size caps: zero 3/12, one 4/12, two 4/12, three 1/12.
  Eligible moons can be starters. Parent magnetic protection applies.
- Edit World's Additions row also offers Artificial Star for parent planetoids
  (including gas giants) and boards. It is mutually exclusive with physical rings,
  and unavailable on moons/engineered habitats. Eligible ringless parents have a
  1-in-20 random chance. Dark starter systems may roll a planetoid instead of
  forcing a megastructure; that planetoid always receives an artificial star.
  It keeps the orbit temperature plus the normal heating, with no habitable
  temperature override. Star choices are Red (+1), Orange (+2), Yellow (+3), Blue
  (+4), growing in visual size with heat. Random stars choose among all four;
  guaranteed dark starters initially receive Red. Heating adds to atmosphere
  warming and caps at Infernal. Its heat is constant, reversible,
  and separate from configured temperature. It produces no radiation.
  It orbits with the existing small artificial-sun appearance and provides local
  daylight for dark hosts. Its sprite stays bright for dark hosts; with a luminous
  host/companion it dims at local night without reducing its heat bonus.
- Moons cannot have rings. Standard parents cannot have both a ring and a moon.
  Rings: one-third chance on giants, one-tenth on ordinary planetoids. Colors vary;
  rings remain visible through clouds, transitions, and from moons. Spacing and
  labels must avoid misleading overlap.
- Shell worlds are inward planetoids with mega-wall pole openings/gray undersides,
  no separate clipping outer shell/round rim. Fly-through of the opaque internal
  sun flips controls/orientation as on other inward habitats. Cylinders have a
  light rod. Ring/Nexus worlds around dark hosts without luminous companions have
  central suns, visible in world images and zoom transitions.
  Nexus artificial suns sit above the mega walls/petals. Their simulated day/night
  cycle has full daylight when on and switches the sprite off at night; sky,
  terrain, critters and held critters share that light cycle without solar sunset
  tinting. Disabling day/night keeps the artificial sun on.

## Climate, moisture, life, and colors

- Glaciers require freezing local temperatures as well as their existing moisture
  and summer-temperature conditions. Crossing into non-freezing temperatures,
  including local heating or seasonal temperature updates, schedules the existing
  gradual 30–120 simulated-second thaw without requiring a global world edit.
  Refreezing can cancel a pending thaw; permanently cold seasonal glaciers remain.

- Mega Slugs forage in Grassland as well as Forest, Swamp, Jungle and Bog.

- World moisture UI order: None, Very Low, Low, Normal, High. It controls sea
  level/water supply and river amount, not blanket tile overrides. None permits
  no rain/rivers. Very Low seas/rivers are below Low; Low max sea level is in
  trenches. Marble is smooth but varied enough for oceans and permits rivers.
- Infernal always has None moisture; Scorching permits None/Very Low/Low.
  Tiers are Subzero, Freezing, Cold, Temperate, Hot, Scorching, Infernal. Subzero
  is entirely cold. Lava is a level with high stone protruding above it.
- Subzero is one temperature category at every orbit, with no extra hidden cold.
  Thick air warms one step: all Subzero baselines become Freezing, and Hot becomes
  Scorching. Artificial-star warming stacks with this. Atmosphere chemistry/freezing
  is not simulated; gas giants retain their Thick atmosphere.
- None/Trace air forces Sterile, including when reduced again. Adding atmosphere
  alone does not seed life/biomes. Thick permits Sterile or Simple, not forced life.
  None world moisture forbids Complex. Random fields/air/moisture/life are equally
  weighted among eligible choices subject to starter/environmental constraints.
- Sterile: no natural critters/living biomes; manual critter placement upgrades to
  Simple. Simple: plankton and descendants, no living biomes. Complex: full ecology.
  Physical Desert exists without Complex if air exceeds None; Arctic also requires
  moisture above None. Desert has no inherent nutrition and does not become
  irradiated wasteland as a nutrition-state conversion.
- Terraformers spread biomes, upgrade Sterile toward Complex subject to caps, and
  become ruins when finished. Atmosphere/field/temperature buildings must not
  secretly seed biomes. HUD offsets show building temperature/air/shield effects.
- Per-tile moisture: Parched below 0.15, Dry below 0.33, Normal below 0.67, then
  Wet. Parched is not another WorldMoisture enum choice. Hot+Parched Desert;
  Hot+Dry Arid; Hot+Normal Savannah; Hot+Wet Jungle. Other Parched temperatures
  produce stone or Arctic if cold enough. Parched cannot rain; Dry can. Special
  moisture view includes Parched.
- Savannah is the renamed old Arid, retaining old color. New Arid is muted richer
  desert, not bright orange. Deserts are tan again. River beds use local stone;
  warm beaches lighter/tanner stone, cold-temperature beaches untanned stone.
- Plankton can spawn under ice sheets. Mountain-tall glaciers follow mountain
  movement rules without food. Preserve full nutrition across seasonal biome changes.
  Ice sheets do not slow critters; movement timing uses the exposed frozen surface
  even when water lies below it. Existing undead open-water slowing still applies.
- World editing preserves critters/buildings where possible, avoids the old slow
  animation, and need not regenerate for color-only changes. Stone previews live
  while cycling. A request for all climate fields to preview live was withdrawn.
- Stone patches/veins are irregular, deterministic, coherent at wraps/face seams,
  available on any orbit. Mixed/Black Glass are removed from selection/randomization
  but retained as reserved legacy enum values. Atmosphere color is separate.
  Thick-air sky gaps should fit atmosphere color, and dark cloud layers must leave
  water/ice readable. Preserve non-Thick sky behavior.

## Critters and conflict

- Mutation births and evolve/devolve changes do not check or prefer suitable
  habitat, movement terrain or food biomes for the new species. Offspring can be
  stranded and succeed or die through the normal simulation. Births still need
  free space within the map and respect solid mega walls; ordinary non-mutant
  fish breeding retains its water preference. Earth Worm → Sandworm retains the
  explicit Desert/Arid biome trigger, but neither its head terrain nor its new tail's
  habitat can veto that mutation. Sandworms have a grace period for unsuitable
  terrain rather than dying immediately after such a mutation.
  Sea Worm's three mutation branches include Earth Worm. At the default total
  evolution chance of 0.5%, this branch averages about one Earth Worm per 600
  successful Sea Worm births. Open-ocean births are allowed, but Earth Worms there
  can subsequently starve; birth permission does not grant habitat immunity.
- Ordinary predator hunt trigger: below four-fifths maximum energy, distinct from
  general hunger and species exceptions. Sea scorpions detect five tiles like
  squid; squid stay faster. Toothed whales: damage 6, movement interval 3.5 seconds.
- Deer feed grassland/forest/Savannah; gazelles also the new Arid. Elk strictly
  grassland/tundra/taiga. Goats traverse mountains/snowy mountains and feed on
  grassland/non-snowy mountains. Non-snowy mountains provide one nutrition only
  goats can use. Therapsids do not feed on Arid.
- Monkeys adjacent-eat most harmless critters except plankton/jellyfish, respecting
  other explicit exclusions; this does not imply distant pursuit. Internal Worm's
  displayed name is Sea Worm.
- Sea Worm keeps the legacy internal `Worm` identity and uses `sea-worm.png`.
  Sea Worms prefer aquatic terrain food and can hunt/eat Plankton when that is
  unavailable, using their existing five-tile awareness and seven-second movement
  interval. Energy/reproduction stats stay the same; Trilobite/Earth Worm diets
  are unchanged.
  Earth Worm is a separate tiny, harmless soil detritivore using `earth-worm.png`,
  with its own tool and Critterpedia entry. Sea Worm offspring can become Earth
  Worms regardless of the offspring's terrain. Earth Worms feed naturally in
  swamp, bog, jungle and forest. Snails also forage in forests alongside their
  existing wetland diet; freshwater and beach restrictions remain. Ordinary
  animal-eaters and all Sea Worm predators can
  consume them as small adjacent prey, while specialist supernatural/filter diets
  remain unchanged. Their maximum/starting energy and reproduction threshold/cost
  match Sea Worms (maximum energy 7, reproduction cost 4); their tiny food value
  and detritivore diet remain their own. Feeding does not consume their whole turn.
  Burrowing prefers deposited death/carcass nutrition over natural biome food,
  including when full; an explicit player destination still has highest priority.
  Deposits can be eaten on any reachable soil, including beaches, without giving
  Earth Worms ordinary beach forage. Occupancy, range and water restrictions still
  apply to these food targets.
  On a tile with edible deposited remains, an autonomous worm stays and feeds at its
  normal rate until the deposits are exhausted, then resumes movement on the
  last-bite turn. Full worms wait for normal hunger/reproduction; they do not waste deposits.
  Worms already in water can consume its deposits before escaping to shore; this
  does not permit land-origin water travel or ordinary freshwater forage. Player
  orders override this autonomous feeding stop.
  Successful burrows have a 35-simulated-second cooldown. Between burrows, worms
  crawl to adjacent safe soil tiles on their normal movement turns, respecting
  occupancy, reservations, seams and diagonal clearance. First burrows and failed
  shore searches are not delayed by a cooldown; it starts only on a successful dig.
  Earth Worms can dig up to 12 connected soil tiles, passing beneath occupants but requiring
  a free emergence tile. Worms starting in open water can tunnel through the bed
  to dry soil within the same 12-tile range, at normal movement speed. This also
  works for rivers/lakes and commanded move orders. Water is transit only: they
  cannot emerge in it, or enter it once a route has reached soil. Worms starting
  ashore cannot tunnel across water. Mega walls, mountains and frozen ground
  remain barriers. Exposed stone, glaciers, ice sheets and Arctic biomes cannot
  be dig origins, transit or emergence tiles. Bare unbiomed land is stone;
  unbiomed beaches remain sand and open water remains eligible for one-way escape.
  These digging restrictions do not prohibit ordinary crawling or mutation births.
  Sandworms can spawn and move in Desert and Arid, with half-speed movement while
  their head is in Arid. Both biomes also permit Earth Worm mutation into Sandworms.
  Digging does not create magical teleport effects. Earth Worms
  alone have a 1-in-20 chance per eligible Desert/Arid movement turn to transform into
  a two-segment Sandworm, preserving identity
  and requiring space for its tail. Sea Worms cannot make that transformation.
  Each visible burrow gets a sink/emerge effect; the old 128-effect rejection cap
  is removed. Off-screen events are culled and dirt particles have a per-frame
  budget. Brown dirt and gray stones use the spring-spray motion. At fast speeds,
  emergence follows the live worm instead of an old hop endpoint. Effects do not delay movement,
  change collision/hunting rules or invoke magical teleport effects.
- Staffed dry/yellow Savannah farms produce three food per simulated minute;
  normal farms four. Do not restore old lower dry-farm production.
  Farmers can consume natural nutrition on their own active work tile without
  leaving it, respecting energy caps and feeding blocks. Automatic food buildings
  prefer the highest food output among legal types/sites (orchard wood does not
  count as food). Villages establish two completed food districts before automatic
  lumber camps, retaining staffing, costs and expansion cooldowns. Player placement
  remains unrestricted by this construction order.
- Uneaten critter deaths deposit half the direct `FoodEnergy` (body-size value),
  rounded down with a minimum of one nutrition, once, including freezing,
  starvation and combat deaths. Plankton are excluded: no death nutrition or
  carcass. Sea Scorpion carcasses yield two nutrition. Consumed prey gives its
  food to the hunter without another tile deposit; inter-world transfers are not
  deaths. Whale carcasses use that same reduced value; Sandworm carcasses divide
  one reduced total across their segments instead of multiplying it per segment.
  All nutrition-producing bodies share the visible **Carcass** marker and HUD
  name, showing remaining body nutrition until it is eaten. Ordinary corpse
  tracking is a portion of deposited food, not an additional food source. Frozen
  bodies keep their ice-cube appearance until disturbed/thawed, without a duplicate
  bones sprite underneath in normal view. Nutrient view shows carcass markers in
  2D and 3D, including frozen deposits and deposits beneath water/ice.
- `CarcassFeeding.cs` defines one diet for ordinary, large and frozen carcasses.
  Scavengers are Sea/Earth Worms, Crabs, Trilobites, Nautiluses, Fish, Squid, Newts,
  Snails, Mega Slugs, Sea Scorpions, Therapsids, Wolves, Dogs, Mega Spiders,
  Mega Toads, Monkeys, and all living apes/traders regardless of village. Jellyfish, Deer,
  Elk, Goats, Gazelles, both whales, Plankton, Squid Eggs, Custodians, Liches,
  Vampires and all undead do not eat carcasses. Sandworms retain their separate
  live-prey/growth behavior. A bite transfers one nutrition on a movement turn,
  stops at full energy, and removes a frozen body's ice visual. Excluded grazers
  can still consume their usual natural plants or non-carcass nutrients without
  eating a body on the same tile. Critterpedia Details shows the carcass rule.
- Sandworms survive 60 simulated active seconds with any segment outside Arid or
  Desert. Their entire body returning to suitable habitat resets that timer.
  Stranded worms can cross other passable dry land and prioritize a bounded
  search for suitable habitat. Ocean, glaciers, mountains, walls and lava are not
  new movement surfaces; ordinary damage/hazards still apply. Held/frozen time
  pauses exposure. Arid movement remains half Desert speed.
- Terrestrial death on freezing tiles can leave a frozen body; aquatic critters
  below ice sheets do not. No floating ice cubes on ordinary water. Death deposits
  tile nutrition; consumption removes remains. Predation feeds the hunter without
  an extra cube. Living units sharing a remains tile stay normal-sized/outside it.
- Albino apes: 1/1,000, inherited by offspring, no job or disease restrictions.
  Missing alternate art falls back to normal same-role art. Deliberately ignore
  colored war/culture headbands for albinos; they still fight normally. Alt Sprite
  also switches ancient/ordinary custodians. Sick/undead have appropriate variants.
- Frozen sprites stay opaque at night; undead albino eyes glow. Building eyes,
  openings, and geothermal orange use existing glow handling aligned underwater.
- Defenders send half toward attackers, half patrol. Nuclear War is player-only,
  not natural technology/events. One 1-Mt missile per military district, at most
  one per target. Military first, then civic targets, village-center fallback;
  stagger launches, 50% retaliation. Single-building settlements get one target.
  Barbarian Nukers travel/detonate on arrival or death. Close missiles must not
  spiral into terrain because of turning limits.
- Fear unrecruits war apes and causes random fleeing with blue/purple punctuation.
  Comets are manual-only, magnitude 0–1, glacier/white icy trail, one moisture step
  per impact irrespective of magnitude, respecting environmental limits.
- Pickup carries critters across galaxy travel and places without ordinary habitat
  restrictions. Shockwaves remove clouds above the affected area.

## Critterpedia and general UI

- Species-only tree. Ape jobs/headbands/sailors/veterans belong under Ape; vampire
  settler/sailor under Ape Vampire. Dog/Undead Dog include wolf-dog variants. Undead
  occupy a disconnected tree section; Lich stays separate. Vampire Plague unchanged.
- Individual appearances unlock when an actual instance appears on the current
  world, even offscreen. Unseen variants including albinos stay blacked out. Cards
  slowly cycle discovered variants. Available art or UI previews are not sightings.
  Sandworm appearances use the head sprite; both live segment rendering and the
  bounded offscreen survey record that appearance despite the segmented renderer.
- Counts are current-world population and unique individuals ever present, not
  accumulated job changes. Click current count/live discovered variant to pan to
  an instance. Details show diet/stats/traits, no redundant prey/hunting or footer.
  Single-appearance species default to Details. Movable/expandable window respects
  HUD/top-left buttons, with scrollable variant galleries.
- Welcome controls opens on launch; movable/mouse-closable, opened by top-left `?`.
  Text is brief/grouped, no fake save/load. Speed arrows clickable, below minimum
  pauses, speed value toggles pause. Auto enables after inactivity and is capped
  at 1× with zero critters. Zero-critters life status needs no zero count.
- Cursor light is free-cam only, covering nearby tiles/critters/buildings and carried
  critter; not a first/third-person lamp. Middle mouse toggles walking mouse capture.

## Command

Implemented, not merely proposed. Other → Command selects one ordinary village or
an individual critter. For villages the left HUD becomes resources, selection,
Army/Build/Stop/building choices, and End. Village control stays in free camera;
individuals can also use first/third person as described below. Regeneration and
world editing are blocked while active. Leaving the world for system/galaxy travel
automatically ends control.
Resources use the economy-view colors and show one signed projected net per minute
beside each stock. Negative net rates are red; stock amounts retain their normal
resource colors. Food subtracts expected consumption, wealth subtracts wages and
building upkeep, and all include applicable tribute. Wood has no recurring upkeep;
one-off purchases debit stocks immediately rather than becoming recurring costs.
Construction choices are sprite buttons;
building names and costs appear on hover, with food green, wood brown, and wealth
gold matching resource colors.
Building costs stay visible while placing; the cost display is red when the
settlement cannot afford the selection. Zero-cost resources remain omitted.
A flat tile square marks a move destination, and a red square follows the current
attack target. Settlement population sorting
includes Last controlled (most recent first, reversible), tracked per world/session.

Box selection prioritizes owned military over civilians when both are covered.
Shift-click toggles an individual unit; Shift-drag adds the newly picked units
without clearing existing selections. Military priority applies to the newly
dragged group, leaving previously selected units intact. Ordinary click/drag
still replaces the selection. Shift is captured when the selection gesture starts.
Regular apes can still attack critters. Right-click issues formation/move or target
orders with adjacent walking steps and normal movement timing, not catch-up bursts
or long transport hops. New/repeated orders preserve the next scheduled movement
or attack time; clicking cannot grant extra steps/hits. Right-click closes command
tabs when it issues no order (including over the panels or with no selection),
and cancels building placement. Successful world orders keep the tab open.
On a training button, right-click first refunds one queued unit of that kind;
only a click with nothing to refund falls back to closing the tab.
Stop releases selected units to normal AI. Civilians waiting
at their destination return to normal AI after ten simulated seconds (checked on
their movement turns); military units keep their orders until stopped/reordered.
Attacking another village starts war; an **enemy civilian target** makes
it Blood War. Sending one's own civilians does not by itself. Existing alliance
and war restrictions apply.

Command targeting an ape with a village opens control of that village; homeless
apes remain individual commands. Dragging draws only the selection rectangle; unit scanning and military priority
are applied once on release, including Shift add/remove behavior. Construction shows colored food
and wood stocks alongside the existing colored costs. Ordinary Apes deal 3 damage;
other ape roles retain their own damage values.
Attack orders mark wolf dens, spider webs and enemy buildings with red sprite
boxes in 2D and 3D, like critter targets. Ordinary movement retains its white tile
marker; destroyed or no-longer-hostile structures clear their target marker.
Commanded routes plan past temporary traffic and resolve collisions on each step.
Friendly commanded units can exchange places in narrow passages; terrain, held/
frozen units, reservations and hostile units remain blockers. Military water routes
use the same sailing eligibility when building and reusing cached paths.

Orders against wolf dens and spider webs start Predator Culls. Targeting an enemy
settlement building starts its normal war. Targeting a wolf, web-owning spider or
nearby toothed whale can also start a cull. Explicit predator attack orders remain
valid even when local cull setup fails (including beyond its radius); 3D clicks
use the full visible sprite bounds rather than a small center-point target. Whale culls track toothed whales within
16 tiles of the village; web culls track the web's spiders and remove the web on
victory. Both reuse wolf-cull recruitment/combat/history. Whale/spider attacks can
trigger retaliation at the existing wolf-retaliation odds. Commanded villages
never automatically conscript civilians; trained military units without explicit
player orders can join/follow the campaign. Stop releases orders back to this AI.

Autonomous villages with conscripts idle through three simulated minutes of peace
send all their conscripts on a reachable nearby barbarian raid or predator cull.
Predators/dens/webs use a 16-tile radius; camps use 32 (ordinary villages are spaced
at least 28 tiles apart). Searches are local. If no campaign can start, conscripts
demobilize instead of waiting indefinitely; offshore units land before reverting.
No additional civilians are conscripted for these expeditions.
Survivors, including conscript veterans, return to unemployed apes afterward;
offshore survivors land before changing role. Professionals keep their roles.
Commanded villages never initiate these expeditions automatically.

Controlled villages have an Auto build toggle beside Auto reproduction, Off each
time command starts. On restores automatic construction, housing/shanty management
and culture development; Off prevents new automatic building decisions without
canceling existing jobs. Settler launch and autonomous war declarations stay paused. Farming/research/reproduction/staffing
and survival continue subject to the reproduction/recruitment controls below;
other villages remain autonomous. Explicit orders use real pathfinding/combat.
Player units still hunger. A controlled village does not automatically surrender,
abandon itself during war, or lose through army-ratio checks while it still has
residents. Combat damage, deaths, and actual building destruction still apply.

Auto reproduction is a command-HUD toggle, Off each time control starts. Off stops automatic resident ape/dog
births and surplus growth feeding for this village; ordinary feeding remains.
Ending command restores normal autonomous reproduction. Train opens a shared
recruitment panel; clicking an empty village/residential building chooses that
ape-training location. Remaining available fertility is shown in the HUD/panel,
and the training header includes the settlement's unemployed ape count.
Training buttons show sprites and current count/capacity; names and colored
resource costs appear only on hover, with a reason if recruitment is unavailable.
Zero-cost resources are omitted from construction/training tooltips; free choices
show only their name. Chiefs are player-recruited through Train while controlled,
with the existing five-resident requirement, one-chief limit, and no resource cost.
Uncontrolled villages keep automatic chief recruitment.
Training uses a shared settlement queue: one unit at a time, ten simulated seconds
per unit. The active button's background fills with progress; each button's corner
shows how many of that kind are queued, including the active item. Queueing pays
the cost immediately and reserves capacity, recruits, and fertility. Right-click
cancels the most recent queued item of that kind and refunds its exact payment;
the active item can also be cancelled. Paid queues survive ending/switching command.
Invalid recruits refund automatically; blocked completion waits and retries at a
bounded rate. Stable village identities prevent a replacement village inheriting
an old queue. NPC recruitment and births respect pending reservations.
An ape costs the normal reproduction food amount (currently 6) and uses one birth
from a reserved eligible resident on completion, inherits albino appearance, and
requires housing plus a free tile at/adjacent to the chosen owned birth building.

Warriors, sailors, and scholars recruit existing available civilians in place,
retaining one civilian. Conscript recruitment is instant, available outside war without
a military district, and costs 1 wood + 1 wealth.
Shift-click recruits up to five, stopping when resources or available unemployed
residents run out; each recruit pays the normal price and one civilian remains.
Conscripts deal 3 base damage and
wear war/culture headbands (blue outside war). The recruitment button matches the
war-side or culture headband instead of always showing blue. Optional albino headband art still
falls back to the existing albino role. Professionals deal 4 base damage, have no
headbands, cost 2 wood + 2 wealth without first-recruit discounts, and retain
timed training. Capacity is four professionals per military district; conscripts use
available unemployed residents instead of professional slots. Both choices are
offered when districts exist. NPC district recruitment uses the same professional
prices. Paid manual conscripts are not charged again for war and remain recruited
after peace. Existing veteran bonuses and professional wages remain unchanged.
The Train panel can dismiss selected conscripts back into unemployed apes while
their village is commanded. This clears their orders and active war membership,
preserves identity/home/position, and gives no resource refund. Professionals and
other villages' units cannot be dismissed through this action.
Sailors use the existing harbor/population limit and first-recruit discount; two
scholars per library. Markets recruit
traders, and trader guards are separately purchased, with existing routes, costs,
and capacity requirements. Automatic specialist/paid hiring is suspended for the
controlled village, including paid civilian war conscripts; already-trained soldiers
can fight. Farming, lumber staffing, existing scholars' research, and other
villages' recruitment continue. Recruitment does not teleport existing residents.

Construction uses connected valid sites, resources, population/staff limits, and
worker build time. Idle apes can bootstrap construction. Choices include farms,
lumber, housing, military, library, market, harbor, shanty, and qualifying
castle/temple development. No free-build bypass. End restores AI; paid jobs can
finish. Village identity checks end control if it disappears. This remains local
light control rather than a global empire system.
Purchased shanty construction costs 2 food. Controlled villages with Auto build Off do not automatically
create or remove shanties; NPC emergency overflow housing retains its existing
behavior and is distinct from purchased construction.

Individual Command uses the same free-camera entry, End/travel cleanup, destination
and attack markers, normal movement cadence and combat. Clicking an occupied tile
chooses its critter; clicking a settlement building without a critter chooses the
village. Individual control suppresses automatic breeding; Reproduce requests one
normal lifecycle attempt, requiring normal energy, fertility, space and species
rules. Stop releases movement/attack orders; End restores autonomous breeding.
While commanding an individual, V enters/leaves first person and C toggles
first/third person. WASD chooses adjacent tile steps relative to the camera;
only the camera interpolates between positions. Input uses the normal simulation
movement deadline, terrain/occupancy/topology rules, game speed and pause state.
Shift/Space do not grant a commanded critter extra speed or free flight. Releasing
movement holds position (existing explicit attack orders may continue); leaving
walking view restores free-camera orders. Village Command remains free-camera.
Left click (or hold) in a walking view buffers an attack on the aimed critter for
the next normal action turn. Mouse capture uses the crosshair; a free cursor uses
the pointer. Ordinary attacks require melee range and do not automatically chase.
Repeated clicks cannot bypass the existing timer or damage rules. Stop cancels a
buffered attack. Sandworms retain their normal adjacent swallowing behavior.
Walking uses normal strength, species, terrain and occupancy rules for shoving
and swaps, rather than stopping at every occupied tile.
Sandworms retain cardinal contiguous-body movement. Ending command or losing its
critter returns to free camera. The real critter is shown in third person rather
than a duplicate ghost, and its own sprite is hidden in first person.
Individual commanded killers, including owned Lich undead, gain the victim's food
energy regardless of diet, capped at their maximum. Ordinary lethal encounters
and command attacks use this reward once, including defensive kills; consumed
victims do not also deposit nutrition/frozen remains. Lich conversion and zombie
reanimation still retain their bodies. Uncommanded diet/feeding rules are unchanged.
Wolves build dens and mega spiders webs at their current valid site for the normal
energy cost. Wild apes/vampires retain village/lair founding rules; liches can found
a necropolis after the existing kill milestone. Feed requests one normal action
using local terrain food, available village/web stores, or adjacent edible prey.
It retains existing orders, cannot accelerate through repeated clicks, and permits
explicit feeding above the automatic hunting threshold without changing diet,
habitat, combat or prey protections. No food is created by the button.
Feed is hidden and unavailable for non-metabolic critters: liches, custodians,
undead warriors/beasts, squid eggs, and sandworms (which have separate swallowing
and growth rules). Ordinary undead apes/canines retain their existing feeding.
The Lich Magic panel only exposes its own abilities: summon existing escorts with
the normal recall cooldown, toggle raising undead from nearby ruins (On by default),
and heal for ten stored kills while standing on its own necropolis. Healing and
escort recall are manual while commanded; uncommanded liches retain automatic
behavior. The HUD shows kill reserve instead of fertility for a lich.
Damage is displayed beside current / maximum energy.
The displayed critter's actual sprite (including its appearance/job) sits beside
its name; settlement headers show their building sprite. Aimed target boxes use
the rendered critter's height and footprint, including swimmers and flattened
under-ice sprites. Command picking looks through transparent ice to the seabed;
other tools retain their existing ice picking. Swimming command cameras stay
below the water/ice rather than being lifted to the surface.
When exactly one owned unit is selected, the name, energy and damage describe
that unit; empty or group selections show the commanded leader. Action buttons
follow the selection: Lich magic/necropolis controls require the Lich selected,
and selecting only undead closes its magic panel. A single undead shows only its
own applicable actions; Feed (where supported) targets that undead. Groups without
the Lich retain movement, attacks and Stop. Selection never changes army ownership.
A commanded Lich's owned undead (including ruin-raised and converted undead)
support click, drag, and Shift selection with
the same move/attack/Stop orders. Other liches' undead are excluded, and selecting
an undead group does not drop the Lich through military selection priority.
General player-tool spells are not available through Lich Command. Commanded lich attacks retain undead conversion
and kill credit. Ordinary uncommanded critters remain autonomous. Atmospheric-world
custodians can also receive movement orders without creating a solid terrain grid.
