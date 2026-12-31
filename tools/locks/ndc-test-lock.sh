#!/usr/bin/env bash
# Machine-wide locks, held by Theseus. This script is the client for anything that
# runs as a command: container-backed test suites, compose builds and whole-solution builds. Theseus holds
# each command for the resources it needs (SQL test containers, a build slot, its source tree, a compose
# project), worked out from the command itself, so two commands that need different things run at once.
# Sessions that hold resources across many commands (the dev stack, llama, a compose project) use the
# lock_acquire / lock_release tools on the Theseus MCP server instead.
#
# Source of truth: C:\dev\git\Theseus\tools\locks\ndc-test-lock.sh, installed to ~/.claude/bin by the
# Theseus installer. Edit it there, not in ~/.claude/bin.
#
# Theseus records every run: its card, commit, command, exit code, and the tests run and failed as the runner's own
# result file gives them. "dotnet test" gets a result file by itself; for another runner name it with --results.
#
# Usage:
#   ndc-test-lock.sh run "<who>" "<label>" [--scope <r>[=<n>],...] [--lock <name>] [--again] [--no-lock]
#                        [--results <file>] [--scenario <name>] [--replaces <run>] -- <command...>
#       Take what the command needs, run it, release when it exits however it exits. Refuses at once if
#       that is busy, unless NDC_TEST_LOCK_WAIT=<seconds> lets it queue that long. --scope adds resources
#       to what the command needs (never fewer); --lock asks for a predefined scope (tests, dev-stack,
#       llama); --again runs a command already running on the same commit for the same card, on purpose.
#       --no-lock takes no lock and is there so the run is recorded; it is refused for a command that needs
#       something shared. --results names a trx or JUnit XML file the command writes. --scenario, for a Tests
#       or verifier card, names the hidden scenario the command decides: exit 0 means it passed.
#       --replaces names a recorded run whose command was wrong, which this one stands in the place of.
#   ndc-test-lock.sh wait "<who>" "<label>" [--scope ...] [--lock <name>] [--wait <seconds>] [-- <command...>]
#       Queue until granted, then print a token. Give the command you will run so Theseus can hold just
#       what it needs; without it, or a scope, the wait is for the old tests lock. Waiting is separate
#       from running, so a long wait does not eat the time limit of the background task that runs it.
#       From a session Theseus launched it queues instead, as "queue" does, and exits 1 unless granted at once.
#   ndc-test-lock.sh queue "<who>" "<label>" [--scope ...] [--lock <name>] -- <command...>
#       For a session Theseus launched: join the queue and return at once with a token. No process waits:
#       Theseus keeps the place for as long as the session lives, and tells the session with its next turn
#       when it is granted, waking it if it is idle. Then start "run --token" within 10 minutes.
#   ndc-test-lock.sh run --token <token> -- <command...>
#       Run a command under a grant from "wait" (start it within 2 minutes) or "queue" (within 10 minutes).
#   ndc-test-lock.sh steps "<who>" "<label>" -- <command...> ::: <command...> ::: <command...>
#       Run commands in order, each held only for what it needs and released after it; later steps keep
#       the sequence's place in the queue. A failing step stops the sequence with its exit code. Run a
#       build, its unit suites and its container suites as separate steps.
#   ndc-test-lock.sh status
#   ndc-test-lock.sh release <token>
#       Let go of a lock, or leave its queue. The token is printed as soon as a request is queued.
#   ndc-test-lock.sh leave "<who>" "<label>" [--lock <name>]
#       Leave a queue without the token, from the directory you queued from. Never releases a held lock.
#
# Exit codes: 0 success (or the command's own code under "run"), 1 not granted within the wait,
# 2 usage, 3 not Git Bash, 4 the ticket ended (cancelled by the owner, dropped, or released), 5 the grant
# lapsed before "run --token" took it up.

set -u

