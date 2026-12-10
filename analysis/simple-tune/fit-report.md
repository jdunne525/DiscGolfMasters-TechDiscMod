# The simple tune's speed gain, retuned 1:1 on the game's own mold

> Kept as the record of a measurement. The engine this law was fitted for,
> `SimpleTunedBaseGame`, is gone from the build: it is no longer a radio option, `FlightRule` holds
> no gain, and `src/TechDiscInput.Il2Cpp/SimpleTune.cs` is deleted. A config that still writes
> `TechDisc.FlightEngine = SimpleTunedBaseGame` names no engine, so it is read as no choice and the
> app's default, `TechDiscWithWind`, answers. Nothing here is read by the build.

The game's carry at each speed is measured in the shipped game (`acc-pur-fit.csv, acc-pur-ext.csv, acc-pur-retry.csv`: the base rounds' first touch on the Driving Range's flat field, launch 8, nose 0, spin welded to the speed, named still air, `base` engine). The target is the TechDisc flight of the same release **asked with that mold's own flight numbers**, read at that throw's own touch depth - one disc on both sides, so what a row leaves over is the game's speed scale rather than the gap between two different discs. `14` rows of `Pure` are fitted, 20 to 100 mph; the mold's carry curve is measured out to 120 mph, because a gain at the top of the axis puts the disc at a speed above the speeds it is fitted at.

## The gain the fit chose

**`scale(mph) = 1.02682 - 0.000569*mph + 0.0001438*mph^2 - 0.0000012*mph^3`, which the plugin holds inside 1.060..1.280**

* shape: cubic in mph, 4 numbers
* coefficients: `1.026820824`, `-0.000568624`, `0.000143797`, `-0.000001234`
* over the axis the gain runs 1.063 to 1.273; the constant it replaces is 1.10
* carry error on `Pure`: RMS 0.73 m, mean 0.63 m, worst 1.36 m - against RMS 10.40 m at x1.10 and RMS 19.05 m with no gain at all

## Every law tried, on the same axis

Scored as metres of carry error over the 14 thrown speeds. `every speed's own gain` is the ceiling of what any gain on speed alone can do here: each thrown speed handed the gain its own flight needs, so it is what a lookup of the answer would leave, not a law anyone would ship.

| law | numbers | RMS | mean | worst |
|---|---|---|---|---|
| every speed's own gain (the ceiling) | 14 | 0.00 | 0.00 | 0.00 |
| cubic in mph | 4 | 0.73 **chosen** | 0.63 | 1.36 |
| table of 6 nodes, straight between | 6 | 0.93 | 0.43 | 3.18 |
| table of 5 nodes, straight between | 5 | 0.95 | 0.46 | 3.18 |
| quadratic in mph | 3 | 1.09 | 0.93 | 2.29 |
| table of 4 nodes, straight between | 4 | 1.70 | 0.86 | 5.15 |
| linear in mph | 2 | 2.21 | 1.70 | 5.81 |
| constant | 1 | 3.90 | 3.42 | 5.86 |

The choice is the fewest numbers within `0.15` m of the best RMS: a law that buys back a third of a metre for three more coefficients is not a number anyone reads off a throw.

## One disc on both sides of every row

Each game row is scored against the flight asked with the numbers that row's own mold carries. The mold's numbers are read back from the throw's `mold_*` columns - the game saying what it flew - and beside them the numbers the flight request was asked with. Where the two columns agree, the row and its target are the same disc.

| mold | rows fitted | the mold's numbers, off the throw | the numbers its flight was asked with | RMS carry error, no gain | worst row |
|---|---|---|---|---|---|
| CAP (Captain) | 8 | `13/5/-2/175` | `13/5/-2/175` | 26.68 m | 54.47 m |
| EXP (Explorer) | 9 | `7/5/0/175` | `7/5/0/175` | 10.66 m | 23.50 m |
| FUS (Fuse) | 9 | `5/6/-1/175` | `5/6/-1/175` | 8.00 m | 14.67 m |
| JUD (Judge) | 14 | `2/4/0/175` | `2/4/0/175` | 15.09 m | 19.69 m |
| PUR (Pure) | 14 | `3/3/-1/175` | `3/3/-1/175` | 19.05 m | 28.29 m |

`PUR` (Pure, `3/3/-1/175`) is the disc the gain is fitted on; the others are read against their own flights as the spot check below. One mold is fitted because one law is what the option is - five laws, one per mold, would be five numbers a throw cannot be read with.

The flight endpoint takes speed, glide, turn and weight. `fade` is carried in the release file so a reader sees the mold, but it is not sent: what the servers do with a fade, a plastic and a mold name is their model of these flight numbers, not a second disc. Where that model of the same numbers flies differently is part of what is left over here, and no gain on the game's speed can answer a shape it disagrees about.

