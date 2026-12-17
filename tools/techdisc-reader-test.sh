#!/bin/bash
# techdisc-reader-test.sh - run the TechDisc reader against a local stub of the API.
#
#   bash tools/techdisc-reader-test.sh
#
# The stub (tools/techdisc-stub.py) serves the documented contract - server time, discs,
# the latest throw, a throw by id, and the long poll with its cursor rules - including the
# cases the API documentation names: a cursor outside the 30-day horizon, a 429 with
# Retry-After, a 204 that must be repeated with the same cursor, a low-speed attempt under
# 10 mph, and a throw whose throwTime sits ahead of server time.
#
# It needs no play token, so it tests everything except the account's own numbers. Run
# tools/techdisc-token.ps1 and then the reader's own commands for those; --raw-out captures
# what the account's API sent, and the stub's --replay serves such a capture back as test
# data, which is how a throw already on an account gets thrown again in the game.
#
# Scratch output goes to _sandbox/techdisc-test/ (not in git).
set -u

REPO="$(cd "$(dirname "$0")/.." && pwd)"
TMP="$REPO/_sandbox/techdisc-test"
PORT=${PORT:-8091}
BASE="http://127.0.0.1:$PORT"
STUB_TOKEN=stub-token
pass=0
fail=0

mkdir -p "$TMP"
rm -f "$TMP"/*.out "$TMP"/stub.log "$TMP"/throws.jsonl "$TMP"/*.tail "$TMP"/*-throws.jsonl \
      "$TMP"/replay-src.json "$TMP"/replay-discs-src.json "$TMP"/replay-both.json \
      "$TMP"/replay-throws.jsonl

reader() {
  dotnet "$REPO/src/TechDiscReader/bin/Release/net8.0/TechDiscReader.dll" "$@"
}

check() {  # check <name> <file> <substring>...
  local name="$1" file="$2"; shift 2
  local ok=1
  for want in "$@"; do
    grep -q -- "$want" "$file" || { ok=0; echo "  missing: $want"; }
  done
  if [ $ok -eq 1 ]; then echo "PASS $name"; pass=$((pass+1)); else echo "FAIL $name"; fail=$((fail+1)); fi
}

check_after() {  # check_after <name> <file> <pattern> <substring>... - the text after the first line matching <pattern>
  local name="$1" file="$2" pat="$3"; shift 3
  awk -v pat="$pat" 'index($0, pat) { on=1; next } on' "$file" > "$file.tail"
  local ok=1
  for want in "$@"; do
    grep -q -- "$want" "$file.tail" || { ok=0; echo "  missing after the match: $want"; }
  done
  if [ $ok -eq 1 ]; then echo "PASS $name"; pass=$((pass+1)); else echo "FAIL $name"; fail=$((fail+1)); fi
}

start_stub() {  # start_stub <port> <args...>
  local port="$1"; shift
  python "$REPO/tools/techdisc-stub.py" --port "$port" "$@" > "$TMP/stub-$port.out" 2>&1 &
  STUBS="$STUBS $!"
  sleep 1
  cat "$TMP/stub-$port.out"
}

echo "== build"
dotnet build "$REPO/src/TechDiscReader/TechDiscReader.csproj" -c Release >/dev/null 2>&1 || { echo "build failed"; exit 1; }

echo "== stub API on $BASE"
STUBS=""
trap 'for p in $STUBS; do kill $p 2>/dev/null; done' EXIT
start_stub "$PORT" --token "$STUB_TOKEN" --wait-sec 2 \
       --inject-after 12 --inject-low-speed-after 15 --inject-skew-after 19 \
       --skew-sec 6 --rate-once --retry-after 2 --refuse-waits 1 --log "$TMP/stub.log"

# the id of the throw the stub seeded 40 days back, for the retrieve-an-old-throw check
OLD_ID=$(grep 'ageDays=40.0' "$TMP/stub-$PORT.out" | sed -n 's/.*id=\([0-9]*\).*/\1/p')
LOW_ID=$(grep 'ageDays=0.0.*low=yes' "$TMP/stub-$PORT.out" | sed -n 's/.*id=\([0-9]*\).*/\1/p')
echo "old throw id=$OLD_ID, low-speed attempt id=$LOW_ID"

