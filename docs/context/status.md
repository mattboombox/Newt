# Status and handoff

Baseline inspected: **2026-12-25**, gameplay commit **`af1f237`**,
`Add settlement command mode and albino ape art`.

## Ready in the repository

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
