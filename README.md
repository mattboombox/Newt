# Newt

> **Development handoff:** Start with [AGENTS.md](AGENTS.md) and the maintained
> [current project context](docs/context/README.md), especially on a new machine.
> Sections below contain historical controls, generation rules, and balance values.
> Where they differ, use current context and source/tests. Save/load is not implemented.

Newt is a deterministic ecosystem simulation in C# with
MonoGame.

Newt's north star is an autonomous living terrarium: species evolve and establish
themselves, civilizations rise and fall, and player control remains an optional
way to inhabit the simulation. Read the full [product vision](docs/vision.md).

## System view

Press **M**, click the world name in the HUD, or choose **System (Save/Load)**
from the view menu. All four orbits start occupied by random worlds, with the
player in the temperate orbit. Boards and planetoids can start Small or Standard;
other shapes start Standard. Shapes are unique except for
planetoids (at most two), whose map types must differ. Manual creation is
unrestricted. Click an
empty orbit marker to create a world; select an occupied world for **Visit**,
**Edit**, **Rename**, or **Destroy**. Edit opens its current generation settings;
**Regenerate World** rebuilds that orbit, while closing the menu cancels.
Double-click a world to visit directly. Four extra
outward wheel steps at maximum zoom also open the system view.
With the Teleport tool selected, clicking a visible sky-world image travels
there instantly without the zoom animation; terrain in front still blocks it.

The sun, worlds, orbit paths, and sky images use one shared 3D scene. A camera
travels from the active world to a fixed-distance, sun-centered overview and back.
Celestial positions are projected directly through that camera, with image size
reflecting physical world dimensions across all shapes and overlap ordered by
distance. Preview cropping preserves that common world scale.
Day/night motion rotates the shared celestial frame relative
to the world; zooming never separately moves the sun or planets.

Select **Orb** in Special Views (or cycle with **F**) to draw the system's orbit
paths in the world's 3D sky while keeping normal terrain and critter rendering.

Only the visited world's simulation runs. Other worlds retain their state in
memory and appear as transparent full-shape previews. Visits preserve free,
first-person, or third-person mode and arrive high above the destination surface.
Rotate freely around the sun using arrow keys or middle-mouse dragging.
Enter applies a rename and Escape cancels editing. Regular tools, views, and the
HUD are unavailable in the system view.

A critter held with Pick Up follows the cursor into system view and stays held
when visiting another world. Place it on a suitable empty tile there to move it
between worlds; unsuccessful placement leaves it safely held.

In first or third person, walking past a ring, cylinder, or Nexus mega wall
allows a fall into space. Falling 64 tiles below the habitat opens system view.
Flying to a height of 512 also opens system view. Nexus flight uses consistent
world height across petals and openings. Players can move beneath boards and
habitats without snapping up; rising firmly into a solid underside returns them
above the surface.

Orbit lines, squares, and labels fade in after departure and fade out early
during Visit. Other worlds remain visible through both zoom directions. Their
previews are captured at full brightness, with strong sky tint when seen in
daylight and original colors at night. Daylight fades in during approach and fades out faster when
leaving. Crossing a habitat boundary fades the sky over time while the sun keeps
moving. The shared star field has subtle blue, red, yellow, and orange tints.

Disk saving and orbit climate offsets are still pending; worlds currently last
only for the running session.

## Magic

Magic tools include Raise Undead, Mass Teleport, Teleport, Banish, Rage,
Resurrect, and Flash Freeze. Use **- / =** to change pulse size. Banish sends
critters to random other worlds with suitable habitat and leaves stone behind.
Banished critters show a green arrival pulse when their destination is visited.
Shockwaves use fixed 1×1×1 cells in 3D, including weapons and events; tsunami
cells are transparent ocean-colored water without emitted light.
Rage lasts two simulation minutes. Flash Freeze holds temperatures at zero for
one minute, then warms over thirty seconds; frozen critters die when thawed.
Raise Undead consumes ruins and creates independent undead. Only directly raised
undead get an extra warrior/beast life; their infections remain ordinary zombies.
Resurrect restores living apes/dogs/wolves, ruins, and stone-covered biomes.

