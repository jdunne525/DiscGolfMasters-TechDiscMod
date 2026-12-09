# The simple tune's speed gain, retuned on the Berg

The game's carry at each speed is measured in the shipped game (`acc-berg-fit2.csv, acc-berg-ext.csv`: the base rounds' first touch on the Driving Range's flat field, launch 8, nose 0, spin welded to the speed, named still air, `base` engine). The target is the TechDisc flight of the same release, read at that throw's own touch depth. `14` rows of `Pure` are fitted, 20 to 100 mph; the mold's carry curve is measured out to 120 mph, because a gain at the top of the axis puts the disc at a speed above the speeds it is fitted at.

## The gain the fit chose

**`scale(mph) = 0.79203 + 0.013643*mph - 0.0001904*mph^2 + 0.0000009*mph^3`, which the plugin holds inside 1.000..1.190**

* shape: cubic in mph, 4 numbers
* coefficients: `0.792028571`, `0.013643300`, `-0.000190413`, `0.000000929`
* over the axis the gain runs 1.000 to 1.181; the constant it replaces is 1.10
* carry error on `Pure`: RMS 0.24 m, mean 0.21 m, worst 0.43 m - against RMS 3.22 m at x1.10 and RMS 11.42 m with no gain at all

## Every law tried, on the same axis

Scored as metres of carry error over the 14 thrown speeds. `every speed's own gain` is the ceiling of what any gain on speed alone can do here: each thrown speed handed the gain its own flight needs, so it is what a lookup of the answer would leave, not a law anyone would ship.

| law | numbers | RMS | mean | worst |
|---|---|---|---|---|
| every speed's own gain (the ceiling) | 14 | 0.00 | 0.00 | 0.00 |
| table of 6 nodes, straight between | 6 | 0.22 | 0.13 | 0.55 |
| cubic in mph | 4 | 0.24 **chosen** | 0.21 | 0.43 |
| table of 5 nodes, straight between | 5 | 0.33 | 0.21 | 0.76 |
| table of 4 nodes, straight between | 4 | 0.40 | 0.29 | 0.80 |
| quadratic in mph | 3 | 0.66 | 0.59 | 1.02 |
| linear in mph | 2 | 0.74 | 0.63 | 1.42 |
| constant | 1 | 2.38 | 1.96 | 4.79 |

The choice is the fewest numbers within `0.15` m of the best RMS: a law that buys back a third of a metre for three more coefficients is not a number anyone reads off a throw.

## Which game mold stands for the Berg

The game holds no Berg mold - its prototype list is DD1, CD1 and Pure, its bag nine molds, none of them a Berg - so a Berg release is flown by one of the game's own molds and the fit is read on the one that lands closest to the Berg's flights. Both putters were thrown at every Berg release for that.

| game mold | the Berg's rows it is scored against | RMS carry error against the Berg, no gain | worst row |
|---|---|---|---|
| JUD (Judge) | 14 rows at 20 to 100 mph | 12.53 m | 17.39 m |
| PUR (Pure) | 14 rows at 20 to 100 mph | 11.42 m | 17.10 m |

`PUR` (Pure) is the closer of the two over the whole axis, so it is the disc the gain is fitted on.

## The axis, speed by speed

`needed` is the speed this mold would have to leave at to land on the Berg's flight, and `needed/v` the gain that buys it on that row alone. The chosen law is one gain per speed that follows those as closely as it can; `error` is metres of carry left over.

| mph | game carry | Berg carry | needed speed | gain needed | gain on the law | carry at x1.10 | error at x1.10 | carry on the law | error on it |
|---|---|---|---|---|---|---|---|---|---|
| 20 | 8.19 | 8.43 | 20.3 | 1.014 | 1.000 | 9.85 | 1.42 | 8.19 | -0.24 |
| 25 | 12.34 | 13.24 | 25.8 | 1.030 | 1.029 | 15.32 | 2.08 | 13.19 | -0.05 |
| 30 | 18.31 | 20.61 | 31.4 | 1.048 | 1.055 | 23.08 | 2.47 | 20.93 | 0.32 |
| 35 | 26.26 | 30.91 | 37.6 | 1.073 | 1.076 | 32.63 | 1.72 | 31.10 | 0.19 |
| 40 | 35.35 | 42.80 | 43.8 | 1.096 | 1.093 | 43.13 | 0.33 | 42.55 | -0.25 |
| 45 | 45.07 | 55.06 | 49.9 | 1.110 | 1.105 | 54.17 | -0.89 | 54.63 | -0.43 |
| 50 | 55.19 | 66.98 | 55.8 | 1.116 | 1.114 | 65.43 | -1.55 | 66.85 | -0.14 |
| 55 | 65.43 | 78.19 | 61.5 | 1.119 | 1.121 | 76.30 | -1.88 | 78.41 | 0.23 |
| 60 | 75.39 | 88.64 | 67.4 | 1.123 | 1.126 | 86.27 | -2.37 | 88.91 | 0.27 |
| 65 | 84.56 | 98.28 | 73.4 | 1.129 | 1.129 | 95.43 | -2.85 | 98.37 | 0.09 |
| 70 | 93.12 | 107.31 | 79.2 | 1.132 | 1.133 | 103.90 | -3.41 | 107.41 | 0.10 |
| 80 | 108.52 | 123.61 | 91.3 | 1.141 | 1.140 | 119.38 | -4.23 | 123.51 | -0.09 |
| 90 | 122.09 | 138.03 | 104.3 | 1.159 | 1.155 | 132.55 | -5.48 | 137.65 | -0.38 |
| 100 | 133.71 | 150.82 | 117.8 | 1.178 | 1.181 | 143.78 | -7.03 | 151.03 | 0.21 |

