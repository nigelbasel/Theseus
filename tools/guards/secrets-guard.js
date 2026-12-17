// PreToolUse guard for shell calls: a session's git push that would carry a key, token or connection string is held for
// the owner, who can answer "push anyway". It reads every line the push adds, commit by commit, because a secret removed
// in a later commit is still pushed in the earlier one.
//
// Only what a session runs comes through here, so the owner's own pushes from his terminal are never checked. The value
// found is never repeated: the reason names the file, the line, the commit and the kind of secret, since it is shown and
// logged where the secret must not go.

const { execFileSync } = require('child_process');
const path = require('path');

const SHELLS = new Set(['Bash', 'PowerShell']);
const MOST_SHOWN = 10;

const PATTERNS = [
    ['a private key', /-----BEGIN (?:RSA |EC |DSA |OPENSSH |PGP |ENCRYPTED )?PRIVATE KEY( BLOCK)?-----/],
    ['an AWS access key', /\b(?:AKIA|ASIA)[0-9A-Z]{16}\b/],
    ['a GitHub token', /\b(?:gh[pousr]_[A-Za-z0-9]{36,}|github_pat_[A-Za-z0-9_]{50,})\b/],
    ['a Slack token', /\bxox[abprs]-[A-Za-z0-9-]{10,}/],
    ['an Anthropic or OpenAI key', /\bsk-(?:ant-[A-Za-z0-9_-]{20,}|proj-[A-Za-z0-9_-]{20,}|[A-Za-z0-9]{40,})/],
    ['a Google API key', /\bAIza[0-9A-Za-z_-]{35}\b/],
    ['a JSON web token', /\beyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}/],
    ['an Azure key in a connection string', /\b(?:AccountKey|SharedAccessKey|SharedAccessSignature)=[A-Za-z0-9+/%]{20,}/i],
    ['a password in a connection string', /\b(?:Server|Data Source|Host)=[^;]+;.*\b(?:Password|Pwd)=(?!\s*[;"'<{$])[^;"'\s]{4,}/i],
    ['a key or token', /\b[\w.-]*(?:api[_-]?key|secret|token|passw(?:or)?d|access[_-]?key|private[_-]?key|\bpat)\b["']?\s*[:=]\s*["']([A-Za-z0-9+/=_.~-]{16,})["']/i],
];

// In these files a key named as a secret is a secret even unquoted: they are where tokens are kept by hand.
const KEPT_BY_HAND = /(^|\/)(\.env(\.[^/]*)?|\.mcp\.json|\.claude\/.*)$/i;
const NAMED_SECRET = /\b[\w.-]*(?:api[_-]?key|secret|token|passw(?:or)?d|access[_-]?key|private[_-]?key|pat|auth|credential)s?\b["']?\s*[:=]\s*["']?([^"'\s,}]{8,})/i;
const PLACEHOLDER = /^(?:\$\{.*\}|\$env:.*|\$[A-Z_][A-Z0-9_]*|%[A-Z_]+%|<[^>]*>|x{4,}|\*{4,}|changeme|your[-_].*|example.*|placeholder.*|true|false|null)$/i;

function decide(decision, reason) {
    process.stdout.write(JSON.stringify({
        hookSpecificOutput: { hookEventName: 'PreToolUse', permissionDecision: decision, permissionDecisionReason: reason },
    }));
    process.exit(0);
}

function commands(line) {
    return line.split(/&&|\|\||[;|\n]/)
        .map(part => (part.match(/"[^"]*"|'[^']*'|\S+/g) || []).map(word => word.replace(/^["']|["']$/g, '')))
        .filter(words => words.length > 0);
}

function gitArguments(words) {
    const at = words.findIndex(word => /(^|[\\/])git(\.exe)?$/i.test(word));
    if (at < 0) {
        return null;
    }
    let folder = null;
    let index = at + 1;
    while (index < words.length && /^-[Cc]$/.test(words[index])) {
        if (words[index] === '-C') {
            folder = words[index + 1];
        }
        index += 2;
    }
    return { folder, rest: words.slice(index) };
}