echo
echo "== token store (no network)"
reader token > "$TMP/token.out" 2>&1
check "token store reports the game's own data folder" "$TMP/token.out" \
  "LocalLow" "Spinoff Games" "Disc Golf Masters" "TechDiscInput" "play-token.txt" "token:"
# Whether the default file holds a token is the person's business - on the machine that
# installed one it does, and that is not a failure - so the empty case is tested against a
# scratch path that is certainly not there.
reader token --token-file "$TMP/no-such-token.txt" > "$TMP/token-absent.out" 2>&1
check "a token file that is not there reads as no token, and says so" "$TMP/token-absent.out" \
  "token:       no token" "expires:     not readable from the token"

echo
echo "== GET /v2/time: the server clock, and the drift the docs warn about"
reader time --base-url "$BASE" --token "$STUB_TOKEN" > "$TMP/time.out" 2>&1
check "server time read, clock drift reported and not used" "$TMP/time.out" \
  "server time:" "status=ok" "local clock drift vs the server" "reported only - no cursor and no recency check uses the local clock"

echo
echo "== a wrong token is refused, and the reason is said"
reader time --base-url "$BASE" --token "wrong-token" > "$TMP/bad.out" 2>&1
check "401 body parsed as the API sends it" "$TMP/bad.out" "HTTP 401" "Invalid token"

echo
echo "== GET /v2/discs"
reader discs --base-url "$BASE" --token "$STUB_TOKEN" --quiet > "$TMP/discs.out" 2>&1
check "disc presets read, and a preset that cannot be simulated is said so" "$TMP/discs.out" \
  "2 disc preset(s)" "stub-driver" "flightNumbers=12/5/-1/175" "not usable for simulation"
reader discs --raw-out "$TMP/replay-discs-src.json" --base-url "$BASE" --token "$STUB_TOKEN" --quiet \
  > "$TMP/discs-raw.out" 2>&1
check "--raw-out writes the presets as the array a replay serves back" "$TMP/replay-discs-src.json" \
  '"id":"stub-driver"' '"flightNumbers"'

echo
echo "== GET /v2/throws/latest"
reader latest --base-url "$BASE" --token "$STUB_TOKEN" --window-sec 120 > "$TMP/latest.out" 2>&1
check "the four numbers come back, and the newest throw is recent by server time" "$TMP/latest.out" \
  "mph=51.8" "rpm=-1005.2" "hyzer=8.0" "launch=11.0" "nose=1.0" "releaseState=measured" \
  "recent within 120 s of server time = true"

echo
echo "== GET /v2/throws/<id> - an old throw, pulled by id"
reader throw "$OLD_ID" --base-url "$BASE" --token "$STUB_TOKEN" > "$TMP/old.out" 2>&1
check "a 40-day-old throw reads, and is not recent" "$TMP/old.out" \
  "by id:" "mph=48.2" "rpm=-905.4" "hyzer=-6.5" "launch=14.0" "40 d old" \
  "recent within 120 s of server time = false"

echo
echo "== a low-speed attempt reads as an attempt, not a throw"
reader throw "$LOW_ID" --base-url "$BASE" --token "$STUB_TOKEN" > "$TMP/low.out" 2>&1
check "below 10 mph: speed only, no release numbers, called an attempt" "$TMP/low.out" \
  "mph=7.4" "rpm=none" "hyzer=none" "launch=none" "releaseState=none" \
  "low speed attempt: below 10 mph, no complete measurements"

