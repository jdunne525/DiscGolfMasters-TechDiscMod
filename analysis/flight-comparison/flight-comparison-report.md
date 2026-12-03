# TechDisc simulated flight vs the Disc Golf Masters physics engine

Course `Bronze` hole `1`, disc `Captain` (13.000 speed / 5.000 glide / -2.000 turn / 2.000 fade, DistanceDriver, 175 g)

Baseline throw: 55.0 mph, 1118.0 rpm, hyzer 0.0, nose 0.0, launch 8.0 deg. Every other condition changes one of those and keeps the rest.

Rows read: 56 game-engine throws (24 clean), 29 simulated-path throws (29 with a path the API returned).

## Wind in the game's physics

- `Debug.NoWind` patches `WeatherManager.GetWindAtPos`, and the flights asked for 118188 wind samples, of which 118188 were answered calm. `wind_off` is `{'1'}` on every row.
- The hole's own conditions were left alone and read `['Gentle Breeze 5.0 m/s Gentle breeze ']`; only the sample the aerodynamics ask for is answered calm.

## The conditions

| condition | changed | game throws | carry m | across aim m | apex m | air s | sim throws | sim carry m | sim across m | sim apex m | sim air s | carry diff m |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| B | baseline | 3 | 87.0 (spread 2.9, sd 1.2) | -14.5 (spread 5.0, sd 2.1) | 5.6 (spread 0.0, sd 0.0) | 5.78 (spread 0.47, sd 0.20) | 5 | 120.6 (spread 0.0, sd 0.0) | 31.9 (spread 0.0, sd 0.0) | 5.7 (spread 0.0, sd 0.0) | 8.82 (spread 0.00, sd 0.00) | -33.5 |
| S40 | speed {'speedMph': 40.0} | 3 | 44.2 (spread 1.0, sd 0.5) | -6.0 (spread 0.6, sd 0.3) | 1.4 (spread 0.0, sd 0.0) | 3.25 (spread 0.10, sd 0.05) | 3 | 63.6 (spread 0.0, sd 0.0) | -11.9 (spread 0.0, sd 0.0) | 2.1 (spread 0.0, sd 0.0) | 5.56 (spread 0.00, sd 0.00) | -19.5 |
| S70 | speed {'speedMph': 70.0} | 0 | - | - | - | - | 0 | - | - | - | - | - |
| L3 | launch angle {'launchDeg': 3.0} | 3 | 87.6 (spread 0.2, sd 0.1) | -4.7 (spread 0.1, sd 0.0) | 1.3 (spread 0.0, sd 0.0) | 4.83 (spread 0.02, sd 0.01) | 4 | 96.3 (spread 0.0, sd 0.0) | 25.3 (spread 0.0, sd 0.0) | 1.6 (spread 0.0, sd 0.0) | 5.58 (spread 0.00, sd 0.00) | -8.7 |
| L14 | launch angle {'launchDeg': 14.0} | 3 | 75.3 (spread 1.6, sd 0.7) | -19.7 (spread 4.4, sd 1.8) | 10.3 (spread 0.0, sd 0.0) | 6.20 (spread 0.27, sd 0.11) | 3 | 96.4 (spread 0.0, sd 0.0) | 3.4 (spread 0.0, sd 0.0) | 10.7 (spread 0.0, sd 0.0) | 8.46 (spread 0.00, sd 0.00) | -21.1 |
| H-12 | hyzer angle {'hyzerDeg': -12.0} | 2 | 94.6 (spread 10.4, sd 5.2) | 11.4 (spread 0.5, sd 0.3) | 4.1 (spread 0.0, sd 0.0) | 6.16 (spread 0.48, sd 0.24) | 2 | 76.1 (spread 0.0, sd 0.0) | 29.8 (spread 0.0, sd 0.0) | 3.7 (spread 0.0, sd 0.0) | 4.53 (spread 0.00, sd 0.00) | 18.6 |
| H+12 | hyzer angle {'hyzerDeg': 12.0} | 2 | 72.8 (spread 2.7, sd 1.4) | -17.2 (spread 2.7, sd 1.3) | 4.3 (spread 0.0, sd 0.0) | 4.43 (spread 0.32, sd 0.16) | 2 | 103.8 (spread 0.0, sd 0.0) | -25.5 (spread 0.0, sd 0.0) | 6.5 (spread 0.0, sd 0.0) | 8.05 (spread 0.00, sd 0.00) | -31.0 |
| P560 | spin {'spinRpm': 560.0} | 3 | 77.9 (spread 2.6, sd 1.1) | -10.8 (spread 5.1, sd 2.1) | 5.5 (spread 0.0, sd 0.0) | 4.89 (spread 0.38, sd 0.16) | 3 | 76.1 (spread 0.0, sd 0.0) | 27.2 (spread 0.0, sd 0.0) | 4.3 (spread 0.0, sd 0.0) | 4.57 (spread 0.00, sd 0.00) | 1.7 |
| P1650 | spin {'spinRpm': 1650.0} | 3 | 92.7 (spread 2.6, sd 1.2) | -16.1 (spread 2.0, sd 0.8) | 5.6 (spread 0.0, sd 0.0) | 6.42 (spread 0.22, sd 0.09) | 5 | 120.5 (spread 0.0, sd 0.0) | 13.9 (spread 0.0, sd 0.0) | 6.2 (spread 0.0, sd 0.0) | 9.21 (spread 0.00, sd 0.00) | -27.8 |

`carry` is measured to the disc's first touch of the ground on both sides; the game row's `game distance` adds the roll, the simulated path has no roll because it ends at the ground.

## What the two engines say about the same release

- Over the 8 conditions with data on both sides, the game engine's carry to the first touch averages -15.2 m from the simulation's, from -33.5 m to +18.6 m.
- Across the aim line the two disagree in direction as well as amount: the game rows average -9.9 m and the simulated paths average +13.8 m.
- Heights agree far better than distances: apex over the release differs by -2.2 to +1.2 m.
- The simulated side's spread is 0.00 in every column, because the same request to `POST /v2/flights` returns the same path: what varies on that side is which release was asked for, not the flight. The variation that does exist there is in the disc the harness flew the path on, in the table below.
- The two sides do not end at the same height, and the row says so. A simulated path's last sample sits 5.0 m under the release (`sim_end_below` holds that height difference, negative is under it): the simulator has no terrain, and the harness asks it to keep flying to `TechDisc.FlightMaxVerticalDropM` plus the tee-to-basket drop below the release. The game's kept throws first touched the fairway 0.4 to 1.3 m under the release (`touch_above_release`), so the simulation's carry runs to a plane about 4.6 m under the ground the game's disc met, and some of the distance gap is that definition rather than physics. Metres of extra descent do not account for the tens of metres in the table.

