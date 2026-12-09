#!/usr/bin/env python3
"""tools/acceptance/run-discs.py - throw a roster round in the shipped game, unattended.

plans/tuned-flight-every-disc.md's step 7: the round the gate is read from is thrown in the
shipped IL2CPP build, and the plugin's own auto-run (MeasurementRun.cs) presses the game's menu
buttons and then throws one row of the script file per throw. Nothing here sends a key or a
click, so a locked workstation is not in the way.

The three rounds of the roster are the same command with different flags:

  python tools/acceptance/run-discs.py --launch --tag roster-base \
         --rows tools/acceptance/roster/rows-base.csv --engine base \
         --out analysis/flight-comparison/data/roster-base.csv \
         --capture analysis/tuned-physics/curve-capture-all-discs.csv
  python tools/acceptance/run-discs.py --watch --tag roster-base
  python tools/acceptance/run-discs.py --kill

--launch writes this folder's cfg/<tag>.cfg from tools/normal-play.cfg - the normal-play file with
one run armed - stages the built dll, the tuned-flight.cfg the tuned engine reads, and that cfg
into _sandbox/game-full, and starts the game. --watch reports how far the run got and exits 0 when
the auto-run says it is done, 1 when it says it stopped, 2 when it is still going. --kill stops it.

The cfg written for a round is committed beside this file, because a round that judges a gate is a
tool and its state should be readable without running it. normal-play.cfg itself is never touched:
the game's folder is put back to it by --kill and by --launch's own start.

Rows come from tools/acceptance/roster/rows-*.csv, which tools/acceptance/make-rows.py writes from
the bag the game dumped. One row per throw, each naming its own disc, wind and flight engine, so
nine discs and two engines run in one session without restarting the game between them.
"""

import argparse
import json
import os
import shutil
import subprocess
import sys
import time

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TOOLS = os.path.join(REPO, "tools", "acceptance")
CFGD = os.path.join(TOOLS, "cfg")
SCRATCH = os.path.join(REPO, "_sandbox", "acceptance")
GAME = os.path.join(REPO, "_sandbox", "game-full")
PLUGIN_DIR = os.path.join(GAME, "BepInEx", "plugins")
CFG_FILE = os.path.join(GAME, "BepInEx", "config", "com.techdisc.input.cfg")
LOG = os.path.join(GAME, "BepInEx", "LogOutput.log")
DLL = os.path.join(REPO, "src", "TechDiscInput.Il2Cpp", "bin", "Release", "net6.0",
                   "TechDiscInput.Il2Cpp.dll")
NORMAL = os.path.join(REPO, "tools", "normal-play.cfg")
TUNED = os.path.join(REPO, "analysis", "tuned-physics", "tuned-flight.cfg")
EXE = os.path.join(GAME, "Disc Golf Masters.exe")

# Which layout of the Driving Range the air over the field comes from. The rows name their own
# wind, so the layout is only what the field's own weather is when a row names none; the sweep
# asks for Calm so a row's wind is the only air in the file.
LAYOUT = "Calm"
CARD = "Driving Range"


def log(msg):
    print(msg, flush=True)