## Prerequisites

- .NET SDK 10.0.300 or newer (including newer major versions and prerelease SDKs)
- MonoGame 3.8.5 project templates

```powershell
dotnet new install MonoGame.Templates.CSharp
```

## Build, test, and run

```powershell
dotnet restore Newt.sln
dotnet build Newt.sln --no-restore
dotnet test Newt.sln --no-build
dotnet run --project src/Newt.Game/Newt.Game.csproj
```

Press Escape to exit. Press **Tab** to switch between **2D and 3D**.
In 2D, planetoids unfold into four equatorial faces with the two polar faces attached above and below.
In 3D, press **V** to switch between the free camera and first person.
While in a character view, press **C** to swap **first person ↔ third person**.
This changes only the camera perspective: position, walking/swimming height,
under-ice state, and look direction are preserved. **C** has no effect in 2D or
the 3D free camera; use **V** to enter first person.
In any 3D view, press **L** to cycle render distance **Max → Medium → Low → Max**.
Max is the default and keeps the original view distance. Medium and Low draw
up to 64 and 32 tiles ahead, with extra allowance for free-camera orbit distance
so zooming out keeps the focused terrain visible. The setting carries across
3D camera modes and world regeneration for the current session.
Entering first person with **V** randomly chooses a critter sprite for the player.
Every **C** press that enters third person chooses a different random critter
sprite, including cosmetic variants but excluding sandworm parts; returning to
first person leaves the choice unchanged. Third person
follows this slightly translucent, blue-tinted ghost at the same sprite scale as
other critters in the walking views. The ghost is
only a visual player marker: it does not occupy tiles, shove critters, or take
part in the simulation. The chase camera pulls closer when terrain, ice, or a
bridge deck would obstruct it, including on curved ring worlds.
Both walking views share the same position and height when switching between them.
They walk at surface height with smooth **WASD** movement and **Shift**
to move faster. Move the **mouse** or use the **arrow keys** to look around:
**Left/Right** turn, and **Up/Down** look up/down. Mouse look needs no button held.
In water, release **Space** to sink, hold **Space** to swim up, or hold **Left Ctrl**
to sink faster. Ice and bridge decks support walking; swimmers can pass below ice.
The zoom wheel is ignored in both walking views. The cursor releases
when menus open or the game loses focus. Press **V** from either walking view to
return to the 3D free camera, or press **Tab** to return to 2D. Walking follows
curved ring worlds too.
In 3D, terrain forms columns whose heights follow elevation, while buildings
and critters face the camera in both yaw and pitch, remaining visible overhead.
Ocean and lake surfaces share a subtle, nearly neutral translucent sheet.
Lakebeds use the same depth-shaded blue as unfrozen 2D lake tiles.
Frozen oceans and lakes have slightly translucent ice sheets in both views,
with land critters on top and
aquatic critters at the bed beneath them. Frozen ocean beds retain ocean colors;
frozen lakebeds retain lake blue.
Use **WASD** to move relative to the camera, **Shift** to move faster,
**middle mouse drag** or the **arrow keys** to rotate and tilt, and the
**mouse wheel** to zoom. All 3D maps can tilt up to 60 degrees above the horizon
while the camera stays above the terrain. Hover and click terrain to inspect or use the selected
tool, including on column sides. Repeated map copies provide seamless camera
wrapping east–west; north–south edges remain finite. Picking any copy selects
the original tile. Wide 3D views show each longitude once, shifting the visible
map seam as the camera pans instead of repeating the world many times.
Nexus worlds remain finite in both views and never wrap.
The 3D zoom-out limit adapts to the viewport so it accommodates the widest 2D
view without zooming in when switching. Entering 3D starts directly
overhead, north up, with a view scale based on the current 2D zoom.
Returning to 2D centers on the terrain under the 3D screen center and selects
the nearest supported zoom based on projected tile size, including tilted views.
The simulation retains its world's original topology when changing views.

