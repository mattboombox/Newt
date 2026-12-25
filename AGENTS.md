# Working on Newt

Newt is an autonomous living terrarium: ecology and civilizations produce their
own histories. Player intervention is optional. Preserve that character while
making large populations practical to simulate.

## Start here

1. Read [current project context](docs/context/README.md).
2. Read [development workflow](docs/context/development.md) and
   [architecture](docs/context/architecture.md).
3. Read [current rules](docs/context/design-rules.md) for the area being changed.
4. Read [status and handoff](docs/context/status.md) before starting new work.
5. Check `git status --short`, relevant source/tests, and any instructions deeper
   in the directories being edited. Preserve existing changes and artwork.

These files are repository context, not a replacement for the user's latest
instructions. Current explicit user requests take precedence. Where older prose
conflicts with implementation, inspect the code and behavioral tests; do not
silently change gameplay to match an old document. Ask about material ambiguity.

## How to collaborate

- Carry authorized work through implementation and appropriate verification.
  Do not stop at a plan or ask permission for routine reversible edits.
- Keep updates and final answers concise, concrete, and understandable. Report
  changes, relevant checks, and real limitations. Do not invent verification.
- Preserve unrelated uncommitted work. Never reset, clean, or overwrite user
  changes to simplify a task. Do not commit or push unless asked.
- Prefer existing patterns and focused partial files over broad rewrites.
- Ask only when a decision materially changes the result. Continue independent
  useful work while awaiting an answer.
- Do not spawn agents unless the user or applicable instructions request it.
- Avoid unsolicited reports, CSVs, and large diagnostic artifacts. Use ignored
  `.tmp/` for temporary checks. This context documentation is intentionally
  maintained; it is not a transcript or a log of every edit.
- Steam publishing, uploads, support messages, pricing, and releases require
  authorization for the action. Never store credentials in the repository.

## Engineering invariants

- `Newt.Simulation` stays independent of MonoGame and the renderer. Keep gameplay
  testable headlessly; rendering and UI belong in `Newt.Game`.
- The simulation runs at 20 ticks per simulated second. Use named timing constants
  rather than assuming frame rate equals tick rate.
- Critter arrays compact on removal. Retain `CritterId`, not a transient array
  index, across deaths, species changes, or other mutations; resolve again.
- Respect each map's topology: cube-face planetoids, wrapped/inward surfaces,
  finite Nexus/board boundaries, and shell openings differ. Use existing topology
  and path helpers rather than raw coordinate arithmetic.
- Gas giants deliberately lack ordinary terrain/elevation simulation. Do not
  allocate a solid surface or enable terrain-dependent events for convenience.
- Append enum values when numeric identities matter. Retired values can remain
  reserved. Use palette/moisture helpers rather than assuming enum order/count.
- Preserve seeded geology, wrapped edges, and planetoid seams. Atmosphere color
  is independent of stone color.
- UI previews and sprite galleries must not unlock Critterpedia discoveries.
- Performance matters, especially apes, wars, crowded worlds, and volcanoes.
  Profile representative Release scenarios before changing behavior. Favor
  bounded searches, cached counts, phased management, and allocation reduction.
  Preserve random draw order and gameplay timing where possible.
- Use the supplied pixel art exactly, with nearest-neighbor sampling. Optional
  alternate art falls back to the ordinary sprite for the same role; missing
  artwork must not restrict jobs or confer disease immunity.
- Rendering changes require attention to alpha, depth, atlas coordinates,
  emissive pixels, render targets, and restored graphics state. Headless tests
  cannot establish that a visual bug is fixed.

## Build and verification

Use the commands in [development.md](docs/context/development.md). Restore on a
fresh checkout. Typical checks are the simulation test project and a Release
game build. Use `-p:UseSharedCompilation=false` if compiler-server stalls occur.
Do not change game behavior merely to make old tests pass. Update expectations
when the user intentionally changed rules; investigate remaining failures.

Add meaningful behavioral regression tests for consequential logic. Avoid tests
that just duplicate implementation or test trivial cosmetic edits. For performance
work compare the same before/after scenario, build mode, seed, and population;
identify what was measured rather than claiming an isolated phase is whole-game
speed. For UI/rendering use an actual graphics session when available, otherwise
state that visual verification remains outstanding.

## Keep the handoff current

When changing gameplay rules, architecture, workflows, or important limitations,
update the affected `docs/context/` reference in the same task. For substantial
new features update `status.md` with implemented behavior, remaining work, and
checks actually performed. Remove resolved issues instead of accumulating stale
warnings. Keep precise balance values near their source or in the rule reference;
avoid duplicating them in multiple documents. Minor fixes need no diary entry.

Do not turn suggestions into commitments or historical bugs into current known
issues. Clearly distinguish implemented behavior, verified limitations, future
ideas, and matters that still need investigation.