## Does the game engine repeat a throw?

Only throws made on the condition's own release line are counted here; a row thrown from a turned line is in the table above but not in this one, because its carry is measured along a different line.

| condition | game throws on its own line | game carry spread (m) | game carry sd | game apex spread | game air spread | sim carry spread | sim carry sd |
|---|---|---|---|---|---|---|---|
| B | 3 | 2.89 | 1.22 | 0.00 | 0.47 | 0.00 | 0.000 |
| S40 | 2 | 0.03 | 0.01 | 0.00 | 0.00 | 0.00 | 0.000 |
| S70 | 0 | - | - | - | - | - | - |
| L3 | 3 | 0.18 | 0.08 | 0.00 | 0.02 | 0.00 | 0.000 |
| L14 | 3 | 1.62 | 0.73 | 0.00 | 0.27 | 0.00 | 0.000 |
| H-12 | 1 | 0.00 | 0.00 | 0.00 | 0.00 | 0.00 | 0.000 |
| H+12 | 0 | - | - | - | - | 0.00 | 0.000 |
| P560 | 2 | 0.97 | 0.48 | 0.00 | 0.38 | 0.00 | 0.000 |
| P1650 | 3 | 2.57 | 1.19 | 0.00 | 0.22 | 0.00 | 0.000 |

- The highest point over the release repeats to the centimetre on every condition (largest apex spread 0.000 m): the release state is written by the harness and the aerodynamic step is the same arithmetic each time, so a repeat throw leaves the pad identically.
- Carry along the line repeats best where the disc comes down on ground that does not vary - S40 at 0.03 m, L3 at 0.18 m - and worst where it comes down in the woods or on uneven ground - B at 2.89 m. With the wind off the air is repeatable; what is left of the spread is the ground.
- 3 row(s) in the game file are throws the row file had not armed - the row file ran out and the game's own swing threw them, at 53.1 mph. Their game distance is 90.8 m (spread 3.4 m), which is what a normal player's repeated swing measures with the wind off.

## Every throw

