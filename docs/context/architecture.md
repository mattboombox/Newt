# Current architecture

## Boundaries

`src/Newt.Simulation` is the headless gameplay library. It owns world generation,
terrain/climate, critters, movement, feeding, evolution, villages, wars, spells,
events, construction, and settlement commands. It has no MonoGame dependency.

`src/Newt.Game` is the MonoGame DesktopGL application. It owns input, tools, UI,
camera modes, world/system/galaxy presentation, sprites, shaders, lighting,
sounds, visual effects, and scene travel. Many `NewtGame.*.cs` files are partial
pieces of the same host. Prefer the relevant focused partial over adding more
unrelated responsibilities to `NewtGame.cs`.

`tests/Newt.Simulation.Tests` uses xUnit. In addition to referencing Simulation,
it links selected pure Game helpers for topology, UI data, visual calculations,
palettes, generation rules, and camera geometry. This is intentional: keep those
helpers independent of a live graphics device.

## Where to look

| Area | Main entry points |
| --- | --- |
| Tick, dense critter data, lifecycle | `SimulationWorld.cs` and focused Simulation partials; `CritterSnapshot.cs`, `CritterSpecies.cs` |
| Diet, habitat, evolution | `CritterNutrition.cs`, `CritterHabitat.cs`, `CritterEvolution.cs`, `CritterKinds.cs` |
| Worm branches | `EarthWorms.cs` provides bounded soil-hop/one-way water-escape search and diet; `Sandworms.cs` handles the Earth-Worm-only Desert/Arid transformation. Water is transit only for worms already in it; emergence remains dry soil. Legacy `Worm` remains aquatic Sea Worm. |
| Worm burrow visuals | `EarthWormBurrowed` reports stable ID/from/to after an actual hop. `NewtGame.EarthWorms.cs` animates visible burrows without a count rejection cap; only dirt particles are budgeted. Emergence follows the live position at fast speeds. Active worms bypass shared artwork caching without changing simulation positions. |
| Generation, climate, water | `WorldGenerator*`, `WorldGenerationOptions.cs`, `TerrainClassifier.cs`, `Hydrology*`, `ClimateSystem.cs`, `ClimateTransitions.cs`, `WorldMoisture.cs` |
| Atmosphere, life, radiation | `Atmosphere*`, `LifeSystem.cs`, `Radiation.cs`, `RadiationSpectrum.cs` |
| Villages and work | `ApeFarming.cs`, `ApeConstruction.cs`, `ApeBuildingStaffing.cs`, `ApeResearch.cs`, `ApeCultureSystem.cs` |
| War and trade | `ApeWars.cs`, `WarRecruitment.cs`, `NuclearWars.cs`, `ApeTraders.cs`, `TraderWarriors.cs` |
| Predator culls | `WolfDenWars.cs` also handles web-associated spiders and roaming toothed-whale culls; the legacy `WolfDen` campaign flag identifies all Predator Culls. `VillageRetaliationWars.cs` shares the existing retaliation roll. |
| Movement cost | `SurfacePathfinding.cs`, `ApeSearchBudgets.cs`, worker/surface route caches and village management phases |
| Player settlement control | Simulation `CritterCommand.cs`, `SettlementCommand.cs`, `SettlementTraining.cs`, `SettlementTrainingQueue.cs`; Game `NewtGame.CritterCommand.cs`, `NewtGame.SettlementCommand.cs`, `NewtGame.SettlementTraining.cs`; `SettlementCommandTests.cs`, `SettlementCommandQueueTests.cs` |
| Individual first/third-person command | `NewtGame.CommandCamera.cs`, `NewtGame.FirstPerson.cs`; Simulation `SetCommandCritterMovement` consumes normal movement turns without changing simulation positions between tiles. Camera smoothing transports heading across planetoid/shell seams. |
| Command aim/markers | `NewtGame.CommandTargets.cs` shares `CritterSpriteHeight3D` with world rendering, projects upright/flat sprite quads, and picks current stable identities from visible snapshots. `RequestCommandCritterAttack` buffers one normal-turn melee attack; command picking optionally ignores ice cover, without changing other tools. |
| Tools and settings | `NewtGame.ToolMenu.cs`, `NewtGame.ViewMenu.cs`, `NewtGame.WorldSettings.cs`, tool definitions/loaders in `NewtGame.cs` |
| System generation | `NewtGame.StartingSystem.cs`, `NewtGame.SystemGeneration.cs`, `StartingWorldEnvironment.cs`, `SystemStarSettings.cs` |
| World regeneration progress | `NewtGame.WorldGeneration.cs` advances a draw-fenced staged job. A worker generates/warms only an unbound simulation; immutable `WorldGenerationProgress` milestones are published with `Volatile`. Renderer setup, environment edits, retained-world terrain phases and preview capture stay on the game thread. `BeginMapTypeTransition` accepts a prepared target so population-preserving edits also avoid blocking on generation. |
| System/sky travel | `NewtGame.SystemView.cs`, `NewtGame.SystemScene.cs`, `NewtGame.SystemStar.cs`, `NewtGame.SkyWorldTravel.cs` |
| First/third-person system flight | `NewtGame.SystemFlight.cs` carries canonical position, velocity, forward/up independently of the surface camera. `SystemFlightGeometry.cs` provides headless inertial integration and swept image entry. The flight state routes through system update/draw and shared camera matrices; M/Esc restores the ordinary overview. |
| Flight target lock | `NewtGame.FlightLock.cs` owns flight-only click targets, world/system identities, click/T acquisition, synthesized beeps, heading assistance and HUD/edge markers. Targets are rebuilt from visible flight markers; neighboring sky systems resolve through the same sky orientation as their artwork. `SystemCanonicalWorldAt` predicts planet/moon orbits; W-held world-lock guidance corrects lateral momentum within existing acceleration. Entry uses relative ship/world sweeps. `SystemFlightGeometry.AimAt` transports the orthonormal frame with a bounded rotation, including antipodal targets. Separate normal/boost flame release envelopes are cosmetic and never add thrust. |
| Galactic flight and thrusters | `NewtGame.GalaxyFlight.cs` switches the shared flight position to galaxy coordinates, with swept system entry. `FinishGalaxyArrival` handles cached/newly generated flight arrivals; staged completion must not require held keys to be released. `NewtGame.FlightFlames.cs` draws bounded cosmetic plumes, using depth-tested quads in worlds and shared particle placement in space. `ThreeDGeometry` owns arrival-height and jump-clearance policy. |
| Flight arrival and audio | `NewtGame.FlightArrival.cs` retains incoming speed, routes cylinder/shell arrivals through their openings, sweeps solid contact and triggers surface-specific particles/small meteor impacts. `RingGeometry.CylinderFlightEntry` and `ShellGeometry.FlightEntry` own headless port/rim geometry. Idle space flight coasts without automatic orbital capture. `NewtGame.ImpactAudio.cs` shares a rate-limited original impact sound. `tools/GenerateOriginalSoundEffects.ps1` synthesizes all shipped WAVs without sampled recordings. |
| World inertia and gravity | The legacy `_worldArrivalVelocity` path in `NewtGame.FlightArrival.cs` also owns ordinary airborne momentum. The normal controller seeds it from actual preceding movement; acceleration, local-up gravity and X braking update velocity without camera-turn redirection. Planetoid movement sweeps Cartesian points through the topology inverse; ring/shell center crossings preserve velocity while changing the camera frame. Ground/water contact returns to walking/swimming. `ThreeDGeometry.PlayerGravityScale` excludes engineered habitats and `AdvanceWorldVelocity` is headless-testable. |
| Spaceship zoom and crossfade | `HandleWalkingWheelZoom` is shared by world/spaceship cameras and switches perspectives at close zoom without moving the avatar. `NewtGame.SpaceshipTransition.cs` captures the departing world, system or galaxy once and composites the live destination over it for 0.7 seconds. World-source capture temporarily restores world visibility without entering flight drawing recursively. Galaxy-source capture preserves its camera and source system ID across destination loading. Restore render targets/viewport/camera/context after capture; release targets on completion, cancellation and unload. |
| Galaxy | `NewtGame.Galaxy*.cs`, `GalaxyGeometry.cs` |
| Moons and rings | `NewtGame.Moons.cs`, `NewtGame.NearbyMoons.cs`, `NewtGame.PlanetRings.cs`, `MoonOrbitGeometry.cs` |
| Orbiting artificial stars | `NewtGame.ArtificialStar.cs` shares the `NewtGame.ShellWorld.cs` sun billboard. `WorldGenerationOptions.ArtificialStar` / `SimulationWorld.HasArtificialStar` feed effective climate independently of the configured base; environment edits and map transitions preserve it. |
| Floating gas habitats | `GasGiantPlatforms.cs` generates a separate Planetoid terrain overlay whose `GasGiantHost` remains surface-free. `FloatingPlatformLayout` caches 1–5 seeded geodesic disks, great-circle bridges, owners and independent map/moisture settings on the host's six-face atlas. `NewtGame.FloatingPlatforms.cs` draws the concentric gas body and labels; `NewtGame.PlatformEditor.cs` edits each habitat. Additions selection lives beside rings/artificial stars; natural generation is gated by `StartingWorldEnvironment.GasGiantPlatforms`. |

