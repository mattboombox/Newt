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

Tunnels run straight in cardinal directions through one to five mountain tiles,
including snowy mountains. Cost: 120 entry + 25 per mountain + exit cost + endpoint
slope cost. Reusing an exact bridge or tunnel omits entry cost and charges 3 per
span tile. Crossing types cannot mix or join midway through a span.

A* uses wrapped octile distance to the nearest target times 3 as its lower bound.
On the unfolded planetoid cube, it conservatively uses zero because map-space
octile distance is invalid across face seams. Existing roads are available at
their discounted cost; manual connections search between the selected villages.
Terrain repairs use the same passability rules as construction, without changing
the separate movement rules used by critters.