Choose **Other → Screen Shot** to save a PNG from the current camera to
**Desktop/Newt Screenshots**. Use **+ / -** to select a resolution (720p through
8K, including the default **3840 × 1240** Steam hero size), then left-click to
capture. The image renders at the selected size regardless of monitor resolution.
The tool hides the first-person crosshair; capturing hides the HUD, and **H**
brings it back.

Press **F** to cycle map charts, including **Infrastructure**.
Gold lines show roads and bridges,
cyan lines show known sea trade routes, and orange lines trace tunnels across
their mountain tiles. Water remains dark blue and rivers and shorelines retain
their chart markings. Settlements, markets, harbors, and teleporters stay visible;
other buildings fade. Traders and their escorts remain in color, while critters
pursuing them or remembered as threats by escorts appear in gray; other critters
are hidden. Bridges use a darker gold than roads. Sea routes reflect discovered trade
paths and current journeys rather than every possible crossing.
Each harbor pair shares one sea path in both directions. Blue lines run only
from harbor to harbor; dock-to-shore access remains part of the road layer.
Naval trade requires at least 50 residents in each harbor settlement; routes are
rechecked when a settlement crosses that threshold.
Harbors can be built on rivers and lakes as well as coastal shallows. Naval trade
can follow connected inland freshwater, including on worlds without oceans.
Automatic harbor placement prefers available coastal shallows, falling back to
lakes and rivers when no valid coastal site is available.
Each village has at most one harbor and receives a free market at 50 residents,
without needing stored resources or an existing trade connection. Markets are
the road nodes; harbors connect directly to their market. Village centers are
not road terminals. A harbor keeps one access path until it becomes blocked,
so district expansion does not add overlapping alternatives. Older center-based
networks are normalized to market connections. Traders stop and exchange cargo
at markets, then choose their next
market destination. Both endpoints need a market before traders can depart.
Boarding and landing use the harbor, and a blocked harbor must clear before a
trader can pass through it.

Autonomous village construction uses lumberjacks: a crew walks to a reserved
site, shown as timber scaffolding, and contributes five worker-seconds of work.
Multiple lumberjacks build faster and pause their lumber production while working.
Castles and Luddite temples follow the same construction flow, activating their
culture on completion. Shanties remain immediate; food districts and the first
lumber camp can be built without lumberjacks to bootstrap early villages.
Manual building tools retain direct placement.
Lumberjacks have high traffic priority within their own village, preferring safe
position swaps with friendly apes and dogs, including traders and military roles.
Combat reservations and blocked terrain still prevent unsafe swaps.

Ring worlds form a closed, inward-facing ring in 3D. The camera follows the
circumference on a rail, with movement and rotation relative to the local surface.
Terrain, water, ice, roads, buildings, critters, and tile picking follow the curve.
Standard (1,280 × 44), Large (2,560 × 44), and Mega (5,120 × 44) all close at the seam.
Zoom is limited to the ring interior; 2D remains the unrolled map.

For an animal-only run, select **Sentience** under World Tools and right-click
the world to disable monkey-to-ape evolution, then generate a fresh world.
Left-click with the tool to enable it again. The setting defaults to on and
persists across world regeneration. Other evolution continues normally;
existing apes and manually placed apes are unaffected. The Evolve tool also
respects this setting when evolving monkeys.

Press **G** for automatic simulation speed. It measures tick cost and sustained
frame slowdown, selecting a sustainable rate from 0.25x to 32x instead of using
population limits. It slows down promptly and increases speed gradually when
performance recovers. Manual speed controls turn auto speed off.
Auto speed tolerates moderate frame slowdown (roughly 30 FPS at the default
60 FPS target) and ignores isolated budget overruns before reducing speed.

