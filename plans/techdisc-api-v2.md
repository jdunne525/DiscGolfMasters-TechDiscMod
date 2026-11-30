# TechDisc V2 API — what it gives us, and how we read it

Written 2026-11-25 from the published documentation, checked against the live service.
This is the contract `src/TechDiscReader` and the plugin's `TechDiscLink` implement, and
the answer to the question the task asked: *can the plug-in read speed, spin, hyzer and
launch angle from Tech Disc, and how does it tell a throw is new?*

## Where the documentation is

| | |
|---|---|
| `https://api.techdisc.com/v2/docs/` | the reference (Swagger UI over the schema) |
| `https://api.techdisc.com/v2/docs/getting-started.md` | the prose guide: auth, discs, throws, low-speed rule, simulation, the wait loop, rate limits |
| `https://api.techdisc.com/v2/docs/throw-disc-v2-openapi.yaml` | the OpenAPI schema (fetched 2026-11-25, 60,639 bytes) |
| `https://api.techdisc.com/v2/docs/physics.html` | units, measured vs corrected angles, flight data |

All three are public — no token is needed to read them. `GET https://api.techdisc.com/v2/time`
without a token answers `401 {"error":"auth token missing"}`, which is how the service was
confirmed reachable from this machine; every documented endpoint sits under
`https://api.techdisc.com`. The guide's own change log is dated November 13th 2026
("Documented low-speed throw handling"), initial beta November 9th 2026.

## The four numbers, and what comes with them

The throw object (`#/components/schemas/Throw`) is what both `GET /v2/throws/latest` and
`GET /v2/throws/latest/wait` return. Only `id` and `throwTime` are required; everything
else is present when it was stored and valid, and the API omits a field rather than
sending `null`.

| field | type | meaning, as the schema states it |
|---|---|---|
| `speedMph` | number | launch speed |
| `spinRpm` | number | **signed** spin: positive clockwise, negative counterclockwise, looking from the disc-local +Z (flight-plate side) toward the centre, inverted releases included |
| `hyzerAngle` | number | hyzer angle in degrees — the *corrected* value for display |
| `noseAngle` | number | nose angle in degrees — likewise corrected |
| `launchAngle` | number | launch (elevation) angle in degrees |
| `wobble` | number | wobble in degrees |
| `upsideDown` | boolean | released upside down |
| `releaseState` | object | instantaneous measured `releaseHyzerAngle`, `releaseNoseAngle`, `gamma`, `wx`, `wy`; omitted if any component is missing, nonfinite or out of range — no zero defaults are manufactured |
| `throwTime` | int64 | throw time in **epoch milliseconds** |
| `discPresetId`, `flightNumbers`, `deviceUid`, `deviceSoftware`, `client`, `handedness`, `primaryType`, `secondaryType`, `tags`, `hidden`, `warningStatus`, `videoUri` | | metadata; `flightNumbers` are the numbers recorded with that throw, `weight` in grams |

So the four values the throw interface already takes — `Launch.SpeedMph`, `Launch.SpinRpm`,
`Launch.HyzerAngleDeg`, `Launch.LaunchAngleDeg` — map to `speedMph`, `spinRpm`,
`hyzerAngle`, `launchAngle`, and `noseAngle` maps to `Launch.NoseAngleDeg`. Nothing else
has to be derived: they arrive as plain numbers in one response.