## The axis, speed by speed

`needed` is the speed this mold would have to leave at to land on its own flight, and `needed/v` the gain that buys it on that row alone. The chosen law is one gain per speed that follows those as closely as it can; `error` is metres of carry left over.

| mph | game carry | flight carry | needed speed | gain needed | gain on the law | carry at x1.10 | error at x1.10 | carry on the law | error on it |
|---|---|---|---|---|---|---|---|---|---|
| 20 | 8.32 | 8.93 | 20.8 | 1.038 | 1.063 | 9.92 | 0.99 | 9.33 | 0.40 |
| 25 | 12.32 | 14.32 | 26.7 | 1.066 | 1.083 | 15.32 | 1.01 | 14.82 | 0.50 |
| 30 | 18.33 | 23.09 | 33.0 | 1.101 | 1.106 | 23.04 | -0.05 | 23.32 | 0.23 |
| 35 | 26.19 | 34.97 | 39.8 | 1.136 | 1.130 | 32.63 | -2.33 | 34.58 | -0.39 |
| 40 | 35.40 | 48.45 | 46.7 | 1.166 | 1.155 | 43.17 | -5.28 | 47.55 | -0.90 |
| 45 | 45.11 | 61.97 | 53.3 | 1.185 | 1.180 | 54.19 | -7.78 | 61.53 | -0.44 |
| 50 | 55.20 | 75.09 | 59.9 | 1.197 | 1.204 | 65.42 | -9.68 | 75.71 | 0.62 |
| 55 | 65.42 | 87.66 | 66.8 | 1.215 | 1.225 | 76.30 | -11.36 | 88.65 | 0.99 |
| 60 | 75.38 | 99.70 | 74.2 | 1.237 | 1.244 | 86.28 | -13.42 | 100.29 | 0.59 |
| 65 | 84.57 | 111.04 | 81.8 | 1.258 | 1.259 | 95.44 | -15.60 | 111.05 | 0.01 |
| 70 | 93.11 | 121.39 | 89.5 | 1.279 | 1.268 | 103.97 | -17.42 | 120.43 | -0.97 |
| 80 | 108.63 | 136.35 | 102.7 | 1.283 | 1.270 | 119.37 | -16.98 | 135.25 | -1.11 |
| 90 | 122.06 | 143.91 | 110.2 | 1.224 | 1.241 | 132.48 | -11.43 | 145.28 | 1.36 |
| 100 | 133.64 | 150.74 | 117.8 | 1.178 | 1.174 | 143.77 | -6.97 | 150.41 | -0.33 |

## The same gain on every disc measured here

Predicted, from each mold's own measured carry curve against its own flights - the spot check of a gain fitted on one disc against discs of other speeds. `curve read to` is the fastest throw that mold has in the rounds: where the gain puts a release above it, the curve can only answer with its own top and errors.csv flags that row - the error there is the mold not having been thrown up there, not the law missing it.

| mold | rows | curve read to | mean, no gain | mean x1.10 | mean on the law | worst no gain | worst x1.10 | worst on the law |
|---|---|---|---|---|---|---|---|---|
| CAP (Captain) | 8 | 100 mph | 21.94 m | 20.03 m | 22.72 m | 54.47 m | 44.27 m | 46.94 m |
| EXP (Explorer) | 9 | 110 mph | 7.95 m | 15.58 m | 24.74 m | 23.50 m | 29.64 m | 57.27 m |
| FUS (Fuse) | 9 | 110 mph | 7.03 m | 5.85 m | 12.25 m | 14.67 m | 14.48 m | 21.56 m |
| JUD (Judge) | 14 | 120 mph | 13.64 m | 5.24 m | 4.09 m | 19.69 m | 7.98 m | 10.54 m |
| PUR (Pure) | 14 | 120 mph | 16.71 m | 8.59 m | 0.63 m | 28.29 m | 17.42 m | 1.36 m |

RMS carry, the same rows:

* `CAP` (Captain): no gain 26.68 m, x1.10 25.32 m, on the law 26.72 m
* `EXP` (Explorer): no gain 10.66 m, x1.10 17.89 m, on the law 29.76 m
* `FUS` (Fuse): no gain 8.00 m, x1.10 7.53 m, on the law 13.61 m
* `JUD` (Judge): no gain 15.09 m, x1.10 5.91 m, on the law 5.56 m
* `PUR` (Pure): no gain 19.05 m, x1.10 10.40 m, on the law 0.73 m

## Thrown on the gain