| side | row | clean | mph | rpm | hyzer | elev | aim offset | carry | across | apex | air | roll | game distance | discarded because |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| game | B-r1 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 88.2 | -16.7 | 5.6 | 5.98 | 5.3 | 92.8 | clean (brushed 1 foliage, at or under Debug.MaxFoliageHits) |
| game | B-r2 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 85.3 | -11.7 | 5.6 | 5.52 | 6.6 | 90.7 | clean (brushed 3 foliage, at or under Debug.MaxFoliageHits) |
| game | B-r3 | 1 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 87.5 | -15.0 | 5.6 | 5.85 | 5.5 | 92.2 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | S40-r1 | 0 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 43.8 | -5.8 | 1.4 | 3.22 | 4.6 | 48.6 | hit TerrainTrees:HardCollider |
| game | S40-r2 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 43.8 | -5.8 | 1.4 | 3.22 | 9.4 | 52.5 |  |
| game | S40-r3 | 0 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 43.8 | -5.8 | 1.4 | 3.22 | 4.1 | 48.0 | hit TerrainTrees:HardCollider |
| game | S70-r1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 115.0 | 19.0 | 8.2 | 6.80 | 2.8 | 119.3 | hit TerrainTrees:HardCollider; 9 foliage hit(s); 1 hard speed drop(s) |
| game | S70-r2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 71.1 | 16.2 | 10.2 | 5.50 | 1.2 | 73.4 | hit TerrainTrees:HardCollider; 20 foliage hit(s); 1 hard speed drop(s) |
| game | S70-r3 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 116.7 | 15.4 | 8.2 | 6.83 | 2.9 | 117.9 | 13 foliage hit(s) |
| game | L3-r1 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 87.7 | -4.8 | 1.3 | 4.83 | 12.7 | 99.1 |  |
| game | L3-r2 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 87.5 | -4.7 | 1.3 | 4.82 | 12.5 | 98.8 |  |
| game | L3-r3 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 87.7 | -4.8 | 1.3 | 4.83 | 11.8 | 98.3 |  |
| game | L14-r1 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 75.8 | -19.4 | 10.3 | 6.17 | 4.1 | 81.0 | clean (brushed 4 foliage, at or under Debug.MaxFoliageHits) |
| game | L14-r2 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 74.3 | -22.0 | 10.3 | 6.35 | 3.2 | 79.2 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | L14-r3 | 1 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 75.9 | -17.6 | 10.3 | 6.08 | 3.2 | 79.4 | clean (brushed 6 foliage, at or under Debug.MaxFoliageHits) |
| game | H-12-r1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 89.4 | 11.1 | 4.1 | 5.92 | 6.6 | 96.2 | clean (brushed 8 foliage, at or under Debug.MaxFoliageHits) |
| game | H-12-r2 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 85.9 | 11.9 | 4.1 | 5.93 | 3.8 | 89.6 | 13 foliage hit(s) |
| game | H-12-r3 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 70.2 | 13.0 | 4.1 | 5.37 | 0.6 | 71.7 | hit TerrainTrees:HardCollider; 1 hard speed drop(s) |
| game | H+12-r1 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | -12.000 | 57.3 | -14.0 | 4.3 | 4.22 | 1.7 | 58.0 | hit TerrainTrees:HardCollider; 12 foliage hit(s); 1 hard speed drop(s) |
| game | H+12-r2 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | -12.000 | 55.9 | -19.3 | 4.4 | 4.70 | 2.2 | 58.5 | hit TerrainTrees:HardCollider; 17 foliage hit(s) |
| game | H+12-r3 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | -12.000 | 61.0 | -17.9 | 4.3 | 3.97 | 7.5 | 67.2 | hit TerrainTrees:HardCollider |
| game | P560-r1 | 0 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 66.5 | -3.9 | 5.5 | 4.48 | 1.8 | 66.3 | hit TerrainTrees:HardCollider; 1 hard speed drop(s) |
| game | P560-r2 | 0 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 67.2 | -1.9 | 5.5 | 4.53 | 2.4 | 69.5 | hit TerrainTrees:HardCollider; 1 hard speed drop(s) |
| game | P560-r3 | 0 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 66.6 | -3.8 | 5.5 | 4.48 | 1.7 | 66.3 | hit TerrainTrees:HardCollider; 1 hard speed drop(s) |
| game | P1650-r1 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 94.4 | -17.1 | 5.6 | 6.52 | 6.2 | 100.0 |  |
| game | P1650-r2 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 91.8 | -15.1 | 5.6 | 6.30 | 6.0 | 96.7 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | P1650-r3 | 1 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 91.9 | -16.1 | 5.6 | 6.43 | 8.4 | 98.0 | clean (brushed 2 foliage, at or under Debug.MaxFoliageHits) |
| game | S40-retry1 | 0 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 43.8 | -5.8 | 1.4 | 3.22 | 8.6 | 51.8 | hit TerrainTrees:HardCollider |
| game | S40-retry2 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 43.8 | -5.8 | 1.4 | 3.22 | 9.6 | 52.5 |  |
| game | S70-retry1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 118.5 | 17.7 | 8.2 | 7.50 | 3.6 | 122.9 | 11 foliage hit(s) |
| game | S70-retry2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 8.2 | - | 0.0 | 136.6 | penalized |
| game | H-12-retry1 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 78.3 | 12.1 | 4.1 | 5.02 | 4.4 | 83.6 | 16 foliage hit(s) |
| game | H-12-retry2 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 70.0 | 10.6 | 4.1 | 5.05 | 0.5 | 71.2 | hit TerrainTrees:HardCollider; 14 foliage hit(s); 2 hard speed drop(s) |
| game | H+12-retry1 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | -12.000 | 58.8 | -14.9 | 4.3 | 3.80 | 4.8 | 61.7 | hit TerrainTrees:HardCollider; 11 foliage hit(s) |
| game | H+12-retry2 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | -12.000 | 69.0 | -11.6 | 4.3 | 4.08 | 5.9 | 73.2 | hit TerrainTrees:HardCollider |
| game | P560-retry1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 77.7 | -13.3 | 5.5 | 5.10 | 6.1 | 78.7 | clean (brushed 6 foliage, at or under Debug.MaxFoliageHits) |
| game | P560-retry2 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 76.7 | -8.2 | 5.5 | 4.72 | 4.6 | 78.7 | clean (brushed 7 foliage, at or under Debug.MaxFoliageHits) |
| game | S40-fill1 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -6.000 | 44.8 | -6.4 | 1.4 | 3.32 | 6.5 | 51.5 |  |
| game | S70-fill1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -18.000 | 74.9 | 6.4 | 7.0 | 5.45 | 0.3 | 75.0 | hit TerrainTrees:HardCollider; 29 foliage hit(s); 1 hard speed drop(s) |
| game | S70-fill2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -24.000 | 76.0 | 29.6 | 6.0 | 5.25 | 5.9 | 87.4 | hit TerrainTrees:HardCollider; 13 foliage hit(s) |
| game | S70-fill3 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -30.000 | - | - | 8.3 | - | 0.0 | 157.2 | penalized; 1 hard speed drop(s) |
| game | H-12-fill1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | -18.000 | 99.8 | 11.6 | 4.1 | 6.40 | 8.1 | 107.0 |  |
| game | H-12-fill2 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -24.000 | 37.3 | 1.9 | 5.7 | 4.15 | 0.8 | 36.6 | hit TerrainTrees:HardCollider; 14 foliage hit(s); 1 hard speed drop(s) |
| game | H+12-fill1 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | -6.000 | 71.4 | -15.9 | 4.3 | 4.27 | 9.0 | 81.0 | clean (brushed 5 foliage, at or under Debug.MaxFoliageHits) |
| game | H+12-fill2 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | 0.000 | 66.3 | -17.2 | 4.3 | 4.30 | 1.9 | 68.1 | hit TerrainTrees:HardCollider; 1 hard speed drop(s) |
| game | H+12-fill3 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 6.000 | 74.2 | -18.5 | 4.3 | 4.58 | 7.4 | 82.5 | clean (brushed 7 foliage, at or under Debug.MaxFoliageHits) |
| game | P560-fill1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -6.000 | 79.2 | -11.1 | 5.5 | 4.85 | 5.4 | 82.8 | clean (brushed 1 foliage, at or under Debug.MaxFoliageHits) |
| game | S70-fill1-retry1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -16.000 | 103.0 | -12.0 | 8.8 | 7.37 | 3.5 | 105.1 | hit TerrainTrees:HardCollider; 11 foliage hit(s) |
| game | S70-fill2-retry1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -16.000 | 107.1 | 10.5 | 7.5 | 6.18 | 7.0 | 113.2 | 14 foliage hit(s) |
| game | S70-fill3-retry1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -16.000 | 85.2 | 10.0 | 7.3 | 4.63 | 1.2 | 86.8 | hit TerrainTrees:HardCollider; 29 foliage hit(s) |
| game | H-12-fill2-retry1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | -16.000 | 99.2 | 11.9 | 4.1 | 6.33 | 8.4 | 106.5 |  |
| game | H+12-fill2-retry1 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 0.000 | 78.1 | -22.3 | 4.3 | 4.75 | 9.9 | 89.0 |  |
| game | S70-fill1-retry2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -16.000 | 116.9 | 11.6 | 7.4 | 7.23 | 5.8 | 121.4 | 9 foliage hit(s) |
| game | S70-probe1 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 4.000 | - | - | 7.7 | - | 0.0 | 123.7 | penalized |
| game | S70-probe2 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | 10.000 | - | - | 7.0 | - | 0.0 | 84.3 | 29 foliage hit(s); penalized |
| game | S70-probe3 | 0 | 70.000 | 1118.000 | 0.000 | 8.000 | -36.000 | - | - | 8.3 | - | 0.0 | 145.5 | 12 foliage hit(s); penalized; 1 hard speed drop(s) |
| sim | B-r1 | 0 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 5.7 | - | 0.0 | 122.9 | hit TerrainTrees:HardCollider; 10 foliage hit(s) |
| sim | B-r2 | 0 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 5.7 | - | 0.0 | 122.3 | hit TerrainTrees:HardCollider; 18 foliage hit(s) |
| sim | B-r3 | 0 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 5.7 | - | 0.0 | 121.7 | hit TerrainTrees:HardCollider; 15 foliage hit(s) |
| sim | S40-r2 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 54.1 | -3.3 | 2.1 | 4.22 | 7.0 | 60.5 |  |
| sim | L3-r1 | 0 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 77.8 | 12.6 | 1.6 | 4.17 | 11.0 | 89.6 | hit TerrainTrees:HardCollider |
| sim | L3-r2 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 77.6 | 12.6 | 1.6 | 4.13 | 10.9 | 89.3 |  |
| sim | L3-r3 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 77.6 | 12.6 | 1.6 | 4.13 | 11.9 | 90.3 |  |
| sim | L14-r1 | 0 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 93.7 | 7.9 | 10.7 | 7.97 | 0.7 | 94.5 | hit TerrainTrees:HardCollider; 12 foliage hit(s) |
| sim | L14-r2 | 0 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 93.9 | 7.8 | 10.7 | 7.95 | 2.4 | 95.4 | hit TerrainTrees:HardCollider |
| sim | L14-r3 | 0 | 55.000 | 1118.000 | 0.000 | 14.000 | -12.000 | 94.1 | 8.2 | 10.7 | 7.95 | 2.7 | 96.5 | hit TerrainTrees:HardCollider |
| sim | H-12-r1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | -12.000 | 68.8 | 21.5 | 3.7 | 3.88 | 9.5 | 81.3 |  |
| sim | P1650-r1 | 0 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 112.8 | 17.4 | 6.3 | 8.30 | 1.8 | 114.2 | hit TerrainTrees:HardCollider; 11 foliage hit(s) |
| sim | P1650-r2 | 0 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 112.8 | 17.4 | 6.3 | 8.30 | 1.9 | 115.8 | hit TerrainTrees:HardCollider; 13 foliage hit(s) |
| sim | P1650-r3 | 0 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 112.8 | 17.4 | 6.3 | 8.30 | 6.9 | 120.6 | hit TerrainTrees:HardCollider; 10 foliage hit(s) |
| sim | S40-retry2 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -12.000 | 53.9 | -3.2 | 2.1 | 4.20 | 5.9 | 59.4 |  |
| sim | P560-retry1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 70.0 | 19.9 | 4.3 | 4.00 | 6.6 | 78.5 |  |
| sim | P560-retry2 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -12.000 | 70.3 | 20.1 | 4.3 | 4.02 | 7.6 | 79.8 |  |
| sim | S40-fill1 | 1 | 40.000 | 1118.000 | 0.000 | 8.000 | -6.000 | 56.5 | -4.5 | 2.1 | 4.50 | 4.5 | 60.9 |  |
| sim | H-12-fill1 | 1 | 55.000 | 1118.000 | -12.000 | 8.000 | -18.000 | 67.7 | 20.7 | 3.7 | 3.83 | 10.7 | 80.7 |  |
| sim | H+12-fill1 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | -6.000 | 101.8 | -19.2 | 6.6 | 7.47 | 3.3 | 105.6 | clean (brushed 5 foliage, at or under Debug.MaxFoliageHits) |
| sim | H+12-fill3 | 1 | 55.000 | 1118.000 | 12.000 | 8.000 | 6.000 | 101.5 | -18.5 | 6.6 | 7.40 | 0.9 | 103.7 | clean (brushed 7 foliage, at or under Debug.MaxFoliageHits) |
| sim | P560-fill1 | 1 | 55.000 | 560.000 | 0.000 | 8.000 | -6.000 | 70.3 | 20.1 | 4.3 | 4.02 | 5.7 | 78.1 |  |
| sim | H-12-fill2-retry1 | 0 | 55.000 | 1118.000 | -12.000 | 8.000 | -16.000 | 68.0 | 20.7 | 3.7 | 3.83 | 10.5 | 80.9 | hit TerrainTrees:HardCollider |
| sim | H+12-fill2-retry1 | 0 | 55.000 | 1118.000 | 12.000 | 8.000 | 0.000 | 101.4 | -18.4 | 6.6 | 7.38 | 4.5 | 106.4 | hit TerrainTrees:HardCollider; 31 foliage hit(s) |
| sim | B-retry1 | 0 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 5.7 | - | 0.0 | 122.5 | hit TerrainTrees:HardCollider; 17 foliage hit(s) |
| sim | B-retry2 | 0 | 55.000 | 1118.000 | 0.000 | 8.000 | -12.000 | - | - | 5.7 | - | 0.0 | 122.5 | 9 foliage hit(s) |
| sim | L3-retry1 | 1 | 55.000 | 1118.000 | 0.000 | 3.000 | -12.000 | 77.9 | 12.7 | 1.6 | 4.15 | 10.0 | 88.6 |  |
| sim | P1650-retry1 | 0 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 112.9 | 17.5 | 6.3 | 8.30 | 3.1 | 117.3 | hit TerrainTrees:HardCollider |
| sim | P1650-retry2 | 0 | 55.000 | 1650.000 | 0.000 | 8.000 | -12.000 | 112.8 | 17.4 | 6.3 | 8.30 | 1.2 | 115.1 | hit TerrainTrees:HardCollider; 17 foliage hit(s) |