## Publishing for Windows

```powershell
dotnet publish src/Newt.Game/Newt.Game.csproj -c Release -r win-x64 --self-contained false -o dist/Newt
```

The application is published as `Newt.exe`; distribute the whole output folder.
This build requires the .NET 10 runtime. Use a fresh output folder when replacing
older releases so the former `Newt.Game.exe` does not remain alongside it.

The executable icon is generated from `Content/Sprites/Critters/newt.png`, the
same sprite used for the game window. After changing that sprite, run
`./tools/Update-AppIcon.ps1` in PowerShell on Windows before publishing. The icon
contains seven sizes with nearest-neighbor sampling and transparency masks to
keep the pixel art crisp at small sizes.

The current prototype supports deterministic generated worlds, camera movement,
zoom, and tile inspection. See [world generation](docs/world-generation.md) for
controls and algorithm notes. Live elevation editing and animated freshwater are
described in [geology and hydrology](docs/geology.md).

The implemented temperature, moisture, Arctic, tundra, taiga, bog, grassland,
forest, swamp, desert, arid, and jungle model is documented in
[climate and biomes](docs/climate-and-biomes.md), together with cold, temperate,
and warm ocean environments.

## Project structure

For a hands-on extension guide, see [Adding critters and buildings](docs/adding-critters-and-buildings.md).

- `src/Newt.Simulation` — deterministic rules with no graphics dependency.
- `src/Newt.Game` — MonoGame input, timing, rendering, audio, and platform host.
- `tests/Newt.Simulation.Tests` — fast headless behavioral tests.
- `docs` — architecture, performance budgets, and decision records.
- `Newt` — legacy Python prototype retained temporarily for reference.

Read the [product vision](docs/vision.md),
[canonical emergent scenario](docs/emergent-scenario.md),
[architecture](docs/architecture.md), and
[performance contract](docs/performance.md) before adding simulation systems.

Seasonal planetoids use a 23.4-degree axial tilt with a fixed orientation in the solar system. Their northern and southern seasons follow opposite halves of the actual orbit; visiting a world synchronizes its climate to the current orbital position. Tilt changes only the celestial frame, preserving local terrain, tile coordinates, and walking cameras. Planetoids with seasons disabled retain zero tilt.

Starting worlds independently randomize seasons on/off for boards and planetoids, or engineered zones/uniform climate for ringworlds, cylinders and Nexus worlds. Seasonal boards share the 23.4-degree, orbit-aligned tilt; seasonless boards and planetoids remain upright.

In system view, press N to wipe the entire current system and generate four fresh worlds using the startup rules. The system view stays open; world names, previews, carried critters and queued travel are discarded.

Magic includes Cure (green shockwave, removes infections and restores undead apes/dogs/wolves and vampires to living forms) and Vanquish Undead (pale violet shockwave, destroys undead and liches without reanimation while sparing living critters). Cure preserves existing living jobs and leaves terrain unchanged.

World setup/edit offers Normal, Thin, None and Trace atmospheres. Thin keeps oceans, sparse clouds, rain/snow and one-third the Normal natural river-source budget, with dry interiors and wetter shores. Trace has a faint sky, sparse ice clouds and occasional snow, no liquid oceans or natural rivers, permanent cold-basin glaciers, and no spontaneous life. None has black sky and no weather or liquid oceans. Both Trace and None cause 1 breathing damage per 5 simulation seconds with the same undead/vampire/custodian immunities; Thin uses that rate but exempts aquatic non-mammals. Starting worlds always use Normal atmosphere. Non-starter generated Mars maps use Trace; other non-starter worlds randomize all four levels. Manual atmosphere choices remain available.

Systems now have five orbits: Hot, Temperate, Cold, Freezing and outermost Subzero. Subzero is also selectable in world setup: its colder latitude climate leaves most land arctic with a narrow milder equatorial band. Explicit Uniform climate remains uniformly frozen. The system overview frames all five orbits; startup and N regeneration fill the new slot using the existing shape, size, climate and Mars limits.

