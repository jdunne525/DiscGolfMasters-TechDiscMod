#!/usr/bin/env python3
"""tools/techdisc-flights.py - ask POST /v2/flights for a list of releases and save each answer.

The tuned flight engine is fitted against TechDisc's own flights, and the honest comparison
needs the whole path rather than only its end: the path's end depends on the flat plane the
request asked for, while the game's disc meets this hole's terrain, so a carry said at a plane
5 m below the release is not the same number as the game's first touch. This script asks for
each release with a plane deep enough to cover any fairway drop, keeps every sample, and
`--targets` later reads those saved paths to say what the flight did at whatever height the
game's disc actually met the ground at.

One request per release, in the order the release file lists them, with a pause between them
and a wait when the answer says 429. Nothing is retried on a 422 - the API says not to.

  python tools/techdisc-flights.py --releases analysis/flight-comparison/data/flight-requests.csv \
         --out analysis/flight-comparison/data/techdisc-flights --limit 50
  python tools/techdisc-flights.py --targets analysis/flight-comparison/data/techdisc-flights \
         --csv analysis/flight-comparison/data/techdisc-flights-targets.csv --drop 6 --target-drop 1.2
  python tools/techdisc-flights.py --releases analysis/flight-comparison/data/flight-requests.csv \
         --rows analysis/flight-comparison/rows-tuned.csv --aim 136
  python tools/techdisc-flights.py --releases analysis/flight-comparison/data/flight-requests.csv \
         --flights analysis/flight-comparison/data/techdisc-flights \
         --compare analysis/flight-comparison/data/tuned-minoka-captain.csv \
         --csv analysis/tuned-physics/acceptance.csv

The token is read the way the plugin and src/TechDiscReader read it: --token, then
TECHDISC_PLAY_TOKEN, then the game's data folder. Nothing prints it.

The answer's shape, as the endpoint sends it: `t` is the sample times in seconds, `p` the
positions as `[[x, y, z], ...]` in the simulator's NWU frame - x along the throw's line, y to the
thrower's LEFT, z up - and the release sits at `z = maxVerticalDrop`, its ground plane at z = 0.
Everything this script reports is therefore read relative to the release: `z - p[0][2]`, so a
height of -1.2 means 1.2 m below the throw, whatever plane was asked for.
"""

import argparse
import csv
import json
import math
import os
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

BASE = "https://api.techdisc.com"
TOKEN_ENV = "TECHDISC_PLAY_TOKEN"
# The folder Unity writes this game's data into is %LOCALAPPDATA%\LocalLow\<company>\<game>, which
# is where src\TechDiscInput.Il2Cpp\TechDiscTokenStore.GameDataDir looks (its `Low` is the `LocalLow`
# sibling of `Local`, not a child of it) and where tools\techdisc-token.ps1 puts the token. Read it
# the same way or the fetch answers "no play token" on a machine that has one.
def _game_data_dir():
    local = os.environ.get("LOCALAPPDATA", "")
    if not local:
        return ""
    appdata = os.path.dirname(local.rstrip("\\/"))
    return os.path.join(appdata, "LocalLow", "Spinoff Games", "Disc Golf Masters", "TechDiscInput")


TOKEN_FILE_DEFAULT = os.path.join(_game_data_dir(), "play-token.txt")

# The spin a disc of this mass carries at this speed, from the release states the harness
# measured: 55 mph came off at 1118 rpm, 40 mph at 1079, 53 mph at 1079 (rows-game.csv). The
# ratio is what a swing does, not a rule, so a release file may state rpm itself.
RPM_PER_MPH = 20.33

# What the game flies a 175 g distance driver as, and what the simulator flies a slower
# one as: DiscMold.MouldType is Putter/Midrange/FairwayDriver/ControlDriver/DistanceDriver
# and src\TechDiscPhysics reads its aero presets by that name.
DEFAULT_MOLD_TYPE = "DistanceDriver"
DEFAULT_DIA_M = 0.210

RELEASE_COLUMNS = ("id", "disc", "mold_type", "speed", "glide", "turn", "fade", "weight_g",
                   "dia_m", "mph", "rpm", "launchAngle", "hyzerAngle", "noseAngle", "wobble",
                   "forehand", "lefty")


def token_path(o):
    return Path(o) if o else Path(TOKEN_FILE_DEFAULT)


def read_token(args):
    if args.token:
        return args.token, "--token"
    env = os.environ.get(TOKEN_ENV, "")
    if env:
        return env, TOKEN_ENV
    p = token_path(args.token_file)
    if p.exists():
        t = p.read_text(encoding="utf-8", errors="replace").strip()
        if t:
            return t, str(p)
    return "", "none"