case "$(uname -s)" in
  MINGW*|MSYS*) ;;
  *)
    echo "REFUSED: ndc-test-lock.sh must run under Git Bash, not $(uname -s)." >&2
    echo "From PowerShell use: & \"C:\Program Files\Git\bin\bash.exe\" \"\$HOME/.claude/bin/ndc-test-lock.sh\" ..." >&2
    exit 3
    ;;
esac

URL="${THESEUS_LOCKS_URL:-http://localhost:47813/locks}"
POLL_SECONDS=10
RESPONSE=""

json() {
  node -e 'process.stdout.write(JSON.stringify(Object.fromEntries(process.argv.slice(1).map(a => { const i = a.indexOf("="); return [a.slice(0, i), a.slice(i + 1)]; }).filter(([, v]) => v !== ""))))' "$@" 2>/dev/null
}

field() {
  printf '%s' "$RESPONSE" | node -e 'let s = ""; process.stdin.on("data", c => s += c).on("end", () => { try { const v = JSON.parse(s)[process.argv[1]]; process.stdout.write(v == null ? "" : String(v)); } catch { } })' "$1" 2>/dev/null
}

call() {
  local verb="$1" body="$2" code
  RESPONSE=$(curl -s -m 10 -o - -w '\n%{http_code}' -X POST -H 'Content-Type: application/json' --data-binary "$body" "$URL/$verb" 2>/dev/null)
  code="${RESPONSE##*$'\n'}"
  RESPONSE="${RESPONSE%$'\n'*}"
  case "$code" in
    200|400) [ "$(field status)" != "" ] ;;
    403) echo "REFUSED by Theseus: $(field detail)" >&2; return 1 ;;
    *) return 1 ;;
  esac
}

stray_container_report() {
  local rows
  rows=$(timeout 10 docker ps --filter "label=org.testcontainers" --format '{{.Names}} ({{.Image}}, {{.Status}})' 2>/dev/null)
  if [ -n "$rows" ]; then
    echo "NOTE: Testcontainers containers are already running on this host:"
    echo "$rows" | sed 's/^/  /'
  fi
}

# What Theseus's status file says about why it is not answering: closed at a time, stopped
# unexpectedly, or never started. Theseus writes it on start and on a clean exit; a process that has
# gone without writing "stopped" crashed. Empty when the file says nothing useful.
theseus_down_reason() {
  local file="${LOCALAPPDATA:-$HOME/AppData/Local}/Theseus/status.json"
  [ -f "$file" ] || { echo "it has not been started on this machine"; return; }
  local stopped started pid
  stopped=$(sed -n 's/.*"stoppedUtc": *"\([^"]*\)".*/\1/p' "$file" | head -1)
  started=$(sed -n 's/.*"startedUtc": *"\([^"]*\)".*/\1/p' "$file" | head -1)
  pid=$(sed -n 's/.*"processId": *\([0-9]*\).*/\1/p' "$file" | head -1)
  if [ -n "$stopped" ]; then
    echo "it was closed at ${stopped:11:5} UTC"
  elif [ -n "$pid" ] && ! tasklist //FI "PID eq $pid" 2>/dev/null | grep -qi theseus; then
    echo "it stopped unexpectedly, having started at ${started:11:5} UTC"
  fi
}

# Calls Theseus, waiting for it while it is not running, for at most the seconds left in the budget.
call_waiting() {
  local verb="$1" body="$2" budget="$3" announced=0 reason=""
  while ! call "$verb" "$body"; do
    if [ "$budget" -le 0 ]; then
      echo "THESEUS NOT REACHABLE at $URL - it holds the machine's locks, so nothing can be granted until it is running." >&2
      echo "Tell the user; do not run the command without the lock." >&2
      return 1
    fi
    if [ "$announced" -eq 0 ]; then
      reason=$(theseus_down_reason)
      echo "Theseus is not running${reason:+ ($reason)}, so the lock cannot be granted. Waiting for it - tell the user." >&2
      announced=1
    fi
    sleep 15
    budget=$((budget - 15))
  done
  WAIT_LEFT="$budget"
}