def cfg_for(args):
    """normal-play.cfg with this round armed. Keys BepInEx has not written yet are added to their
    section, because Bind() writes a default only when the key is absent and a round must not
    depend on what an earlier session left in the file."""
    set_keys = {
        "Debug": {
            "EnableDebugControls": "true",
            "EnableUIDriver": "false",
            "SkipInputLineVisuals": "false",
            "ShowStatusHud": "true",
            # The rows name the wind; the run's own calm switch would answer every wind
            # sample zero, which is how a wind round reads as a calm one.
            "NoWind": "false",
            "WindOverride": "",
            "RecordFlight": "true",
            "FlightLogFile": args.out,
            "SessionTag": args.tag,
            "ThrowScriptFile": args.rows,
            # Each row names its own disc's numbers, so this is only what a row that names
            # none would fly. The roster's rows all name theirs.
            "ScriptFlightNumbers": "",
            "RestartHoleAfterThrowSec": "6",
            "RestartIfThrowStallsSec": "90",
            "MaxFoliageHits": "8",
            "FixDisc": "true",
            # The disc is moved per row, through DiscHarness.Retarget; a name here would
            # fight the rows.
            "FixDiscMold": "",
            "TestFlightEngine": "true",
            "MeasurementAutoRun": "true",
            "AutoRunCourseCard": CARD,
            "AutoRunCardIndex": "-1",
            "AutoRunLayoutCard": LAYOUT,
            "AutoRunStepSec": "1.2",
            "AutoRunThrowAfterSec": "4",
            "AutoRunLogButtons": "true",
            "DrivingRangeOnHole": "false",
            "RangeWorldProbe": "false",
            "DiscListFile": "",
            "AeroProbeFile": args.capture or "",
            "AttitudeProbeFile": "",
            "AttitudeProbeEveryN": "0",
        },
        "Launch": {
            "Enabled": "false",
            # The row's launch angle alone, with the course's own tilt dropped: every throw
            # of the round leaves at its row's degrees above level.
            "LaunchAngleMode": "Replace",
            "KeepCourseLaunchAngle": "false",
        },
        "TechDisc": {
            "TunedFlightFile": args.tuning,
            "FlightEngine": args.engine,
            "ForceDisableWind": "false",
            "SimulatedFlight": "false",
            "TunedFlight": "true" if args.engine in ("tuned", "TunedBaseGameEngine") else "false",
            "SimulatedFlightWind": "true",
            "FlightWaitSec": "20",
            "AlwaysUseSelectedEngine": "false",
            "PuttingUsesSelectedEngine": "false",
            "DrivingRangeCourse": "true",
            "DrivingRangeLayout": "",
            "DrivingRangeBaseLayout": "",
        },
    }

    lines = open(NORMAL, encoding="utf-8").read().splitlines()
    out, section, seen = [], None, set()

    def flush():
        if section in set_keys:
            for k, v in set_keys[section].items():
                if (section, k) not in seen:
                    out.append("")
                    out.append("# Added by tools\\acceptance\\run-discs.py for %s." % args.tag)
                    out.append("%s = %s" % (k, v))
                    seen.add((section, k))

    for line in lines:
        s = line.strip()
        if s.startswith("[") and s.endswith("]"):
            flush()
            section = s[1:-1]
            out.append(line)
            continue
        if "=" in s and not s.startswith("#") and section in set_keys:
            key = s.split("=", 1)[0].strip()
            if key in set_keys[section]:
                out.append("%s = %s" % (key, set_keys[section][key]))
                seen.add((section, key))
                continue
        out.append(line)
    flush()

    path = os.path.join(CFGD, args.tag + ".cfg")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(out) + "\n")
    missing = [(sec, k) for sec in set_keys for k in set_keys[sec] if (sec, k) not in seen]
    if missing:
        log("NOT SET (no such key in normal-play.cfg): %s" % (missing,))
    log("wrote %s: %d keys set" % (path, len(seen)))
    return path