def num(row, key, default=None):
    v = (row.get(key) or "").strip()
    if not v:
        return default
    try:
        return float(v)
    except ValueError:
        return default


def flag(row, key):
    return (row.get(key) or "").strip().lower() in ("1", "true", "yes", "y")


def csv_rows(path):
    """A CSV file the way this tool's own files are written: the header is the first line that is
    not a comment. The game's telemetry rows, the release files and the depth files all carry the
    comment lines that say what they are, so a plain csv.DictReader would read a comment as the
    header and find no column in the file."""
    with open(path, encoding="utf-8", newline="") as f:
        lines = [line for line in f if line.strip() and not line.lstrip().startswith("#")]
    return list(csv.DictReader(lines))


def load_releases(path, limit, only=""):
    out = []
    with open(path, encoding="utf-8", newline="") as f:
        # A release file is allowed to carry the comment lines that say what it is and why the
        # rows are what they are, the way the harness's row files and the curve capture do; the
        # header is the first line that is not one.
        lines = [line for line in f
                 if line.strip() and not line.lstrip().startswith("#")]
        for row in csv.DictReader(lines):
            mph = num(row, "mph")
            if mph is None or mph < 10:
                continue
            rid = (row.get("id") or "").strip()
            # One disc's rows out of a file that holds several: the in-game runs are one disc per
            # session (Debug.FixDiscMold pins the mold), so a run asks for its own rows only.
            if only and not rid.startswith(only):
                continue
            numbers = {}
            for k, col in (("speed", "speed"), ("glide", "glide"), ("turn", "turn"), ("weight", "weight_g")):
                v = num(row, col)
                if v is None:
                    print(f"  {row.get('id')}: no {col}, skipped - the endpoint needs all four")
                    numbers = None
                    break
                numbers[k] = v
            if numbers is None:
                continue
            rpm = num(row, "rpm")
            if rpm is None:
                rpm = round(mph * RPM_PER_MPH)
            out.append({
                "id": rid or f"r{len(out) + 1}",
                "disc": (row.get("disc") or "").strip() or "disc",
                "mph": mph,
                "rpm": rpm,
                "launchAngle": num(row, "launchAngle", 8.0),
                "hyzerAngle": num(row, "hyzerAngle", 0.0),
                "noseAngle": num(row, "noseAngle", 0.0),
                "wobble": num(row, "wobble", 0.0),
                "forehand": flag(row, "forehand"),
                "lefty": flag(row, "lefty"),
                "flightNumbers": numbers,
                "fade": num(row, "fade", 0.0),
                "moldType": (row.get("mold_type") or "").strip() or DEFAULT_MOLD_TYPE,
                "diaM": num(row, "dia_m", DEFAULT_DIA_M),
            })
            if limit and len(out) >= limit:
                break
    return out


def body_for(r, drop):
    """The documented body. spinRpm keeps its sign: the guide says to preserve it, and the
    game's spin rule makes a right-hand backhand disc spin clockwise from above, which the
    simulation's frame carries as negative."""
    spin = -abs(r["rpm"]) if not r["lefty"] else abs(r["rpm"])
    return {
        "speedMph": r["mph"],
        "spinRpm": spin,
        "launchAngle": r["launchAngle"],
        "hyzerAngle": r["hyzerAngle"],
        "noseAngle": r["noseAngle"],
        "wobble": r["wobble"],
        "flightNumbers": r["flightNumbers"],
        "maxVerticalDrop": drop,
    }


def post(base, token, body, timeout):
    req = urllib.request.Request(
        base + "/v2/flights",
        data=json.dumps(body).encode("utf-8"),
        headers={"Authorization": "Bearer " + token, "Content-Type": "application/json",
                 "Accept": "application/json"},
        method="POST")
    with urllib.request.urlopen(req, timeout=timeout) as resp:
        return resp.status, resp.read().decode("utf-8", "replace"), dict(resp.headers)


