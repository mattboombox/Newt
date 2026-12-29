# Current project context

This is the maintained handoff for development on another machine or in a new
Codex session. It was established on 2026-12-25 against gameplay commit
`af1f237` (`Add settlement command mode and albino ape art`). Later development
should update the affected pages rather than treating this baseline as permanent.

| Reference | Purpose |
| --- | --- |
| [AGENTS.md](../../AGENTS.md) | Instructions for coding agents and documentation maintenance |
| [Development](development.md) | Laptop setup, build/test/publish, Git synchronization |
| [Architecture](architecture.md) | Code map, simulation/rendering boundaries, pitfalls |
| [Design rules](design-rules.md) | Current decisions that supersede older conversation requests |
| [Status](status.md) | Recent work, verification, limitations, priorities and release context |
| [Product vision](../vision.md) | Long-term direction; some direct-control ideas remain future work |

## What Newt is

Newt is a C#/.NET ecosystem sandbox rendered with MonoGame DesktopGL. Critters
feed, reproduce, evolve, fight, and form civilizations. Villages farm, trade,
research, build, wage wars, and decline. Galaxies contain systems, worlds, moons,
and engineered habitats. Observation and optional intervention are the core
experience; extinction and ruins are history, not mandatory failure screens.

Keep systems understandable and emergent. Optional settlement control uses real
units, resources, construction, and combat, rather than a parallel strategy layer.
Free-camera Command supports individual critters as well as villages. Commanded
individuals also support first/third-person WASD control on the normal simulation
movement schedule, with tile-based positions and a smoothly following camera.
Uncommanded first/third-person exploration remains a separate camera avatar;
shallow progression in the vision document remains an aspiration.

## Source of truth

Use the latest explicit user direction, then inspect current code and relevant
behavioral tests. These pages capture decisions and intent. The root README and
older topical documents contain useful background but also obsolete controls,
balance values, and generation rules. They are not an exact current specification.
Resolve contradictions explicitly; do not revive an old behavior merely because
an older document describes it.

Conversation history does not transfer through Git. These files, committed
source, tests, and art do. Local running processes, unpublished builds, Steamworks
state, ignored diagnostic files, and uncommitted files do not automatically follow
the repository to a laptop.