## The disc flown on the simulated path

| row | sim path says carry | the disc in the game went | across, path vs disc | apex, path vs disc | handback |
|---|---|---|---|---|---|
| B-r1 | 120.6 | - | 31.9 vs - | 5.7 vs 5.7 | the simulated path ran out |
| B-r2 | 120.6 | - | 31.9 vs - | 5.7 vs 5.7 | the simulated path ran out |
| B-r3 | 120.6 | - | 31.9 vs - | 5.7 vs 5.7 | the simulated path ran out |
| S40-r2 | 63.6 | 54.1 | -11.9 vs -3.3 | 2.1 vs 2.1 | the disc touched the real ground |
| L3-r1 | 96.3 | 77.8 | 25.3 vs 12.6 | 1.6 vs 1.6 | the disc touched the real ground |
| L3-r2 | 96.3 | 77.6 | 25.3 vs 12.6 | 1.6 vs 1.6 | the disc touched the real ground |
| L3-r3 | 96.3 | 77.6 | 25.3 vs 12.6 | 1.6 vs 1.6 | the disc touched the real ground |
| L14-r1 | 96.4 | 93.7 | 3.4 vs 7.9 | 10.7 vs 10.7 | the disc touched the real ground |
| L14-r2 | 96.4 | 93.9 | 3.4 vs 7.8 | 10.7 vs 10.7 | the disc touched the real ground |
| L14-r3 | 96.4 | 94.1 | 3.4 vs 8.2 | 10.7 vs 10.7 | the disc touched the real ground |
| H-12-r1 | 76.1 | 68.8 | 29.8 vs 21.5 | 3.7 vs 3.7 | the disc touched the real ground |
| P1650-r1 | 120.5 | 112.8 | 13.9 vs 17.4 | 6.2 vs 6.3 | the disc touched the real ground |
| P1650-r2 | 120.5 | 112.8 | 13.9 vs 17.4 | 6.2 vs 6.3 | the disc touched the real ground |
| P1650-r3 | 120.5 | 112.8 | 13.9 vs 17.4 | 6.2 vs 6.3 | the disc touched the real ground |
| S40-retry2 | 63.6 | 53.9 | -11.9 vs -3.2 | 2.1 vs 2.1 | the disc touched the real ground |
| P560-retry1 | 76.1 | 70.0 | 27.2 vs 19.9 | 4.3 vs 4.3 | the disc touched the real ground |
| P560-retry2 | 76.1 | 70.3 | 27.2 vs 20.1 | 4.3 vs 4.3 | the disc touched the real ground |
| S40-fill1 | 63.6 | 56.5 | -11.9 vs -4.5 | 2.1 vs 2.1 | the disc touched the real ground |
| H-12-fill1 | 76.1 | 67.7 | 29.8 vs 20.7 | 3.7 vs 3.7 | the disc touched the real ground |
| H+12-fill1 | 103.8 | 101.8 | -25.5 vs -19.2 | 6.5 vs 6.6 | the disc touched the real ground |
| H+12-fill3 | 103.8 | 101.5 | -25.5 vs -18.5 | 6.5 vs 6.6 | the disc touched the real ground |
| P560-fill1 | 76.1 | 70.3 | 27.2 vs 20.1 | 4.3 vs 4.3 | the disc touched the real ground |
| H-12-fill2-retry1 | 76.1 | 68.0 | 29.8 vs 20.7 | 3.7 vs 3.7 | the disc touched the real ground |
| H+12-fill2-retry1 | 103.8 | 101.4 | -25.5 vs -18.4 | 6.5 vs 6.6 | the disc touched the real ground |
| B-retry1 | 120.6 | - | 31.9 vs - | 5.7 vs 5.7 | the simulated path ran out |
| B-retry2 | 120.6 | - | 31.9 vs - | 5.7 vs 5.7 | the simulated path ran out |
| L3-retry1 | 96.3 | 77.9 | 25.3 vs 12.7 | 1.6 vs 1.6 | the disc touched the real ground |
| P1650-retry1 | 120.5 | 112.9 | 13.9 vs 17.5 | 6.2 vs 6.3 | the disc touched the real ground |
| P1650-retry2 | 120.5 | 112.8 | 13.9 vs 17.4 | 6.2 vs 6.3 | the disc touched the real ground |