Airless frozen basins are permanent Glacier terrain, seeded once from the mean generation climate. Glaciers retain the ice palette but are solid ground, provide no food or underwater habitat, create no beaches and do not grow or shrink during seasonal climate refreshes. Normal and Thin worlds retain their existing seasonal sea/lake ice.

The top-left menu includes Edit World, opening the same settings as the system editor for the currently visited world. Regenerating updates that orbit and its preview in place, preserves the world name, and leaves other worlds unchanged; Cancel keeps the current world.

Regenerating through Edit World while visiting preserves the current player/camera position, walking height and flight state, view direction, zoom and 2D pan. Normal visits from system view retain their arrival camera behavior.

World travel selects a random arrival tile, preferring dry ground and avoiding mega walls, lava and Nexus gaps. Teleporting through a sky image places walking players directly on the surface; ordinary visits retain their arrival from above. Ocean-only worlds fall back to the water surface.

Banish and Mass Teleport shockwaves affect the first/third-person player once per pulse when standing on the ground or swimming. Airborne players and free camera are unaffected. Banish moves the player to another world with a green arrival effect; Mass Teleport relocates them within the current world. Player checks run every simulation tick so high speeds cannot skip the front.


Normal and Thin atmospheric worlds now seed permanent land glaciers when estimated peak-summer temperature stays below freezing and moisture is at least the non-dry threshold. Seasonal temperature amplitude is included in this estimate, so winter frost alone cannot create glaciers. Rivers, lakes, oceans, sea ice and lava/stone covers are excluded. Glaciers are seeded once at generation and remain fixed through later climate refreshes; sea/lake ice remains seasonal. Airless worlds retain their existing frozen-basin rule.

Five-orbit startup and N regeneration now guarantee three planetoids, with at most one Earth map type and one Mars map type across the entire system. Non-starter worlds independently randomize all four atmosphere levels (Mars defaults to Trace); the temperate starter always has Normal atmosphere. Existing shape uniqueness and at-most-one Small planetoid rules remain in force. Manual world creation remains unrestricted.

Click the sun in system view to choose Yellow Star, Red Giant, Red Dwarf or Blue Supergiant. Giants permanently destroy worlds in engulfed inner orbits and hide those orbit slots (one for Red Giant, two for Blue Supergiant). Surviving orbital climates shift warmer by one or two steps, or cooler by one for Red Dwarf with Subzero as the cold limit. Changing back reopens empty slots without restoring destroyed worlds. Star size/color also changes in world skies; N starts a fresh system with the normal star.

Radiation uses integers from 0 to 100. Stellar exposure is star power * 9 / (orbit index + 2)^2 (integer division); star powers are Red Dwarf 8, Yellow Star 40, Red Giant 160 and Blue Supergiant 640. Magnetic shielding leaves 100%/50%/10% for None/Weak/Strong; atmosphere leaves 100%/90%/50%/10% for None/Trace/Thin/Normal. Their remaining fractions multiply and round down, so Yellow Star + Normal atmosphere + Strong shielding has zero background radiation. Shielding defaults to Strong and remains independent of atmosphere.

Tile stellar radiation varies from the world baseline: elevation relative to sea level contributes up to +/-20%, and stable seed/coordinate noise contributes +/-12%. Water transmits 75% down to 50% with depth, and ice sheets, frozen lakes and glaciers transmit a further 60%. Results round to whole numbers; zero background stays zero. Persistent local nuclear contamination is added after terrain shielding and the total is capped at 100. Seasons can change shielding by freezing or thawing water; the seed-based noise does not drift. Future nuclear weapons/reactor disasters can use AddNuclearContamination; contamination does not spread or decay. Radiation 10-24 reduces natural nutrition capacity by 1; 25-39 reduces it by 2. Productive climate biomes remain intact with light yellow or stronger brown-yellow tints and explicit (-1)/(-2) penalties beside tile HUD nutrition values. A living land biome reduced to zero nutrition becomes the existing Irradiated Wasteland, also with zero food. Radiation 40+ prevents living land biomes and natural food production. Existing critter damage still begins only above 40. Water and glacier terrain retain their identities. The Rad special view, tile HUD and world HUD show radiation.