## The same gain on every disc measured here

Predicted, from each mold's own measured carry curve against its own flights - the spot check of a gain fitted on one disc against discs of other speeds.

| mold | rows | mean, no gain | mean x1.10 | mean on the law | worst no gain | worst x1.10 | worst on the law |
|---|---|---|---|---|---|---|---|
| CAP (Captain) | 9 | 21.24 m | 20.18 m | 20.28 m | 54.47 m | 44.41 m | 42.56 m |
| EXP (Explorer) | 8 | 5.99 m | 13.96 m | 15.95 m | 17.57 m | 29.62 m | 35.55 m |
| FUS (Fuse) | 9 | 7.03 m | 5.86 m | 6.60 m | 14.65 m | 14.35 m | 16.08 m |
| JUD (Judge) | 14 | 10.89 m | 3.32 m | 1.54 m | 17.39 m | 5.93 m | 6.35 m |
| PUR (Pure) | 14 | 9.96 m | 2.69 m | 0.21 m | 17.10 m | 7.03 m | 0.43 m |

RMS carry, the same rows:

* `CAP` (Captain): no gain 25.69 m, x1.10 24.98 m, on the law 25.71 m
* `EXP` (Explorer): no gain 7.67 m, x1.10 16.30 m, on the law 19.53 m
* `FUS` (Fuse): no gain 8.00 m, x1.10 7.52 m, on the law 8.79 m
* `JUD` (Judge): no gain 12.53 m, x1.10 3.74 m, on the law 2.17 m
* `PUR` (Pure): no gain 11.42 m, x1.10 3.22 m, on the law 0.24 m

## Thrown on the gain

`tools/simple-tune/rows-check.csv` flown in the shipped game with this law on the release. `gain` is the ratio the launch line shows - the mph the disc left with over the mph the row asked for - and the error is that throw's first touch against the flight of the release it asked for, read at that throw's own touch.

| row | asked mph | left at | gain | game carry | flight | error | predicted from the base curve |
|---|---|---|---|---|---|---|---|
| JUD-25 | 25 | 25.7 | 1.029 | 13.08 | 13.24 | -0.16 | 13.18 |
| JUD-40 | 40 | 43.7 | 1.093 | 41.93 | 42.74 | -0.81 | 42.07 |
| JUD-55 | 55 | 61.7 | 1.121 | 76.59 | 78.23 | -1.64 | 76.54 |
| JUD-70 | 70 | 79.3 | 1.133 | 105.20 | 107.31 | -2.11 | 105.18 |
| PUR-20 | 20 | 20.0 | 1.000 | 8.19 | 8.30 | -0.11 | 8.19 |
| PUR-25 | 25 | 25.7 | 1.029 | 13.08 | 13.24 | -0.16 | 13.19 |
| PUR-40 | 40 | 43.7 | 1.093 | 42.57 | 42.74 | -0.17 | 42.55 |
| PUR-55 | 55 | 61.7 | 1.121 | 78.55 | 78.23 | 0.32 | 78.41 |
| PUR-70 | 70 | 79.3 | 1.133 | 107.55 | 107.31 | 0.23 | 107.41 |
| PUR-90 | 90 | 103.9 | 1.155 | 137.79 | 137.98 | -0.19 | 137.65 |
| CAP-40 | 40 | 43.7 | 1.093 | 53.10 | 55.85 | -2.75 | 54.06 |
| CAP-60 | 60 | 67.5 | 1.126 | 140.73 | 99.05 | 41.68 | 141.68 |
| EXP-40 | 40 | 43.7 | 1.093 | 53.01 | 48.70 | 4.31 | 53.24 |
| EXP-60 | 60 | 67.5 | 1.126 | 118.16 | 99.52 | 18.65 | 118.21 |
| FUS-40 | 40 | 43.7 | 1.093 | 52.83 | 51.73 | 1.09 | 52.70 |
| FUS-60 | 60 | 67.5 | 1.126 | 104.01 | 104.50 | -0.48 | 103.51 |

Over the 16 thrown rows: mean 4.68 m, worst 41.68 m, RMS 11.51 m of carry.

## Sideways

A gain moves the release speed, so it moves the side a disc lands on only through the flight time it buys. These are the base round's first touches across the aim line against each flight's own sideways reading. Where a game mold drifts the other way from the flight it is scored against, no speed fixes that, and it is said here rather than folded into the carry the fit minimises.

| mold | rows | mean side error, no gain | worst side error |
|---|---|---|---|
| CAP (Captain) | 9 | 15.52 m | 49.61 m |
| EXP (Explorer) | 8 | 6.57 m | 22.15 m |
| FUS (Fuse) | 9 | 8.81 m | 26.80 m |
| JUD (Judge) | 14 | 1.26 m | 6.48 m |
| PUR (Pure) | 14 | 8.15 m | 32.46 m |

Thrown on the gain: mean 6.47 m, worst 32.94 m across the aim line over 16 rows.

## What is outside this fit

* 20 to 100 mph is the axis the gain is fitted on and 120 mph is where the carry curve was measured to; a throw outside the axis is given the clamp, not an extrapolation of the law.
* The Berg's flight is scored against the game's `Pure` mold, because that is what a Berg release actually flies in this game. The mold's own shape is part of the disagreement, and the gain answers the pair rather than a Berg-shaped mold.
* First touch on a flat field with the wind off: roll, a hole's terrain and a breeze are not in the numbers this reads.
* The gain moves the release speed only. Spin comes along because the game welds it to the speed; the lean, the nose and the flight's shape are left as the game's own.
