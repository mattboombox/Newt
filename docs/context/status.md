# Status and handoff

Baseline inspected: **2026-12-25**, gameplay commit **`af1f237`**,
`Add settlement command mode and albino ape art`.

## Ready in the repository

Mega-wall impact sparks now scatter irregularly with emissive +/* cores and
additive halos. Player impacts temporarily break ocean/frozen-lake sheets; openings
persist through climate rebuilds, repeated hits extend them, and cold water
refreezes after 30 simulated seconds. Submerged glacier ground is preserved.
Verified: 5,017 tests passed and the Release build succeeded. Regression checks
cover timing, repeated hits, warming, lakes and planetoid seams;
spark appearance still needs native visual playtesting.

Floating platforms now offer shared habitat air and independent optional temperature
choices beside their map/moisture controls. The editor opens alongside Edit World
when the addition is selected; both windows remain interactive so Regenerate World
works without first closing the platform editor. Count selects 1–5 habitats and is
honored independently of the seed. World temperature inherits the existing climate.
Randomize rerolls all platform settings and shared air. Starter worlds can now roll
platform habitats with Normal air, Complex life, safe starter settings and independent
climates; they retain their starter designation instead of moving it to a moon.
Explicit temperatures survive climate rebuilds and retain shared air warming.
Habitats sit slightly higher above the gas. Volcanoes, successor vents and lava
cannot occupy the gas navigation cells, and stale off-platform vents are removed.
Gravity HUD text uses Low/Normal/High/Crushing. The warmup loading phase is labeled
Generating world. Verified: 5,012 tests passed and the
Release build succeeded, including local temperatures, shared air, preserved gas
host, explicit platform counts, starter platform climate/life and off-platform
volcanism checks. Visual verification was blocked because
computer access to Newt was denied; the updated editor layout remains unverified.

World regeneration now presents a modal themed progress bar, including platform
generation, warmup, retained-world terrain phases and final image preparation.
Fresh simulations are generated off-thread and installed on the game thread;
seeded output and warmup timing are preserved. X in world flight now brakes into
a gravity-countering hover while held, with orange jets; release resumes falling.
World speed caps are removed. Board spawns are inset and directed at terrain;
ordinary planet/gas arrivals point inward, with spawn clearance above real ground.
Departure drift points outward, held controls resume without a release gate, and
source-world capture stays disabled until beyond two image radii. Incoming ring/
cylinder/shell flights follow their safe port approach. Ordinary shell-hole
gravity carries players outward instead of attracting them back to the hull.
Automatic camera-targeting jets are removed; real correction/brake jets remain.
Headless game checks covered the staged regeneration job, exact stationary hover,
brake exhaust, low-speed contact on every shape and gas/platform navigation,
and outward shell-hole falling. Native appearance/flight feel remain unverified.
Verified: 4,987 tests passed and the Release game build succeeded. New regression
coverage checks deterministic progress reporting, prepared terrain transitions,
world hover across gravity levels, unrestricted speed, board insets, outward
departure/recapture clearance and both shell polar exits.

Platform player-snap fixes filter ground-height corrections out of launch
momentum, clear the launch cache on landing, transport inertial headings across
planetoid seams, and preserve valid habitat positions when entering player view.
Regression coverage includes a wall step-up, carried jump velocity, three face
crossings and non-center platform spawn preservation.
Verified: 4,973 tests passed, Release build succeeded, and headless game checks
confirmed spawn preservation, landing-cache cleanup and local contact resolution.
In-game visual playtesting remains outstanding.

Airborne player movement now conserves momentum across released thrust and
camera turns, with gravity, smooth X braking and existing contact/impact handling.
Walking/jump motion seeds free-flight velocity; ordinary planet movement sweeps
Cartesian points through the topology inverse. Ring/cylinder center crossing and
Nexus opening behavior remain supported. Ordinary gravity scales with world size;
engineered habitats retain standard gravity (precise rules in design-rules.md).
Verified: 4,966 tests passed and the Release build succeeded. Headless game checks
covered actual coasting, jump momentum, standard gravity, curved Cartesian motion,
Nexus open-air falling and inertial cylinder crossing. Native flight feel and
visual transitions still need playtesting.

Flying out of a world now crossfades the departing world view into live System
Flight using the existing 0.7-second spaceship transition. Source capture restores
world/system visibility and camera state afterward; controls stay active. Shell
system images retain a pole-facing view with a slight tilt to expose inner terrain.
Release build passed; the new fade and preview appearance need in-game checking.

System/Galactic Flight now supports click-to-toggle heading locks on worlds,
systems and neighboring sky systems, with T to acquire the crosshair target or
unlock. World locks lead orbital motion and assist W-held interception within
normal acceleration. Lateral correction now stays active without W for every
flight lock, preserving closing speed; manual strafe/vertical input overrides its
axis and X takes priority. Automatic-only correction uses orange side jets.
Idle space flight now coasts without automatic orbiting or a player orbit line.
Focused lock/flight tests and a Release
build verify the change; visual feel remains unverified.
Manual strafing/vertical input can also accompany guided approach; entry
checks include moving-world sweeps. A linked white lead circle marks the exact
predicted point used by heading assistance. Q/E remain manual roll.
Guided W now automatically brakes excessive closing and lateral velocity relative
to the orbiting world, retaining a gentle entry speed. Boost uses the same safe
approach plan, and the brake jets show automatic slowing. High-speed moving-world
approach tests passed both with and without boost.
The themed flight panel shows speed plus the current lock name/distance; locked squares/home diamonds
gain outward ticks and off-screen targets gain direction arrows. Original
runtime beeps distinguish locking/unlocking. A neighboring-system lock follows
the transition into galactic flight; arrival/map exit clears it. Thrust, braking
and roll flames now fade briefly after release, keeping their exhaust direction.
Boost has a single centered blue plume with an independent fade into ordinary
dual orange thrust. Roll/brake flames stay orange and Shift does not speed them up.
Verified: 4,954 tests passed and the Release build succeeded, including automatic
approach braking from high speed with/without boost, gentle moving-world entry, gradual
and antipodal aiming, orbital interception with lateral momentum, relative entry
sweeps, unchanged Shift braking, frame orthogonality and flame release/repress
regressions. Headless game checks verified independent blue/orange fade channels,
centered boost/dual normal geometry and orange roll/brake palette under Shift.
Live marker picking, HUD appearance, flight feel and sound playback remain unverified.

Gas giants now offer Floating platforms in the Additions list, with a rare
natural-generation roll. The seed chooses 1–5 circular habitats following the
globe's curvature, joined by randomized great-circle bridges and bordered by
mega walls. Each habitat has independent procedural map/moisture settings in
Edit platforms. The gas sphere remains traversable between habitats; its actual
simulation host remains surface-free. Bridge decks exclude freshwater, and gas
impacts do not excavate terrain. System images include the gas body and habitats.
Platform walls now ignore gas navigation elevations and follow the ring-world
height/mountain-clearance rules. Backing uses mega-wall gray and sits just above
the gas. Clouds add the platform offset and use a conservative interior mask at
the Nexus cloud level; geometry stays contained while weather evolves. All 4,946
tests and the Release build passed. Headless game checks verified cloud mesh
height, stationary containment frame, gray underside vertices and gas clearance;
actual appearance remains unverified.
Newly generated bridge approaches now grade extreme terrain smoothly toward the
deck, preserving distant terrain and wall borders. All 17 platform tests and a
Release build passed after this change; rendered appearance still needs checking.
Verified: 4,920 tests passed and the Release game built successfully. Headless
game checks covered independent editor settings, seeded counts, curved coordinate
round-trips, deck/cloud clearance, gas movement, first/third-person camera heights
and system-image bounds. Actual rendered appearance remains unverified.

Engineered worlds now support flight crashes against Nexus platforms and
ring/cylinder/shell surfaces. Rings and cylinders enter through an open side/end above the rim,
then angle onto the inner deck. Shells enter through the nearer polar port, clear
the mega-wall collar and strike inner terrain. Bounded swept movement stops both
at their first solid contact, preserving entry speed and keeping the camera above
the inner surface. First/third-person cameras are constrained above solid habitat
floors while preserving openings/tunnels. Gas giant impacts use sound and a pale
atmospheric particle burst, without terrain changes or impact waves.
Release build, 26 arrival tests, headless high-speed opening-to-impact checks,
36 first/third-person camera-clearance checks, and gas impact/no-surface-allocation
checks passed. Earlier shell checks applied the actual rim walls.
New appearance remains a native graphics-session check.

Shift flames are blue and wider,
boost accelerates faster to 15 units/s, and releasing Shift preserves momentum
even with ordinary thrust held. X braking is smoother in space and during entry.
Release build, 30 focused flight/arrival tests, and headless actual crashes on all
four engineered shapes plus dust normals/blue palette/flame width passed. New
appearance and audio/flight feel remain native graphics-session checks.

Flight now uses directional, slightly pitched thruster plumes and opposing roll
jets, without smoke trails. Space plumes are drawn behind/in front of the
avatar according to their position; world plumes use terrain/avatar depth. Active
world descent can show thrust; passive falling alone cannot. System flight uses
temperature orbit colors, green complex-life markers, softer green simple-life
markers and a speed readout;
galactic flight also shows speed. First-visit system generation holds the galaxy
flight sky behind the progress bar, then starts the 0.7-second arrival fade.

World arrivals now use close body-scaled clearance, retaining the incoming flight
velocity and an entry-speed ceiling while steering/braking. Contact is clamped to the surface;
hard landings show dirt and very fast arrivals create a small meteor impact.
Exit velocity is reduced to extremely gentle drift. After world exit, speed stays
at or below 0.5 units/s for three seconds, then its limit eases upward over eight
seconds; held first-person movement must be released before thrust resumes.
Space acceleration is now gradual in both scales. Inactive thrust in system
flight gradually relaxes toward an orbit. Galactic flight coasts without automatic
slowdown; manual braking remains available.

V enters first person from either map at the overview eye and heading; C switches
perspective and V/M/Esc returns to the map. Wheel-in from third person reaches
first person; wheel-out returns to close third person. Wheel-in in first person
has no effect; Z controls magnification in worlds and space. Normal world flight
still ramps over five seconds, including ascent/descent, without changing ground,
swimming or commanded-critter movement. Galactic Connections/L controls remain.

All shipped WAVs were replaced with original, reproducible crunchy synthetic
sound effects after the owner identified the old clips as third-party game audio.
Nukes, meteors, comets and player impacts share a bounded crash sound. Rebuild
assets with tools/GenerateOriginalSoundEffects.ps1; no sampled recordings are used.

Verified: Release compilation, 4,883 passing tests, and headless shell approach/
contact, retained entry momentum, fast-impact dirt, forward/reverse
plume pitch and all six PCM WAV checks.
Current tests cover inertial coasting, surface tunneling prevention and arrival
clearance. Actual new rendering, audio quality and flight feel remain unverified:
recent native graphics probes stalled creating a device before drawing. Earlier
native flight checks are historical evidence, not validation of these new effects.

Nutrient view now shows ordinary/frozen carcass nutrition markers in 2D/3D.
Village apes can scavenge alongside villageless apes. Subzero has no hidden outer-
orbit cold; one warming step always reaches Freezing. Artificial stars have four
editable/random heat levels with corresponding size/color: Red +1, Orange +2,
Yellow +3, Blue +4. Idle autonomous conscripts without valid campaign targets
demobilize after the existing peace timeout. Checked with 4,847 passing tests,
a Release build, native four-color/size sun renders and 2D/3D nutrient markers.

Orbiting Artificial Stars are available in Edit World's Rings row on parent
planetoids/boards, mutually exclusive with physical rings. Ringless eligible
parents roll a 1-in-20 chance; dark starter systems can roll a planetoid and
guarantee its artificial star. Those starters keep orbital temperature rather
than receiving a habitable override. Heating adds its selected level alongside atmosphere,
respecting the Infernal cap, and reverses on removal.
The existing small sun sprite orbits in world/system views, supplies dark-host
lighting without dimming, and dims at local night with luminous hosts/companions.
Verified with 4,842 passing tests, a Release build, and native sprite opacity,
system/world draw, day/night/binary lighting, editor cycling and dark-starter checks.
Satellite thumbnail position/size now match the live geometry, and artificial-star
worlds use the early thumbnail transition crossfade. A subsequent Release build
and native planetoid/board image/live/departure position-size checks passed.

Carcass diets now share one whitelist across ordinary, frozen and large remains.
The approved scavengers are allowed; grazers/whales/Jellyfish and specialized
non-scavengers are excluded. Living apes scavenge regardless of village. Excluded
grazers still eat normal plants without touching colocated carcasses. Critterpedia
diet details reflect eligibility, including the ape village condition. Checked
with 4,826 passing simulation tests, a Release build and native diet-panel renders.

Carcasses now yield half the direct-eating food value, rounded down with a
one-unit minimum; Plankton yield none and leave no carcass. Direct meals keep
their full value. Sea Scorpion remains provide two nutrition. Verified with
the 4,775-test full suite and 29 focused checks including new rounding, Plankton
exclusion and Sea Scorpion scavenging tests. Release build checked.

All uneaten corpses now have the shared Carcass visual/inspection label while
food remains. Ordinary corpse amounts are tracked as part of deposited nutrition,
preserving feeding rules and avoiding duplicate food; frozen bodies retain their
ice appearance. Sandworms now have a 60-second unsuitable-terrain grace period,
can cross other dry land to recover, and reset exposure once fully in Arid/Desert.
The 4,766-test full suite passed, followed by 66 focused checks after the status-
effect exposure adjustment. Native 2D/3D carcass rendering, labels, depletion and
frozen-body non-duplication passed. Release build checked.

Uneaten deaths deposit their reduced carcass food value once through the shared death
notification. Frozen deaths use the same amount; consumed prey and transfers do
not duplicate food. Whale carcasses use reduced carcass value and Sandworms distribute one
total value across segments. The 4,757-test full suite passed; 13 focused tests
then passed with added small-body and long-segment coverage. Release game builds.

Local temperature crossings now schedule glacier thaw without waiting for a
global climate edit; warming/refreezing and stable seasonal glaciers have
regression coverage. Sandworms now resolve their head appearance through the
shared sprite observer, and live segment rendering records it too. Checked with
4,744 passing simulation tests, a Release build, and a native discovery check
covering live survey, segment rendering and preview non-discovery.

Autonomous conscripts now seek a nearby camp raid/cull after a peacetime timeout.
All conscripts join without levying more civilians, and survivors demobilize after
the campaign (offshore survivors land first, including veterans). Commanded
villages retain manual declarations; professionals retain their roles. Search
ranges and timings are documented in design-rules.md and ConscriptExpeditions.cs.
Nexus artificial suns are above the walls, switch fully off at night, and share
a daylight cycle with sky/surface/held-critter lighting; permanent sunset tint is
removed. Mega Slugs now forage in Grassland too.
Verified with 4,742 passing simulation tests, a Release build, and native Nexus
sun position/day-night sprite/sky checks.

Live drag-selection scans/highlights are removed; selection is computed once on
release. Explicit predator attacks work even beyond the local cull radius, and
3D target picking uses sprite bounds. Auto build beside Auto reproduction defaults
Off on command entry and restores automatic building/housing/culture when enabled.
Checked with 4,733 passing simulation tests, a Release build, and a native HUD
render/click check at 1280×800.

Command now routes village-owned apes to village control, previews drag selection
with military priority, and shows colored food/wood stocks in Construction.
Friendly commanded units can pass each other in narrow spaces; commanded route
searches tolerate friendly traffic and retain military water paths. Ordinary Ape
damage is 3, with other roles unchanged. Predator Culls now cover spider webs and
nearby toothed whales, reuse wolf recruitment/combat, and keep commanded-village
conscription manual. Existing/newly trained military units without explicit orders
can follow culls; commands register their campaign participants correctly.
Attack orders now show red sprite boxes around dens, webs and hostile buildings,
with white tile markers reserved for movement. Both 2D and 3D marker pixels and
friendly/destroyed target exclusions were checked in a native graphics session.

Command training now offers instant paid conscripts alongside timed professionals.
Conscripts use available unemployed residents, retain one civilian, and do not fill
professional district slots. Damage, costs, appearance and persistence are in
the Command rules. AI war recruitment remains automatic; trained manual conscripts
can participate without a second recruitment payment.
They are named Conscripts in the Train panel, which also provides dismissal of
selected conscripts into unemployed apes, including during war, without a refund. Shift-click recruits up to five within resource/resident limits, and the button matches the current war-side/culture headband.
Verified with 4,718 passing simulation tests, a Release game build, and native
renders of Train and Construction, dismissal and Shift-click recruitment, blue/red/green/purple button sprites, village-owned ape targeting, and military-priority drag release.

Latest gameplay is committed: Command Settlement, ecological/climate rules,
galaxy/system generation, alternate artwork, and Critterpedia. Branch `main`
matched cached `origin/main` at inspection; no fresh network verification was made.

Command is the newest large feature. See [rules](design-rules.md#command)
and the Simulation/Game partials. It includes one-village free-camera control,
military-priority selection, movement/attacks, Blood War for enemy civilian targets,
resource-based construction, paused automatic development, and End. Travel now
ends control automatically, as described in the latest update below.
It also supports individual critter orders and first/third-person direct movement,
as described below.

Albino art is committed, including guards, rulers, scholars, traders, sailors,
colonists, priests, bombers, sick and undead forms. Missing art falls back without
blocking jobs. The formerly missing ordinary albino trader-sailor-warrior has been
added. The owner said to ignore other remaining optional variants; do not treat
them as required unfinished work. Generated sprite reference sheets are not runtime
content and are excluded from the repository.

## Latest ecology update

World free cameras support right-drag panning when the active tool does not use
right-click. Command, secondary tool actions, UI capture and walking cameras take
priority. Verified by a Release build and native graphics checks for 2D/3D panning
and UI blocking; controls help includes the gesture.

Earth Worm energy now matches Sea Worms, including the higher reproduction cost.
Successful digs have a cooldown; worms crawl normally between digs and still stay
to finish deposited meals. Timing and precise values are in the rules/source.
Visible burrows no longer compete for 128 animation slots: off-screen events are
culled, dirt detail is budgeted separately, and emergence follows the live worm
when fast simulation has already moved it onward.

Sandworms now accept Arid habitat at half their Desert movement speed. Earth Worm
digging rejects stone, glaciers, ice sheets and Arctic at the origin and throughout
the route; ordinary crawling and terrain-independent births remain unchanged.
Verified with 4,728 passing simulation tests and a Release game build. The burrow
rendering was also checked in a native graphics session with 300 visible worms in
both 2D and 3D, including sinking, emergence and effect expiry.

Earth Worm burrows now prioritize deposited remains above natural biome food,
including when full. They remain on edible deposits until the last bite, then
resume burrowing; full worms wait for normal hunger/reproduction. Worms already
in water can finish its deposits before escaping; explicit player orders override
the feeding stop. Beach deposits
are edible without adding normal beach forage; range, occupancy, frozen/solid
barriers and one-way water escape remain unchanged. Regression checks use actual
critter deaths and cover feeding, shore escape, water barriers and command orders.

Earth Worms born/displaced into open water can now burrow to reachable dry soil,
including across planetoid seams. Water is a one-way transit route, with the usual
12-tile limit, free emergence and solid/frozen barriers. Shore-origin burrows
cannot cross water. Water escape uses normal movement timing and supports
individual command orders. Desert-to-Sandworm conversion is ten times as likely;
the precise odds are in the rules/source.
A natural-mutation audit confirmed every branch can be born on ocean or mountain
terrain with desert, arctic or jungle biomes. At default evolution settings,
10,000 actual Sea Worm births produced 17 Earth Worms, including open-ocean
births. No gameplay filter or branch fix was needed. New regression tests cover
that default path and show an offshore mutant can later starve while its world
historical count remains recorded. The explicit Sandworm Desert/Arid trigger remains.

Earth Worms can burrow after feeding instead of staying on productive tiles every
movement turn. Their connected-soil range is now 12 tiles. A simulation event
drives a bounded 1.2-second sink/emerge visual with spring-style brown dirt and
gray stone particles, without delaying gameplay movement. Native 2D/3D renders
checked both phases; tests cover feeding plus movement, endpoints, long range,
barriers and Sea-Worm-predator compatibility. Fast simulation updates emergence
positions without continually restarting the sink phase.

Sea Worm now loads the renamed `sea-worm.png`. Earth Worm is a separate tiny
soil-feeding species with `earth-worm.png`, spawn tool, names/diet text and
Critterpedia support. It branches naturally from Sea Worm offspring without habitat filtering,
feeds in swamp/bog/jungle, and burrows up to 12 connected soil tiles on its
normal movement turn. Search is bounded and reuses scratch collections; occupied
tiles may be passed underground but emergence must be free. Ordinary predators
can eat Earth Worms, including adjacent shoreline feeding, without changing
specialist supernatural/filter diets. Desert conversion to Sandworm now applies
only to Earth Worm, with the increased roll and retained stable identity and tail-space
checks. Native graphics checks confirmed both textures match supplied pixels,
single-variant galleries and the Earth Worm command HUD.
Verified: 4,578 tests passed and the Release game built successfully. New coverage
includes feeding, burrow barriers/occupancy/seams, reserved emergence tiles,
natural offspring, Sea Worm non-conversion, Earth Worm conversion identity, and
actual land/shoreline predator meals.

Mutations no longer use habitat preferences: mutant fish can be born on land even
when water is available. Ordinary fish breeding keeps its water preference.
Birth occupancy, reservations, map bounds and solid-wall placement rules remain.
Earth Worm → Sandworm retains the requested Desert/Arid biome trigger but does not
validate the new body's terrain; unsuitable heads/tails can cause immediate
natural failure. Player-spawned Sandworms retain their existing placement rules.
Verified: 4,587 tests passed and the Release game built successfully, including
mutant placement without habitat preference, unsuitable mutation births and
Sandworm body placement, plus retained desert/occupancy/reservation rules.

## Latest settlement control update

Walking Command now supports left-click/hold attacks on the aimed critter, buffered
until a normal action turn, with ordinary damage and melee range and no automatic
chase. WASD uses existing shove/swap rules. Critter names and settlement headers
show their sprites. Red attack boxes and target picking now share the actual
render height/quad, including aquatic and under-ice targets; command cameras for
swimmers stay below water/ice. Native checks passed for first/third-person aiming,
buffered clicks/damage, walking shoves in both perspectives, visible under-ice red
boxes/picking, and critter/building HUD rendering.
Verified: 4,539 tests passed and the Release build succeeded. Regression coverage
includes attack timing/damage, invalid/stale targets, Stop cancellation, land and
aquatic shoves, and normal sandworm swallowing.

Individual Command now supports V for first person/free camera and C for
first/third-person switching. WASD requests whole-tile steps on normal movement
turns; only the camera follows smoothly. Input release holds, game speed/pause and
normal movement restrictions apply, and End/death returns to free camera. The
real critter replaces the exploration ghost. Commanded killers gain food energy
regardless of diet, capped at maximum, without duplicating death nutrition.
Lich conversions remain intact. Native checks covered entry, W cadence, camera
smoothing, perspective switching/validation, return to free camera, End and a
third-person render, plus planetoid and shell seam following. Verified: 4,532 tests
passed and the Release build succeeded. Whole-world-shape camera feel has not
been manually tested.

Farmers now feed from natural nutrition on their own active work tile while
remaining at work. Automatic farm construction ranks legal types/sites by food
output and establishes two completed food districts before automatic lumber camps.
Staffing, prices, cooldowns, and player construction rules remain in effect.
Verified: 4,521 tests passed, including all farm types, productive site/type choice,
second-farm planning, and simulated farm-before-lumber progression. A separate
Release output built successfully because the running game locked the normal one.

Command now selects a village or an individual critter. Village auto breeding starts
off; the birth gate covers terrain-fed apes and resident dogs. Individual commands
support movement, attacks, a one-attempt Reproduce button using normal lifecycle
rules, species-specific homes, and a Lich Magic panel for escort summoning, ruin
raising toggle, and healing on its own necropolis for the existing stored-kill cost.
General player spells have been removed from Lich Command. Feed uses real nearby
food/prey on a normal action turn and keeps existing orders.
End and world travel release control. Lich combat retains undead conversion.
Damage appears beside energy. The selected unit supplies its displayed stats and
available actions; Lich magic/necropolis buttons require the Lich selected, and
selecting only undead closes its magic panel. Feed targets the selected eligible
undead rather than the controlling Lich. While commanding a Lich, its owned undead support
click/drag/Shift selection and movement/attack/Stop orders. Mixed selections keep
the leader, and foreign armies remain excluded. Ice-sheet movement timing now
uses the exposed surface so underlying water does not apply a swimming slowdown.
New source entry points are Simulation `CritterCommand.cs` and Game
`NewtGame.CritterCommand.cs`. Verified headlessly: 4,512 tests passed, including
new breeding, identity, movement, building, atmospheric-world movement, and Lich
ability/conversion regressions, real-food feeding, feeding cadence, retained orders,
ruin toggle, summoning cooldown, healing costs/location, undead group selection and
ice-sheet speed across eligible species. Release game build has
zero warnings/errors. Native graphics/input checks passed for Feed, the restricted
Lich panel, ruin toggle, paid healing, undead click/Shift-click/Shift-drag selection,
damage display, and End cleanup. Earlier checks covered
individual entry/selection and Reproduce input.

Command mode supports manual chief/specialist recruitment, auto-reproduction
control, fertility/unemployment display, resource-based construction, Shift
selection, in-place role changes, and shared settlement capacities. Controlled
villages resist automatic war surrender/abandonment while residents survive.
Leaving the world ends control; paid jobs can continue. Shanty construction costs
2 food, and zero-cost resources are omitted from hover costs.

Training now queues units at ten simulated seconds each, one at a time per
settlement. Button backgrounds show active progress and corner counts show queued
units. Payments, recruits, housing capacity, and fertility are reserved; right-click
cancels/refunds a queued unit. Blocked completions wait, invalid recruits refund,
and paid jobs survive ending or switching control. The public player-facing entry
points are TryQueueSettlementTraining and TryCancelSettlementTraining; the internal
TryTrainSettlementUnit is only a completion primitive, not an instant UI action.

New/repeated orders preserve movement/attack cadence instead of giving a click
an immediate step or hit. No-op right-clicks close command tabs; queued-button
refunds take priority. The command resource line shows compact signed projected
nets, including expected food consumption, wealth upkeep and tribute, with no
breakdown. The training header shows unemployed apes.

Verified: **4,439 tests passed**, Release build zero warnings/errors, and native
input/render checks for queue clicks, progress fill, corner counts, active/waiting
refunds, tab closing, successful orders retaining the tab, movement cadence,
unemployment and resource nets. Regression tests cover serial timing, reserved
capacity/fertility/civilians, discounted costs, death refunds, blocked exits,
queued traders/guards, and completion after switching control.

## Earlier verification baseline

This documentation task reran the complete test project: **4,408 passed, zero
failed/skipped**, and rebuilt the Release game with **zero warnings/errors**.
All new context document file links resolve, and the diff passes whitespace checks.
No gameplay code was changed. The test runner emits an informational artifact-directory
fallback message; it does not indicate a test failure.

Before this task, native graphics checks covered settlement selection/boxes, UI,
travel locks, and End. Those were not rerun for documentation-only changes. This
is not a claim that every feature or graphics driver has been tested.

## Priorities and remaining scope

There is no automatically assigned next feature after the handoff; continue the
owner's explicit request. Current interests:

1. Responsive large critter populations, villages, wars, and events. Measure
   before/after and preserve behavior rather than simply reducing simulation.
2. Playtest new settlement controls on the laptop, especially construction,
   civilian attacks, incoming wars, and 2D/3D camera interaction.
3. Visual clarity, natural geology, smooth travel, and easy integration of the
   owner's/friends' small pixel-art additions.
4. Keep rules/tests/context consistent as changes continue.

Confirmed limitations and future ideas, **not current bug reports**:

- No disk save/load; cached worlds are not persistence.
- First/third person are camera modes. Individual possession/stat progression
  in the vision document are future ideas.
- Command Settlement does not promise control groups, queued orders, or
  shift-additive selection. Do not add unrequested full RTS facilities.
- Automated tests do not replace graphics/playtesting on a new machine.
- Older documents have obsolete values/controls; inspect current code/reference.
- The VS publish profile has an original-machine Desktop output path. Override it.
- Original-machine compiler-server stalls were avoided with shared compilation
  disabled; the laptop may not have this problem.

Historical regression areas, not asserted unresolved defects: zero-delta
terraforming rebases, stale selection indices during system regeneration, nebula
generation, giant special views, shell-opening clouds, underwater glow, frozen
remains, and transition camera orientation. Inspect existing fixes/tests if touched.
This handoff asserts no verified outstanding crash.

## Steam/release context

Historical public IDs: full-game AppID **5395670**, content DepotID **5395671**.
A separate free demo was created; the owner later reported demo setup complete.
Desired full-game price: **US$3.99**, demo free. Converting the original free
configuration involved Valve support. These are historical intentions/status,
not current store verification.

Previously uploaded `NewtBuild1` is an old snapshot, not today's gameplay source.
SDK/scripts, publish folders, current pricing/approvals, and demo AppID are not
established by this handoff. Inspect the authorized release environment when asked.
Do not upload/publish/release/change prices/contact support as a coding side effect.
Never put session credentials in these documents.

## Maintaining this handoff

Replace outdated status with implemented behavior and actual checks after
substantial changes. Distinguish suggestions from accepted requirements. Remove
resolved issues; do not append a transcript. The baseline test count is not a
permanent required count.