Player-only terraforming buildings are available in Building Tools: Geothermal Heater / Heat Extractor, Field Generator / Field Dampener, and Atmosphere Generator / Atmospheric Scrubber. Each contributes one world-setting step with no resource cost, jobs or upkeep. Placement replaces exactly one opposing building and leaves the new building, giving a net two-step change; out-of-range results are rejected without deleting anything. Right-click removes a terraforming building and removes its contribution. Temperature uses Subzero/Freezing/Cold/Temperate/Hot, field uses None/Weak/Strong, and atmosphere uses None/Trace/Thin/Normal. Engineered/uniform climate mode is preserved. Existing same-shape terrain transitions rebase the building contributions onto the edited settings. Impacts can destroy them. Heat Extractors intermittently vent a red-orange upward beam; Atmosphere Generators emit white expanding smoke puffs; Scrubbers draw brief inward wisps. All have distinct pixel sprites and Normal/Eco/Rad overlays.

The player Settler tool bypasses food/blood affordability for villages, camps and vampire lairs, grants full travel provisions and spends only the available reserve without going negative. Automatic settler/colony expansion still requires funding. Vampire lairs store blood gained from hunting living apes, capped at 25, and spend 25 on an automatically funded colony. Blood reserves are shown in the lair building inspection and economy hover. Physical launch-space, reachable-destination and one-traveling-vampire-colonist rules remain in effect.

Reproduction on a parent tile above 10 radiation gains an evolution chance bonus rising to ten percentage points at radiation 100 (rounded up to existing half-percent chance steps). The global zero-evolution setting remains off, existing species bonuses and sentience restrictions remain in force, and the total chance is capped at 100%.

Atmosphere changes now use a shared terrain update from the Atmosphere world tool (L thicker / R thinner), terraforming buildings and same-shape world edits. Natural river sources are pruned or replenished to the Normal budget or one-third budget for Thin; None and Trace remove surface rivers. Player river sources survive changes between liquid-water atmospheres. Glacier coverage is reassessed after explicit atmosphere/global temperature changes while seasonal refreshes still leave established glaciers intact. Unsupported glaciers are marked Melting Glacier and melt tile by tile after staggered 30-120 simulation seconds; cold/moist conditions can cancel melting, and water/sea ice replaces exposed frozen basins as appropriate. Melting is processed in small batches and river sources stay stable during updates.

Geothermal Heaters and Heat Extractors add a local temperature offset of +0.06/-0.06 at their tile, fading to zero at four tiles away, on top of their existing world-level contribution. Local offsets follow planetoid seams, survive climate refreshes and disappear on removal. Heater vents pulse over eight seconds and cast a subtle warm light on nearby terrain at night; ground lighting is suppressed in daylight and data views.

Automatically generated systems keep Strong magnetic shielding on the world the player starts on, while other worlds randomly choose None, Weak or Strong shielding. Generated ring/cylinder/Nexus worlds now always use engineered climate zones; Uniform climate remains available only through the manual climate toggle in world creation/editing.

World-setting and terraforming changes start new rivers as flowing springs instead of drawing completed channels. Existing channels remain when adding sources. Land biomes settle gradually using the same 18�45 simulation-second staggering as stone recovery, while water ice responds immediately. Additional cloud cover from atmosphere changes fades in over six seconds.

World editing offers Sterile, Simple, and Complex life. Sterile removes critters and land biomes; Simple permits plankton and unrestricted descendant evolution without land biomes; Complex enables the full ecosystem. The starter is Complex, other generated worlds randomize life, and successful player critter placement or held-critter transfer promotes a Sterile destination to Simple. Physical oceans, rivers, glaciers and seasonal ice remain available at every level.

