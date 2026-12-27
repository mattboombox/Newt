# Status and handoff

Baseline inspected: **2026-12-25**, gameplay commit **`af1f237`**,
`Add settlement command mode and albino ape art`.

## Ready in the repository

Latest gameplay is committed: Command Settlement, ecological/climate rules,
galaxy/system generation, alternate artwork, and Critterpedia. Branch `main`
matched cached `origin/main` at inspection; no fresh network verification was made.

Command Settlement is the newest large feature. See [rules](design-rules.md#command-settlement)
and the Simulation/Game partials. It includes one-village free-camera control,
military-priority selection, movement/attacks, Blood War for enemy civilian targets,
resource-based construction, paused automatic development, and End. Travel now
ends control automatically, as described in the latest update below.
Individual critter possession is not included.

Albino art is committed, including guards, rulers, scholars, traders, sailors,
colonists, priests, bombers, sick and undead forms. Missing art falls back without
blocking jobs. The formerly missing ordinary albino trader-sailor-warrior has been
added. The owner said to ignore other remaining optional variants; do not treat
them as required unfinished work. `artifacts/albino-ape-sprites.png` is an untracked
reference sheet at handoff, not required runtime content.

## Latest settlement control update

Training follow-up: controlled villages resist automatic war surrender/abandonment
while residents survive. Auto reproduction defaults On and can be toggled. Train
provides manual ape births at owned village/housing buildings, spending reproduction
food and resident fertility, plus shared recruitment limits for warriors, sailors,
scholars, traders and trader guards. Existing residents change role in place.
Paid/specialist automatic hiring and paid war levies are paused while controlled;
other settlements retain their normal AI. Purchased shanties cost 2 food, and
controlled housing is no longer automatically removed as surplus.

Verified this follow-up: **4,427 tests passed**, clean Release build, and native
click/render checks of the reproduction toggle, training panel, paid ape creation,
housing training-site selection, capacity/cost display, and fertility HUD.

Command movement now resets overdue movement schedules and restricts commanded
worker routes to adjacent walking steps. Stop releases orders for all selected
units; civilians idle at destinations return to normal AI after ten simulated
seconds, while military units keep orders. HUD construction choices use icons
with hover names/costs, resources use economy colors, destinations have flat tile
markers, and attack targets have red boxes. Leaving the world ends command mode.
The settlement population chart includes reversible Last controlled sorting.
Selection also supports Shift-click to toggle individual units and Shift-drag to
add a group while retaining the current selection.
The selection follow-up passed a clean Release build and native input checks for
2D/3D toggling, additive dragging, both Shift keys, empty modified clicks, and
ordinary replacement selection. Shift is captured at mouse-down.

Verified: **4,416 tests passed**, Release build zero warnings/errors, and native
renderer/input smoke checks for selection, move input, icon/resource rendering,
red target marker, flat 2D/3D destination markers, and ending command on travel.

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
