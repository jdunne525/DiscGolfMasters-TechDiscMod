# Write the config this throw-data sweep runs under, from tools\normal-play.cfg.
#
#   python _sandbox/throw-data/make-cfg.py
#
# normal-play.cfg is the file the game ships back to: every harness switch off, nothing armed.
# The sweep is that file with one run armed - the auto-run that walks the menus, the rows it
# throws, the winds the rows name, the telemetry file they land in, and the three engine switches
# left to the rows. Keys BepInEx has not written yet are added to their section, because Bind()
# writes a default only when the key is absent and the sweep must not depend on what a previous
# session left in the file.
import io
import os

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(REPO, 'tools', 'normal-play.cfg')
OUTDIR = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(OUTDIR, 'run.cfg')

SET = {
    'Debug': {
        'EnableDebugControls': 'true',
        'EnableUIDriver': 'false',
        'SkipInputLineVisuals': 'false',
        'ShowStatusHud': 'true',
        # The rows name the wind; the run's own calm switch would answer every wind sample zero.
        'NoWind': 'false',
        'WindOverride': '',
        'RecordFlight': 'true',
        'FlightLogFile': os.path.join(OUTDIR, 'sweep.csv'),
        'SessionTag': 'throw-data',
        'ThrowScriptFile': os.path.join(OUTDIR, 'rows.csv'),
        'ScriptFlightNumbers': '13/5/-2/175',
        'RestartHoleAfterThrowSec': '6',
        'RestartIfThrowStallsSec': '90',
        'MaxFoliageHits': '8',
        'FixDisc': 'true',
        'FixDiscMold': 'Captain',
        # The engine a row selects flies that row's throw, however the disc was released.
        'TestFlightEngine': 'true',
        # The range is reached by playing its card, which is the way it is meant to be reached;
        # DrivingRangeOnHole is the version that flattens somebody else's hole instead.
        'DrivingRangeOnHole': 'false',
        'RangeWorldProbe': 'false',
        'MeasurementAutoRun': 'true',
        'AutoRunCourseCard': 'Driving Range',
        'AutoRunCardIndex': '-1',
        'AutoRunLayoutCard': 'Calm',
        'AutoRunStepSec': '1.2',
        'AutoRunThrowAfterSec': '4',
        'AutoRunLogButtons': 'true',
    },
    'Launch': {
        'Enabled': 'false',
        # The row's launch angle alone, with the course's own tilt dropped: every throw of the
        # sweep leaves at 5 degrees above level, whatever the borrowed tee was aimed at.
        'LaunchAngleMode': 'Replace',
        'KeepCourseLaunchAngle': 'false',
    },
    'TechDisc': {
        # Where the tuning the Tuned engine applies is read from. The sandbox game's plugin folder
        # holds no tuned-flight.cfg of its own, and a Tuned row that found none would silently fly
        # the base engine.
        'TunedFlightFile': r'G:\work\git\DiscGolfMasters_TechDiscMod\analysis\tuned-physics\tuned-flight.cfg',
        'FlightEngine': 'BaseGameEngine',
        'ForceDisableWind': 'false',
        'SimulatedFlight': 'false',
        'TunedFlight': 'false',
        'SimulatedFlightWind': 'true',
        # How long a Tech Disc row's release waits for its flight path. The default 4 s is a person
        # at a keyboard's patience; this build's answers arrive 5 to 10 s after the request, and a
        # wait that runs out releases the disc before its path exists - the log says "the path did
        # not arrive in time; the game's own physics flies this disc", and the row is a base-engine
        # throw wearing a Tech Disc label. 20 s is the answer plus room for a slow one.
        'FlightWaitSec': '20',
        'AlwaysUseSelectedEngine': 'false',
        'PuttingUsesSelectedEngine': 'false',
        'DrivingRangeCourse': 'true',
        'DrivingRangeLayout': '',
        'DrivingRangeBaseLayout': '',
    },
}

lines = open(SRC, encoding='utf-8').read().splitlines()
out = []
section = None
seen = set()

for line in lines:
    stripped = line.strip()
    if stripped.startswith('[') and stripped.endswith(']'):
        # Flush the section that is ending: add the keys it does not hold yet.
        if section in SET:
            for k, v in SET[section].items():
                if (section, k) not in seen:
                    out.append('')
                    out.append('# Added by _sandbox\\throw-data\\make-cfg.py for this run.')
                    out.append('%s = %s' % (k, v))
                    seen.add((section, k))
        section = stripped[1:-1]
        out.append(line)
        continue

    if '=' in stripped and not stripped.startswith('#') and section in SET:
        key = stripped.split('=', 1)[0].strip()
        if key in SET[section]:
            out.append('%s = %s' % (key, SET[section][key]))
            seen.add((section, key))
            continue

    out.append(line)

if section in SET:
    for k, v in SET[section].items():
        if (section, k) not in seen:
            out.append('')
            out.append('# Added by _sandbox\\throw-data\\make-cfg.py for this run.')
            out.append('%s = %s' % (k, v))
            seen.add((section, k))

open(OUT, 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
missing = [(s, k) for s in SET for k in SET[s] if (s, k) not in seen]
print('wrote %s: %d keys set, %d lines' % (OUT, len(seen), len(out)))
if missing:
    print('NOT SET:', missing)
