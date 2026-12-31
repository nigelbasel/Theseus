// PreToolUse guard for Bash and PowerShell: refuses container-backed test runs, compose builds and
// solution-wide builds that do not go through ~/.claude/bin/ndc-test-lock.sh. Many Claude sessions
// share this machine; two such runs at once starve each other and fail like real defects. A rule in
// CLAUDE.md only reaches sessions started after it was written; this hook reaches every session.
// Theseus's own suites take no lock, but start through the script so that they wait for free memory.
// Override for one command by setting NDC_TEST_LOCK_BYPASS=1 in that command (for the lock's own holder).
//
// Source of truth: C:\dev\git\Theseus\tools\locks\ndc-test-lock-guard.js, installed to ~/.claude/bin by the
// Theseus installer. The locks themselves are held by Theseus at http://localhost:47813/locks/.

const http = require('http');

const LOCKS_URL = process.env.THESEUS_LOCKS_URL || 'http://localhost:47813/locks';

function listing(done) {
  const request = http.get(`${LOCKS_URL}/`, { timeout: 1500 }, response => {
    let body = '';
    response.on('data', chunk => { body += chunk; });
    response.on('end', () => {
      try {
        done(JSON.parse(body));
      } catch {
        done(null);
      }
    });
  });
  request.on('timeout', () => request.destroy());
  request.on('error', () => done(null));
}

