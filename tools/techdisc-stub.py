#!/usr/bin/env python3
"""techdisc-stub.py - a local stand-in for https://api.techdisc.com/v2, for testing.

The play token is the person's and it was not supplied with this task, so no real throw
data can be pulled yet. What can be verified without it is the part that is easy to get
wrong: the cursor rules. This stub serves the documented contract closely enough to
exercise it -

  GET  /v2/time                  {"status":"ok","time":<epoch ms>}   the server clock
  GET  /v2/discs                 the presets, one of them missing a flight number
  GET  /v2/throws/latest         newest eligible throw, or 204
  GET  /v2/throws/<id>           a throw by id, with no eligibility filter - the only way
                                 the API reaches an old throw, since it lists none
  GET  /v2/throws/latest/wait    long poll; after_time or after_id, at most one; the cursor
                                 must sit between 30 days ago and server now, else 400;
                                 204 when nothing newer arrives within --wait-sec
  POST /v2/flights               a simulated flight for the throw in the body: the documented
                                 t/p/v/qw/qx/qy/qz arrays, NWU metres, non-uniform sample
                                 times, ending at the maxVerticalDrop plane or at 15 s. The
                                 two refusals the endpoints have are reproduced: a body under
                                 10 mph is a 422 low_speed_throw, and a body without all four
                                 flightNumbers is a 422. It is a shape, not a flight model -
                                 the point is that the game can be run with
                                 TechDisc.SimulatedFlight on and nothing real asked of it.

The injected throw is the drive the shipped game was measured with, and two flags change only
what the record calls it: --forehand says it as a sidearm throw (RHFH) and --lefty as a
left-hand one (handedness LEFT, LHBH, or LHFH with both). They exist so a game run can see an
arm and a hand the account has never thrown - see plans/techdisc-lefty-throws.md, which says
what those synthetic records prove and what they cannot.

and it reproduces the three cases the documentation calls out: a 429 with Retry-After, a
throw whose throwTime is ahead of the server's clock (device skew, which makes the cursor
that is built from it a future cursor and earns a 400), and a low-speed attempt under
10 mph that carries speed and metadata but no release measurements.

The throws it serves are invented numbers, clearly labelled as stub data by their
deviceUid. They are there to move the contract through the reader, not to imitate anyone's
throwing. One thing they cannot do is carry a real throw's numbers, and the API will not
hand an old throw to a client - it lists none, and the game reads none. --replay does that:
it serves a throw record captured from the real API (reader --raw-out) as test data, so a
throw already on the account can be thrown again in the game.

Run it:
  python tools/techdisc-stub.py --port 8091 --token stub-token --wait-sec 2 \
         --inject-after 5 --inject-skew-after 12 --rate-once
Then:
  dotnet run --project src/TechDiscReader -c Release --no-build -- watch \
         --base-url http://127.0.0.1:8091 --token stub-token --max-throws 3

Or replay a captured throw:
  tools\reader.cmd latest --raw-out _sandbox\techdisc-test\account-throw.json
  python tools/techdisc-stub.py --port 8099 --token stub-token --wait-sec 5 \
         --replay _sandbox/techdisc-test/account-throw.json --replay-after 190
"""

import argparse
import json
import math
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import urlparse, parse_qs

DAY_MS = 86_400_000
THIRTY_DAYS_MS = 30 * DAY_MS


def load_replay(path):
    """A throw captured from the real API (and the disc presets beside it), for --replay.

    Accepted shapes, because the captures come from different tools:
      * a bare throw object,
      * {"throw": {...}} - one line of the reader's or the plugin's throw log, which wraps
        the record in receivedAtServerMs / ageSec / recent. Those wrappers are the moment
        it was read, not part of the throw, so they are dropped,
      * any of the above with "discs": [...] beside the throw.

    A JSON-lines file is read line by line and the newest throw in it is used, which is what
    'latest' would mean for a log of several.

    Returns (throw-or-None, discs-or-None). Every field of the throw is kept as the API sent
    it - the numbers, the id, the disc, the release state - because the whole point is that
    these are someone's real numbers rather than stub ones.
    """
    with open(path, "r", encoding="utf-8") as f:
        text = f.read()

    docs = []
    try:
        docs = [json.loads(text)]
    except ValueError:
        for line in text.splitlines():
            line = line.strip()
            if not line:
                continue
            try:
                docs.append(json.loads(line))
            except ValueError:
                continue

    throw = None
    discs = None
    for d in docs:
        if not isinstance(d, dict):
            continue
        if isinstance(d.get("discs"), list):
            discs = d["discs"]
        t = d.get("throw") if isinstance(d.get("throw"), dict) else d
        if not isinstance(t, dict) or t.get("throwTime") is None:
            continue
        if throw is None or t["throwTime"] > throw["throwTime"]:
            throw = t
    return throw, discs


