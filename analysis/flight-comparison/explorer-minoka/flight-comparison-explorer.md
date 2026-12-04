# TechDisc simulated flight vs the Disc Golf Masters physics engine

Course `Yellow` hole `1`, disc `Explorer` (7.000 speed / 5.000 glide / 0.000 turn / 2.000 fade, FairwayDriver, 175 g)

Baseline throw: 55.0 mph, 1118.0 rpm, hyzer 0.0, nose 0.0, launch 8.0 deg. Every other condition changes one of those and keeps the rest.

Rows read: 33 game-engine throws (25 clean), 10 simulated-path throws (10 with a path the API returned).

## Wind in the game's physics

- `Debug.NoWind` patches `WeatherManager.GetWindAtPos`, and the flights asked for 72598 wind samples, of which 72598 were answered calm. `wind_off` is `{'1'}` on every row.
- The hole's own conditions were left alone and read `['Calm Breeze 1.0 m/s Calm Breeze']`; only the sample the aerodynamics ask for is answered calm.

## The conditions

| condition | changed | game throws | carry m | across aim m | apex m | air s | sim throws | sim carry m | sim across m | sim apex m | sim air s | carry diff m |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| B | baseline | 3 | 83.0 (spread 0.1, sd 0.0) | -14.4 (spread 0.1, sd 0.0) | 4.3 (spread 0.0, sd 0.0) | 5.79 (spread 0.02, sd 0.01) | 1 | 90.3 (spread 0.0) | -26.3 (spread 0.0) | 5.8 (spread 0.0) | 7.41 (spread 0.00) | -7.3 |
| S40 | speed {'speedMph': 40.0} | 3 | 51.7 (spread 0.0, sd 0.0) | -9.1 (spread 0.0, sd 0.0) | 1.1 (spread 0.0, sd 0.0) | 4.28 (spread 0.00, sd 0.00) | 1 | 58.7 (spread 0.0) | -17.9 (spread 0.0) | 1.8 (spread 0.0) | 5.50 (spread 0.00) | -7.0 |
| S70 | speed {'speedMph': 70.0} | 1 | 110.9 (spread 0.0) | -11.4 (spread 0.0) | 8.3 (spread 0.0) | 8.25 (spread 0.00) | 1 | 123.9 (spread 0.0) | -22.9 (spread 0.0) | 10.4 (spread 0.0) | 9.18 (spread 0.00) | -13.0 |
| L3 | launch angle {'launchDeg': 3.0} | 3 | 76.8 (spread 0.0, sd 0.0) | -4.7 (spread 0.0, sd 0.0) | 0.7 (spread 0.0, sd 0.0) | 4.35 (spread 0.00, sd 0.00) | 1 | 104.2 (spread 0.0) | -18.6 (spread 0.0) | 1.7 (spread 0.0) | 7.07 (spread 0.00) | -27.4 |
| L14 | launch angle {'launchDeg': 14.0} | 3 | 72.8 (spread 0.0, sd 0.0) | -22.5 (spread 0.1, sd 0.0) | 8.8 (spread 0.0, sd 0.0) | 6.59 (spread 0.02, sd 0.01) | 1 | 70.8 (spread 0.0) | -27.3 (spread 0.0) | 10.3 (spread 0.0) | 7.24 (spread 0.00) | 2.0 |
| H-12 | hyzer angle {'hyzerDeg': -12.0} | 3 | 88.8 (spread 0.1, sd 0.0) | 11.9 (spread 0.0, sd 0.0) | 3.4 (spread 0.0, sd 0.0) | 6.03 (spread 0.00, sd 0.00) | 2 | 108.4 (spread 0.0, sd 0.0) | 11.1 (spread 0.0, sd 0.0) | 4.6 (spread 0.0, sd 0.0) | 8.25 (spread 0.00, sd 0.00) | -19.6 |
| H+12 | hyzer angle {'hyzerDeg': 12.0} | 3 | 72.3 (spread 0.1, sd 0.1) | -20.8 (spread 0.1, sd 0.1) | 3.3 (spread 0.0, sd 0.0) | 4.57 (spread 0.02, sd 0.01) | 1 | 83.1 (spread 0.0) | -38.4 (spread 0.0) | 4.4 (spread 0.0) | 6.24 (spread 0.00) | -10.9 |
| P560 | spin {'spinRpm': 560.0} | 3 | 75.0 (spread 0.0, sd 0.0) | -15.5 (spread 0.1, sd 0.0) | 4.3 (spread 0.0, sd 0.0) | 4.98 (spread 0.00, sd 0.00) | 1 | 84.4 (spread 0.0) | -25.0 (spread 0.0) | 5.7 (spread 0.0) | 6.40 (spread 0.00) | -9.4 |
| P1650 | spin {'spinRpm': 1650.0} | 3 | 86.8 (spread 0.0, sd 0.0) | -12.7 (spread 0.0, sd 0.0) | 4.3 (spread 0.0, sd 0.0) | 6.18 (spread 0.00, sd 0.00) | 1 | 93.7 (spread 0.0) | -25.8 (spread 0.0) | 5.9 (spread 0.0) | 7.96 (spread 0.00) | -6.9 |