Sign conventions are the first thing the manual test has to settle, so all three are config
switches rather than assumptions: the API's `spinRpm` for a right-hand backspin throw is
negative in its own example (`-1071.56`), while the game's `Throw.launchRPM` is positive
(the game welds spin to speed at 20.3 RPM per mph, `Huckit.MPHtoRPM`). `TechDisc.InvertSpin`
defaults to **false**, which writes the magnitude — positive, matching what the game
produces on its own. `TechDisc.InvertHyzer` defaults to false too, because a reported
positive hyzer drifts an RHBH disc left in the game, which is a hyzer. A disc thrown forehand
takes that angle negated whatever the switch says — the tilt's side belongs to the arm, and the
game does not flip it for a forehand — so `hyzerAngle +10` reaches a forehand disc as `-10`,
which is the measurement in `plans/techdisc-implementation.md`'s forehand section. `TechDisc.InvertNose`
defaults to **true**, because the two nose conventions are mirror images: Tech Disc gives
nose-up as positive, and the game's `Throw.initialNoseAngle` is added to the disc's world X
euler (`transform.localEulerAngles.x += t.initialNoseAngle` in `DiscBehaviour.Throw`), which
Unity turns *downward* for a positive value. Writing the reported number therefore threw a
nose-up disc nose-down; the measurement is in "What has been run" below.

## Handedness, and what the schema does not say about it