def restamp(t, now_ms):
    """The replayed throw, arriving now: its throwTime is the stub's clock, so a client's
    RecentWindowSec admits it and the cursor built from it sits inside the 30-day horizon.
    The id stays the id of the throw it replays, so the panel and the log name the same
    throw the account's own app shows; client says where the record came from."""
    r = dict(t)
    r["throwTime"] = int(now_ms)
    r["client"] = "stub-replay"
    return r


def throw(throw_ms, **fields):
    """One throw record, id derived from its timestamp the way the API's examples show."""
    t = {
        "id": str(int(throw_ms / 1000)),
        "throwTime": int(throw_ms),
        "deviceUid": "TD-STUB-0001",
        "deviceSoftware": "0.16.35",
        "client": "stub",
        "handedness": "RIGHT",
        "primaryType": "RHBH",
        "discPresetId": "stub-driver",
        "flightNumbers": {"speed": 9, "glide": 5, "turn": -1, "weight": 175},
    }
    t.update(fields)
    # the API omits a field rather than sending null when it has no valid value
    return {k: v for k, v in t.items() if v is not None}


def measured(speed, spin, hyzer, nose, launch, wobble=2.0, **extra):
    return throw(
        extra.pop("at_ms"),
        speedMph=speed,
        spinRpm=spin,
        hyzerAngle=hyzer,
        noseAngle=nose,
        launchAngle=launch,
        wobble=wobble,
        upsideDown=False,
        releaseState={
            "releaseHyzerAngle": hyzer + 0.5,
            "releaseNoseAngle": nose + 0.4,
            "gamma": -0.8093636014071313,
            "wx": -4.2,
            "wy": 13.705045591296123,
        },
        **extra,
    )


class State:
    def __init__(self, args):
        self.args = args
        self.lock = threading.Lock()
        now_ms = int(time.time() * 1000)
        # Old throws, in the order an account would really have them.
        self.throws = [
            measured(at_ms=now_ms - 90 * DAY_MS, speed=62.4, spin=-1150.6, hyzer=14.0,
                     nose=3.0, launch=9.0, wobble=1.7, secondaryType="Hyzer flip",
                     tags=["distance-driver", "field-work"]),
            measured(at_ms=now_ms - 40 * DAY_MS, speed=48.2, spin=-905.4, hyzer=-6.5,
                     nose=-2.0, launch=14.0, wobble=3.4, primaryType="RHFH",
                     discPresetId="stub-midrange",
                     flightNumbers={"speed": 5, "glide": 4, "turn": 0, "weight": 172}),
            # 30-day cursor horizon: this one is inside it, so a cursor may sit on it.
            measured(at_ms=now_ms - 3 * DAY_MS, speed=55.0, spin=-1071.5, hyzer=12.5,
                     nose=3.5, launch=8.0, wobble=2.1),
            # A low-speed attempt: speed and metadata only, exactly as the API sends it.
            throw(now_ms - 20 * 60_000, speedMph=7.4, warningStatus="LOW_SPEED",
                  primaryType="putt", tags=["connection-check"]),
            measured(at_ms=now_ms - 30_000, speed=51.8, spin=-1005.2, hyzer=8.0,
                     nose=1.0, launch=11.0, wobble=2.6),
        ]
        self.throws.sort(key=lambda t: t["throwTime"])
        self.injected = []
        self.rate_left = 1 if args.rate_once else 0
        self.refuse_left = args.refuse_waits
        self.replay, self.replay_discs = (None, None)
        if args.replay:
            self.replay, captured = load_replay(args.replay)
            if captured is not None:
                self.replay_discs = captured
            if self.replay is None:
                raise SystemExit(f"--replay {args.replay}: no throw object in it "
                                 "(a bare throw, {\"throw\": {...}}, or a throw-log jsonl file)")
            if args.replay_after <= 0:
                # Served at its own throwTime: it reads as the account's history, which is
                # what a client says it will not throw.
                with self.lock:
                    self.throws.append(self.replay)
                    self.throws.sort(key=lambda t: t["throwTime"])

    def all_throws(self):
        with self.lock:
            return list(self.throws) + list(self.injected)

    def server_now_ms(self):
        return int(time.time() * 1000)

    def inject_replay(self):
        """The captured throw, arriving on the stub's clock so a client arms it."""
        t = restamp(self.replay, self.server_now_ms())
        with self.lock:
            self.injected.append(t)
        return t

    def inject(self, skew_sec, low_speed=False, forehand=False, lefty=False):
        now_ms = self.server_now_ms()
        at_ms = now_ms + skew_sec * 1000
        if low_speed:
            # Below 10 mph: the API sends speed and metadata only, no release numbers.
            t = throw(at_ms, speedMph=6.8, warningStatus="LOW_SPEED", primaryType="putt",
                      tags=["connection-check"], flightNumbers=None)
        else:
            # --forehand says this same measured drive as a sidearm throw, and --lefty as a
            # left-hand one (handedness LEFT with LHBH, or LHFH with both). The numbers are the
            # ones the shipped game was already measured with, so the only difference a run
            # sees is the arm and the hand the record names - which is what the game's own
            # forehand switch and the mod's hand reading are being checked against.
            #
            # They are synthetic. Nothing on this account is a left-hand throw and the API lists
            # no history to look for one in, so a --lefty record says what the MOD does with a
            # lefty throw, never what someone's device sent.
            arm = ("LH" if lefty else "RH") + ("FH" if forehand else "BH")
            t = measured(at_ms=at_ms, speed=58.3, spin=-1120.0, hyzer=10.0,
                         nose=4.0, launch=7.0, wobble=2.2, discPresetId="stub-driver",
                         **{"primaryType": arm, "secondaryType": "Hyzer",
                            "handedness": "LEFT" if lefty else "RIGHT"}
                         if (forehand or lefty) else {})
        with self.lock:
            self.injected.append(t)
        return t


