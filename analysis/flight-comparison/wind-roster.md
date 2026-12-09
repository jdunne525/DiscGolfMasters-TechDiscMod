# What the wind does to a tuned disc, and to an untuned one

`analysis/flight-comparison/data/acc-roster-wind.csv`, driving range, one release thrown twice - once
on the tuning, once on the game's own physics - beside the same release thrown calm in
the acceptance rounds. Nothing here is scored against TechDisc: the API answers still
air, so a wind row has no saved path and only the difference the air makes is measured.

| disc | wind | engine | calm carry | wind carry | push along | calm right | wind right | push across |
|---|---|---|---|---|---|---|---|---|
| Captain | along -8.0 m/s | tuned | 109.96 | 56.77 | -53.19 | 28.55 | 18.55 | -10.00 |
| Captain | along -8.0 m/s | base | 89.25 | 86.12 | -3.13 | -16.23 | 42.34 | +58.57 |
| Captain | across +8.0 m/s | tuned | 109.96 | 113.82 | +3.86 | 28.55 | 57.49 | +28.94 |
| Captain | across +8.0 m/s | base | 89.25 | 86.60 | -2.65 | -16.23 | 1.79 | +18.02 |
| Malm | along -8.0 m/s | tuned | 82.53 | 46.12 | -36.41 | -21.22 | -25.06 | -3.85 |
| Malm | along -8.0 m/s | base | 84.57 | 64.28 | -20.30 | -12.64 | -2.20 | +10.45 |
| Malm | across +8.0 m/s | tuned | 82.53 | 77.29 | -5.25 | -21.22 | -0.62 | +20.60 |
| Malm | across +8.0 m/s | base | 84.57 | 80.58 | -3.99 | -12.64 | 5.05 | +17.69 |
| Fuse | along -8.0 m/s | tuned | 91.96 | 55.07 | -36.89 | 4.83 | 35.56 | +30.73 |
| Fuse | along -8.0 m/s | base | 79.00 | 51.85 | -27.15 | 3.50 | 22.34 | +18.84 |
| Fuse | across +8.0 m/s | tuned | 91.96 | 92.05 | +0.09 | 4.83 | 27.46 | +22.64 |
| Fuse | across +8.0 m/s | base | 79.00 | 80.54 | +1.53 | 3.50 | 21.44 | +17.95 |
| Judge | along -8.0 m/s | tuned | 80.60 | 54.53 | -26.07 | -8.99 | -10.82 | -1.83 |
| Judge | along -8.0 m/s | base | 64.06 | 42.28 | -21.78 | -4.34 | -9.00 | -4.66 |
| Judge | across +8.0 m/s | tuned | 80.60 | 74.80 | -5.80 | -8.99 | 9.12 | +18.11 |
| Judge | across +8.0 m/s | base | 64.06 | 61.90 | -2.17 | -4.34 | 9.72 | +14.06 |
| Maverick | along -8.0 m/s | tuned | 100.98 | 61.31 | -39.67 | 4.47 | 34.11 | +29.64 |
| Maverick | along -8.0 m/s | base | 92.09 | 69.79 | -22.30 | -8.00 | 36.18 | +44.18 |
| Maverick | across +8.0 m/s | tuned | 100.98 | 100.03 | -0.95 | 4.47 | 28.77 | +24.30 |
| Maverick | across +8.0 m/s | base | 92.09 | 90.05 | -2.04 | -8.00 | 12.54 | +20.54 |
| Trust | along -8.0 m/s | tuned | 83.13 | 54.78 | -28.35 | -14.54 | -12.76 | +1.78 |
| Trust | along -8.0 m/s | base | 70.91 | 49.14 | -21.77 | -10.59 | -16.48 | -5.88 |
| Trust | across +8.0 m/s | tuned | 83.13 | 76.78 | -6.35 | -14.54 | 5.80 | +20.35 |
| Trust | across +8.0 m/s | base | 70.91 | 66.48 | -4.43 | -10.59 | 3.94 | +14.54 |

## The same air, on both engines

| disc | wind | tuned push along | base push along | tuned push across | base push across |
|---|---|---|---|---|---|
| Captain | across +8.0 m/s | +3.86 | -2.65 | +28.94 | +18.02 |
| Captain | along -8.0 m/s | -53.19 | -3.13 | -10.00 | +58.57 |
| Fuse | across +8.0 m/s | +0.09 | +1.53 | +22.64 | +17.95 |
| Fuse | along -8.0 m/s | -36.89 | -27.15 | +30.73 | +18.84 |
| Judge | across +8.0 m/s | -5.80 | -2.17 | +18.11 | +14.06 |
| Judge | along -8.0 m/s | -26.07 | -21.78 | -1.83 | -4.66 |
| Malm | across +8.0 m/s | -5.25 | -3.99 | +20.60 | +17.69 |
| Malm | along -8.0 m/s | -36.41 | -20.30 | -3.85 | +10.45 |
| Maverick | across +8.0 m/s | -0.95 | -2.04 | +24.30 | +20.54 |
| Maverick | along -8.0 m/s | -39.67 | -22.30 | +29.64 | +44.18 |
| Trust | across +8.0 m/s | -6.35 | -4.43 | +20.35 | +14.54 |
| Trust | along -8.0 m/s | -28.35 | -21.77 | +1.78 | -5.88 |

The pushes are the same question the game answers twice, so a tuned disc whose push
matches the untuned disc's is a tuning that leaves the air alone. Where they differ,
the tuning moved how the disc answers the wind as well as where it lands in still air.

The widest difference between the two engines is 68.6 m - Captain in the along -8.0 m/s wind, on the across axis. The tuning's drag scale
is above 1 on every class, so the air the disc is pushed through bites harder on a tuned
disc than on an untuned one: a headwind costs a tuned disc more carry, and a crosswind
moves it further right. None of this is scored against TechDisc, and none of it is a
wind tuning - the fitting was done in still air, and these rows say what that leaves
behind rather than claiming it away.