`carry` is measured to the disc's first touch of the ground on both sides; the game row's `game distance` adds the roll, the simulated path has no roll because it ends at the ground.

## What the two engines say about the same release

- Over the 9 conditions with data on both sides, the game engine's carry to the first touch averages -11.1 m from the simulation's, from -27.4 m to +2.0 m.
- Across the aim line the two disagree in direction as well as amount: the game rows average -11.0 m and the simulated paths average -18.0 m.
- Heights agree far better than distances: apex over the release differs by -2.1 to -0.7 m.
- The simulated side's spread is 0.00 in every column, because the same request to `POST /v2/flights` returns the same path: what varies on that side is which release was asked for, not the flight. The variation that does exist there is in the disc the harness flew the path on, in the table below.
- The two sides do not end at the same height, and the row says so. A simulated path's last sample sits 7.5 m under the release (`sim_end_below` holds that height difference, negative is under it): the simulator has no terrain, and the harness asks it to keep flying to `TechDisc.FlightMaxVerticalDropM` plus the tee-to-basket drop below the release. The game's kept throws first touched the fairway 0.0 to 3.3 m under the release (`touch_above_release`), so the simulation's carry runs to a plane about 7.5 m under the ground the game's disc met, and some of the distance gap is that definition rather than physics. Metres of extra descent do not account for the tens of metres in the table.

## Does the game engine repeat a throw?

Only throws made on the condition's own release line are counted here; a row thrown from a turned line is in the table above but not in this one, because its carry is measured along a different line.

| condition | game throws on its own line | game carry spread (m) | game carry sd | game apex spread | game air spread | sim carry spread | sim carry sd |
|---|---|---|---|---|---|---|---|
| B | 3 | 0.07 | 0.03 | 0.00 | 0.02 | 0.00 | 0.000 |
| S40 | 3 | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 | 0.000 |
| S70 | 0 | - | - | - | - | 0.00 | 0.000 |
| L3 | 3 | 0.04 | 0.02 | 0.00 | 0.00 | 0.00 | 0.000 |
| L14 | 3 | 0.00 | 0.00 | 0.00 | 0.02 | 0.00 | 0.000 |
| H-12 | 3 | 0.05 | 0.02 | 0.00 | 0.00 | 0.00 | 0.000 |
| H+12 | 3 | 0.12 | 0.05 | 0.00 | 0.02 | 0.00 | 0.000 |
| P560 | 3 | 0.05 | 0.02 | 0.00 | 0.00 | 0.00 | 0.000 |
| P1650 | 3 | 0.02 | 0.01 | 0.00 | 0.00 | 0.00 | 0.000 |

- The highest point over the release repeats to the centimetre on every condition (largest apex spread 0.000 m): the release state is written by the harness and the aerodynamic step is the same arithmetic each time, so a repeat throw leaves the pad identically.
- Carry along the line repeats best where the disc comes down on ground that does not vary - S40 at 0.00 m, L14 at 0.00 m - and worst where it comes down in the woods or on uneven ground - H+12 at 0.12 m. With the wind off the air is repeatable; what is left of the spread is the ground.
- 1 row(s) in the game file are throws the row file had not armed - the row file ran out and the game's own swing threw them, at 53.1 mph. Their game distance is 81.6 m (spread 0.0 m), which is what a normal player's repeated swing measures with the wind off.

## Every throw