def eligible(t):
    """Latest/wait eligibility, per the API: a throwTime, and either finite nonzero spin
    or a finite speed below 10 mph (a low-speed attempt still reaches the client)."""
    if not isinstance(t.get("throwTime"), int):
        return False
    spin = t.get("spinRpm")
    speed = t.get("speedMph")
    if isinstance(spin, (int, float)) and spin != 0:
        return True
    return isinstance(speed, (int, float)) and speed < 10


def simulated_flight(body, drop):
    """A flight path in the shape the endpoint returns: t, p, v and the four quaternion
    arrays, in NWU metres, with non-uniform sample times, ending at the plane rather than at
    15 s. It is a shape - a disc that leaves at the launch angle, leans at the hyzer angle,
    keeps spinning about its own up and comes down - not TechDisc's model, which nobody
    outside their server has. Positions are given to 3 decimals and quaternion parts to 6,
    which is what the guide says arrives, so a client that assumes unit-length quaternions is
    shown the same problem the real endpoint gives it."""
    rs = body.get("releaseState") or {}
    mspeed = float(body["speedMph"]) / 2.23694
    launch = math.radians(float(body.get("launchAngle") or 0.0))
    hyzer = math.radians(float(rs.get("releaseHyzerAngle") if rs.get("releaseHyzerAngle") is not None
                           else body.get("hyzerAngle") or 0.0))
    nose = math.radians(float(rs.get("releaseNoseAngle") if rs.get("releaseNoseAngle") is not None
                             else body.get("noseAngle") or 0.0))
    spin_rpm = float(body["spinRpm"])
    numbers = body["flightNumbers"]

    # How fast it slows: the disc's own speed rating, so a putter-stub throw and a driver-stub
    # throw do not land at the same metre.
    drag = 0.12 - 0.006 * max(float(numbers.get("speed") or 8), 1.0)
    drag = min(max(drag, 0.03), 0.12)
    spin_rate = spin_rpm * 2.0 * math.pi / 60.0

    vx, vy, vz = mspeed * math.cos(launch), 0.0, mspeed * math.sin(launch)
    t, x, y, z = 0.0, 0.0, 0.0, 0.0
    ts, ps, vs, qs = [], [], [], []
    step = 0.05
    i = 0
    while t <= 15.0:
        ts.append(round(t, 3))
        ps.append([round(x, 3), round(y, 3), round(z, 3)])
        vs.append([round(vx, 3), round(vy, 3), round(vz, 3)])
        # The axial spin is inside the quaternion, as the guide says it is: no separate spin
        # rotation is asked of the client.
        lean = hyzer + 0.06 * t * abs(hyzer) / max(abs(hyzer), 0.2) if hyzer else 0.0
        qs.append(quaternion(spin_rate * t, lean, nose))
        if z <= -drop and t > 0.2:
            break
        dt = step + 0.012 * math.sin(i * 1.7)          # not a uniform step
        vx -= vx * drag * dt
        vy -= vy * drag * dt
        vz = (vz - 9.81 * dt) - vz * drag * dt
        x += vx * dt
        y += vy * dt
        z += vz * dt
        t += dt
        i += 1

    return {"t": ts, "p": ps, "v": vs,
            "qw": [q[0] for q in qs], "qx": [q[1] for q in qs],
            "qy": [q[2] for q in qs], "qz": [q[3] for q in qs]}