# A run started by the old directory-based script before the switch to Theseus still holds this, and
# overlapping it is the failure the lock exists to prevent. Nothing creates it any more.
LEGACY_LOCK_DIR="${NDC_TEST_LOCK_DIR:-/c/tmp/ndc-test.lock}"

legacy_holder_alive() {
  local pid
  [ -d "$LEGACY_LOCK_DIR" ] || return 1
  pid=$(sed -n 's/^pid: *//p' "$LEGACY_LOCK_DIR/holder" 2>/dev/null)
  if [ -n "$pid" ] && kill -0 "$pid" 2>/dev/null; then
    return 0
  fi
  rm -rf "$LEGACY_LOCK_DIR" 2>/dev/null
  return 1
}

wait_for_legacy_holder() {
  local budget="$1"
  while legacy_holder_alive; do
    if [ "$budget" -le 0 ]; then
      echo "LOCK BUSY - a run started before the switch to Theseus still holds the old lock:" >&2
      sed 's/^/  /' "$LEGACY_LOCK_DIR/holder" >&2
      return 1
    fi
    sleep "$POLL_SECONDS"
    budget=$((budget - POLL_SECONDS))
  done
}

# Theseus hands a ticket's token only to the request that created it: asking again with the same names keeps the place
# but returns no token, because the names are public. So a wait run again finds its token here, kept from the first ask.
token_file() {
  local folder="${THESEUS_LOCK_TOKENS_DIR:-${LOCALAPPDATA:-$HOME/AppData/Local}/Theseus/lock-tokens}"
  mkdir -p "$folder" 2>/dev/null
  printf '%s/%s' "$folder" "$(printf '%s' "$1" | sha1sum | cut -c1-40)"
}

# Queues for a lock until granted or the budget runs out. Leaves TOKEN set either way.
queue() {
  local lock="$1" who="$2" label="$3" budget="$4" last="" status detail kept
  local body
  if [ -z "$lock" ] && [ -z "$scope_option" ] && [ -z "$command_text" ]; then
    lock="tests"
  fi
  if [ "$lock" != "dev-stack" ] && [ "$lock" != "llama" ] && [ -z "$no_lock" ]; then
    wait_for_legacy_holder "$budget" || return 1
  fi
  body=$(json lock="$lock" who="$who" purpose="$label" mode=process cwd="$(pwd -W 2>/dev/null || pwd)" \
    reason="${NDC_TEST_LOCK_REASON:-}" scope="$scope_option" command="$command_text" again="$again" since="$since" \
    noLock="$no_lock" scenario="$scenario" \
    root="$(git rev-parse --show-toplevel 2>/dev/null)" commit="$(git rev-parse HEAD 2>/dev/null)" \
    owner="${THESEUS_SESSION_ID:-}" card="${THESEUS_CARD:-}")
  WAIT_LEFT="$budget"
  call_waiting request "$body" "$WAIT_LEFT" || return 1
  TOKEN=$(field token)
  kept=$(token_file "$lock|$scope_option|$command_text|$who|$label|$(pwd -W 2>/dev/null || pwd)|$no_lock|$scenario")
  if [ -n "$TOKEN" ]; then
    printf '%s' "$TOKEN" > "$kept" 2>/dev/null
  elif [ -r "$kept" ]; then
    TOKEN=$(cat "$kept")
  elif [ "$(field status)" = "waiting" ] || [ "$(field status)" = "granted" ]; then
    echo "LOCK REFUSED: a request with this name and label from this folder is already queued, and only whoever asked first has its token. Use another label, or wait for it to finish." >&2
    return 2
  fi
  if [ "$(field status)" = "waiting" ] && [ "$budget" -gt 0 ]; then
    echo "QUEUED for the $(field lock) lock. Token: $TOKEN"
    echo "To leave the queue: ndc-test-lock.sh release $TOKEN   (or: ndc-test-lock.sh leave \"$who\" \"$label\")"
  fi
  # Interrupting a wait gives the place up, so a session that stops waiting does not leave a ticket to
  # be granted and then lapse in front of everyone behind it. A wait that simply runs out keeps it.
  trap 'call release "$(json token="$TOKEN")" >/dev/null; exit 130' INT
  trap 'call release "$(json token="$TOKEN")" >/dev/null; exit 143' TERM
  while true; do
    status=$(field status)
    detail=$(field detail)
    case "$status" in
      granted) trap - INT TERM; return 0 ;;
      waiting) ;;
      ended) echo "LOCK TICKET ENDED: $detail" >&2; return 4 ;;
      *) echo "LOCK REFUSED: $detail" >&2; return 2 ;;
    esac
    if [ "$detail" != "$last" ]; then
      echo "$detail Tell the user you are waiting; never ask the holder to give way."
      last="$detail"
    fi
    if [ "$WAIT_LEFT" -le 0 ]; then
      trap - INT TERM
      return 1
    fi
    sleep "$POLL_SECONDS"
    WAIT_LEFT=$((WAIT_LEFT - POLL_SECONDS))
    call_waiting check "$(json token="$TOKEN")" "$WAIT_LEFT" || return 1
  done
}

