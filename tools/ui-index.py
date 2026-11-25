#!/usr/bin/env python
# ui-index.py <LogOutput.log> <needle>  -> prints the pointer index of the first
# button in the LAST dump whose line contains <needle>, or -1.
import re, sys

path, needle = sys.argv[1], sys.argv[2]
lines = open(path, encoding='utf-8', errors='replace').read().splitlines()
start = max(i for i, l in enumerate(lines) if re.search(r"': \d+ buttons", l))
for l in lines[start:]:
    m = re.search(r"button\[(\d+)\]\s+(.*)", l)
    if m and needle in l:
        print(m.group(1))
        sys.exit(0)
print(-1)