def quaternion(spin_about_z, lean_about_x, nose_about_y):
    """Hamilton quaternion (w, x, y, z) for the three turns, multiplied in z-x-y order and
    normalized - then rounded to the 6 decimals the endpoint's parts arrive at, which is what
    makes them not quite unit length."""
    def q(axis, ang):
        h = ang / 2.0
        s = math.sin(h)
        if axis == "z":
            return (math.cos(h), 0.0, 0.0, s)
        if axis == "x":
            return (math.cos(h), s, 0.0, 0.0)
        return (math.cos(h), 0.0, s, 0.0)

    def mul(a, b):
        w1, x1, y1, z1 = a
        w2, x2, y2, z2 = b
        return (w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2,
                w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2,
                w1 * y2 + y1 * w2 + z1 * x2 - x1 * z2,
                w1 * z2 + z1 * w2 + x1 * y2 - y1 * x2)

    r = mul(mul(q("z", spin_about_z), q("x", lean_about_x)), q("y", nose_about_y))
    n = math.sqrt(sum(c * c for c in r)) or 1.0
    return [round(c / n, 6) for c in r]


class Handler(BaseHTTPRequestHandler):
    state = None  # set on the class before serving

    def log_message(self, fmt, *args):  # keep the console clean; the log file has the calls
        pass

    def _send(self, code, body=None, headers=None):
        payload = b"" if body is None else (body if isinstance(body, bytes)
                       else json.dumps(body, separators=(",", ":")).encode())
        self.send_response(code)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(payload)))
        for k, v in (headers or {}).items():
            self.send_header(k, v)
        self.end_headers()
        if payload:
            self.wfile.write(payload)
        with self.state.lock:
            if self.state.args.log:
                with open(self.state.args.log, "a", encoding="utf-8") as f:
                    f.write(f"{self.state.server_now_ms()} {self.command} {self.path} -> {code}\n")

    def _unauthorized(self, msg):
        self._send(401, {"error": msg})

    def do_GET(self):
        url = urlparse(self.path)
        path = url.path
        q = parse_qs(url.query)

        auth = self.headers.get("Authorization", "")
        if not auth:
            return self._unauthorized("auth token missing")
        if auth != f"Bearer {self.state.args.token}":
            return self._unauthorized("Invalid token")

        if path == "/v2/time":
            if q:
                return self._send(400, {"error": "Unsupported query parameter"})
            return self._send(200, {"status": "ok", "time": self.state.server_now_ms()})

        if path == "/v2/discs":
            if self.state.replay_discs is not None:
                # The account's own presets, captured with reader --raw-out, so a replayed
                # throw names the disc it was really made with.
                return self._send(200, self.state.replay_discs)
            return self._send(200, [
                {"id": "stub-driver", "name": "Stub Driver", "mold": "Force", "plastic": "Star",
                 "manufacturer": "Discraft", "wear": "seasoned", "class": "distance",
                 "flightNumbers": {"speed": 12, "glide": 5, "turn": -1, "weight": 175}},
                # Stored numbers are not range-checked, and a field can be absent: this
                # preset cannot be used for a simulation, which is what the reader says.
                {"id": "stub-midrange", "name": "Stub Midrange", "mold": "Mako", "plastic": "DX",
                 "manufacturer": "Discraft", "wear": "worn", "class": "midrange",
                 "flightNumbers": {"speed": 5, "glide": 4, "turn": 0}},
            ])

        if path == "/v2/throws/latest":
            newest = [t for t in self.state.all_throws() if eligible(t)]
            if not newest:
                return self._send(204)
            return self._send(200, max(newest, key=lambda t: t["throwTime"]))

        if path.startswith("/v2/throws/latest/wait"):
            return self._wait(q)

        if path.startswith("/v2/throws/"):
            tid = path[len("/v2/throws/"):]
            for t in self.state.all_throws():
                if t["id"] == tid:
                    return self._send(200, t)
            return self._send(404, {"error": "Throw not found", "code": "throw_not_found"})

        return self._send(404, {"error": "Not found"})

    def do_POST(self):
        """POST /v2/flights - a flight for the throw in the body.

        A shape rather than a flight model: a disc that goes out along +x, leans over its
        hyzer angle, spins about its +z (the sign the body's spinRpm carried), and comes down
        to the maxVerticalDrop plane. Nothing in it is wind, because nothing in the request is
        wind - that is the whole cost of the option, and a run against this stub shows the disc
        flying in still air on a flat floor, which is what the real endpoint does too.
        """
        url = urlparse(self.path)
        path = url.path
        if path != "/v2/flights":
            return self._send(404, {"error": "Not found"})

        auth = self.headers.get("Authorization", "")
        if not auth:
            return self._unauthorized("auth token missing")
        if auth != f"Bearer {self.state.args.token}":
            return self._unauthorized("Invalid token")

        n = int(self.headers.get("Content-Length") or 0)
        raw = self.rfile.read(n).decode("utf-8", "replace") if n else ""
        try:
            body = json.loads(raw) if raw else {}
        except ValueError:
            return self._send(400, {"error": "Request body is not JSON"})
        if not isinstance(body, dict):
            return self._send(400, {"error": "Request body is not a JSON object"})

        speed = body.get("speedMph")
        if not isinstance(speed, (int, float)):
            return self._send(422, {"error": "speedMph is required", "code": "missing_speed"})
        if speed < 10:
            # The rule all three flight endpoints answer with, and the docs' own advice not to
            # retry the same request.
            return self._send(422, {"error": "Throw is below the minimum speed",
                                    "code": "low_speed_throw"})
        numbers = body.get("flightNumbers")
        if not isinstance(numbers, dict) or any(k not in numbers for k in ("speed", "glide", "turn", "weight")):
            return self._send(422, {"error": "flightNumbers with speed, glide, turn and weight is required",
                                    "code": "missing_flight_numbers"})
        if not isinstance(body.get("spinRpm"), (int, float)):
            return self._send(422, {"error": "spinRpm is required", "code": "missing_spin"})

        drop = body.get("maxVerticalDrop")
        drop = drop if isinstance(drop, (int, float)) else 1.5
        if drop < 0.5 or drop > 1000:
            return self._send(422, {"error": "maxVerticalDrop must be between 0.5 and 1000",
                                    "code": "out_of_range"})

        return self._send(200, simulated_flight(body, drop))

    def _wait(self, q):
        st = self.state
        if "after_id" in q and "after_time" in q:
            return self._send(400, {"error": "Use only one of after_id or after_time"})

        now_ms = st.server_now_ms()
        cursor_ms = None
        if "after_time" in q:
            raw = q["after_time"][0]
            if not raw.isdigit():
                return self._send(400, {"error": "after_time must be decimal digits only"})
            cursor_ms = int(raw)
        elif "after_id" in q:
            tid = q["after_id"][0]
            match = [t for t in st.all_throws() if t["id"] == tid]
            if not match:
                return self._send(404, {"error": "after_id was not found"})
            cursor_ms = match[0]["throwTime"]
        else:
            # No cursor: the request establishes an exclusive boundary at its start.
            cursor_ms = now_ms

        if cursor_ms < now_ms - THIRTY_DAYS_MS or cursor_ms > now_ms:
            return self._send(400, {"error": "cursor is outside the 30-day horizon"})

        if st.refuse_left > 0:
            st.refuse_left -= 1
            return self._send(400, {"error": "cursor is outside the 30-day horizon"})

        if st.rate_left > 0:
            st.rate_left -= 1
            return self._send(429, {"error": "Rate limit exceeded, try again later"},
                              {"Retry-After": str(st.args.retry_after)})

        deadline = time.monotonic() + st.args.wait_sec
        while time.monotonic() < deadline:
            newer = [t for t in st.all_throws() if eligible(t) and t["throwTime"] > cursor_ms]
            if newer:
                return self._send(200, max(newer, key=lambda t: t["throwTime"]))
            time.sleep(0.2)
        return self._send(204)


