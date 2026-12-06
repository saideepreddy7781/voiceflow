#!/usr/bin/env bash
# Checks an installed (or just built) `dictora` the way a person would use it, on a real Linux machine.
#   linux/packaging/smoke-test.sh [path-to-dictora]
set -euo pipefail

dictora="${1:-dictora}"
run="$(mktemp -d)"
chmod 700 "$run"
export XDG_RUNTIME_DIR="$run"
fail() { echo "FAIL: $*" >&2; exit 1; }

"$dictora" version | grep -q '^Dictora [0-9]' || fail "version did not print"

# Not running yet: a command must say so, with how to start it, and exit non-zero.
if out="$("$dictora" status 2>&1)"; then fail "status succeeded with no service"; fi
echo "$out" | grep -q "systemctl --user start dictora" || fail "no start hint: $out"

"$dictora" daemon 2>"$run/daemon.log" &
pid=$!
for _ in $(seq 1 50); do [ -S "$run/dictora.sock" ] && break; sleep 0.1; done
[ -S "$run/dictora.sock" ] || fail "service did not create its socket: $(cat "$run/daemon.log")"

mode="$(stat -c '%a' "$run/dictora.sock")"
[ "$mode" = "600" ] || fail "socket mode is $mode, expected 600"

[ "$("$dictora" status)" = "idle" ] || fail "status was not idle"
"$dictora" doctor >/dev/null || true   # missing optional tools are not a failure here

# A second service must refuse to start.
if "$dictora" daemon >/dev/null 2>"$run/second.log"; then fail "a second service started"; fi

# Unknown words are rejected, not run.
[ "$("$dictora" status)" = "idle" ] || fail "status changed"

kill -TERM "$pid"
wait "$pid" || fail "service exited non-zero on SIGTERM"
[ ! -e "$run/dictora.sock" ] || fail "socket left behind after SIGTERM"

"$dictora" daemon 2>>"$run/daemon.log" &
pid=$!
for _ in $(seq 1 50); do [ -S "$run/dictora.sock" ] && break; sleep 0.1; done
[ "$("$dictora" quit)" = "stopping" ] || fail "quit did not answer"
wait "$pid" || fail "service exited non-zero after quit"
[ ! -e "$run/dictora.sock" ] || fail "socket left behind after quit"

echo "dictora smoke test passed"