| Surface geometry | `PlanetoidGeometry.cs`, `RingGeometry.cs`, `ShellGeometry.cs`, Simulation layout helpers, `NewtGame.ShellWorld.cs`, `NewtGame.Ring3D.cs` |
| Pixel art and glow | sprite loading/draw dispatch in `NewtGame.cs`; `BuildingGlow.cs`; role-specific Game partials |
| Stone and atmosphere colors | Game `StoneColors.cs`; Simulation `StonePalette.cs`; atmosphere uses a separate palette property |
| Critterpedia | `Critterpedia.cs`, `NewtGame.Critterpedia*.cs`, Simulation `CritterKnowledge.cs` |
| Population/camera helpers | `PopulationCounts.cs`, `ChartCameraPan.cs`, `SystemSceneGeometry.cs`, `SystemOrbitGeometry.cs`, `OrbitalViewGeometry.cs` |
| Darkness/clouds/screenshots | `NewtGame.CursorLight.cs`, cloud rendering partials, `ScreenshotStorage.cs`, content effects |

Artificial-star system images composite the moving satellite around the terrain
thumbnail rather than baking a second star into it. Use physical world radius
for satellite position/size, not the cropped thumbnail span. The active satellite
shares its exact live 3D position; the transition crossfades it with the world.

Some topics span several partials; search callers and tests before changing a
single entry point. The table is a navigation aid, not an exhaustive dependency list.