def injector(st):
    """Throws appear on the stub's clock while a test is running, so the wait loop's 204,
    arrival, skew and dedupe paths all get exercised in one run."""
    if st.args.inject_after > 0:
        threading.Timer(st.args.inject_after,
                         lambda: st.inject(0, forehand=st.args.forehand,
                                           lefty=st.args.lefty)).start()
    if st.args.inject_low_speed_after > 0:
        threading.Timer(st.args.inject_low_speed_after, lambda: st.inject(0, low_speed=True)).start()
    if st.args.inject_skew_after > 0:
        threading.Timer(st.args.inject_skew_after, lambda: st.inject(st.args.skew_sec)).start()
    if st.args.inject_second_after > 0:
        # The other arm, so one run shows the stance moving both ways. The hand stays the
        # --lefty one if --lefty was asked for: a run measuring the arm x handedness
        # combinations wants both throws from the same hand.
        threading.Timer(st.args.inject_second_after,
                        lambda: st.inject(0, forehand=not st.args.forehand,
                                          lefty=st.args.lefty)).start()
    if st.args.replay_after > 0 and st.replay is not None:
        threading.Timer(st.args.replay_after, lambda: st.inject_replay()).start()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--port", type=int, default=8091)
    ap.add_argument("--token", default="stub-token")
    ap.add_argument("--wait-sec", type=float, default=2.0, help="how long a wait holds before 204")
    ap.add_argument("--inject-after", type=float, default=0, help="seconds until a new throw appears")
    ap.add_argument("--inject-low-speed-after", type=float, default=0,
                    help="seconds until a below-10-mph attempt appears")
    ap.add_argument("--inject-skew-after", type=float, default=0,
                    help="seconds until a throw with a throwTime ahead of server time appears")
    ap.add_argument("--forehand", action="store_true",
                    help="say the injected throw as a forehand (primaryType RHFH) rather than "
                         "the default RHBH: the throw a game run is measuring a forehand "
                         "switch on, numbers and all")
    ap.add_argument("--lefty", action="store_true",
                    help="say the injected throw as a left-hand throw: handedness LEFT and "
                         "primaryType LHBH, or LHFH with --forehand, same numbers as the "
                         "measured drive. Synthetic - no throw on this account is left-handed "
                         "and the API lists no history to find one in, so these records test "
                         "what the mod does with a lefty throw")
    ap.add_argument("--inject-second-after", type=float, default=0,
                    help="seconds until a SECOND throw appears, with the other arm than the "
                         "first one's: two throws in a row is how a switch in both directions "
                         "is measured in one run")
    ap.add_argument("--skew-sec", type=float, default=60, help="how far ahead of server time it sits")
    ap.add_argument("--rate-once", action="store_true", help="answer the first wait with 429")
    ap.add_argument("--refuse-waits", type=int, default=0,
                    help="answer the first n waits with 400, as an aged-out cursor does")
    ap.add_argument("--retry-after", type=int, default=2)
    ap.add_argument("--replay", default="",
                    help="path to a throw record captured from the real API "
                         "(tools\\reader.cmd latest --raw-out <path>); served as test data")
    ap.add_argument("--replay-after", type=float, default=0,
                    help="seconds until the replayed throw appears, restamped to server time "
                         "so a client's recent window admits it; 0 serves it at its own "
                         "throwTime, as history")
    ap.add_argument("--log", default="")
    args = ap.parse_args()

    st = State(args)
    Handler.state = st
    injector(st)
    srv = ThreadingHTTPServer(("127.0.0.1", args.port), Handler)
    now = st.server_now_ms()
    print(f"stub TechDisc API on http://127.0.0.1:{args.port} (token {args.token}); "
          f"{len(st.throws)} seeded throws, oldest {int(now - st.throws[0]['throwTime']) / DAY_MS:.1f} d", flush=True)
    if st.replay is not None:
        age_sec = (now - st.replay.get("throwTime", now)) / 1000.0
        print(f"replay id={st.replay.get('id')} ageSec={age_sec:.0f} "
              f"speed={st.replay.get('speedMph')} spin={st.replay.get('spinRpm')} "
              f"disc={st.replay.get('discPresetId')} "
              f"{'restamped to server time at +' + str(st.args.replay_after) + ' s' if st.args.replay_after > 0 else 'served at its own throwTime'}"
              f"{'; ' + str(len(st.replay_discs)) + ' replay disc presets' if st.replay_discs else ''}", flush=True)
    for t in st.throws:
        age_days = (now - t["throwTime"]) / DAY_MS
        print(f"seed id={t['id']} ageDays={age_days:.1f} speed={t.get('speedMph')} "
              f"low={'yes' if (t.get('speedMph') or 0) < 10 else 'no'}", flush=True)
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        srv.shutdown()


if __name__ == "__main__":
    main()