echo
echo "== watch: arm on server time, long-poll, and follow the cursor rules"
echo "   (the stub answers the first wait with 400 as an aged cursor does, the next with 429,"
echo "    a new throw at +12 s, a low-speed attempt at +15 s, and a throw stamped 6 s ahead of"
echo "    server time at +19 s; ~35 s of watching. The inject times are measured from the"
echo "    stub's own start, and the watch does not arm its cursor until the reader commands"
echo "    above have run - about 7 s on this machine - so the first throw must land well after"
echo "    that arming or it sits behind the fresh cursor and is never reported.)"
reader watch --base-url "$BASE" --token "$STUB_TOKEN" --window-sec 120 \
  --max-throws 4 --max-empty-waits 8 --max-repeats 5 --json-out "$TMP/throws.jsonl" \
  > "$TMP/watch.out" 2>&1
sed -e 's/^/  | /' "$TMP/watch.out"
check "armed from the server clock, never from the local one" "$TMP/watch.out" \
  "armed on server time" "local clock is"
check "429 retried after Retry-After with the same cursor" "$TMP/watch.out" \
  "Rate limit exceeded" "keeping the same cursor and retrying in 2 s"
check "204 repeated with the same cursor" "$TMP/watch.out" \
  "wait expired with nothing new (204); repeating the same cursor"
check "a new throw arrives, is read, and is recent on the server clock" "$TMP/watch.out" \
  "NEW THROW" "mph=58.3" "hyzer=10.0" "launch=7.0" "recent within 120 s of server time = true"
check "a low-speed attempt is acknowledged and the cursor still advances" "$TMP/watch.out" \
  "low speed attempt: acknowledged, cursor advanced, listening for another throw"
check "device clock skew is handled the way the docs say" "$TMP/watch.out" \
  "throwTime is ahead of server time (device clock skew)" \
  "the cursor is re-armed from GET /v2/time rather than built from it"
check "the future cursor that follows it is refused and re-armed" "$TMP/watch.out" \
  "cursor refused (400" "re-arming from GET /v2/time"
check "a throw already handled is skipped by id" "$TMP/watch.out" \
  "already handled this session; skipped (deduplicated by id)"
check "the skewed throw stops coming back once the server's clock passes its stamp" "$TMP/watch.out" \
  "holding" "for the server's clock to pass its timestamp, then re-arming"
check_after "nothing new arrives after that hold: the skewed throw no longer masks the wait" "$TMP/watch.out" \
  "for the server's clock to pass its timestamp" \
  "wait expired with nothing new (204)" "stopping after 8 empty waits"
n=$(grep -c "NEW THROW" "$TMP/watch.out" 2>/dev/null || echo 0)
if [ "$n" = "3" ]; then echo "PASS each throw reported once (three NEW THROW lines)"; pass=$((pass+1));
else echo "FAIL each throw reported once: found $n NEW THROW lines, wanted 3"; fail=$((fail+1)); fi

echo
echo "== the throw log the reader leaves with the game data"
check "three throws recorded as JSON lines" "$TMP/throws.jsonl" \
  '"speedMph":58.3' '"speedMph":6.8' '"receivedAtServerMs"' '"recent":true'
n=$(grep -c . "$TMP/throws.jsonl" 2>/dev/null || echo 0)
echo "  lines: $n"

echo
echo "== replay: a throw captured with --raw-out, served back as test data"
echo "   (the API hands a client no list and the game reads no history, so this is how a"
echo "    throw already on an account gets thrown again: capture it, replay it restamped)"
reader throw "$OLD_ID" --raw-out "$TMP/replay-src.json" --base-url "$BASE" --token "$STUB_TOKEN" \
       --quiet > "$TMP/replay-src.out" 2>&1
check "--raw-out names the file it wrote" "$TMP/replay-src.out" "raw json:"
check "the captured record is the API's own bytes, numbers unrounded" "$TMP/replay-src.json" \
  "\"id\":\"$OLD_ID\"" '"spinRpm":-905.4' '"launchAngle":14.0'