| side | row | clean | mph | rpm | hyzer | elev | aim offset | carry | across | apex | air | roll | game distance | discarded because |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| game | B-r1 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 83.0 | -14.3 | 4.3 | 5.78 | 5.9 | 88.3 | clean (brushed 1 foliage, at or under Debug.MaxFoliageHits) |
| game | B-r2 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 83.1 | -14.4 | 4.3 | 5.80 | 5.4 | 87.9 |  |
| game | B-r3 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 83.0 | -14.3 | 4.3 | 5.78 | 5.5 | 87.9 |  |
| game | S40-r1 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 51.7 | -9.1 | 1.1 | 4.28 | 6.9 | 58.4 |  |
| game | S40-r2 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 51.7 | -9.1 | 1.1 | 4.28 | 6.9 | 58.4 |  |
| game | S40-r3 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 51.7 | -9.1 | 1.1 | 4.28 | 6.9 | 58.5 |  |
| game | S70-r1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 121.9 | -10.0 | 8.3 | 7.90 | 3.3 | 123.7 | penalized |
| game | S70-r2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 121.9 | -10.0 | 8.3 | 7.90 | 3.2 | 124.0 | penalized |
| game | S70-r3 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 121.8 | -9.9 | 8.3 | 7.90 | 3.4 | 124.5 | penalized |
| game | L3-r1 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | 136.000 | 76.8 | -4.7 | 0.7 | 4.35 | 7.5 | 84.2 |  |
| game | L3-r2 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | 136.000 | 76.8 | -4.7 | 0.7 | 4.35 | 7.5 | 84.2 |  |
| game | L3-r3 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | 136.000 | 76.7 | -4.7 | 0.7 | 4.35 | 9.7 | 86.3 |  |
| game | L14-r1 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | 136.000 | 72.8 | -22.4 | 8.8 | 6.58 | 3.8 | 77.3 |  |
| game | L14-r2 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | 136.000 | 72.8 | -22.6 | 8.8 | 6.60 | 2.9 | 77.3 |  |
| game | L14-r3 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | 136.000 | 72.8 | -22.6 | 8.8 | 6.60 | 2.7 | 76.6 |  |
| game | H-12-r1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | 136.000 | 88.8 | 11.9 | 3.4 | 6.03 | 3.3 | 92.2 | clean (brushed 3 foliage, at or under Debug.MaxFoliageHits) |
| game | H-12-r2 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | 136.000 | 88.8 | 11.9 | 3.4 | 6.03 | 2.6 | 91.7 | clean (brushed 3 foliage, at or under Debug.MaxFoliageHits) |
| game | H-12-r3 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | 136.000 | 88.8 | 11.9 | 3.4 | 6.03 | 4.0 | 93.5 | clean (brushed 3 foliage, at or under Debug.MaxFoliageHits) |
| game | H+12-r1 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 136.000 | 72.3 | -20.8 | 3.3 | 4.57 | 6.8 | 80.4 |  |
| game | H+12-r2 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 136.000 | 72.2 | -20.7 | 3.3 | 4.57 | 6.9 | 80.6 |  |
| game | H+12-r3 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 136.000 | 72.4 | -20.9 | 3.3 | 4.58 | 5.6 | 79.7 |  |
| game | P560-r1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | 136.000 | 75.0 | -15.5 | 4.3 | 4.98 | 3.5 | 78.2 |  |
| game | P560-r2 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | 136.000 | 75.0 | -15.5 | 4.3 | 4.98 | 3.5 | 77.4 |  |
| game | P560-r3 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | 136.000 | 75.0 | -15.5 | 4.3 | 4.98 | 4.4 | 76.6 |  |
| game | P1650-r1 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | 136.000 | 86.8 | -12.7 | 4.3 | 6.18 | 7.6 | 94.2 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | P1650-r2 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | 136.000 | 86.8 | -12.7 | 4.3 | 6.18 | 8.3 | 94.8 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | P1650-r3 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | 136.000 | 86.8 | -12.7 | 4.3 | 6.18 | 7.6 | 94.3 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | S70-retry1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 16.000 | 90.9 | -16.0 | 8.3 | 6.33 | 0.9 | 92.8 | hit TerrainTrees:HardCollider; 11 foliage hit(s); penalized |
| game | S70-retry2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 16.000 | 94.4 | -10.4 | 8.2 | 7.40 | 1.2 | 94.1 | 26 foliage hit(s); penalized |
| game | S70-retry3 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 16.000 | 92.4 | -10.0 | 8.4 | 7.43 | 0.5 | 92.8 | hit TerrainTrees:HardCollider; 27 foliage hit(s); penalized |
| game | S70-fill1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 130.000 | 122.1 | -10.4 | 8.3 | 7.95 | 6.4 | 126.2 | penalized |
| game | S70-fill2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 124.000 | 121.7 | -9.8 | 8.3 | 7.88 | 7.2 | 127.3 | penalized |
| game | S70-fill3 | 1 | 70.000 | 1118.000 | 0.000 | 8.000 | 142.000 | 110.9 | -11.4 | 8.3 | 8.25 | 1.9 | 110.9 | clean (brushed 6 foliage, at or under Debug.MaxFoliageHits) |
| sim | B-r1 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 87.4 | -15.7 | 5.9 | 6.45 | 2.7 | 90.4 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| sim | S40-r1 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | 136.000 | 55.2 | -11.0 | 1.9 | 4.75 | 3.2 | 57.9 |  |
| sim | L3-r1 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | 136.000 | 87.3 | -5.5 | 1.7 | 5.23 | 5.9 | 93.0 |  |
| sim | L14-r1 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | 136.000 | 72.2 | -21.2 | 10.3 | 6.72 | 1.1 | 75.1 |  |
| sim | H-12-r1 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | 136.000 | 93.6 | 17.6 | 4.6 | 6.58 | 2.7 | 97.7 | 17 foliage hit(s) |
| sim | H+12-r1 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 136.000 | 77.9 | -26.1 | 4.5 | 5.25 | 2.7 | 83.4 |  |
| sim | P560-r1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | 136.000 | 81.4 | -16.5 | 5.8 | 5.68 | 0.9 | 83.2 |  |
| sim | P1650-r1 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | 136.000 | 90.4 | -14.2 | 5.9 | 6.82 | 4.4 | 94.0 |  |
| sim | S70-fill3 | 1 | 70.000 | 1118.000 | 0.000 | 8.000 | 142.000 | 121.6 | -11.3 | 10.4 | 8.20 | 3.4 | 123.0 | clean (path flown; the game's rules flagged a penalty) |
| sim | H-12-retry1 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | 16.000 | - | - | 4.6 | - | 0.0 | 100.4 | hit TerrainTrees:HardCollider; 25 foliage hit(s) |

## The disc flown on the simulated path

| row | sim path says carry | the disc in the game went | across, path vs disc | apex, path vs disc | handback |
|---|---|---|---|---|---|
| B-r1 | 90.3 | 87.4 | -26.3 vs -15.7 | 5.8 vs 5.9 | the disc touched the real ground |
| S40-r1 | 58.7 | 55.2 | -17.9 vs -11.0 | 1.8 vs 1.9 | the disc touched the real ground |
| L3-r1 | 104.2 | 87.3 | -18.6 vs -5.5 | 1.7 vs 1.7 | the disc touched the real ground |
| L14-r1 | 70.8 | 72.2 | -27.3 vs -21.2 | 10.3 vs 10.3 | the disc touched the real ground |
| H-12-r1 | 108.4 | 93.6 | 11.1 vs 17.6 | 4.6 vs 4.6 | the disc touched the real ground |
| H+12-r1 | 83.1 | 77.9 | -38.4 vs -26.1 | 4.4 vs 4.5 | the disc touched the real ground |
| P560-r1 | 84.4 | 81.4 | -25.0 vs -16.5 | 5.7 vs 5.8 | the disc touched the real ground |
| P1650-r1 | 93.7 | 90.4 | -25.8 vs -14.2 | 5.9 vs 5.9 | the disc touched the real ground |
| S70-fill3 | 123.9 | 121.6 | -22.9 vs -11.3 | 10.4 vs 10.4 | the disc touched the real ground |
| H-12-retry1 | 108.4 | - | 11.1 vs - | 4.6 vs 4.6 | still flying |

## Throws that met something on the way

Game engine: 8 row(s) discarded. Simulation: 2 row(s) whose flown disc met something. A game throw that hit a tree, brushed more foliage than the tolerance, met the chains or took a penalty is not flight data, and the run answered each one by arming the same throw again, then with the release line turned away from the side it drifted to. On the simulation side no line was turned: the path's own numbers are what the comparison uses, and a flown disc that met a tree says where that path crosses this hole's woods.
- `S70-r1` (game): penalized [foliage:11.5m/s|foliage:5.8m/s|foliage:4.8m/s|Default:Collider|foliage:1.9m/s]
- `S70-r2` (game): penalized [foliage:11.5m/s|foliage:5.9m/s|foliage:4.7m/s|Default:Collider]
- `S70-r3` (game): penalized [foliage:11.5m/s|foliage:5.3m/s|foliage:4.6m/s|Default:Collider|Default:Collider|Default:Collider]
- `S70-retry1` (game): hit TerrainTrees:HardCollider; 11 foliage hit(s); penalized [foliage:14.8m/s|foliage:14.2m/s|foliage:13.7m/s|TerrainTrees:HardCollider|foliage:13.1m/s|foliage:8.8m/s|foliage:8.6m/s|foliage:8.9m/s|foliage:8.6m/s|foliage:11.8m/s|foliage:9.7m/s|foliage:7.5m/s]
- `S70-retry2` (game): 26 foliage hit(s); penalized [foliage:14.7m/s|foliage:14.2m/s|foliage:13.8m/s|foliage:13.3m/s|foliage:12.9m/s|foliage:12.5m/s|foliage:12.1m/s|foliage:11.8m/s|foliage:11.4m/s|foliage:11.0m/s|foliage:10.7m/s|foliage:10.4m/s|foliage:10.1m/s|foliage:9.8m/s|foliage:9.5m/s|foliage:8.9m/s|foliage:8.6m/s|foliage:8.4m/s|foliage:8.0m/s|foliage:7.8m/s|foliage:7.6m/s|foliage:7.3m/s|foliage:7.1m/s|foliage:10.8m/s|foliage:10.6m/s|foliage:2.2m/s]
- `S70-retry3` (game): hit TerrainTrees:HardCollider; 27 foliage hit(s); penalized [foliage:14.8m/s|foliage:14.3m/s|foliage:13.7m/s|foliage:13.3m/s|foliage:12.9m/s|foliage:12.5m/s|foliage:12.1m/s|foliage:11.7m/s|foliage:11.3m/s|foliage:11.0m/s|foliage:10.6m/s|foliage:10.1m/s|foliage:9.8m/s|foliage:9.4m/s|foliage:8.5m/s|foliage:8.2m/s|foliage:7.9m/s|foliage:10.3m/s|foliage:10.1m/s|foliage:9.8m/s|foliage:9.7m/s|foliage:9.5m/s|foliage:9.3m/s|foliage:9.1m/s|TerrainTrees:HardCollider|foliage:9.6m/s|foliage:7.6m/s|foliage:3.8m/s]
- `S70-fill1` (game): penalized [foliage:6.2m/s|foliage:5.4m/s]
- `S70-fill2` (game): penalized []
- `H-12-r1` (sim): 17 foliage hit(s) [foliage:11.9m/s|foliage:11.8m/s|foliage:11.5m/s|foliage:11.1m/s|foliage:10.8m/s|foliage:10.5m/s|foliage:11.7m/s|foliage:10.7m/s|foliage:10.7m/s|foliage:10.4m/s|foliage:10.7m/s|foliage:10.6m/s|foliage:10.6m/s|foliage:9.9m/s|foliage:9.9m/s|foliage:3.5m/s|foliage:1.8m/s]
- `H-12-retry1` (sim): hit TerrainTrees:HardCollider; 25 foliage hit(s) [foliage:10.0m/s|foliage:10.0m/s|foliage:9.7m/s|foliage:10.0m/s|foliage:9.8m/s|foliage:9.5m/s|foliage:9.8m/s|foliage:9.7m/s|foliage:9.7m/s|foliage:9.7m/s|TerrainTrees:HardCollider|foliage:10.0m/s|foliage:9.6m/s|foliage:9.6m/s|foliage:9.6m/s|foliage:9.3m/s|foliage:9.0m/s|foliage:9.6m/s|foliage:9.6m/s|foliage:9.6m/s|foliage:9.4m/s|foliage:9.7m/s|foliage:9.4m/s|foliage:9.1m/s|foliage:9.7m/s|foliage:9.7m/s]