`tools/simple-tune/rows-check.csv` flown in the shipped game with this law on the release. `gain` is the ratio the launch line shows - the mph the disc left with over the mph the row asked for - and the error is that throw's first touch against the flight of the release it asked for, read at that throw's own touch.

| row | asked mph | left at | gain | game carry | flight | error | predicted from the base curve |
|---|---|---|---|---|---|---|---|
| PUR-20 | 20 | 21.3 | 1.063 | 9.03 | 8.73 | 0.29 | 9.33 |
| PUR-25 | 25 | 27.1 | 1.083 | 14.59 | 14.33 | 0.26 | 14.82 |
| PUR-40 | 40 | 46.2 | 1.155 | 47.53 | 48.44 | -0.90 | 47.55 |
| PUR-55 | 55 | 67.4 | 1.225 | 88.80 | 87.71 | 1.09 | 88.65 |
| PUR-70 | 70 | 88.8 | 1.268 | 120.50 | 121.40 | -0.90 | 120.43 |
| PUR-90 | 90 | 111.7 | 1.241 | 145.41 | 143.98 | 1.43 | 145.28 |
| JUD-25 | 25 | 27.1 | 1.083 | 14.61 | 14.67 | -0.05 | 14.83 |
| JUD-40 | 40 | 46.2 | 1.155 | 46.76 | 47.10 | -0.33 | 46.87 |
| JUD-55 | 55 | 67.4 | 1.225 | 86.55 | 81.37 | 5.18 | 86.42 |
| JUD-70 | 70 | 88.8 | 1.268 | 119.00 | 109.57 | 9.43 | 118.87 |
| CAP-40 | 40 | 46.2 | 1.155 | 60.28 | 55.87 | 4.41 | 61.25 |
| CAP-60 | 60 | 74.6 | 1.244 | 163.94 | 99.08 | 64.86 | 146.04 |
| EXP-40 | 40 | 46.2 | 1.155 | 59.40 | 48.75 | 10.65 | 59.59 |
| EXP-60 | 60 | 74.6 | 1.244 | 139.07 | 99.49 | 39.58 | 139.55 |
| FUS-40 | 40 | 46.2 | 1.155 | 58.75 | 51.72 | 7.03 | 58.62 |
| FUS-60 | 60 | 74.6 | 1.244 | 114.83 | 104.56 | 10.27 | 114.26 |

Over the 16 thrown rows: mean 9.79 m, worst 64.86 m, RMS 19.66 m of carry.

The same rows by mold, the fitted disc first - every one of them scored against the flight of its own mold:

| mold | rows | mean | worst | RMS |
|---|---|---|---|---|
| PUR (Pure) - **fitted on** | 6 | 0.81 m | 1.43 m | 0.91 m |
| CAP (Captain) | 2 | 34.63 m | 64.86 m | 45.97 m |
| EXP (Explorer) | 2 | 25.12 m | 39.58 m | 28.99 m |
| FUS (Fuse) | 2 | 8.65 m | 10.27 m | 8.80 m |
| JUD (Judge) | 4 | 3.75 m | 9.43 m | 5.38 m |

## Sideways

A gain moves the release speed, so it moves the side a disc lands on only through the flight time it buys. These are the base round's first touches across the aim line against each flight's own sideways reading. Where a game mold drifts the other way from the flight it is scored against, no speed fixes that, and it is said here rather than folded into the carry the fit minimises.

| mold | rows | mean side error, no gain | worst side error |
|---|---|---|---|
| CAP (Captain) | 8 | 16.37 m | 49.56 m |
| EXP (Explorer) | 9 | 8.45 m | 23.49 m |
| FUS (Fuse) | 9 | 8.83 m | 26.86 m |
| JUD (Judge) | 14 | 4.13 m | 9.41 m |
| PUR (Pure) | 14 | 9.36 m | 33.99 m |

Thrown on the gain: mean 4.92 m, worst 22.53 m across the aim line over 16 rows.

## What is outside this fit

* 20 to 100 mph is the axis the gain is fitted on and 120 mph is where the fitted mold's carry curve was measured to; a release outside the axis is given the gain of the nearest speed inside it, never the polynomial read past the throws that fitted it.
* The gain is fitted on one mold - `PUR` (Pure, `3/3/-1/175`) - and every disc is then read on that one law. The spot check above says where it overshoots a faster mold, and the tuned game engine is the option that answers a disc's own numbers.
* The flight is asked with the mold's speed, glide, turn and weight; the servers' own fade, plastic and mold model come with them and are not a second disc here.
* First touch on a flat field with the wind off: roll, a hole's terrain and a breeze are not in the numbers this reads.
* The gain moves the release speed only. Spin comes along because the game welds it to the speed; the lean, the nose and the flight's shape are left as the game's own.