# Whether "dotnet test" here is VSTest, which knows --logger. Microsoft.Testing.Platform refuses it.
tests_with_vstest() {
  local root
  root=$(git rev-parse --show-toplevel 2>/dev/null) || root="."
  ! grep -qs 'Microsoft.Testing.Platform' "$root/global.json" ./global.json
}

# Sets RUN to the command, with a trx result file added to a "dotnet test" beside whatever loggers it has, and
# RESULTS_DIR to where that file goes: the command's own results folder when it names one, else this run's.
with_result_file() {
  local index own="" logs="" word previous=""
  RUN=("$@")
  RESULTS_DIR="$RUN_DIR"
  tests_with_vstest || return 0
  for ((index = 1; index < ${#RUN[@]}; index++)); do
    case "${RUN[index - 1]}" in
      dotnet|dotnet.exe|*/dotnet|*/dotnet.exe|*\\dotnet.exe) [ "${RUN[index]}" = "test" ] && break ;;
    esac
  done
  [ "$index" -lt "${#RUN[@]}" ] || return 0
  for word in "${RUN[@]:index + 1}"; do
    [ "$word" = "--" ] && break
    case "$word" in
      --results-directory=*|--results-directory:*) own="${word#--results-directory?}" ;;
      --logger=trx*|--logger:trx*|-l:trx*|-l=trx*) logs="trx" ;;
    esac
    case "$previous" in
      --results-directory) own="$word" ;;
      --logger|-l) case "$word" in trx*) logs="trx" ;; esac ;;
    esac
    previous="$word"
  done
  local added=()
  [ -n "$logs" ] || added+=(--logger trx)
  if [ -n "$own" ]; then
    RESULTS_DIR="$own"
  else
    added+=(--results-directory "$(cygpath -m "$RUN_DIR")")
  fi
  RUN=("${RUN[@]:0:index + 1}" "${added[@]}" "${RUN[@]:index + 1}")
}

# The result files written since the run started, one Windows path a line. An older one is some other run's.
result_files() {
  local file
  {
    find "$RESULTS_DIR" -maxdepth 1 -name '*.trx' -newer "$RUN_DIR/started" 2>/dev/null
    for file in "${results[@]}"; do
      find "$file" -maxdepth 0 -type f -newer "$RUN_DIR/started" 2>/dev/null
    done
  } | sort -u | while IFS= read -r file; do cygpath -am "$file"; done
}