def stage(args):
    if not os.path.exists(DLL):
        raise SystemExit("no built plugin at %s - run tools\\build-deploy-il2cpp.ps1 first" % DLL)
    if not os.path.exists(EXE):
        raise SystemExit("no game at %s" % EXE)
    os.makedirs(PLUGIN_DIR, exist_ok=True)
    subprocess.call(["taskkill", "/F", "/IM", "Disc Golf Masters.exe"],
                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(2)
    shutil.copy(DLL, PLUGIN_DIR)
    shutil.copy(args.tuning, PLUGIN_DIR)
    log("staged plugin and %s into %s" % (os.path.basename(args.tuning), PLUGIN_DIR))


def launch(args, cfg_path):
    os.makedirs(SCRATCH, exist_ok=True)
    stage(args)
    shutil.copy(cfg_path, CFG_FILE)
    log("staged %s as %s" % (cfg_path, CFG_FILE))
    if args.capture and os.path.exists(args.capture):
        # The probe appends one block per mold, so a round that reuses a capture file would
        # put two blocks on one disc's angle axis. A re-run says so rather than mixing them.
        log("NOTE: capture %s already holds blocks; the probe appends, so move it aside "
            "before a re-run of the same discs." % args.capture)
    if os.path.exists(args.out):
        os.remove(args.out)
    if os.path.exists(LOG):
        os.replace(LOG, LOG + ".previous")
    player_log = os.path.join(SCRATCH, args.tag + "-player.log")
    subprocess.check_call(
        ["powershell", "-NoProfile", "-Command",
         "Start-Process -FilePath '%s\\Disc Golf Masters.exe' -ArgumentList '-logFile','%s'"
         % (GAME, player_log)])
    state = {"tag": args.tag, "rows": args.rows, "out": args.out,
             "capture": args.capture or "", "engine": args.engine,
             "started": time.strftime("%Y-%m-%d %H:%M:%S"), "log": LOG,
             "playerLog": player_log}
    with open(os.path.join(SCRATCH, args.tag + ".json"), "w", encoding="utf-8") as f:
        json.dump(state, f, indent=2)
    total = count_rows(args.rows)
    log("launched %s: %d rows to throw, telemetry to %s" % (args.tag, total, args.out))
    log("boot is ~100 s on this machine and a throw about 30 s, so %d rows are about %d minutes"
        % (total, 2 + int(total * 30 / 60)))


def count_rows(path):
    n = 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            s = line.strip()
            if not s or s.startswith("#"):
                continue
            if s.lower().startswith("seq,") or s.split(",")[0] == "seq":
                continue
            n += 1
    return n


def count_telemetry(path):
    if not os.path.exists(path):
        return 0
    with open(path, encoding="utf-8") as f:
        return max(0, sum(1 for _ in f) - 1)


def read_log():
    if not os.path.exists(LOG):
        return ""
    with open(LOG, encoding="utf-8", errors="replace") as f:
        return f.read()


def watch(args):
    text = read_log()
    total = count_rows(args.rows) if os.path.exists(args.rows) else 0
    got = count_telemetry(args.out)
    thrown = text.count("measurement script: row")
    field = "field built" in text
    done = "auto-run: done" in text
    stopped = "auto-run: stopped" in text
    log("%s: telemetry rows %d of %d, script rows asked %d, field %s, %s"
        % (args.tag, got, total, thrown, "built" if field else "not yet",
           "DONE" if done else "stopped" if stopped else "running"))
    for line in text.splitlines():
        if "auto-run: done" in line or "auto-run: stopped" in line:
            log("  " + line.strip())
    for line in text.splitlines():
        if "the tee is ready" in line and "nothing to throw" in line:
            log("  " + line.strip())
    if "EXCEPTION" in text or "Error initializing" in text:
        log("  the log holds an exception line; read " + LOG)
        return 1
    if done:
        # A row whose throw never ended is reported by the watchdog; say which rows are missing
        # rather than leaving a short file to be read as a clean round.
        if got < total:
            log("  %d row(s) did not land: read the watchdog lines in %s" % (total - got, LOG))
        return 0
    if stopped:
        return 1
    return 2


def kill(args):
    subprocess.call(["taskkill", "/F", "/IM", "Disc Golf Masters.exe"],
                    stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    shutil.copy(NORMAL, CFG_FILE)
    log("stopped the game and put %s back to normal play" % CFG_FILE)
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--tag", required=True, help="the round's name; its cfg is cfg/<tag>.cfg")
    ap.add_argument("--rows", default=os.path.join(TOOLS, "roster", "rows-acc.csv"),
                    help="the throw-script file the round throws")
    ap.add_argument("--out", default=None, help="where the telemetry rows go")
    ap.add_argument("--engine", default="tuned",
                    help="the flight engine a row that names none flies")
    ap.add_argument("--tuning", default=TUNED, help="the tuned-flight.cfg the tuned engine reads")
    ap.add_argument("--capture", default="", help="append each thrown disc's curve blocks here")
    ap.add_argument("--launch", action="store_true")
    ap.add_argument("--watch", action="store_true")
    ap.add_argument("--kill", action="store_true")
    args = ap.parse_args()
    if not args.out:
        args.out = os.path.join(REPO, "analysis", "flight-comparison", "data",
                                 "acc-%s.csv" % args.tag)
    # The game's own working directory is _sandbox\game-full, so a relative path in the cfg is
    # read from there and the run finds no rows - which the auto-run reports as a file that
    # "holds no row 1". Every path the plugin reads is made absolute here, not in the cfg.
    args.rows = os.path.abspath(args.rows)
    args.out = os.path.abspath(args.out)
    args.tuning = os.path.abspath(args.tuning)
    args.capture = os.path.abspath(args.capture) if args.capture else ""
    os.makedirs(CFGD, exist_ok=True)
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    if args.launch:
        launch(args, cfg_for(args))
        return 0
    if args.kill:
        return kill(args)
    return watch(args)

if __name__ == "__main__":
    sys.exit(main())
