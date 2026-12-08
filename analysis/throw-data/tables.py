# tables.py - the throw-data sweep as the tables the task asked for.
#
#   python _sandbox/throw-data/tables.py [sweep.csv]
#
# Grouped by wind condition first - one table per wind - each row a disc, and the columns grouped
# by flight engine: distance, side-to-side travel, apex height. The numbers come straight from the
# telemetry rows the plugin wrote; nothing here is computed except feet off metres.
import csv
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'sweep.csv')

WINDS = [('W0', 'No wind'), ('W1', 'Left to right, 7 mph'), ('W2', 'Right to left, 7 mph')]
DISCS = ['CAP', 'EXP', 'PUR']
DISC_NAME = {'CAP': 'Captain', 'EXP': 'Explorer', 'PUR': 'Pure'}
ENGINES = [('TECH', 'Tech disc with wind'), ('BASE', 'Base'), ('TUNE', 'Tuned')]

M_PER_FT = 0.3048


def m(v):
    return float(v)


def main():
    rows = list(csv.DictReader(open(SRC, newline='', encoding='utf-8-sig')))
    by = {}
    for r in rows:
        parts = r['row_id'].split('-')
        if len(parts) != 3:
            continue
        by[(parts[0], parts[1], parts[2])] = r

    print('rows read: %d, clean: %d' % (len(rows), sum(1 for r in rows if r['clean'] == '1')))
    missing = [(w, d, e) for (w, _) in WINDS for d in DISCS for (e, _) in ENGINES
               if (w, d, e) not in by]
    if missing:
        print('MISSING ROWS: %s' % ', '.join('%s-%s-%s' % t for t in missing))

    for wkey, wname in WINDS:
        print()
        print('### %s' % wname)
        print()
        head = ['Disc']
        for _, ename in ENGINES:
            head += [ename + ': distance', ename + ': side to side', ename + ': apex']
        print('| ' + ' | '.join(head) + ' |')
        print('|' + '---|' * len(head))
        for d in DISCS:
            cells = [DISC_NAME[d]]
            for e, _ in ENGINES:
                r = by.get((wkey, d, e))
                if r is None:
                    cells += ['-', '-', '-']
                    continue
                dist = m(r['game_distance'])
                side = m(r['final_right'])
                apex = m(r['apex_above_ground'])
                cells += [
                    '%.1f m (%.0f ft)' % (dist, dist / M_PER_FT),
                    '%+.1f m (%s %.0f ft)' % (side, 'right' if side >= 0 else 'left', abs(side) / M_PER_FT),
                    '%.1f m (%.0f ft)' % (apex, apex / M_PER_FT),
                ]
            print('| ' + ' | '.join(cells) + ' |')

    print()
    print('Every row, as the telemetry wrote it:')
    print()
    print('| row | mode | engine | disc | distance | carry | roll | side | apex above ground | apex above release | first touch | flight s |')
    print('|---|---|---|---|---|---|---|---|---|---|---|---|')
    for r in rows:
        print('| %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s | %s |' % (
            r['row_id'], r['mode'], r['engine'], r['disc'], r['game_distance'], r['final_carry'],
            r['roll'], r['final_right'], r['apex_above_ground'], r['apex_above_release'],
            r['touch_carry'], r['duration']))


main()