# Tells Theseus how the run ended, for two minutes if it is restarting, since the record is all that shows what ran.
record_end() {
  local code="$1" body left="${NDC_TEST_LOCK_FINISH_WAIT:-120}"
  body=$(json token="$TOKEN" results="$(result_files)")
  body="${body%\}},\"exit\":$code}"
  while ! call finish "$body"; do
    if [ "$left" -le 0 ]; then
      echo "NOT RECORDED: Theseus did not answer, so nothing but your word shows how this run ended (exit $code)." >&2
      return 1
    fi
    sleep 5
    left=$((left - 5))
  done
  if [ -n "$(field recorded)" ]; then
    echo "Recorded by Theseus: $(field recorded) (run $(field run))."
  else
    echo "NOT RECORDED: Theseus did not confirm a record of this run (exit $code)." >&2
  fi
  return 0
}

# Runs the command under the granted ticket and records how it ended against the commit and command, so a report of
# it can be checked and a repeat of it told what happened. Returns the command's code; 5 if the grant has gone.
attach_run_and_finish() {
  local winpid code scope body dirty=""
  winpid=$(cat "/proc/$$/winpid" 2>/dev/null)
  RUN_DIR=$(mktemp -d "${TMPDIR:-/tmp}/theseus-run-XXXXXXXX")
  [ -n "$(git status --porcelain 2>/dev/null | head -1)" ] && dirty="true"
  body=$(json token="$TOKEN" command="$*" commit="$(git rev-parse HEAD 2>/dev/null)" dirty="$dirty" scenario="$scenario" replaces="$replaces")
  if ! call attach "${body%\}},\"pid\":${winpid:-0}}" || [ "$(field status)" != "granted" ]; then
    echo "LOCK NOT TAKEN UP: $(field detail)" >&2
    if [ -z "$given_token" ]; then
      call release "$(json token="$TOKEN")" >/dev/null
    elif [ "$(field status)" = "refused" ]; then
      echo "Token $TOKEN still stands until its time is up: start 'run --token' again with the right options." >&2
    fi
    rm -rf "$RUN_DIR"
    return 5
  fi
  scope=$(printf '%s' "$RESPONSE" | node -e 'let s = ""; process.stdin.on("data", c => s += c).on("end", () => { try { process.stdout.write((JSON.parse(s).scope || []).join(" + ")); } catch { } })' 2>/dev/null)
  trap 'call release "$(json token="$TOKEN")" >/dev/null; rm -rf "$RUN_DIR"' EXIT
  trap 'exit 130' INT
  trap 'exit 143' TERM
  if [ "$(field lock)" = "none" ]; then
    echo "NO LOCK TAKEN: Theseus records this run."
  else
    echo "LOCK HELD (${scope:-$(field lock)}) for this command; it is released when the command exits."
    stray_container_report
  fi
  with_result_file "$@"
  touch "$RUN_DIR/started"
  "${RUN[@]}"
  code=$?
  record_end "$code" || call release "$(json token="$TOKEN")" >/dev/null
  rm -rf "$RUN_DIR"
  trap - EXIT INT TERM
  return "$code"
}

attach_and_run() {
  attach_run_and_finish "$@"
  exit $?
}

given_token=""
lock_name=""
scope_option=""
again=""
no_lock=""
scenario=""
replaces=""
results=()
command_text=""
since=""

# Reads the options before the command; the command is what follows "--", or the first word that is not one of
# them, so a command given without "--" runs whole, as it always has.
take_options() {
  ARGS=()
  while [ "$#" -gt 0 ]; do
    case "$1" in
      --lock) lock_name="${2:-tests}"; shift 2 ;;
      --scope) scope_option="${2:-}"; shift 2 ;;
      --again) again="true"; shift ;;
      --no-lock) no_lock="true"; shift ;;
      --scenario) scenario="${2:-}"; shift 2 ;;
      --replaces) replaces="${2:-}"; shift 2 ;;
      --results) results+=("${2:-}"); shift 2 ;;
      --wait) budget="${2:-5400}"; shift 2 ;;
      --) shift; ARGS=("$@"); return 0 ;;
      *) ARGS=("$@"); return 0 ;;
    esac
  done
}