## Throws that met something on the way

Game engine: 32 row(s) discarded. Simulation: 16 row(s) whose flown disc met something. A game throw that hit a tree, brushed more foliage than the tolerance, met the chains or took a penalty is not flight data, and the run answered each one by arming the same throw again, then with the release line turned away from the side it drifted to. On the simulation side no line was turned: the path's own numbers are what the comparison uses, and a flown disc that met a tree says where that path crosses this hole's woods.
- `S40-r1` (game): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:6.2m/s]
- `S40-r3` (game): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:6.2m/s]
- `S70-r1` (game): hit TerrainTrees:HardCollider; 9 foliage hit(s); 1 hard speed drop(s) [foliage:19.0m/s|foliage:18.4m/s|foliage:17.8m/s|foliage:17.2m/s|foliage:16.7m/s|foliage:16.2m/s|foliage:15.7m/s|foliage:12.8m/s|TerrainTrees:HardCollider|foliage:12.7m/s|Default:Cylinder (1)]
- `S70-r2` (game): hit TerrainTrees:HardCollider; 20 foliage hit(s); 1 hard speed drop(s) [foliage:19.1m/s|foliage:18.4m/s|TerrainTrees:HardCollider|foliage:18.4m/s|foliage:13.5m/s|foliage:12.3m/s|foliage:11.8m/s|foliage:10.8m/s|foliage:10.4m/s|foliage:10.1m/s|TerrainTrees:HardCollider|foliage:9.3m/s|TerrainTrees:HardCollider|foliage:1.9m/s|foliage:2.1m/s|foliage:2.2m/s|foliage:7.8m/s|foliage:7.8m/s|foliage:7.6m/s|foliage:7.5m/s|foliage:7.4m/s|foliage:8.0m/s|foliage:7.9m/s]
- `S70-r3` (game): 13 foliage hit(s) [foliage:19.0m/s|foliage:18.4m/s|foliage:17.8m/s|foliage:17.3m/s|foliage:16.8m/s|foliage:16.3m/s|foliage:15.7m/s|foliage:15.2m/s|foliage:14.7m/s|foliage:14.2m/s|foliage:11.8m/s|foliage:11.5m/s|foliage:11.1m/s|Terrain:Terrain|Terrain:Terrain]
- `H-12-r2` (game): 13 foliage hit(s) [foliage:14.5m/s|foliage:13.9m/s|foliage:13.4m/s|foliage:13.0m/s|foliage:12.6m/s|foliage:11.4m/s|foliage:11.0m/s|foliage:10.6m/s|foliage:10.3m/s|foliage:10.0m/s|foliage:9.7m/s|foliage:9.4m/s|foliage:9.0m/s]
- `H-12-r3` (game): hit TerrainTrees:HardCollider; 1 hard speed drop(s) [foliage:14.0m/s|foliage:13.6m/s|TerrainTrees:HardCollider|foliage:13.5m/s|foliage:4.6m/s|TerrainTrees:HardCollider|foliage:5.6m/s|Default:beech_forest_stones_01_8_LOD0]
- `H+12-r1` (game): hit TerrainTrees:HardCollider; 12 foliage hit(s); 1 hard speed drop(s) [foliage:16.4m/s|foliage:15.0m/s|foliage:14.6m/s|foliage:14.2m/s|foliage:13.7m/s|foliage:13.3m/s|foliage:12.9m/s|foliage:12.5m/s|foliage:12.1m/s|foliage:11.7m/s|foliage:11.4m/s|TerrainTrees:HardCollider|foliage:11.5m/s]
- `H+12-r2` (game): hit TerrainTrees:HardCollider; 17 foliage hit(s) [foliage:15.4m/s|foliage:14.9m/s|foliage:14.5m/s|foliage:14.0m/s|foliage:13.6m/s|foliage:13.2m/s|TerrainTrees:HardCollider|foliage:13.1m/s|foliage:8.2m/s|foliage:8.0m/s|foliage:7.8m/s|foliage:7.5m/s|foliage:7.3m/s|foliage:7.1m/s|foliage:6.8m/s|foliage:6.6m/s|foliage:6.4m/s|foliage:6.2m/s]
- `H+12-r3` (game): hit TerrainTrees:HardCollider [foliage:16.4m/s|foliage:14.7m/s|foliage:14.3m/s|foliage:13.8m/s|TerrainTrees:HardCollider|foliage:13.8m/s]
- `P560-r1` (game): hit TerrainTrees:HardCollider; 1 hard speed drop(s) [TerrainTrees:HardCollider|foliage:13.9m/s]
- `P560-r2` (game): hit TerrainTrees:HardCollider; 1 hard speed drop(s) [foliage:13.5m/s|foliage:13.1m/s|foliage:12.7m/s|TerrainTrees:HardCollider|foliage:12.7m/s|foliage:4.8m/s]
- `P560-r3` (game): hit TerrainTrees:HardCollider; 1 hard speed drop(s) [TerrainTrees:HardCollider|foliage:13.9m/s]
- `S40-retry1` (game): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:5.7m/s]
- `S70-retry1` (game): 11 foliage hit(s) [foliage:19.0m/s|foliage:18.4m/s|foliage:17.8m/s|foliage:17.3m/s|foliage:16.8m/s|foliage:16.3m/s|foliage:15.7m/s|foliage:15.2m/s|foliage:14.6m/s|foliage:14.1m/s|foliage:6.7m/s|Default:Cylinder (1)|Default:Cylinder (1)|Default:Cube (7)|Default:Cylinder (1)|Default:Cylinder (1)]
- `S70-retry2` (game): penalized [foliage:19.0m/s|foliage:18.4m/s|foliage:17.8m/s|foliage:17.3m/s|foliage:16.5m/s|foliage:16.0m/s|Default:Cylinder (1)|Default:Cylinder (1)|Default:Cube (61)|Default:Cylinder (1)|Default:Cube (61)|Default:Cube (61)]
- `H-12-retry1` (game): 16 foliage hit(s) [foliage:14.5m/s|foliage:14.0m/s|foliage:13.6m/s|foliage:13.2m/s|foliage:12.7m/s|foliage:12.3m/s|foliage:12.0m/s|foliage:11.6m/s|foliage:11.3m/s|foliage:10.9m/s|foliage:10.5m/s|foliage:10.2m/s|foliage:9.9m/s|foliage:9.6m/s|foliage:9.3m/s|foliage:9.0m/s]
- `H-12-retry2` (game): hit TerrainTrees:HardCollider; 14 foliage hit(s); 2 hard speed drop(s) [foliage:14.4m/s|foliage:13.9m/s|foliage:13.5m/s|foliage:13.0m/s|foliage:12.6m/s|foliage:11.8m/s|foliage:11.5m/s|TerrainTrees:HardCollider|foliage:11.4m/s|foliage:2.2m/s|foliage:2.5m/s|foliage:2.5m/s|foliage:2.6m/s|foliage:2.6m/s|foliage:2.8m/s|Default:beech_forest_stones_01_8_LOD0]
- `H+12-retry1` (game): hit TerrainTrees:HardCollider; 11 foliage hit(s) [foliage:15.4m/s|foliage:14.9m/s|foliage:14.5m/s|foliage:14.0m/s|foliage:13.6m/s|foliage:13.2m/s|TerrainTrees:HardCollider|foliage:13.1m/s|foliage:10.7m/s|foliage:10.4m/s|foliage:10.1m/s|foliage:9.8m/s]
- `H+12-retry2` (game): hit TerrainTrees:HardCollider [foliage:16.4m/s|foliage:15.1m/s|foliage:14.6m/s|foliage:14.2m/s|foliage:13.7m/s|TerrainTrees:HardCollider|foliage:14.0m/s]
- `S70-fill1` (game): hit TerrainTrees:HardCollider; 29 foliage hit(s); 1 hard speed drop(s) [foliage:22.9m/s|foliage:22.1m/s|foliage:21.5m/s|foliage:20.7m/s|foliage:20.1m/s|foliage:19.4m/s|foliage:17.5m/s|foliage:16.9m/s|foliage:16.3m/s|foliage:15.8m/s|foliage:15.4m/s|foliage:14.9m/s|foliage:11.9m/s|foliage:11.5m/s|foliage:11.2m/s|foliage:10.4m/s|foliage:10.0m/s|TerrainTrees:HardCollider|foliage:8.5m/s|TerrainTrees:HardCollider|foliage:4.8m/s|foliage:4.3m/s|foliage:6.3m/s|foliage:6.2m/s|foliage:6.0m/s|foliage:5.9m/s|foliage:6.2m/s|foliage:6.0m/s|foliage:6.1m/s|foliage:6.0m/s|foliage:5.9m/s]
- `S70-fill2` (game): hit TerrainTrees:HardCollider; 13 foliage hit(s) [foliage:24.2m/s|foliage:23.5m/s|foliage:22.8m/s|foliage:22.1m/s|foliage:21.4m/s|foliage:19.9m/s|foliage:19.3m/s|foliage:18.6m/s|TerrainTrees:HardCollider|foliage:17.5m/s|foliage:14.3m/s|foliage:13.9m/s|foliage:13.5m/s|foliage:13.1m/s]
- `S70-fill3` (game): penalized; 1 hard speed drop(s) [Default:box (9)|Default:Cube (75)|Default:box (9)|Default:box (9)|Default:box (9)|Default:box (9)|Default:box (9)|Default:box (9)]
- `H-12-fill2` (game): hit TerrainTrees:HardCollider; 14 foliage hit(s); 1 hard speed drop(s) [foliage:16.8m/s|TerrainTrees:HardCollider|foliage:16.7m/s|TerrainTrees:HardCollider|foliage:9.8m/s|TerrainTrees:HardCollider|TerrainTrees:HardCollider|foliage:7.2m/s|foliage:6.5m/s|foliage:5.9m/s|foliage:5.6m/s|foliage:4.7m/s|foliage:4.6m/s|foliage:4.5m/s|foliage:4.4m/s|foliage:5.9m/s|foliage:5.8m/s|foliage:5.7m/s]
- `H+12-fill2` (game): hit TerrainTrees:HardCollider; 1 hard speed drop(s) [TerrainTrees:HardCollider|foliage:14.9m/s]
- `S70-fill1-retry1` (game): hit TerrainTrees:HardCollider; 11 foliage hit(s) [foliage:21.2m/s|foliage:20.6m/s|foliage:17.6m/s|foliage:17.1m/s|TerrainTrees:HardCollider|foliage:16.9m/s|foliage:12.6m/s|foliage:12.2m/s|foliage:11.8m/s|foliage:11.4m/s|foliage:11.0m/s|foliage:10.6m/s]
- `S70-fill2-retry1` (game): 14 foliage hit(s) [foliage:21.2m/s|foliage:20.6m/s|foliage:19.9m/s|foliage:19.3m/s|foliage:18.8m/s|foliage:16.4m/s|foliage:15.9m/s|foliage:15.2m/s|foliage:14.7m/s|foliage:14.3m/s|foliage:13.9m/s|foliage:13.4m/s|foliage:13.0m/s|foliage:12.5m/s]
- `S70-fill3-retry1` (game): hit TerrainTrees:HardCollider; 29 foliage hit(s) [foliage:21.3m/s|foliage:20.6m/s|foliage:20.0m/s|foliage:17.8m/s|foliage:17.3m/s|foliage:16.8m/s|foliage:15.9m/s|foliage:15.4m/s|foliage:14.9m/s|foliage:14.4m/s|foliage:13.3m/s|foliage:12.9m/s|foliage:12.5m/s|foliage:12.2m/s|foliage:11.8m/s|foliage:11.5m/s|foliage:11.1m/s|foliage:10.8m/s|foliage:10.5m/s|foliage:10.2m/s|foliage:9.9m/s|foliage:9.6m/s|foliage:9.3m/s|TerrainTrees:HardCollider|foliage:9.3m/s|foliage:8.6m/s|foliage:9.1m/s|foliage:8.9m/s|foliage:8.6m/s|foliage:8.4m/s]
- `S70-fill1-retry2` (game): 9 foliage hit(s) [foliage:21.3m/s|foliage:20.6m/s|foliage:20.0m/s|foliage:19.4m/s|foliage:18.8m/s|foliage:18.2m/s|foliage:17.6m/s|foliage:15.2m/s|foliage:14.0m/s]
- `S70-probe1` (game): penalized [foliage:22.3m/s|foliage:21.6m/s|foliage:21.0m/s|foliage:20.2m/s|foliage:19.6m/s|foliage:19.0m/s|foliage:18.3m/s]
- `S70-probe2` (game): 29 foliage hit(s); penalized [foliage:22.6m/s|foliage:21.8m/s|foliage:21.2m/s|foliage:20.5m/s|foliage:19.9m/s|foliage:19.2m/s|foliage:18.6m/s|foliage:17.7m/s|foliage:16.9m/s|foliage:16.1m/s|foliage:15.6m/s|foliage:15.2m/s|foliage:14.7m/s|foliage:14.3m/s|foliage:13.8m/s|foliage:13.4m/s|foliage:13.0m/s|foliage:12.4m/s|foliage:10.5m/s|foliage:10.1m/s|foliage:9.8m/s|foliage:9.6m/s|foliage:9.2m/s|foliage:8.9m/s|foliage:8.6m/s|foliage:8.4m/s|foliage:8.1m/s|foliage:7.9m/s|foliage:7.6m/s]
- `S70-probe3` (game): 12 foliage hit(s); penalized; 1 hard speed drop(s) [foliage:17.0m/s|foliage:16.5m/s|foliage:13.0m/s|foliage:12.6m/s|foliage:12.2m/s|foliage:11.5m/s|foliage:11.2m/s|foliage:10.8m/s|foliage:10.4m/s|foliage:10.1m/s|foliage:9.9m/s|foliage:9.6m/s|Default:cP_Dock01 (1)|Default:cP_Dock01 (1)]
- `B-r1` (sim): hit TerrainTrees:HardCollider; 10 foliage hit(s) [foliage:13.8m/s|TerrainTrees:HardCollider|foliage:13.8m/s|TerrainTrees:HardCollider|foliage:14.1m/s|foliage:13.5m/s|foliage:13.1m/s|foliage:13.5m/s|foliage:13.2m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:13.1m/s|Default:Cylinder (1)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)]
- `B-r2` (sim): hit TerrainTrees:HardCollider; 18 foliage hit(s) [foliage:13.8m/s|foliage:13.8m/s|foliage:13.8m/s|foliage:13.7m/s|foliage:13.3m/s|TerrainTrees:HardCollider|foliage:13.3m/s|foliage:13.5m/s|foliage:13.1m/s|foliage:12.7m/s|foliage:13.5m/s|foliage:13.1m/s|foliage:13.3m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:12.5m/s|foliage:13.2m/s|foliage:13.2m/s|foliage:12.8m/s|Default:Cylinder (1)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)]
- `B-r3` (sim): hit TerrainTrees:HardCollider; 15 foliage hit(s) [foliage:13.9m/s|foliage:13.8m/s|foliage:13.8m/s|foliage:13.3m/s|foliage:13.7m/s|TerrainTrees:HardCollider|foliage:13.7m/s|foliage:13.7m/s|foliage:13.7m/s|foliage:13.2m/s|foliage:13.5m/s|foliage:13.5m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:12.4m/s|foliage:13.2m/s|Default:Cylinder (1)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)]
- `L3-r1` (sim): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:16.5m/s]
- `L14-r1` (sim): hit TerrainTrees:HardCollider; 12 foliage hit(s) [foliage:9.9m/s|foliage:9.8m/s|foliage:9.3m/s|foliage:9.3m/s|foliage:9.3m/s|foliage:9.0m/s|foliage:9.2m/s|foliage:9.0m/s|foliage:8.7m/s|TerrainTrees:HardCollider|foliage:9.5m/s|foliage:9.1m/s|foliage:9.1m/s]
- `L14-r2` (sim): hit TerrainTrees:HardCollider [foliage:9.9m/s|TerrainTrees:HardCollider|foliage:10.2m/s|TerrainTrees:HardCollider|foliage:10.1m/s|TerrainTrees:HardCollider|TerrainTrees:HardCollider|foliage:10.0m/s|foliage:9.1m/s]
- `L14-r3` (sim): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:10.0m/s|foliage:9.4m/s|foliage:9.4m/s|foliage:9.4m/s|foliage:9.3m/s|foliage:9.3m/s]
- `P1650-r1` (sim): hit TerrainTrees:HardCollider; 11 foliage hit(s) [foliage:12.5m/s|foliage:12.4m/s|foliage:12.4m/s|foliage:12.0m/s|foliage:11.7m/s|foliage:11.3m/s|foliage:6.9m/s|TerrainTrees:HardCollider|foliage:6.8m/s|foliage:6.4m/s|TerrainTrees:HardCollider|foliage:6.4m/s|foliage:3.6m/s]
- `P1650-r2` (sim): hit TerrainTrees:HardCollider; 13 foliage hit(s) [foliage:12.5m/s|foliage:12.4m/s|foliage:12.0m/s|foliage:11.7m/s|foliage:11.3m/s|foliage:11.0m/s|foliage:10.6m/s|foliage:10.3m/s|foliage:10.0m/s|foliage:9.7m/s|foliage:7.7m/s|TerrainTrees:HardCollider|foliage:5.8m/s|foliage:2.0m/s]
- `P1650-r3` (sim): hit TerrainTrees:HardCollider; 10 foliage hit(s) [foliage:12.8m/s|foliage:12.5m/s|foliage:12.5m/s|foliage:12.1m/s|foliage:11.7m/s|TerrainTrees:HardCollider|foliage:12.8m/s|foliage:12.3m/s|foliage:12.3m/s|foliage:11.9m/s|foliage:6.8m/s|Default:Cylinder (1)]
- `H-12-fill2-retry1` (sim): hit TerrainTrees:HardCollider [TerrainTrees:HardCollider|foliage:17.2m/s]
- `H+12-fill2-retry1` (sim): hit TerrainTrees:HardCollider; 31 foliage hit(s) [foliage:13.6m/s|foliage:13.6m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:13.3m/s|foliage:12.9m/s|foliage:13.2m/s|TerrainTrees:HardCollider|foliage:13.6m/s|foliage:13.1m/s|foliage:12.7m/s|foliage:12.3m/s|foliage:11.9m/s|foliage:12.6m/s|foliage:12.5m/s|foliage:12.4m/s|foliage:12.3m/s|foliage:12.3m/s|foliage:11.9m/s|foliage:12.2m/s|foliage:11.8m/s|foliage:11.5m/s|foliage:11.1m/s|foliage:10.8m/s|foliage:12.2m/s|foliage:11.8m/s|foliage:12.1m/s|foliage:12.1m/s|foliage:11.7m/s|foliage:12.0m/s|foliage:11.8m/s|foliage:11.8m/s]
- `B-retry1` (sim): hit TerrainTrees:HardCollider; 17 foliage hit(s) [foliage:13.8m/s|foliage:13.8m/s|foliage:13.8m/s|foliage:13.3m/s|foliage:13.7m/s|TerrainTrees:HardCollider|foliage:13.7m/s|TerrainTrees:HardCollider|foliage:13.5m/s|foliage:13.1m/s|foliage:12.7m/s|foliage:12.3m/s|foliage:13.5m/s|foliage:13.3m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:12.5m/s|foliage:13.2m/s|foliage:13.1m/s|Default:Cylinder (1)|Default:Cylinder (1)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)]
- `B-retry2` (sim): 9 foliage hit(s) [foliage:13.7m/s|foliage:13.4m/s|foliage:13.0m/s|foliage:12.6m/s|foliage:12.2m/s|foliage:13.4m/s|foliage:13.2m/s|foliage:12.8m/s|foliage:13.2m/s|Default:Cylinder (1)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)|Default:Cube (71)]
- `P1650-retry1` (sim): hit TerrainTrees:HardCollider [foliage:12.7m/s|foliage:12.3m/s|foliage:12.4m/s|foliage:12.3m/s|foliage:11.9m/s|foliage:7.3m/s|TerrainTrees:HardCollider|foliage:6.5m/s|TerrainTrees:HardCollider|TerrainTrees:HardCollider|foliage:2.3m/s]
- `P1650-retry2` (sim): hit TerrainTrees:HardCollider; 17 foliage hit(s) [foliage:12.5m/s|foliage:12.2m/s|foliage:12.5m/s|foliage:12.1m/s|foliage:11.7m/s|foliage:12.4m/s|foliage:12.0m/s|foliage:11.7m/s|foliage:12.3m/s|foliage:12.0m/s|foliage:12.3m/s|foliage:6.9m/s|foliage:6.4m/s|TerrainTrees:HardCollider|foliage:6.4m/s|TerrainTrees:HardCollider|foliage:4.5m/s|TerrainTrees:HardCollider|foliage:4.4m/s|foliage:1.2m/s]