function git(folder, args) {
    return execFileSync('git', ['-C', folder, ...args],
        { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'], timeout: 15000, maxBuffer: 256 * 1024 * 1024 });
}

// The local refs a push sends, and the remote it goes to.
function pushed(rest, folder) {
    const positional = rest.filter(word => !word.startsWith('-'));
    if (rest.some(word => word === '--delete' || /^-[a-z]*d[a-z]*$/.test(word))) {
        return null;
    }
    let remote = positional[0];
    let sources = positional.slice(1).map(ref => ref.replace(/^\+/, '')).filter(ref => !ref.startsWith(':'))
        .map(ref => (ref.includes(':') ? ref.slice(0, ref.indexOf(':')) : ref));
    if (rest.some(word => word === '--all' || word === '--mirror')) {
        sources = ['--branches'];
    }
    if (sources.length === 0) {
        sources = ['HEAD'];
    }
    if (!remote) {
        try {
            const branch = git(folder, ['symbolic-ref', '--short', 'HEAD']).trim();
            remote = git(folder, ['config', `branch.${branch}.remote`]).trim();
        } catch {
            remote = 'origin';
        }
    }
    return { remote, sources };
}

function findings(folder, remote, sources) {
    let patch;
    try {
        patch = git(folder, ['log', '-p', '--unified=0', '--no-color', '--no-ext-diff', '--format=commit %h',
            ...sources, '--not', `--remotes=${remote}`]);
    } catch {
        return [];
    }

    const found = [];
    let commit = '';
    let file = null;
    let line = 0;
    for (const text of patch.split('\n')) {
        if (text.startsWith('commit ')) {
            commit = text.slice(7).trim();
        } else if (text.startsWith('+++ ')) {
            file = text === '+++ /dev/null' ? null : text.slice(4).replace(/^b\//, '');
        } else if (text.startsWith('@@')) {
            line = Number((text.match(/\+(\d+)/) || [])[1] || 0);
        } else if (text.startsWith('+') && file !== null) {
            const kind = kindOf(file, text.slice(1));
            if (kind) {
                found.push(`${file}:${line} (commit ${commit}): ${kind}`);
            }
            line += 1;
        }
    }
    return [...new Set(found)];
}

function kindOf(file, text) {
    for (const [kind, pattern] of PATTERNS) {
        const match = text.match(pattern);
        if (match && (match[1] === undefined || looksRandom(match[1]))) {
            return kind;
        }
    }
    if (KEPT_BY_HAND.test(file)) {
        const named = text.match(NAMED_SECRET);
        if (named && !PLACEHOLDER.test(named[1]) && looksRandom(named[1])) {
            return 'a value named as a secret';
        }
    }
    return null;
}

// A value only named as a secret counts when it looks generated: letters and digits, and not words joined by hyphens,
// which is how tests and examples name their made-up secrets.
function looksRandom(value) {
    return /[A-Za-z]/.test(value) && /\d/.test(value) && !/^[a-z]+(?:[-_][a-z0-9]+)+$/.test(value);
}

let raw = '';
process.stdin.on('data', chunk => { raw += chunk; });
process.stdin.on('end', () => {
    let parsed;
    try {
        parsed = JSON.parse(raw);
    } catch {
        process.exit(0);
    }
    const input = parsed.tool_input || {};
    if (!SHELLS.has(parsed.tool_name) || typeof input.command !== 'string') {
        process.exit(0);
    }

    let cwd = path.resolve(typeof parsed.cwd === 'string' && parsed.cwd ? parsed.cwd : '.');
    const found = [];
    for (const words of commands(input.command)) {
        if (/^(cd|Set-Location|pushd)$/i.test(words[0]) && words[1]) {
            cwd = path.resolve(cwd, words[1]);
            continue;
        }
        const call = gitArguments(words);
        if (!call || call.rest[0] !== 'push') {
            continue;
        }
        const folder = call.folder ? path.resolve(cwd, call.folder) : cwd;
        const push = pushed(call.rest.slice(1), folder);
        if (push) {
            found.push(...findings(folder, push.remote, push.sources));
        }
    }

    if (found.length > 0) {
        const shown = found.slice(0, MOST_SHOWN).join('; ');
        const more = found.length > MOST_SHOWN ? `; and ${found.length - MOST_SHOWN} more` : '';
        decide('ask', `This push looks as if it carries a secret: ${shown}${more}. Take it out of the commits and rotate it if `
            + 'it was real, or answer "push anyway" if it is not a secret.');
    }
    process.exit(0);
});