## Simulation invariants

Ticks are fixed at 20 per simulated second. Rendering frames and accelerated
simulation do not change that unit. Critters use dense arrays with stable
`CritterId` handles and index lookups. Death/removal can move another critter into
an index; do not retain array indices across mutating operations. Species/role
changes and undead transformations also need their bookkeeping preserved.

Occupancy, held critters, frozen remains, segmented critters, water/ice layers,
and path caches have special rules. Avoid introducing a second unsynchronized
position or ownership representation. Settlement control routes explicit orders
through existing movement/combat/construction rather than teleporting units or
creating free structures.

World shapes have different neighbors and orientations. Planetoids traverse cube
faces; rings/cylinders/shells have inward geometry; shell poles have exit holes;
Nexus/board edges can be finite. Raw X/Y deltas and universal wrapping assumptions
are unsafe. Use layout and neighbor helpers and test seams/openings when relevant.

Gas giants intentionally expose a navigable coordinate layer without normal
terrain data. Terrain-dependent events must respect this instead of manufacturing
a solid surface. Floating platforms are a separate surface-bearing SimulationWorld
with a `FloatingPlatformLayout` and a reference to their surface-free gas host;
they do not turn on ground arrays in the gas world. Terrain rendering excludes
the atmospheric cells, but player navigation covers the entire globe. The overlay
uses Planetoid topology and adds `FloatingPlatformLayout.HeightOffset` to rendered
local heights; atmospheric navigation subtracts that offset from the host's normal
navigation height. Gas picking, impacts and chase-camera obstruction share that
virtual surface. Per-platform source terrain is generated in small tangent patches,
then copied above a common sea level; local moisture survives climate rebuilds.
Hydrology excludes gas and bridge decks. Wall-height sampling ignores atmospheric
cells. Cloud geometry adds the same height offset as terrain and uses a cached,
conservative interior footprint; it does not rotate away from the habitat mask.
Precipitation and cloud damage use that shared stationary frame. The host mesh uses a cached generated band texture and normal-lit
sphere, nearest-neighbor filtering, restored graphics state and enclosing preview
bounds. Visible parent planets/moons do not imply every world in a galaxy
is actively simulated. Worlds are cached in memory; unvisited systems are lazily
generated. Inactive worlds are generally paused. There is no disk persistence yet.