# Joins the queue as a session that is told when it is granted, and returns at once.
queue_told() {
  local body
  if [ -z "$lock_name" ] && [ -z "$scope_option" ] && [ -z "$command_text" ]; then
    lock_name="tests"
  fi
  body=$(json lock="$lock_name" who="$who" purpose="$label" cwd="$(pwd -W 2>/dev/null || pwd)" \
    reason="${NDC_TEST_LOCK_REASON:-}" scope="$scope_option" command="$command_text" again="$again" \
    noLock="$no_lock" scenario="$scenario" \
    root="$(git rev-parse --show-toplevel 2>/dev/null)" commit="$(git rev-parse HEAD 2>/dev/null)" \
    owner="$THESEUS_SESSION_ID" card="$THESEUS_CARD")
  call_waiting queue "$body" 0 || return 1
  TOKEN=$(field token)
  case "$(field status)" in
    granted)
      if [ -z "$TOKEN" ]; then
        echo "ALREADY GRANTED: a request with this name and label from this folder holds the lock. Theseus tells its session the token with its next turn, if it has not already. $(field detail)"
        return 0
      fi
      echo "LOCK GRANTED at once. Token: $TOKEN"
      echo "$(field detail)"
      echo "Start it now, in a fresh background call:"
      echo "  ndc-test-lock.sh run --token $TOKEN ${scenario:+--scenario \"$scenario\" }-- ${command_text:-<command...>}"
      ;;
    waiting)
      if [ -z "$TOKEN" ]; then
        echo "ALREADY QUEUED: a request with this name and label from this folder is already in the queue. $(field detail)"
        return 0
      fi
      echo "QUEUED for the $(field lock) lock. Token: $TOKEN"
      echo "$(field detail)"
      echo "Nothing is left waiting: Theseus keeps your place and tells you, with your next turn, when it is granted."
      echo "You then have 10 minutes to start: ndc-test-lock.sh run --token $TOKEN ${scenario:+--scenario \"$scenario\" }-- ${command_text:-<command...>}"
      echo "Tell the user you are queued; never ask the holder to give way. To leave the queue: ndc-test-lock.sh release $TOKEN"
      ;;
    ended) echo "LOCK TICKET ENDED: $(field detail)" >&2; return 4 ;;
    *) echo "LOCK REFUSED: $(field detail)" >&2; return 2 ;;
  esac
}

# Whether this session is one Theseus launched, which it can tell when a lock is granted.
theseus_session() {
  [ -n "${THESEUS_SESSION_ID:-}" ] && [ -n "${THESEUS_CARD:-}" ]
}

trap "" PIPE