def fetch(args, releases, token, source):
    outdir = Path(args.out)
    outdir.mkdir(parents=True, exist_ok=True)
    index_path = outdir / "index.csv"
    done = set()
    if index_path.exists():
        with open(index_path, encoding="utf-8", newline="") as f:
            for row in csv.DictReader(f):
                if (row.get("status") or "").startswith("200"):
                    done.add(row.get("id"))
    mode = "a" if done else "w"
    header_needed = not done
    f = open(index_path, mode, encoding="utf-8", newline="")
    w = csv.writer(f)
    if header_needed:
        w.writerow(["id", "disc", "mph", "rpm", "launchAngle", "hyzerAngle", "noseAngle",
                    "forehand", "lefty", "speed", "glide", "turn", "fade", "weight_g",
                    "dia_m", "mold_type",
                    "maxVerticalDrop", "status", "samples", "end_sec", "carry", "right",
                    "apex", "lowest_z", "file", "note"])

    asked = 0
    for r in releases:
        if r["id"] in done:
            continue
        if asked >= args.limit:
            print(f"  limit of {args.limit} reached, {len(releases) - asked} releases left unasked")
            break
        body = body_for(r, args.drop)
        note = ""
        status = 0
        raw = ""
        for attempt in range(3):
            try:
                status, raw, hdr = post(args.base, token, body, args.timeout)
                break
            except urllib.error.HTTPError as e:
                status = e.code
                raw = e.read().decode("utf-8", "replace")[:400]
                note = f"http {e.code}"
                if e.code == 429:
                    wait = int(e.headers.get("Retry-After") or args.retry_after)
                    print(f"  429, waiting {wait} s")
                    time.sleep(wait)
                    continue
                break                        # 4xx: the docs say do not retry the same request
            except Exception as e:           # noqa: BLE001 - a network failure is worth one more try
                status = 0
                raw = ""
                note = type(e).__name__
                time.sleep(args.retry_after)
        asked += 1

        file = outdir / (r["id"] + ".json")
        if status == 200:
            file.write_text(raw, encoding="utf-8")
            try:
                j = json.loads(raw)
            except ValueError:
                note = "not JSON"
                j = {}
            t, rel = path_relative(j)
            # NWU: x along the throw's line, y west (the thrower's LEFT), z up, with the release
            # at z = maxVerticalDrop. path_relative has already turned those into the tuner's
            # names: carry along the line, right positive to the thrower's right, height measured
            # from the release rather than from the plane the request asked for.
            carry = rel[-1][0] if rel else ""
            right = rel[-1][1] if rel else ""
            apex = max((h for _, _, h in rel), default="") if rel else ""
            lowest = min((h for _, _, h in rel), default="") if rel else ""
            end = t[-1] if t else ""
            n = len(t)
        else:
            n = end = carry = right = apex = lowest = ""
            file.write_text(raw, encoding="utf-8")   # keep the refusal too, so it is not asked twice

        fn = r["flightNumbers"]
        w.writerow([r["id"], r["disc"], f"{r['mph']:.3f}", f"{r['rpm']:.0f}",
                    f"{r['launchAngle']:.3f}", f"{r['hyzerAngle']:.3f}", f"{r['noseAngle']:.3f}",
                    int(r["forehand"]), int(r["lefty"]),
                    fn["speed"], fn["glide"], fn["turn"], r["fade"], fn["weight"], r["diaM"],
                    r["moldType"],
                    args.drop, status, n, end, carry, right, apex, lowest,
                    file.name, note])
        f.flush()
        print(f"  {r['id']}: {status} {'ok' if status == 200 else note} ({asked} asked)")
        time.sleep(args.pause)
    f.close()
    print(f"wrote {index_path}")
    return asked


