// PreToolUse guard for the Bash tool: refuses a command that redirects to `nul` (`> nul`, `2>nul`, `&>nul`, `>>NUL`).
// In cmd and PowerShell `nul` is the null device, but on Windows the Bash tool runs Git Bash, where `nul` is an ordinary
// file name: MSYS creates a real file called `nul` that Windows then cannot delete or rename normally.
//
// Not refused: `>nul` inside quoted text, which is an argument rather than a redirect (a `cmd /c "..."` command line, or
// a commit message); after an unquoted `cmd /c`, within cmd's own command up to the next pipe or separator, which cmd
// handles correctly; and inside heredoc bodies, the text of a .cmd or .bat file being written, where `>nul` is right.
const REDIRECT_TO_NUL = /(?:[0-9]|&)?>>?[ \t]*nul(?![A-Za-z0-9_.\-/\\])/i;
const CMD_INVOCATION = /(^|[\s;&|(])cmd(\.exe)?\s+(\/|\/\/)[cCkK]\b/;

function withoutHeredocBodies(command) {
    const lines = command.split(/\r?\n/);
    const kept = [];
    let terminator = null;
    for (const line of lines) {
        if (terminator !== null) {
            if (line.trim() === terminator) {
                terminator = null;
            }
            continue;
        }
        kept.push(line);
        const start = /(?<!<)<<(?!<)-?\s*(['"]?)([A-Za-z_][A-Za-z0-9_]*)\1/.exec(line);
        if (start) {
            terminator = start[2];
        }
    }
    return kept.join('\n');
}

function withoutQuotedText(command) {
    return command.replace(/"(?:[^"\\]|\\.)*"|'[^']*'/g, '""');
}

function offendingSegment(command) {
    const scanned = withoutQuotedText(withoutHeredocBodies(command));
    for (const segment of scanned.split(/\n|;|&&|\|\||(?<![>|])\|(?!\|)|(?<![>&])&(?![>&])/)) {
        if (CMD_INVOCATION.test(segment)) {
            continue;
        }
        if (REDIRECT_TO_NUL.test(segment)) {
            return segment.trim();
        }
    }
    return null;
}

let raw = '';
process.stdin.on('data', chunk => { raw += chunk; });
process.stdin.on('end', () => {
    let command = '';
    try {
        const input = JSON.parse(raw);
        if (input.tool_name && input.tool_name !== 'Bash') {
            process.exit(0);
        }
        command = String((input.tool_input || {}).command || '');
    } catch {
        process.exit(0);
    }
    const segment = offendingSegment(command);
    if (segment === null) {
        process.exit(0);
    }
    const reason = 'This command redirects to `nul`. The Bash tool runs Git Bash, where `nul` is an ordinary file '
        + 'name, so it would create a real file called `nul` that Windows cannot delete normally. Use `/dev/null` '
        + 'instead (for example `2>/dev/null` or `>/dev/null 2>&1`) and run the command again. Offending part: '
        + segment.slice(0, 200);
    process.stdout.write(JSON.stringify({
        hookSpecificOutput: {
            hookEventName: 'PreToolUse',
            permissionDecision: 'deny',
            permissionDecisionReason: reason
        }
    }));
    process.exit(0);
});