case "${1:-status}" in
  run)
    shift
    if [ "${1:-}" = "--token" ]; then
      TOKEN="${2:-}"
      given_token="true"
      shift 2 2>/dev/null || true
      take_options "$@"
      set -- "${ARGS[@]}"
      if [ -z "$TOKEN" ] || [ "$#" -eq 0 ]; then
        echo "usage: ndc-test-lock.sh run --token <token> [--results <file>] -- <command...>" >&2
        exit 2
      fi
      call_waiting check "$(json token="$TOKEN")" 0 || exit 1
      case "$(field status)" in
        granted) attach_and_run "$@" ;;
        waiting) echo "NOT YET GRANTED: $(field detail) If you queued it, Theseus tells you when it is granted; otherwise use 'wait' first." >&2; exit 1 ;;
        *) echo "LOCK TICKET ENDED: $(field detail)" >&2; exit 5 ;;
      esac
    fi
    who="${1:-unknown}"; label="${2:-unspecified}"
    shift 2 2>/dev/null || true
    take_options "$@"
    set -- "${ARGS[@]}"
    if [ "$#" -eq 0 ]; then
      echo "usage: ndc-test-lock.sh run \"<who>\" \"<label>\" [--scope <r>[=<n>],...] [--lock <name>] [--again] [--no-lock] [--results <file>] -- <command...>" >&2
      exit 2
    fi
    command_text="$*"
    queue "$lock_name" "$who" "$label" "${NDC_TEST_LOCK_WAIT:-0}"
    result=$?
    if [ "$result" -ne 0 ]; then
      if [ "$result" -eq 1 ] && [ -n "${TOKEN:-}" ] && [ "${NDC_TEST_LOCK_WAIT:-0}" -le 0 ]; then
        busy_detail=$(field detail)
        call release "$(json token="$TOKEN")" >/dev/null
        echo "LOCK BUSY: $busy_detail" >&2
        echo "Queue for it: 'queue' then 'run --token' from a session Theseus launched; otherwise 'wait' then 'run --token', or NDC_TEST_LOCK_WAIT=<seconds> on run." >&2
      fi
      exit "$result"
    fi
    attach_and_run "$@"
    ;;
  wait)
    shift
    who="${1:-unknown}"; label="${2:-unspecified}"
    shift 2 2>/dev/null || true
    budget="${NDC_TEST_LOCK_WAIT:-5400}"
    take_options "$@"
    command_text="${ARGS[*]}"
    if theseus_session; then
      echo "Theseus launched this session and can tell it when it is granted, so this request is queued instead of waiting. Use 'queue' next time."
      queue_told || exit $?
      [ "$(field status)" = "granted" ] && [ -n "$TOKEN" ] && exit 0
      exit 1
    fi
    queue "$lock_name" "$who" "$label" "$budget"
    result=$?
    if [ "$result" -eq 0 ]; then
      echo "LOCK GRANTED. Token: $TOKEN"
      echo "Start the command within 2 minutes, in a fresh background call:"
      echo "  ndc-test-lock.sh run --token $TOKEN -- <command...>"
    elif [ "$result" -eq 1 ] && [ -n "${TOKEN:-}" ]; then
      echo "STILL WAITING when this wait ran out. Run the same 'wait' again within 5 minutes to keep your place."
    fi
    exit "$result"
    ;;
  queue)
    shift
    who="${1:-unknown}"; label="${2:-unspecified}"
    shift 2 2>/dev/null || true
    take_options "$@"
    command_text="${ARGS[*]}"
    if ! theseus_session; then
      echo "queue needs a session Theseus launched, which it can tell when the lock is granted. Use 'wait', then 'run --token', instead." >&2
      exit 2
    fi
    queue_told
    ;;
  status)
    listing=$(curl -s -m 10 "$URL/" 2>/dev/null)
    if [ -z "$listing" ]; then
      echo "THESEUS NOT REACHABLE at $URL - no lock can be granted until it is running."
    elif RESPONSE="$listing" && [ "$(field status)" = "refused" ]; then
      echo "REFUSED by Theseus: $(field detail)"
    else
      printf '%s' "$listing" | node -e '
        let s = ""; process.stdin.on("data", c => s += c).on("end", () => {
          const now = Date.now(), ago = t => { const m = Math.floor((now - Date.parse(t)) / 60000); return m < 60 ? `${m} min` : `${Math.floor(m / 60)}h${String(m % 60).padStart(2, "0")}`; };
          const state = JSON.parse(s), scope = t => (t.scope || []).join(" + ");
          for (const lock of state.locks) {
            console.log(lock.holder ? `${lock.name}: HELD by ${lock.holder.who} for ${lock.holder.purpose}, ${ago(lock.holder.granted)}` : `${lock.name}: free`);
          }
          const tickets = state.tickets || [], held = tickets.filter(t => t.granted), waiting = tickets.filter(t => !t.granted);
          if (held.length) { console.log("Held:"); held.forEach(t => console.log(`  ${t.who} for ${t.purpose}: ${scope(t)}, ${ago(t.granted)}`)); }
          if (waiting.length) { console.log("Waiting, in order:"); waiting.forEach((t, i) => console.log(`  ${i + 1}. ${t.who} for ${t.purpose}: ${scope(t)}, waiting ${ago(t.requested)}${t.reason ? ` (${t.reason})` : ""}`)); }
          if (state.memory) { console.log(`Memory: ${state.memory}`); }
          if (state.memoryHold) { console.log(`Held back for memory: ${state.memoryHold}`); }
          (state.runs || []).slice(0, 5).forEach(r => console.log(`Finished ${ago(r.when)} ago with exit ${r.exit}${r.peak ? `, memory peak ${r.peak}` : ""}: ${r.card || "?"} on ${(r.commit || "?").slice(0, 9)}: ${r.command}`));
          (state.deadlocks || []).slice(0, 3).forEach(d => console.log(`Refused as a deadlock ${ago(d.when)} ago: ${d.detail}`));
        });' 2>/dev/null
    fi
    stray_container_report
    ;;
  release)
    TOKEN="${2:-}"
    if [ -z "$TOKEN" ]; then
      echo "usage: ndc-test-lock.sh release <token>   (only the token's holder can release it)" >&2
      exit 2
    fi
    call release "$(json token="$TOKEN")" && echo "$(field detail)"
    ;;
  leave)
    shift
    who="${1:-}"; label="${2:-}"
    shift 2 2>/dev/null || true
    take_options "$@"
    if [ -z "$who" ] || [ -z "$label" ]; then
      echo "usage: ndc-test-lock.sh leave \"<who>\" \"<label>\" [--lock <name>]   (run it from the same directory you queued from)" >&2
      exit 2
    fi
    call leave "$(json lock="$lock_name" who="$who" purpose="$label" cwd="$(pwd -W 2>/dev/null || pwd)")" || { echo "THESEUS NOT REACHABLE at $URL" >&2; exit 1; }
    echo "$(field detail)"
    [ "$(field status)" = "ended" ]
    ;;
  steps)
    shift
    who="${1:-unknown}"; label="${2:-unspecified}"
    shift 2 2>/dev/null || true
    take_options "$@"
    set -- "${ARGS[@]}"
    if [ "$#" -eq 0 ]; then
      echo "usage: ndc-test-lock.sh steps \"<who>\" \"<label>\" -- <command...> ::: <command...>" >&2
      exit 2
    fi
    STEPS=()
    current=""
    for word in "$@"; do
      if [ "$word" = ":::" ]; then
        [ -n "$current" ] && STEPS+=("$current")
        current=""
      else
        current+="$(printf '%q ' "$word")"
      fi
    done
    [ -n "$current" ] && STEPS+=("$current")
    since="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
    number=0
    for step in "${STEPS[@]}"; do
      number=$((number + 1))
      eval "set -- $step"
      command_text="$*"
      echo "STEP $number of ${#STEPS[@]}: $command_text"
      queue "$lock_name" "$who" "$label (step $number of ${#STEPS[@]})" "${NDC_TEST_LOCK_WAIT:-5400}"
      result=$?
      [ "$result" -eq 0 ] || exit "$result"
      attach_run_and_finish "$@"
      result=$?
      if [ "$result" -ne 0 ]; then
        echo "STEP $number FAILED with exit $result; the sequence stops here." >&2
        exit "$result"
      fi
    done
    ;;
  acquire)
    echo "acquire is gone. For a long wait use 'wait' then 'run --token'; to hold a lock across many commands use the lock_acquire tool on the Theseus MCP server." >&2
    exit 2
    ;;
  *)
    echo "usage: ndc-test-lock.sh {run|queue|wait|steps|status|release|leave}" >&2
    exit 2
    ;;
esac