## Performance and rendering pitfalls

- Keep per-critter work bounded. Repeated whole-population scans, unconstrained
  pathfinding, and per-frame allocations become expensive at tens of thousands
  of critters. Reuse existing count caches, search budgets, and phased work.
- Keep cache invalidation correct when roles, homes, deaths, buildings, terrain,
  climate, or visual state change. Faster stale data is not a correct optimization.
- Preserve random sequencing where feasible when optimizing; seeded comparisons
  become misleading if unrelated random draws change.
- Preserve alpha when applying darkness. Frozen critters must remain opaque;
  emissive eyes/windows are separately full bright. Atlas UVs and underwater
  overlays must align with the base sprite.
  Flat farm artwork draws roads after crops in both 2D and the 3D atlas; economy
  overlays retain their infrastructure colors.
- Restore render targets, viewport, depth/blend/sampler state, and matching
  sprite-batch boundaries after special rendering. Actual graphics checks matter.
- System regeneration changes slot arrays and moon relationships. Validate both
  bounds and nullability of selected/hovered slots during loading and drawing.
- Climate adjustment APIs can reject zero changes. Skip zero deltas when rebasing
  terraforming settings instead of weakening validation indiscriminately.
- World moisture's numeric enum order is not its UI order; retired stone enum
  values remain in source. Use the public helpers for selection/randomization.

## Adding alternate sprites

Put source PNGs under `Content/Sprites/Critters`. Check loading and role dispatch
in `LoadApeVariantSprites`/`AlbinoApeDrawSprites` and relevant role helpers, including
trader warriors. Register the same appearance in Critterpedia, player/flash draws,
and emissive handling where applicable. Optional files use same-role normal art
as fallback. Do not infer job eligibility from sprite availability.

Appearance discovery must reflect an actual critter appearing on the current
world. Galleries, menu icons, previews, and generated sprite sheets do not count
as sightings. Preserve the distinction between species identity, job, alternate
appearance, and historical individual counts.

Idle conscript expeditions are managed by `ConscriptExpeditions.cs`: phased peace
tracking uses village identity, a bounded topology-aware local target search,
and existing war/cull execution. `ApeWars.cs` handles survivor demobilization and
safe offshore landing; professional recruitment and player command remain separate.

`CritterRemoval.cs` deposits uneaten death nutrition by `GetCarcassFoodEnergy` exactly once
from the shared death notification. Existing earlier starvation/combat calls use
the same ID guard. Whale/Sandworm carcasses use their dedicated storage but the
same reduced carcass total; consumed removals and transfers bypass deposition.
`GetCarcassNutrition` unifies corpse inspection/rendering. The ordinary-carcass
array tracks a subset of deposited food; it must never be added to total tile
nutrition again. Consumption decrements that marker and map transitions clear it.
Legacy whale-fall storage/API remains for specialized scavenger feeding and art
compatibility; player-facing names and rendering use Carcass.
`CarcassFeeding.cs` is the shared species eligibility source; living apes can
scavenge regardless of village membership. Environmental food searches/consumption must
distinguish ordinary carcass nutrition from non-carcass deposits so excluded
grazers cannot bypass that policy while eating plants on the same tile.