`handedness` is one of the metadata fields: the schema names it and states nothing further about
it — no enumerated values, no note about which way a left-hand throw's angles read. What the
account's own throws carry is `handedness: "RIGHT"` beside `primaryType: "RHBH"`, so the two
fields agree there and `ThrowRecord.HandOf` reads both, taking `primaryType`'s `L`/`R` prefix when
they disagree (it is the record's own classification of the throw and what the arm is read from).
`primaryType` carries the hand in its first letter — `LHBH`, `LHFH` — so a hand is readable from
the classification alone, which is how `plans\techdisc-lefty-throws.md` came to synthesize one.

Two of the flight numbers have no left-hand statement at all:

* **`spinRpm`** is documented as an absolute sense — "positive clockwise, negative
  counterclockwise, looking from the disc-local +Z (flight-plate side) toward the centre,
  inverted releases included" — so it mirrors between a left-hand and a right-hand throw without
  anything being said about handedness. That is why no lefty spin rule is needed: the mod writes
  the magnitude (`TechDiscThrowState` writes `Math.Abs`, with `TechDisc.InvertSpin` as the only
  sign switch) and the disc's rotational sense is the game's own,
  `ThrowAngles.SpinDirection(forehand, lefty)`. The account's `RHBH` throw `1795136250` came back
  `+972.1` where the documentation's own RHBH example is `-1071.56`, which is a second reason not
  to read a hand out of a sign.
* **`hyzerAngle` and `noseAngle`** are documented only as "hyzer angle in degrees — the *corrected*
  value for display" and "nose angle in degrees — likewise corrected". Nothing in that says whether
  the correction is thrower-relative, so **the left-hand reading of these two is not documented.**

The question put to Tech Disc support (or to their manual, if a copy reaches this machine — there
is no browser here, so a fetched page has to be pasted in) is: *for a left-hand throw, is
`hyzerAngle` the thrower-relative tilt, so a lefty hyzer is the mirror of a righty hyzer in world
terms, and is `noseAngle` likewise?* **No answer has come back, and none is recorded here.** What
is used meanwhile is written as an assumption, not as a fact: a left-hand hyzer fades to the
opposite side of the line from a right-hand hyzer, the physical mirror.

What that assumption is used *for* is the aim of the mod's tilt rule: a throw made with the other
hand should fade on the mirrored side of the line, and `TechDiscThrowState.HyzerForDisc` turns the
angle over to get there. What the shipped game does was measured, not assumed — it mirrors a lefty
disc's spin and natural fade but applies the tilt the same way in world terms either way, so the
negation goes to the arm **or** the hand, one negation for a disc that is both
(`plans\techdisc-implementation.md`'s section on the throwing hand, and `tools\panel-test.cmd`).
None of that says how Tech Disc numbers a left-hand throw: whether their `hyzerAngle` arrives
thrower-relative or world-relative is still unknown, and a left-handed throw arriving while the game
throws the other hand is reported rather than corrected.

The left-handed records this repo can produce are synthetic. `tools\techdisc-stub.py --lefty`
sends `handedness "LEFT"` with `primaryType "LHBH"`, and `--lefty --forehand` as `LHFH`, with the
same numbers as the drive the shipped game was measured with (58.3 mph, −1120 rpm, hyzer +10,
nose +4, launch +7, wobble 2.2). Nothing on this account is a left-hand throw, and there is no
history endpoint to look for one in, so those records test what the **mod** does with a left-hand
record — its hand reading, its warning, its tilt sign — and never what someone's device sent.

## Reading it

`src/TechDiscReader` is the command-line client, and it shares its parsing, clock and
token store with the plugin by compiling those files directly
(`MiniJson.cs`, `ServerClock.cs`, `TechDiscPayload.cs`, `TechDiscTokenStore.cs`), so what
the tests exercise is what runs in the game.

```powershell
dotnet run --project src\TechDiscReader -- time            # server clock + the drift line
dotnet run --project src\TechDiscReader -- discs           # the account's disc presets
dotnet run --project src\TechDiscReader -- latest          # newest eligible throw, 204 = none
dotnet run --project src\TechDiscReader -- throw <id>      # one throw by id - the only way back
dotnet run --project src\TechDiscReader -- watch           # the documented new-throw loop
dotnet run --project src\TechDiscReader -- token           # where the token is, and its expiry
```

There is no list endpoint: `GET /v2/throws/{id}` is the only way to reach an older throw,
and `latest` / `latest/wait` return only the newest eligible one. Old throw data therefore
comes either from ids the TechDisc app shows, or by leaving `watch` running.

## The time rules — the part the task called out

The guide is explicit, and the implementation follows it:

1. **`GET /v2/time` is the clock.** It answers `{"status":"ok","time":<epoch ms>}` and is
   the connection heartbeat. The wait cursor is built from it: *"Never build the boundary
   from the client's clock."* `ServerClock` anchors on that reading and advances it with
   `Stopwatch` (a monotonic elapsed measure, so a wrong or re-synced local clock cannot
   make a throw look new or old). `DateTime.UtcNow` appears in exactly one place, the
   reported drift figure, and nothing branches on it.
2. **Arm, then long-poll.** `GET /v2/throws/latest/wait?after_time=<time>`. A newer
   eligible throw returns immediately; otherwise the request holds ~60 s and returns
   `204 No Content`. The HTTP timeout must be longer than the hold — both clients use 95 s.
3. **After `204`, repeat with the same cursor.**
4. **After a throw, advance the cursor to `after_time=<that throw's throwTime>`** —
   exclusive, covering the whole millisecond, so the same throw never comes back.
   `after_id=<id>` is equivalent (the server resolves it to the same `throwTime`); sending
   both is a `400`, so the client enforces the mutual exclusion the schema cannot express.
5. **The cursor has a horizon:** it must sit between 30 days ago and the current server
   time. Older or future cursors return `400`; a `400` or `404` from the wait means
   re-arm from `GET /v2/time`.
6. **Device clock skew is named explicitly.** *"A throw whose `throwTime` is ahead of
   server time (device clock skew) is rejected as a future cursor with `400`: re-arm from
   `GET /v2/time` and let `seen` skip that throw when it comes back."* Implemented:
   `ServerClock.IsAhead` marks a throw more than `SkewToleranceMs` (2 s) ahead as untrustworthy
   — its timestamp never becomes a cursor, the cursor is re-armed from server time, and the
   `seen` set keeps it handled once. A stamp a fraction ahead is only the round trip (the
   in-game check measured ~0.1 s) and is used as the cursor.
   The docs' loop then hands that same throw back on every re-arm: while its stamp is ahead
   of the server's clock, every cursor the API will accept — none of them may be in the
   future — sits below it, so it stays the newest throw after the cursor and hides the
   throws made after it. Following the guidance literally would ask for it twice per second.
   Both clients therefore hold until the server's clock passes that stamp — `MaxSkewWaitSec`
   caps the hold at 300 s, so a device whose clock is hours ahead does not park the session —
   and re-arm after it. One idle stretch instead of a request storm, and the masked throws
   become visible again. The repeat counter still stops the loop after 8 duplicates in a row.
7. **Retry `429`** (after `Retry-After` seconds), `5xx` and network failures **with the
   same cursor** and a bounded backoff; `401` needs a new token — the API does not refresh
   tokens.
8. **Deduplicate by `id`, never order by it.** The wait returns the *newest* eligible throw
   after the cursor, so two throws during one long poll collapse to the newer one.

"Is this throw recent" is therefore `ServerClock.AgeSec(throwTime)` — server-now minus the
throw's own `throwTime` — against `TechDisc.RecentWindowSec` (default 120 s). The PC clock
is never in that comparison.

## Low-speed attempts

Below 10 mph the API sends an attempt, not a throw measurement: speed and metadata only,
with `spinRpm`, `wobble`, `hyzerAngle`, `noseAngle`, `launchAngle`, `upsideDown` and
`releaseState` omitted, because players toss the disc up and catch it to check the
connection. The guide says to **check the number, not the warning label** (`warningStatus`
is only forwarded when stored). Implemented in `ThrowRecord.IsLowSpeed`: acknowledged, the
cursor still advances, no launch values written, listening continues. The flight endpoints
answer such a throw with `422 low_speed_throw`.

## Rate limits and caching

| budget | |
|---|---|
| per account, across tokens and clients | 60 requests/minute, 1,000/hour |
| per client IP, across the eight endpoints | 1,200 requests/minute |
| active long polls | 3 per account |
| active flight streams | 3 per account |

Every response is `Cache-Control: no-store`, so nothing caches a body. Missing or invalid
tokens still consume the IP budget — relevant when a token is absent, which is why the
link makes no request at all until a token exists, and backs off 60 s when one is refused.
The watch loop costs about one request per minute, so the account budget is not at risk.

## The play token — where it is kept, and how it changes

The credential is a **Play token** from the TechDisc web or mobile app, sent as
`Authorization: Bearer <token>` on every request. The schema's security scheme describes
it as a JWT containing `loadLastThrow: true`, signed with a **60-day lifetime**; accounts
are checked on each request and resource endpoints do not refresh tokens, which is the
"changes every month" the task describes.

It is deliberately **not in the plug-in** — not in the dll, not in
`BepInEx/config/com.techdisc.input.cfg` (that file gets pasted into bug reports, and
BepInEx echoes config in its log on some setups). It lives with the game's own data:

```text
%LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt
```

That is Unity's `persistentDataPath` for this game, verified on this machine — the same
folder holds the game's `Player.log` and `PlayerStats\round_*.json`. The mod's throw record,
`techdisc-throws.jsonl`, goes beside it.

Rotating it is overwriting that file, with no rebuild and no restart:

```powershell
powershell -File tools\techdisc-token.ps1                      # show where it lives, its expiry
powershell -File tools\techdisc-token.ps1 -Token "<token>"     # store a new one
powershell -File tools\techdisc-token.ps1 -FromClipboard       # copy it in the TechDisc app
echo "<token>" | powershell -File tools\techdisc-token.ps1 -FromStdin
powershell -File tools\techdisc-token.ps1 -Clear
```

The running plugin re-reads the file about once a second and acts only when its timestamp
moves; a new token drops the request in flight, empties the seen set and re-arms the cursor
from `GET /v2/time`. Writes go through a temp name and a move, so a watcher cannot read a
half-written token. Nothing prints the token: `tools\techdisc-token.ps1` and the reader show
its length and a fingerprint, and the JWT's own `exp` claim is decoded to say when it dies
(warning inside 7 days). The fingerprint is the same 31-bit rolling hash on both sides —
measured, a 274-character token reads `fingerprint 6a520788` from the reader and from the
script — so a rotation can be confirmed against the plugin's log line. `TECHDISC_PLAY_TOKEN`
overrides the file, for tests. Precedence: `--token` argument, then the environment
variable, then the file.

## What has been run, and what has not

* `tools\techdisc-reader-test.sh` runs the reader against `tools\techdisc-stub.py`, a local
  stand-in for the documented contract, and covers: server time and the drift line, a
  refused token, discs (including a preset whose missing flight number makes it unusable
  for simulation), the latest throw's four numbers, a 40-day-old throw pulled by id and
  called not-recent, a below-10-mph attempt, the wait loop's 400 / 429 / 204 / arrival /
  skew / re-arm / dedupe paths, that a skewed throw stops coming back once the server's
  clock passes its stamp, and the bounded repeat when it cannot. 23 checks, all passing
  (`_sandbox\techdisc-test\` holds the output).
* **In the game, end to end**, with `TechDisc.Enabled = true`, `ApplyThrowToLaunch = true`
  and `BaseUrl` pointed at the stub: connected, server time read, disc presets read, a
  throw received and recorded in the game's data folder, and its numbers written onto the
  launch override — the game's own launch line reads `launch: mph=58.3 rpm=1120.0
  hyzer=10.0 nose=4.0 oatTorque=0.00 elev=7.0` and the disc landed 278.6 ft
  (`_sandbox\run-T4.out`, `_sandbox\techdisc-test\game-throws-t4.jsonl`). The low-speed
  attempt that followed was recorded and changed nothing. Token rotation while the game
  runs — removed, re-added, replaced with a bad one — was run in `_sandbox\run-T3.sh` and
  `_sandbox\run-T2b.sh`: the link stops requesting, says where to put a token, and
  re-authenticates from `GET /v2/time` when one appears.
* **Against the live service**, everything that is reachable without a credential
  (2026-11-25): the three documentation pages fetch unauthenticated; `GET /v2/time`,
  `/v2/discs`, `/v2/throws/latest`, `/v2/throws/latest/wait?after_time=…` and
  `/v2/throws/1747170261` all answer `401 {"error":"auth token missing"}` with
  `Cache-Control: no-store`; a garbage bearer value answers `401 {"error":"Invalid token"}`.
  An unknown path answers `401` too, so a `401` says the token is missing rather than that
  the path exists — the paths come from the schema, not from this probe. The server's `Date`
  header matched this PC's clock to the second at the time of the probe; nothing in the
  mod uses that clock either way.
* **The account's own throw data — run 2026-11-26.** A play token arrived with the next
  task and is stored in the game's own data folder (209 chars, fingerprint `245f0c48`,
  expires 2027-01-24 18:08:44Z). Against `https://api.techdisc.com`: `GET /v2/time` 200,
  the drift line reads ±0.2 s on this PC; `/v2/discs` gives 11 presets (first `Felon`,
  `9/3/0.5/175`); `/v2/throws/latest` gives `id=1795136250`, 2026-11-20 00:57:30Z,
  `mph=53.45 spinRpm=972.1 hyzerAngle=13.81 noseAngle=6.61 launchAngle=9.25 wobble=3.01`,
  `primaryType=RHBH secondaryType=Hyzer`, disc `12.5/6/-1.5/175`; `/v2/throws/1795136250`
  returns the same throw by id. That throw is 6 days old, so the recency rule correctly
  calls it not-recent and the shipping path does not throw it.
* **That throw thrown once in the shipped game, and measured** (`_sandbox\run-real.sh`,
  scratch; `Debug.LoadLatestThrowOnConnect = true`, which was the harness-only read above).
  Canon Park 1, tee, same disc: the game's own controls give
  `mph=53.1 rpm=1079.3 hyzer=0.0 nose=0.0 elev=5.3` and land 272-273 ft; the Tech Disc
  throw gives `launch override: nose->6.6 hyzer->13.8 elev->9.1 (game -0.2 + tech 9.2),
  course tilt 5.3 dropped mph->53.5 rpm->972.1 [source: techdisc throw 1795136250]` and
  lands 226-245 ft, 32-43 ft left of the aim line. Higher release, more hyzer, less spin,
  shorter flight — and the drift is to the left, which is what an RHBH hyzer does, so
  `InvertHyzer` and `InvertSpin` stay off. The throw's raw API body lands in the plugin's
  throw log with the server's timestamp on it.
  **That switch is gone** (task `p1hA30CiE0P9`): reading the account's history into the game
  is how a past throw's speed ended up on a putt made with the mouse, and nothing in play
  needs it. The throw-source switch went with it, and `Debug.LaunchOverrideInGameControls`
  with it: there is no `TechDisc.Enabled` any more, so the measurement is made by serving the
  throw's four numbers from `tools\techdisc-stub.py` on the shipping wait path, which is what
  the current runs do — `_sandbox\run-nose.sh` is one of them.
* **A throw arriving while playing, released by itself**: with the stub serving the shipping
  wait path and `AutoThrow = true`, an arrival at `age 0.16 s` armed the override and
  released the disc with no key press — `launch: mph=58.3 rpm=1120.0 hyzer=10.0 nose=4.0
  elev=7.2 (game 0.2 + tech 7.0), course tilt 4.7 dropped`, landed 297.6 ft
  (`_sandbox\run-mode.sh F-auto-throw`). The same run shows the guard's other side: an
  arrival while the player is not ready, or with a disc in flight, is armed and reported,
  not fired.
* **The nose angle's sign, measured against the stub (2026-11-28, `_sandbox\run-nose.sh`).**
  One throw's numbers served twice on the shipping wait path — `speedMph 53.1`, `spinRpm
  973.6`, `hyzerAngle 1.1`, `noseAngle 9.2`, `launchAngle 7.1` — on Canon Park 1, same tee
  (`start=(542.2, 41.4, 674.0)`), same disc (`Explorer`), same elevation (`elev=7.1`, course
  tilt dropped), the only difference `TechDisc.InvertNose`:
  - `InvertNose = false` — `launch: nose=9.2` — **`distance=31.2 m (102.3 ft)`, `duration=2.8 s`**,
    which is the flight the person described as skimming the ground, against the 213 ft the
    Tech Disc physics report for these numbers;
  - `InvertNose = true` — `launch: nose=-9.2` — **`distance=66.6 m (218.4 ft)`, `duration=8.7 s`**.
  So the game's positive nose is nose-DOWN and the reported value has to be negated; the panel
  shows both numbers (`nose +9.2° -> -9.2°`) so the mapping is readable off the screen. The
  launch angle itself was not the shortfall: both runs released along `elev=7.1`.
* Still unmeasured, and only the person's own throwing can measure it: a throw made on the
  Tech Disc *during* a round, end to end from the real service. Everything it needs — the
  token, the wait, the recency rule, the release, the numbers on the launch state — has
  been run against the real service and against the shipping wait path separately.

  `throw <id>` is how an old throw is pulled: the API lists none, so `latest` and the wait
  give only the newest eligible one, and an id is the only other address. Ids are what the
  TechDisc app shows for a throw, and leaving `watch` running collects them as they arrive.

## Not implemented (out of this task's scope)

The flight endpoints (`GET /v2/flights/{throw_id}`, `POST /v2/flights`,
`POST /v2/flights/stream`) are documented and untouched here: this task reads throws. If a
later stage wants TechDisc's own simulated flight for comparison with the game's,
`ThrowRecord.TrySimFlightNumbers` already checks the four `flightNumbers` fields against
the simulator's ranges (speed 0–14, glide 1–6, turn −4–3, weight 135–180 g), which is what
the guide says to do before sending them.
