#!/usr/bin/env bash
# The Linux part of the CI, outside GitHub Actions (docs/ci.md): what
# Linux can do for a Windows app – restore (locked), a Release build of every
# project (EnableWindowsTargeting), the .NET unit tests and the box API shim's
# Node tests. The Windows part (publish, end-to-end tests, installer) is
# build/ci.ps1 on the Windows build machine.
#
#   build/ci.sh                  everything, the log in ci-logs/ci-<time>.log
#   build/ci.sh --log FILE       the log there
#
# Same interface as the iptvos repository's local CI (scripts/ci/run.sh
# starts it): one line per step, then "PASSED in <n>s: ..." or
# "FAILED in <n>s: ..."; exit code 0 = all passed, 1 = a step failed,
# 2 = wrong usage. Needs the .NET SDK of global.json (dotnet on PATH, or in
# $DOTNET_ROOT or ~/.dotnet) and Node.js 20 or newer. A missing tool fails its
# step, nothing is skipped silently.
set -uo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT" || exit 2
LOG=""
while [ $# -gt 0 ]; do
  case "$1" in
    --log) [ $# -ge 2 ] || { echo "usage: build/ci.sh [--log FILE]" >&2; exit 2; }; LOG="$2"; shift 2 ;;
    *) echo "usage: build/ci.sh [--log FILE]" >&2; exit 2 ;;
  esac
done
[ -n "$LOG" ] || { mkdir -p ci-logs; LOG="ci-logs/ci-$(date +%Y%m%d-%H%M%S).log"; }
mkdir -p "$(dirname "$LOG")"; : > "$LOG"
LOG="$(cd "$(dirname "$LOG")" && pwd)/$(basename "$LOG")"

for d in "${DOTNET_ROOT:-}" "$HOME/.dotnet" "$(getent passwd "$(id -un)" | cut -d: -f6)/.dotnet"; do
  command -v dotnet >/dev/null && break
  [ -n "$d" ] && [ -x "$d/dotnet" ] && { PATH="$d:$PATH"; export DOTNET_ROOT="$d"; break; }
done
export PATH
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
# Directory.Build.props: a CI build (deterministic paths, locked restore)
export IPTVOS_CI=true

TMP="$(mktemp -d "${TMPDIR:-/tmp}/stb-ci.XXXXXX")"
trap 'rm -rf "$TMP"' EXIT
trap 'exit 130' INT TERM

START=$(date +%s)
PASSED="" FAILED=""
# step NAME COMMAND...: runs it after the steps before it passed; one line on
# stdout, its output into the log (and its last lines on stdout when it failed)
step() {
  local name="$1"; shift
  if [ -n "$FAILED" ]; then
    printf 'skip  %-10s the steps above failed\n' "$name" | tee -a "$LOG"
    return 0
  fi
  local t0=$SECONDS
  ( "$@" ) > "$TMP/out" 2>&1
  local rc=$? secs=$((SECONDS - t0))
  { echo "===== $name (exit $rc, ${secs}s)"; cat "$TMP/out"; echo; } >> "$LOG"
  if [ "$rc" = 0 ]; then
    PASSED="$PASSED $name"; printf 'ok    %-10s %4ss\n' "$name" "$secs"
  else
    FAILED="$FAILED $name"; printf 'FAIL  %-10s %4ss\n' "$name" "$secs"
    tail -15 "$TMP/out" | sed 's/^/      | /'
  fi
}
need() { for t in "$@"; do command -v "$t" >/dev/null || { echo "missing tool: $t (docs/ci.md)"; return 1; }; done; }

do_sdk() {
  need dotnet || return 1
  # global.json's SDK must be there (dotnet --version fails otherwise)
  dotnet --version
}
do_restore() { dotnet restore --locked-mode; }
do_build() { dotnet build -c Release --no-restore; }
do_test() { dotnet test -c Release --no-build --logger "trx" --results-directory "$ROOT/TestResults"; }
do_shim() {
  need node || return 1
  node --version
  node --test tests/shim/stb-shim.test.mjs
}

step sdk do_sdk
step restore do_restore
step build do_build
step test do_test
step shim do_shim

secs=$(( $(date +%s) - START ))
if [ -z "$FAILED" ]; then
  echo "PASSED in ${secs}s:$PASSED" | tee -a "$LOG"
  echo "log: $LOG"
  exit 0
fi
echo "FAILED in ${secs}s:$FAILED" | tee -a "$LOG"
echo "log: $LOG"
exit 1