function announceWaitIfHeldByAnother(command, finish) {
  const request = /ndc-test-lock\.sh"?\s+(run|wait|queue)\s+"([^"]*)"\s+"([^"]*)"/.exec(command);
  if (!request) {
    finish();
    return;
  }
  if (/\s--no-lock\s/.test(command) || (!/--(lock|scope)\s/.test(command) && onlyTheseusSuites(classify(command)))) {
    finish();
    return;
  }
  const wanted = (/--lock\s+"?([a-z-]+)/.exec(command) || [])[1] || 'tests';
  listing(state => {
    const lock = state && (state.locks || []).find(candidate => candidate.name === wanted);
    if (!state) {
      process.stdout.write(JSON.stringify({
        systemMessage: `Theseus is not reachable, so the ${wanted} lock cannot be granted to "${request[3]}" until it is running.`,
      }));
    } else if (state.status === 'refused') {
      process.stdout.write(JSON.stringify({ systemMessage: `Theseus refused the lock listing: ${state.detail}` }));
    } else if (lock && lock.holder && lock.holder.who !== request[2]) {
      const waits = request[1] !== 'run' || /NDC_TEST_LOCK_WAIT=[1-9]\d*/.test(command);
      const queued = (lock.waiting || []).length;
      process.stdout.write(JSON.stringify({
        systemMessage:
          `${wanted} lock busy: this session wants it for "${request[3]}", but "${lock.holder.who}" holds it for ` +
          `"${lock.holder.purpose}" since ${lock.holder.granted}${queued ? `, with ${queued} already waiting` : ''}. ` +
          (waits ? 'This session is now queued for it.' : 'This session cannot start that run until the lock is free.'),
      }));
    }
    finish();
  });
}

// Whether the guard can be sure how a shell reads this command's quotes: every quote balanced, and none of the
// constructs where bash and PowerShell read quotes differently from each other or from a plain reading. When it
// cannot be sure it splits as if there were no quotes, which can refuse a correct run but never hide a command
// (guard-mentions, fix pass 3: fail closed when unsure).
function quotingIsSimple(command) {
  if (/\\["']|`|\$'|#|@['"]/.test(command)) {
    return false;
  }
  let quote = null;
  for (const character of command) {
    if (quote) {
      if (character === quote) {
        quote = null;
      }
    } else if (character === '"' || character === "'") {
      quote = character;
    }
  }
  return quote === null;
}

// Splits a command line at newlines, &&, ||, ; and | that are outside quotes. A separator inside quotes
// belongs to the argument it is in (a commit message, a label, the script given to bash -c), not to the line.
function splitOutsideQuotes(command) {
  const segments = [];
  let current = '';
  let quote = null;
  for (let index = 0; index < command.length; index++) {
    const character = command[index];
    if (quote) {
      if (character === '\\' && quote === '"' && index + 1 < command.length) {
        current += character + command[++index];
        continue;
      }
      if (character === quote) {
        quote = null;
      }
      current += character;
      continue;
    }
    if (character === '"' || character === "'") {
      quote = character;
      current += character;
      continue;
    }
    const pair = command.slice(index, index + 2);
    if (pair === '&&' || pair === '||') {
      segments.push(current);
      current = '';
      index++;
      continue;
    }
    if (character === ';' || character === '|' || character === '\n' || character === '\r') {
      segments.push(current);
      current = '';
      continue;
    }
    current += character;
  }
  segments.push(current);
  return segments;
}

// The program a command segment starts, and its first argument, after any PowerShell call operator and any
// VAR=value prefixes.
function programAndArgument(segment) {
  const text = segment.trim().replace(/^&\s*/, '').replace(/^(?:[A-Za-z_][A-Za-z0-9_]*=(?:"[^"]*"|'[^']*'|\S*)\s+)*/, '');
  const token = /^\s*(?:"([^"]*)"|'([^']*)'|(\S+))/;
  const first = token.exec(text);
  if (!first) {
    return { program: '', argument: '' };
  }
  const second = token.exec(text.slice(first[0].length)) || [];
  return { program: first[1] ?? first[2] ?? first[3], argument: second[1] ?? second[2] ?? second[3] ?? '' };
}

// Whether a segment executes the lock script: through bash or sh, or by calling the script itself.
function runsLockScript(segment) {
  const { program, argument } = programAndArgument(segment);
  const isScript = path => /(^|[\\/])ndc-test-lock\.sh$/.test(path);
  return isScript(program) || (/(^|[\\/])(bash|sh)(\.exe)?$/i.test(program) && isScript(argument));
}

function viaGitBash(segment) {
  return /Git[\\/](usr[\\/])?bin[\\/]bash(\.exe)?$/i.test(programAndArgument(segment).program);
}

// The command classes Theseus reads too (command-classes.json beside this file), so the two agree on what needs a
// lock. Without the file the guard still refuses what it always has.
const BUILT_IN_CLASSES = {
  exempt: ['Api\\.Mcp\\.Tests'],
  classes: [
    { name: 'theseus-suite', describe: 'a Theseus test suite',
      pattern: 'dotnet(\\.exe)?\\s+(test|vstest)\\b[^\\n;&|]*\\bTheseus\\.([^\\s;&|"\']*Tests|slnx)\\b' },
    { name: 'container-suite', describe: 'a container-backed test suite (or a whole-solution test run)',
      pattern: 'dotnet(\\.exe)?\\s+test\\b[^\\n;&|]*(Api\\.Tests|Api\\.[A-Za-z]+\\.Tests|Persistence\\.?Tests|IntegrationTests|Content\\.Service\\.UnitTests|\\.slnf?\\b)' },
    { name: 'compose-build', describe: 'a docker compose build',
      pattern: 'docker(-compose|\\s+compose)\\b[^\\n;&|]*(\\sbuild\\b|\\sup\\b[^\\n;&|]*--build)' },
    { name: 'solution-build', describe: 'a whole-solution build', pattern: 'dotnet(\\.exe)?\\s+build\\b[^\\n;&|]*\\.slnf?\\b' },
  ],
};

function commandClasses() {
  try {
    const text = require('fs').readFileSync(require('path').join(__dirname, 'command-classes.json'), 'utf8');
    const parsed = JSON.parse(text);
    if (Array.isArray(parsed.classes) && parsed.classes.length > 0) {
      return parsed;
    }
  } catch {
  }
  return BUILT_IN_CLASSES;
}

function classify(command) {
  const file = commandClasses();
  const text = (file.exempt || []).reduce((current, exempt) => current.replace(new RegExp(exempt, 'gi'), 'exempt'), command);
  return file.classes.filter(entry => new RegExp(entry.pattern, 'i').test(text));
}

function onlyTheseusSuites(matched) {
  return matched.length > 0 && matched.every(entry => entry.name === 'theseus-suite');
}

function inTheseusTree(folder) {
  const path = require('path');
  let current = path.resolve(folder);
  while (!require('fs').existsSync(path.join(current, 'Theseus.slnx'))) {
    if (path.dirname(current) === current) {
      return false;
    }
    current = path.dirname(current);
  }
  return true;
}

// A command segment's words, each without its quotes: a quoted text is one word, however many it holds.
function wordsOf(segment) {
  return (segment.match(/(?:"[^"]*"|'[^']*'|[^\s"'])+/g) || [])
    .map(word => word.replace(/["']/g, '').replace(/^(?:\$?\(|[&{])+(?=\S)/, ''));
}

const TEST_OPTIONS_WITH_A_VALUE = new Set(['--filter', '-c', '--configuration', '-f', '--framework', '-l', '--logger', '-r', '--runtime',
  '--results-directory', '-a', '--arch', '--os', '-v', '--verbosity', '-s', '--settings', '-d', '--diag', '-o', '--output', '-e',
  '--environment', '--collect', '--test-adapter-path', '--artifacts-path', '--blame-hang-timeout', '--blame-hang-dump-type',
  '--blame-crash-dump-type']);

// What each test run in a segment is pointed at: a path, or null when it names none or names it by a shell variable or
// wildcard. A test run inside $(...) or the script given to a shell is found too; one only mentioned in a quoted text, or
// in a message written with $(cat <<EOF), is not.
function testTargets(segment) {
  const words = wordsOf(segment);
  const targets = [];
  const inScript = script => script.split(/\r?\n|&&|\|\||;|\|/).forEach(part => targets.push(...testTargets(part)));
  [...segment.matchAll(/\$\((?!\s*cat\b)([^)]*)/g)].forEach(substitution => inScript(substitution[1]));
  words.forEach((word, index) => {
    if (/(^|[\\/])dotnet(\.exe)?$/i.test(word) && /^(vs)?test$/i.test((words[index + 1] || '').replace(/[)}]+$/, ''))) {
      targets.push(targetAmong(words.slice(index + 2)));
    } else if (/(^|[\\/])(bash|sh|pwsh|powershell|cmd|eval)(\.exe)?$/i.test(word)) {
      words.slice(index + 1).filter(argument => /\s/.test(argument))
        .forEach(inScript);
    }
  });
  return targets;
}

function targetAmong(words) {
  for (let index = 0; index < words.length && words[index] !== '--'; index++) {
    const word = words[index];
    if (TEST_OPTIONS_WITH_A_VALUE.has(word.toLowerCase()) || /^\d?>>?$/.test(word)) {
      index++;
    } else if (!/^-|^\/[a-z]+:|^\d?>/i.test(word)) {
      const target = word.replace(/[)}]+$/, '');
      return target === '' || /[$*%`]/.test(target) ? null : target;
    }
  }
  return null;
}

function windowsPath(target) {
  return target.replace(/^(~|\$HOME|\$env:USERPROFILE)(?=$|[\\/])/i, () => require('os').homedir())
    .replace(/^\/([a-z])(?=$|\/)/i, '$1:/');
}

// Whether a command runs tests from the Theseus source without saying which suite, such as "dotnet test" alone in one
// of its folders, which no command class can tell from the text.
function runsUnnamedTheseusSuite(segments, startFolder) {
  const path = require('path');
  let folder = startFolder;
  for (const segment of segments) {
    const change = /^[\s(]*(?:cd|pushd|Push-Location|Set-Location)\s+(?:"([^"]+)"|'([^']+)'|(\S+))/i.exec(segment);
    if (change) {
      const target = windowsPath(change[1] ?? change[2] ?? change[3]);
      // A folder named by a variable cannot be known here, so the one before it stands.
      if (!/[$%]/.test(target)) {
        folder = path.resolve(folder || '.', target);
      }
      continue;
    }
    for (const target of testTargets(segment)) {
      const named = target === null ? '' : windowsPath(target);
      if ((folder || path.isAbsolute(named)) && inTheseusTree(path.resolve(folder || '.', named))) {
        return true;
      }
    }
  }
  return false;
}

let raw = '';
process.stdin.on('data', chunk => { raw += chunk; });
process.stdin.on('end', () => {
  if (process.argv.includes('--classify')) {
    process.stdout.write(JSON.stringify(classify(raw).map(entry => entry.name)));
    process.exit(0);
  }

  let command = '';
  let toolName = '';
  let folder = '';
  try {
    const input = JSON.parse(raw);
    toolName = String(input.tool_name || '');
    command = String((input.tool_input || {}).command || '');
    folder = String(input.cwd || '');
  } catch {
    process.exit(0);
  }

  const deny = reason => {
    process.stdout.write(JSON.stringify({
      hookSpecificOutput: {
        hookEventName: 'PreToolUse',
        permissionDecision: 'deny',
        permissionDecisionReason: reason,
      },
    }));
    process.exit(0);
  };

  // Only a segment that RUNS the lock script is a locked run. A command that merely mentions it (a commit
  // message, a grep, a git log) is checked like any other, and every other segment of a command that does run
  // it is still checked: mentioning the script must neither refuse a harmless command nor excuse an unlocked one.
  const segments = quotingIsSimple(command) ? splitOutsideQuotes(command) : command.split(/\r?\n|&&|\|\||;|\|/);
  const lockRuns = segments.filter(runsLockScript);
  const unlocked = segments.filter(segment => !runsLockScript(segment));
  const rest = unlocked.join('\n');

  if (lockRuns.length > 0 && toolName === 'PowerShell' && !lockRuns.every(viaGitBash)) {
    deny(
      'Blocked: in PowerShell, "bash" is WSL\'s bash, which sees a different home directory and process ' +
      'table, so the lock would not exclude anyone. Call Git Bash explicitly:\n' +
      '  & "C:\\Program Files\\Git\\bin\\bash.exe" "$HOME/.claude/bin/ndc-test-lock.sh" run "<your session name>" "<suite>" -- <command>');
  }

  if (/NDC_TEST_LOCK_BYPASS=1/.test(command)) {
    process.exit(0);
  }

  const lockedOrNothing = () => lockRuns.length > 0
    ? announceWaitIfHeldByAnother(command, () => process.exit(0))
    : process.exit(0);

  const matched = classify(rest);
  const unnamed = runsUnnamedTheseusSuite(unlocked, folder);
  const theseusOnly = matched.length > 0 ? onlyTheseusSuites(matched) : unnamed;
  const what = matched.length > 0 ? matched[0].describe : null;

  if (!what && !unnamed) {
    lockedOrNothing();
    return;
  }

  const runner = toolName === 'PowerShell'
    ? '& "C:\\Program Files\\Git\\bin\\bash.exe" "$HOME/.claude/bin/ndc-test-lock.sh"'
    : 'bash ~/.claude/bin/ndc-test-lock.sh';

  if (theseusOnly) {
    deny(
      'Blocked: a Theseus test suite starts only when the machine has enough free memory, because Claude Code stops ' +
      'background commands when memory runs low. It takes no lock, so it runs beside other suites.\n' +
      'Run it as, naming the project or Theseus.slnx:\n' +
      `  ${runner} run "<your session name>" "<suite>" -- dotnet test <project> --no-build\n` +
      `If there is not enough memory yet, ${runner} queue "<your session name>" "<suite>" -- <the same command> ` +
      'returns at once from a session Theseus launched, and Theseus tells you when to start it with run --token. ' +
      'Tell the user you are waiting.');
  }

  deny(
    `Blocked: ${what} must run through the machine-wide lock, because other Claude sessions share ` +
    `this machine's Docker and CPU and concurrent runs fail like real defects.\n` +
    `Run it as:\n` +
    `  ${runner} run "<your session name>" "<suite or build>" -- <the same command>\n` +
    `Check who holds it: ${runner} status. If busy, queue: from a session Theseus launched, ${runner} queue "<your session name>" ` +
    `"<suite or build>" -- <the same command>, which returns at once and leaves nothing running; Theseus tells you with your next turn when ` +
    `it is granted, and you then start ${runner} run --token <token> -- <the same command> within 10 minutes, in a background call. ` +
    `From any other session, in the background, ${runner} wait "<your session name>" "<suite or build>" -- <the same command>, then ` +
    `run --token in a fresh background call. Tell the user you are waiting. If it is urgent, tell the user. ` +
    `Never ask the holder to stop or give way, and never kill a run to free the lock. Verify locally before pushing; do not offload verification to CI. ` +
    `Unit suites (*.UnitTests, *.Unit.Tests, Api.Mcp.Tests) are not blocked. ` +
    `Run a build, its unit suites and its container suites as separate steps, each held only for what it needs: ` +
    `${runner} steps "<your session name>" "<label>" -- <build> ::: <unit suite> ::: <container suite>. ` +
    `Chaining them with && holds everything they need for the whole chain.`);
});