python - "$TMP" <<'PY'
import json, sys
tmp = sys.argv[1]
throw = json.load(open(tmp + "/replay-src.json", encoding="utf-8"))
discs = json.load(open(tmp + "/replay-discs-src.json", encoding="utf-8"))
json.dump({"throw": throw, "discs": discs}, open(tmp + "/replay-both.json", "w", encoding="utf-8"))
PY
start_stub 8093 --token "$STUB_TOKEN" --wait-sec 1 --replay "$TMP/replay-both.json" \
       --replay-after 3 --log "$TMP/stub-8093.log"
check "the replay file is read: its throw and its presets are named" "$TMP/stub-8093.out" \
  "replay id=$OLD_ID" "speed=48.2" "restamped to server time at +3.0 s" "2 replay disc presets"
reader watch --base-url "http://127.0.0.1:8093" --token "$STUB_TOKEN" --window-sec 120 \
  --max-throws 1 --max-empty-waits 4 --quiet --json-out "$TMP/replay-throws.jsonl" \
  > "$TMP/replay-watch.out" 2>&1
sed -e 's/^/  | /' "$TMP/replay-watch.out"
check "the captured throw arrives as a throw made now, with its own numbers" "$TMP/replay-watch.out" \
  "NEW THROW" "mph=48.2" "rpm=-905.4" "hyzer=-6.5" "launch=14.0" \
  "recent within 120 s of server time = true"
check "the id it replays is kept, so the log names the same throw the account's app shows" "$TMP/replay-throws.jsonl" \
  "\"id\":\"$OLD_ID\"" '"speedMph":48.2'
start_stub 8094 --token "$STUB_TOKEN" --wait-sec 1 --replay "$TMP/replay-src.json"
check "with no --replay-after the throw is served at its own throwTime, as history" "$TMP/stub-8094.out" \
  "replay id=$OLD_ID" "served at its own throwTime"
# the wrapper a throw log puts around a record (receivedAtServerMs / ageSec / recent) is not
# part of the throw, so a log file replays as the throw inside it
start_stub 8095 --token "$STUB_TOKEN" --wait-sec 1 --replay "$TMP/throws.jsonl"
check "a throw-log jsonl line replays as the throw it wraps" "$TMP/stub-8095.out" "replay id="

echo
echo "== a device clock hours ahead: the bounded recovery, not a request storm"
echo "   (this stub's skew throw is stamped 600 s ahead, so no cursor the API accepts"
echo "    can get past it; the watch holds a capped 2 s twice and then stops)"
start_stub 8092 --token "$STUB_TOKEN" --wait-sec 1 \
       --inject-skew-after 2 --skew-sec 600 --log "$TMP/stub-8092.log"
reader watch --base-url "http://127.0.0.1:8092" --token "$STUB_TOKEN" --window-sec 120 \
  --max-throws 5 --max-empty-waits 20 --max-repeats 2 --max-skew-wait 2 \
  --json-out "$TMP/skew-throws.jsonl" \
  > "$TMP/skew.out" 2>&1
sed -e 's/^/  | /' "$TMP/skew.out"
check "the skewed throw is read once, as not recent" "$TMP/skew.out" \
  "NEW THROW" "ahead of server time (device clock skew, past the 2 s tolerance)" \
  "recent within 120 s of server time = false"
check "the hold is capped, so a clock hours ahead does not park the session" "$TMP/skew.out" \
  "holding 2 s for the server's clock to pass its timestamp"
check "the watch stops on repeats rather than hammering the account budget" "$TMP/skew.out" \
  "in a row were already handled; stopping the watch"
n=$(grep -c . "$TMP/stub-8092.log" 2>/dev/null || echo 0)
echo "  requests to that stub: $n (one arm, one arrival, and the recovery re-arms)"

echo
echo "== what the API says, live, without a token"
reader time --anonymous > "$TMP/live.out" 2>&1
check "https://api.techdisc.com/v2/time answers, and wants a real token" "$TMP/live.out" \
  "https://api.techdisc.com" "HTTP 401" "auth token missing"

echo
echo "== $pass passed, $fail failed"
for p in $STUBS; do kill $p 2>/dev/null; done
exit $fail