def path_arrays(j):
    """The answer's samples as (times, positions). `p` arrives as a list of [x, y, z] triples;
    a flat list of the same numbers is read too, so an answer shaped either way is read."""
    t = j.get("t") or []
    p = j.get("p") or []
    if p and isinstance(p[0], (list, tuple)):
        pos = [(float(q[0]), float(q[1]), float(q[2])) for q in p if len(q) >= 3]
    else:
        pos = [(float(p[i * 3]), float(p[i * 3 + 1]), float(p[i * 3 + 2]))
               for i in range(len(p) // 3)]
    return t, pos


def path_relative(j):
    """The path with heights measured from the release, and the sideways sign the tuner's rows
    use: (t, [(carry, right, height), ...]) with right positive to the thrower's RIGHT.

    The answer's `y` is positive to the thrower's right, which the fetched flights themselves
    say rather than anything written down: `hyzerAngle +10` (CAP-06, CAP-14) comes back with y
    negative and `hyzerAngle -10` (CAP-05, CAP-12) with y positive, and a right-hand backhand
    hyzer drifts left while anhyzer drifts right; the baseline release CAP-01, the throw
    plans\tuned-flight-within-5m.md measured at 31.9 m right in game, comes back y = +31.6. So
    `y` is read straight, with no negation, and it matches FlightRecorder's own right, which is
    `Vector3.Cross(up, aim)`. `p[0][2]` is the release's own height above the plane the request
    asked for, so heights are measured from it to say how far below the release the disc is."""
    t, pos = path_arrays(j)
    if not t or not pos:
        return [], []
    z0 = pos[0][2]
    return list(t), [(x, y, z - z0) for x, y, z in pos]


def sample_at_height(t, path, z):
    """Where the path first reaches height z (metres relative to the release), by linear
    interpolation between the two samples around it. None when the path never gets there."""
    if len(t) < 2 or len(path) < 2:
        return None
    prev_z = path[0][2]
    for i in range(1, len(path)):
        x, y, zz = path[i]
        if zz <= z <= prev_z or prev_z >= z >= zz:
            span = prev_z - zz
            k = 0.0 if abs(span) < 1e-9 else (prev_z - z) / span
            x0, y0 = path[i - 1][0], path[i - 1][1]
            return (x0 + (x - x0) * k, y0 + (y - y0) * k, t[i - 1] + (t[i] - t[i - 1]) * k)
        prev_z = zz
    return None


# The times through a flight the disc's attitude and height are read at, as fractions of the
# flight's own air time to the height it is read at. src\TechDiscPhysics scores a flight at these
# same points (AttitudeTarget.MaxSamples) and weights them under the lie, so the tuning is built
# against the shape of the flight and not only against where it ended: the plan for the tuned
# engine (plans\tuned-flight-within-5m.md) asks for the roll, the nose and the height through the
# flight to be matched as the way to land within 5 m, and a lie alone leaves many flights that
# reach it by different routes.
ATTITUDE_FRACTIONS = (0.2, 0.4, 0.6, 0.8, 1.0)


def quaternions(j):
    """The answer's per-sample orientations as (w, x, y, z), or None when it states none."""
    keys = ("qw", "qx", "qy", "qz")
    if not all(j.get(k) for k in keys):
        return None
    n = min(len(j[k]) for k in keys)
    return [(j["qw"][i], j["qx"][i], j["qy"][i], j["qz"][i]) for i in range(n)]


def face_normal(q):
    """The disc's face normal: the answer's own z axis, carried by its quaternion.
    Rotating v = (0, 0, 1) by q = (w, x, y, z) is v + 2w(qv x v) + 2(qv x (qv x v)), and with
    v on the z axis the two cross products are (y, -x, 0) and (z*x, z*y, -(x*x + y*y)), so
    the normal is (2wy + 2zx, -2wx + 2zy, 1 - 2(x*x + y*y)).

    The answer's z axis is the disc's spin axis, which is what makes it the readable one: X and Y
    of the same quaternion turn with the disc at twenty revolutions a second, and Z holds the
    tilt. Measured on the saved answers - two samples 0.02 s apart read the same Z to three
    decimals while X swings across the disc."""
    w, x, y, z = q
    return (2.0 * w * y + 2.0 * z * x, -2.0 * w * x + 2.0 * z * y, 1.0 - 2.0 * (x * x + y * y))


def lean_of(q):
    """The disc's lean in the signs the tuner and `Debug.AttitudeProbeFile` use: (roll, nose) in
    degrees, roll positive with the top of the disc toward the thrower's LEFT and nose positive
    nose UP.

    The answer's frame is the tuner's ground frame mirrored - its `y` is positive to the
    thrower's RIGHT, where `FlightEngine.RightOf` makes this frame's y the thrower's left - so
    the sideways component is negated on the way across; the rest is the model's own reading of
    its face normal, roll = atan2(y, z) and nose = -asin(x). Read against the release rather than
    reasoned: CAP-06, asked at `hyzerAngle +10` with launch 8 and nose 0, comes back roll +10.1
    deg and nose +7.9 deg at t = 0, which is the tilt that release was thrown with."""
    nx, ny, nz = face_normal(q)
    roll = math.degrees(math.atan2(-ny, nz))
    nose = -math.degrees(math.asin(max(-1.0, min(1.0, nx))))
    return roll, nose


def attitude_readings(t, path, quats, air_sec):
    """(time, roll, nose, height) at each of ATTITUDE_FRACTIONS of `air_sec`, off the saved path.

    The lean is the nearest sample's quaternion: the samples are hundredths of a second apart,
    which is far less than a fifth of a flight, and a quaternion has no linear interpolation to
    fall back on. The height is interpolated, because a height does. None when the answer states
    no orientations, which leaves the columns empty rather than guessed."""
    if not quats or len(t) < 2 or air_sec <= 0:
        return []
    out = []
    for f in ATTITUDE_FRACTIONS:
        tm = air_sec * f
        i = min(range(len(t)), key=lambda k: abs(t[k] - tm))
        if i >= len(quats) or i >= len(path):
            out.append((tm, "", "", ""))
            continue
        roll, nose = lean_of(quats[i])
        # A height interpolated between the two samples around the time, the same way
        # sample_at_height reads a position at a height.
        h = path[i][2]
        if i > 0 and t[i] != t[i - 1] and t[i - 1] <= tm <= t[i]:
            k = (tm - t[i - 1]) / (t[i] - t[i - 1])
            h = path[i - 1][2] + (path[i][2] - path[i - 1][2]) * k
        out.append((tm, roll, nose, h))
    return out


def attitude_columns():
    """The column names, one group of four per reading, in the order src\\TechDiscPhysics reads
    them (TelemetryTargets.ReadAttitude)."""
    names = []
    for i in range(1, len(ATTITUDE_FRACTIONS) + 1):
        for base in ("sim_att_sec", "sim_att_roll", "sim_att_nose", "sim_att_height"):
            names.append(base + str(i))
    return names


def attitude_cells(readings):
    """The readings as cells, padded to the whole set of columns so a path that states no
    orientations still holds the file's shape."""
    cells = []
    for tm, roll, nose, h in readings:
        cells.extend([f"{tm:.3f}", f"{roll:.3f}", f"{nose:.3f}", f"{h:.3f}"])
    while len(cells) < len(attitude_columns()):
        cells.append("")
    return cells


def targets(args):
    """Read the saved paths and write the flight each one made, at --target-drop below the release.

    The row is shaped like the harness's telemetry so src\\TechDiscPhysics reads it as it reads a
    simulated-path row: sim_carry/sim_right/sim_apex/sim_end_sec at the height the game's disc
    meets its fairway at, sim_end_below naming that height (which is the ground the model is told
    to fly to), and the release's own numbers beside it. mold_type and mold_fade come from the
    release file, not from the disc's speed: the game flies a FairwayDriver's own curve preset and
    its own fade number, and a row that called an Explorer a Midrange or a Captain fade 0 asked
    the fit to match a flight of a different disc.
    """
    indir = Path(args.in_dir)
    index = indir / "index.csv"
    if not index.exists():
        print(f"no {index} - run the fetch first")
        return 1
    rows = csv_rows(index)
    # The depth each flight is read at, from the game's own throws: plans\tuned-flight-within-5m.md
    # cause 2 is a carry read at the plane the request asked for being compared with a disc that
    # met this hole's fairway at its own height. Where a game row says its disc touched at 0.8 m
    # below its release, that flight is read at 0.8 m; a flight nobody threw in game falls back to
    # --target-drop, which is the depth the tees measured sit at.
    depths = {}
    if args.depths:
        for r in csv_rows(args.depths):
            rid = (r.get("row_id") or "").strip()
            if rid.startswith("script-"):
                rid = rid[len("script-"):]
            # A throw tried again after it met something is the same release at nearly the same
            # height, so its depth counts for that flight too.
            if "-retry" in rid:
                rid = rid.split("-retry")[0]
            try:
                v = float(r.get("touch_above_release") or "")
            except ValueError:
                continue
            # The telemetry writes the touch's height relative to the release, so a disc that met
            # the ground 1.36 m below its release writes -1.36. The depth a flight is read at is
            # that distance below, a positive number, so it is negated here; a touch above the
            # release is not a depth and falls back to --target-drop.
            if v <= 0:
                depths[rid] = -v
        print(f"{len(depths)} flights will be read at the height their own game throw touched at")
    out = Path(args.csv)
    cols = ["tag", "seq", "row_id", "mode", "source", "flight", "course", "hole", "pin",
            "putt", "forehand", "lefty", "disc", "mold_type", "mold_speed", "mold_glide",
            "mold_turn", "mold_fade", "mold_mass_kg", "mold_dia_m", "mph", "rpm", "hyzer_deg",
            "nose_deg", "oat_torque", "elev_deg", "aim_offset_deg", "wind_off", "clean",
            "sim_samples", "sim_end_sec", "sim_carry", "sim_right", "sim_apex", "sim_end_below",
            "sim_full_carry", "sim_full_sec", "sim_request_drop", "sim_end_reached"]
    cols += attitude_columns()
    written = 0
    missed = 0
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f, quoting=csv.QUOTE_MINIMAL)
        w.writerow(cols)
        for i, row in enumerate(rows, 1):
            if not (row.get("status") or "").startswith("200"):
                continue
            try:
                j = json.loads((indir / row["file"]).read_text(encoding="utf-8"))
            except (OSError, ValueError):
                continue
            t, path = path_relative(j)
            if len(t) < 2 or len(path) < 2:
                continue
            target_drop = depths.get(row["id"], args.target_drop)
            at = sample_at_height(t, path, -target_drop)
            if at is None:
                # The path never came down to that height: the flight is still a flight, but its
                # carry at the fairway's height is not known, so it is said rather than guessed.
                missed += 1
                continue
            x, right, sec = at
            mass = float(row["weight_g"]) / 1000.0
            dia = float(row.get("dia_m") or DEFAULT_DIA_M)
            apex = max(h for _, _, h in path)
            readings = attitude_readings(t, path, quaternions(j), sec)
            mold = (row.get("mold_type") or "").strip() or DEFAULT_MOLD_TYPE
            fade = row.get("fade") if row.get("fade") not in (None, "") else "0"
            w.writerow([
                "techdisc-flight", i, row["id"], "sim", "POST /v2/flights saved by tools\\techdisc-flights.py",
                f"simulated path ({row['id']}, {len(t)} samples, read at {target_drop} m below the release)",
                "Tuning", "1", "Default", 0, int(row["forehand"] or 0), int(row["lefty"] or 0),
                row["disc"], mold,
                row["speed"], row["glide"], row["turn"], fade,
                f"{mass:.3f}", f"{dia:.3f}", row["mph"], row["rpm"], row["hyzerAngle"],
                row["noseAngle"], "0.000", row["launchAngle"], "0.000", 1, 1,
                len(t), f"{sec:.3f}", f"{x:.3f}", f"{right:.3f}", f"{apex:.3f}", f"{-target_drop:.3f}",
                row["carry"], row["end_sec"], f"{-float(row.get('maxVerticalDrop') or args.drop):.3f}",
                f"{path[-1][2]:.3f}"] + attitude_cells(readings))
            written += 1
    print(f"wrote {out} with {written} flights, each read at the depth its game throw touched "
          f"at, or {args.target_drop} m below the release where nobody threw it")
    if missed:
        print(f"{missed} saved paths never reached that height, and are not in the file")
    return 0


def rows(args):
    """Write the release file as the harness's throw rows, so the shipped game throws exactly the
    releases the flights were asked for.

    The row file is the plugin's own shape (ThrowScript.cs): `noseDeg` in the game's sign - the
    release file states the API's, where positive is nose up, so it is negated here - and
    `aimOffsetDeg` turning the release to the thrower's right, which is how one tee's fairway is
    aimed at. `flightNumbers` is the four the flight endpoint takes, so a `sim` row of the same
    numbers asks for the same flight.
    """
    releases = load_releases(args.releases, args.limit, args.only or "")
    if not releases:
        print(f"no releases read from {args.releases}")
        return 1
    # A row's own aim, when one is given for it. `--aim` is the line one tee is aimed at; a table
    # turns each row aside on its own, which is what a hole whose fairway is not the tee's own
    # line needs - the drift a TechDisc flight shows is metres the game's disc will also go, and
    # a throw that meets a tree is a throw that says nothing about the physics.
    aims = {}
    if args.aim_table:
        with open(args.aim_table, encoding="utf-8", newline="") as f:
            lines = [ln for ln in f if ln.strip() and not ln.lstrip().startswith("#")]
        for r in csv.DictReader(lines):
            rid = (r.get("id") or "").strip()
            raw = (r.get("aimDeg") or r.get("aim_deg") or r.get("aim") or "").strip()
            if rid and raw:
                try:
                    aims[rid] = float(raw)
                except ValueError:
                    continue
    out = Path(args.rows)
    mode = args.row_mode
    turned = 0
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(["seq", "id", "mode", "speedMph", "spinRpm", "hyzerDeg", "noseDeg",
                    "launchDeg", "aimOffsetDeg", "flightNumbers"])
        for i, r in enumerate(releases, 1):
            fn = r["flightNumbers"]
            aim = aims.get(r["id"], args.aim)
            if aim != args.aim:
                turned += 1
            w.writerow([i, r["id"], mode, f"{r['mph']:.3f}", f"{r['rpm']:.0f}",
                        f"{r['hyzerAngle']:.3f}", f"{-r['noseAngle']:.3f}",
                        f"{r['launchAngle']:.3f}", f"{aim:.3f}",
                        f"{fn['speed']:g}/{fn['glide']:g}/{fn['turn']:g}/{fn['weight']:g}"])
    print(f"wrote {out} with {len(releases)} {mode} rows, aim {args.aim:+.1f} deg right "
          f"({turned} turned aside by the aim table)")
    return 0


def compare(args):
    """Score the shipped game's throws against the saved paths, at the height each throw touched.

    A game row says where its disc first touched the ground (`touch_carry`, `touch_right`) and how
    far below its own release that ground was (`touch_above_release`). The saved path is read at
    exactly that height, so the two numbers are the same flight at the same depth rather than a
    carry said at one plane against a touch at another. One row per game throw, metres of
    disagreement, and pass/fail against --tolerance.
    """
    indir = Path(args.flights)
    index = indir / "index.csv"
    if not index.exists():
        print(f"no {index} - run the fetch first")
        return 1
    by_id = {}
    for row in csv.DictReader(open(index, encoding="utf-8", newline="")):
        if not (row.get("status") or "").startswith("200"):
            continue
        try:
            j = json.loads((indir / row["file"]).read_text(encoding="utf-8"))
        except (OSError, ValueError):
            continue
        t, path = path_relative(j)
        if len(t) >= 2 and len(path) >= 2:
            by_id[row["id"]] = (t, path)

    tele = list(csv.DictReader(open(args.compare, encoding="utf-8", newline="")))
    out = Path(args.csv)
    cols = ["row_id", "disc", "mph", "rpm", "hyzer_deg", "elev_deg", "clean", "discard_reason",
            "game_carry", "game_right", "game_touch_below", "touch_above_release",
            "sim_carry", "sim_right", "sim_read_below", "carry_error", "right_error",
            "result"]
    written = 0
    worst_carry = worst_right = 0.0
    fails = 0
    with open(out, "w", encoding="utf-8", newline="") as f:
        w = csv.writer(f)
        w.writerow(cols)
        for r in tele:
            if (r.get("tag") or "") != args.tag and args.tag:
                continue
            rid = (r.get("row_id") or "").strip()
            key = rid[len("script-"):] if rid.startswith("script-") else rid
            # A throw tried again after it met something is the same release: after-throw.py
            # appends it as `<id>-retry<n>` with the aim moved, and its flight is the flight the
            # row was asked for.
            if "-retry" in key:
                key = key.split("-retry")[0]
            got = by_id.get(key)
            if got is None:
                w.writerow([rid, r.get("disc", ""), r.get("mph", ""), r.get("rpm", ""),
                            r.get("hyzer_deg", ""), r.get("elev_deg", ""), r.get("clean", ""),
                            r.get("discard_reason", ""), r.get("touch_carry", ""),
                            r.get("touch_right", ""), "", r.get("touch_above_release", ""),
                            "", "", "", "", "", "no saved flight for this row"])
                continue
            t, path = got
            depth = r.get("touch_above_release") or ""
            try:
                below = float(depth)
            except ValueError:
                w.writerow([rid, r.get("disc", ""), r.get("mph", ""), r.get("rpm", ""),
                            r.get("hyzer_deg", ""), r.get("elev_deg", ""), r.get("clean", ""),
                            r.get("discard_reason", ""), r.get("touch_carry", ""),
                            r.get("touch_right", ""), "", depth,
                            "", "", "", "", "", "the row states no touch height"])
                continue
            at = sample_at_height(t, path, below)
            if at is None:
                w.writerow([rid, r.get("disc", ""), r.get("mph", ""), r.get("rpm", ""),
                            r.get("hyzer_deg", ""), r.get("elev_deg", ""), r.get("clean", ""),
                            r.get("discard_reason", ""), r.get("touch_carry", ""),
                            r.get("touch_right", ""), "", depth,
                            "", "", f"{below:.3f}", "", "", "the saved path never reached that height"])
                continue
            sx, sr, _sec = at
            try:
                gc, gr = float(r.get("touch_carry") or ""), float(r.get("touch_right") or "")
            except ValueError:
                w.writerow([rid, r.get("disc", ""), r.get("mph", ""), r.get("rpm", ""),
                            r.get("hyzer_deg", ""), r.get("elev_deg", ""), r.get("clean", ""),
                            r.get("discard_reason", ""), r.get("touch_carry", ""),
                            r.get("touch_right", ""), f"{-below:.3f}", depth,
                            f"{sx:.3f}", f"{sr:.3f}", f"{-below:.3f}", "", "",
                            "the game row has no first touch"])
                continue
            ce, re = gc - sx, gr - sr
            ok = abs(ce) <= args.tolerance and abs(re) <= args.tolerance
            if (r.get("clean") or "1") == "1":
                worst_carry = max(worst_carry, abs(ce))
                worst_right = max(worst_right, abs(re))
                if not ok:
                    fails += 1
            w.writerow([rid, r.get("disc", ""), r.get("mph"), r.get("rpm"), r.get("hyzer_deg"),
                        r.get("elev_deg"), r.get("clean", ""), r.get("discard_reason", ""),
                        f"{gc:.3f}", f"{gr:.3f}", f"{-below:.3f}", depth,
                        f"{sx:.3f}", f"{sr:.3f}", f"{-below:.3f}", f"{ce:.3f}", f"{re:.3f}",
                        "pass" if ok else "fail"])
            written += 1
    print(f"wrote {out}: {written} throws scored against their saved paths at {args.tolerance} m")
    print(f"worst clean row: carry {worst_carry:.3f} m, sideways {worst_right:.3f} m, "
          f"{fails} row(s) over the tolerance")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--releases", help="the release file to ask for")
    ap.add_argument("--out", help="folder the answers are saved in")
    ap.add_argument("--limit", type=int, default=50, help="at most this many requests (default 50)")
    ap.add_argument("--drop", type=float, default=6.0,
                    help="maxVerticalDrop to ask for, generous enough that no fairway cuts the path short")
    ap.add_argument("--base", default=BASE)
    ap.add_argument("--token", default="")
    ap.add_argument("--token-file", default="")
    ap.add_argument("--timeout", type=int, default=120)
    ap.add_argument("--pause", type=float, default=30.0,
                    help="seconds between requests - the API flags a faster pace as hammering")
    ap.add_argument("--retry-after", type=int, default=15)
    ap.add_argument("--targets", help="folder of saved answers to turn into a targets CSV")
    ap.add_argument("--in-dir", dest="in_dir", help="same as --targets, for callers that prefer it")
    ap.add_argument("--csv", help="where the written CSV goes")
    ap.add_argument("--target-drop", type=float, default=1.2,
                    help="targets mode: the height below the release the targets are read at - the "
                         "fairway drop, only meaningful with --targets since the touch that answers "
                         "for a real throw is that throw's own")
    ap.add_argument("--depths", help="targets mode: a game telemetry file whose touch_above_release "
                                     "says how far below its release each row's disc touched")
    ap.add_argument("--rows", help="rows mode: write the release file as the harness's throw rows")
    ap.add_argument("--row-mode", default="game", choices=("game", "sim"),
                    help="rows mode: `game` throws the row through the game's own flight")
    ap.add_argument("--aim", type=float, default=0.0,
                    help="rows mode: aimOffsetDeg, positive to the thrower's right")
    ap.add_argument("--aim-table", help="rows mode: a CSV of id,aimDeg turning each row aside on "
                                        "its own, for a hole whose fairway is not the tee's line")
    ap.add_argument("--only", default="",
                    help="rows mode: keep the release ids that start with this, one disc's rows")
    ap.add_argument("--flights", help="compare mode: the folder of saved paths")
    ap.add_argument("--compare", help="compare mode: the game's telemetry rows to score")
    ap.add_argument("--tag", default="dgm-throw", help="compare mode: the telemetry tag to keep")
    ap.add_argument("--tolerance", type=float, default=5.0,
                    help="compare mode: the metres a throw may disagree by and still pass")
    args = ap.parse_args()

    if args.targets or args.in_dir:
        if not args.csv:
            print("--targets needs --csv")
            return 2
        if not args.in_dir:
            args.in_dir = args.targets
        return targets(args)

    if args.rows:
        if not args.releases:
            print("--rows needs --releases")
            return 2
        return rows(args)

    if args.compare:
        if not args.flights or not args.csv:
            print("--compare needs --flights and --csv")
            return 2
        return compare(args)

    if not args.releases or not args.out:
        print("give --releases and --out, or --targets with --csv, or --rows with --releases, "
              "or --compare with --flights and --csv")
        return 2
    token, source = read_token(args)
    if not token:
        print(f"no play token ({source}) - put it in {token_path(args.token_file)} or {TOKEN_ENV}")
        return 2
    releases = load_releases(args.releases, args.limit, args.only or "")
    print(f"{len(releases)} releases to ask for, token from {source}, {args.limit} requests at most")
    asked = fetch(args, releases, token, source)
    print(f"asked {asked} requests")
    return 0


if __name__ == "__main__":
    sys.exit(main())
