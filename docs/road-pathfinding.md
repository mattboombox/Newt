# Road pathfinding

Road construction follows the supplied `ROAD_PATHFINDING_RULES.md`, with stone
ignored in favor of its climate-derived biome and no construction on ice sheets
or lava. All tuning values live in `src/Newt.Simulation/RoadConstructionRules.cs`.
Optional per-tile noise is disabled.

Land costs are biome cost times elevation multiplier. Biome costs: grassland 10,
arid 12, forest/tundra 14, desert/taiga 16, arctic 22, bog 28, swamp 30, jungle 32.
Freezing land uses arctic; beaches instead cost 13 temperate/hot, 16 cold, or
20 freezing. Elevation multipliers: plains 1, lowlands 1.15, hills 1.3, highlands 1.7, canyon
1.8, trench 2.5. Existing road tiles cost 3.

Walking uses eight neighbors with diagonal multiplier 1.414 and adds 8 per
elevation level changed. Levels are trench 0, canyon 1, lowlands 2, plains/beach 3,
hills 4, highlands 5, mountain 6. Land steps and crossing endpoints must differ by at most one
level. Diagonals cannot pass beside mountains or water, even an existing bridge.

Bridges run straight in cardinal directions over one or two river, lake, frozen
lake, or shallows tiles. Cost: 80 entry + water costs + landing cost + endpoint
slope cost. Water costs are respectively 40, 50, 55, and 60. Ocean and deep ocean
are never bridgeable. Frozen freshwater lakes are bridgeable; ocean ice sheets
are not.

Tunnels run straight in cardinal directions through one to seven mountain tiles,
including snowy mountains. Cost: 120 entry + 25 once per tunnel + exit cost + endpoint
slope cost. Reusing an exact bridge or tunnel omits entry cost and charges 3 per
span tile. The unchanged entry and tile values are applied once to each new tunnel
route transition, so a substantial shortcut can outweigh its still-high cost.
Crossing types cannot mix or join midway through a span.

A* uses wrapped octile distance to the nearest target times 3 as its lower bound.
On the unfolded planetoid cube, it conservatively uses zero because map-space
octile distance is invalid across face seams. Existing roads are available at
their discounted cost; manual connections search between the selected villages.
Terrain repairs use the same passability rules as construction, without changing
the separate movement rules used by critters.

Markets are the road endpoints, with no fallback to village centers. Villages
receive a free market at 50 residents without requiring another settlement or
stored food or wood. Manual road connections can establish missing markets.
Each village's single harbor approach connects directly to its market through
the connected district footprint. Its path remains fixed while usable; replacing
a blocked path removes old local edges while retaining edges shared by inter-village
roads. The final shore-to-harbor edge is dock access, not a bridge. Markets and
harbor approaches survive branch pruning; centers have no terminal status.
Legacy center-based networks are rebuilt once around their markets, preserving
settlement connectivity while discarding accumulated local loops. Duplicate
markets after village merges become housing.
Traders select other settlements' markets as their stops and exchange cargo there.
Naval boarding and landing follow the designated dock access edge, including
during congestion recovery.

Naval legs share one cached water-only path per unordered harbor pair, reversed
for the return trip. The infrastructure overlay draws that path once and never
colors shore access edges blue. Unrelated transport revisions retain usable sea
paths; a blocked path or invalid harbor removes the complete leg until another
valid route is found. Collecting the overlay does not start new route searches.