The player-only Terraformer building spreads climate-appropriate biomes outward by one tile per simulation second, crossing oceans and map seams to reach the world. It raises Sterile or Simple worlds to Complex without triggering global biome recovery. Additional buildings add fronts; removing the last pauses expansion. Atmosphere, temperature and radiation still determine which biomes can grow.

Worlds generated with None or Trace atmosphere always start Sterile. Any later change to either atmosphere level sterilizes the world again, clearing critters and land biomes. Restoring atmosphere does not restore life; a Terraformer can reintroduce Complex life and spread biomes.

Stone color in world editing offers Mixed, Charcoal, Slate, Warm gray, Cream, and Dusty pink. New worlds choose a palette independently of orbit. Seeded broad geological patches and subtle grain stay stable through climate changes and wrap continuously across map seams; water and ice keep their own surface colors. Compatible edits retain world contents.

Stone palettes now include twelve additional muted geological schemes (18 total). Random generation and the Stone color editor enumerate the palette catalog rather than assuming six choices. The original six palette numbers and sampling remain unchanged. New palettes combine independent regional lithology, deposits, folded bands, flow textures or mineral seams:

| Palette | Inspiration |
| --- | --- |
| Rust red | Hematite-stained sandstone with darker beds and pale cement |
| Ochre gold | Yellow-brown ironstone, goethite-like stains and pale deposits |
| Moss green | Mottled serpentinite with dark inclusions and calcite-like veins |
| Blue green | Chlorite-rich greenschist with folded pale mineral seams |
| Blue gray | Glaucophane-inspired blueschist with slate and light bands |
| Lavender gray | Muted purple-gray rhyolite with flow banding |
| Burgundy | Dark red jasper-like rock with quartz-colored seams |
| Buff sandstone | Tan sedimentary beds and pale mineral cement |
| Chalk white | White-gray quartzite with subdued iron staining |
| Black glass | Obsidian-like dark rock with brown devitrification bands |
| Silver gneiss | Alternating quartz-feldspar and dark mica-like bands |
| Olive ash | Altered volcanic tuff with gray-green patches and beige deposits |

Every palette remains available independently of orbit, temperature and atmosphere. Mineral colors do not emit light or alter biomes, water, ice or radiation. Geological patches remain deterministic and continuous across wrapped edges and planetoid faces.

Stone formations use seeded, domain-warped multi-scale noise for irregular lithology patches and intersecting, variable-width mineral veins, replacing the repeating sine-wave bands. Rendered tile colors are cached until the world seed or palette changes. World-menu edits apply immediately: palette and environmental changes update the existing world directly; seed/type edits complete their preserving terrain rebuild without animation. The N-key transition remains animated.

Systems have eight orbital slots. Yellow-star temperatures run Scorching, Hot, Temperate, Cold, Freezing, then Subzero for the remaining outer slots; Blue Supergiants engulf slots 1�2 and span Scorching through Subzero in slots 3�8. Startup and system regeneration create exactly five worlds across randomly selected orbits, retaining a temperate-orbit starter and three planetoids. Boards remain manually available but are excluded from natural generation. Subzero climates remain below freezing across the entire world, including the equator and all seasons. Scorching is also available in world editing and the terraforming temperature ladder.

Natural systems now contain either five planetoids (50% chance) or four planetoids and one megastructure (50%). Ring worlds, cylinders and Nexus share that one megastructure allowance, and it can occupy any generated-world position. Procedural planetoid layouts may repeat so Earth and Mars remain uncommon and unique per system. Manual world creation remains unrestricted.

Mixed stone selects four distinct non-Mixed palettes from the full catalog and combines their rock formations in irregular spatial regions. Re-selecting Mixed in the edit menu rolls a different assortment and updates the live preview. Cancel restores the original assortment and its seed; Apply preserves the selected mixture without regenerating terrain.
