// PreToolUse guard for every tool: what only the owner does to a trunk and its pull requests, enforced in code rather
// than left to a session's judgement or the auto-mode classifier (factory blockers).
//
// Refused outright, whoever asks:
//   completing, merging, approving, abandoning or auto-completing a pull request, or bypassing a branch policy
//   (gh pr merge, gh pr review --approve, az repos pr update/set-vote, a REST call that sets a pull request's status,
//   an MCP tool that merges or approves one);
//   pushing to main, master or trunk, force-pushing to one, or deleting one.
// Asked of the owner, so an unattended card parks instead of doing it:
//   deleting a branch, local or remote, whose tip a trunk does not already hold, or that a worktree has checked out;
//   force-pushing any other branch, --force-with-lease included.
// Everything else passes, including an ordinary push of a workstream branch or a project's primary, and deleting a
// branch whose work a trunk, local or remote, already holds. A remote branch is judged by the tip the remote holds now.
//
// A tripwire for cooperating sessions, like the lock and holdout guards: it reads the command line, not what a script
// it runs does.

const { execFileSync } = require('child_process');
const path = require('path');

const SHELLS = new Set(['Bash', 'PowerShell']);
// Every git question shares one budget, inside the 20 seconds the hook allows the whole guard: on a loaded machine one
// slow answer can use what a quick one leaves. A machine whose hook allows more can say so.
const GIT_BUDGET_MS = Number(process.env.TRUNK_GUARD_GIT_BUDGET_MS) || 15000;
const startedAt = Date.now();
let gitWasSlow = false;
const TRUNKS = new Set(['main', 'master', 'trunk']);

function decide(decision, reason) {
    process.stdout.write(JSON.stringify({
        hookSpecificOutput: {
            hookEventName: 'PreToolUse',
            permissionDecision: decision,
            permissionDecisionReason: reason,
        },
    }));
    process.exit(0);
}

const deny = reason => decide('deny', `${reason} Only the owner does this, never a session; say so in your report and carry on with the rest.`);
const ask = reason => decide('ask', reason);

// The commands of a command line, split at && || ; | and newlines, each as its words without quotes.
function commands(line) {
    return line.split(/&&|\|\||[;|\n]/)
        .map(part => (part.match(/"[^"]*"|'[^']*'|\S+/g) || []).map(word => word.replace(/^["']|["']$/g, '')))
        .filter(words => words.length > 0);
}

// The words after "git" and any -C <dir> or -c <x>, with the folder -C named.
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

function branchOf(ref) {
    const target = ref.includes(':') ? ref.slice(ref.lastIndexOf(':') + 1) : ref;
    return target.replace(/^\+/, '').replace(/^refs\/heads\//, '');
}

function repository(folder, cwd) {
    return folder ? path.resolve(cwd || '.', folder) : (cwd || '.');
}

function currentBranch(folder, cwd) {
    try {
        return runGit(folder, cwd, ['symbolic-ref', '--short', 'HEAD']).trim();
    } catch {
        return '';
    }
}

function runGit(folder, cwd, args) {
    try {
        return execFileSync('git', ['-C', repository(folder, cwd), ...args],
            { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'], timeout: Math.max(1, startedAt + GIT_BUDGET_MS - Date.now()) });
    } catch (failure) {
        gitWasSlow = gitWasSlow || failure.code === 'ETIMEDOUT';
        throw failure;
    }
}

function inATrunk(commit, folder, cwd) {
    try {
        return runGit(folder, cwd, ['for-each-ref', '--format=%(refname)', '--contains', commit, 'refs/heads', 'refs/remotes'])
            .split(/\r?\n/).filter(Boolean)
            .some(holder => /^refs\/(heads|remotes\/[^/]+)\/(main|master|trunk)$/i.test(holder));
    } catch {
        return false;
    }
}

function checkedOut(branches, folder, cwd) {
    try {
        const held = new Set(runGit(folder, cwd, ['worktree', 'list', '--porcelain'])
            .split(/\r?\n/).filter(line => line.startsWith('branch refs/heads/')).map(line => line.slice('branch refs/heads/'.length)));
        return branches.filter(branch => held.has(branch));
    } catch {
        return [];
    }
}

function remoteTip(remote, branch, folder, cwd) {
    try {
        const line = runGit(folder, cwd, ['ls-remote', remote, `refs/heads/${branch}`]).trim();
        return line ? line.split(/\s+/)[0] : null;
    } catch {
        return null;
    }
}

function checkDeletion(branches, tipOf, folder, cwd, where) {
    const trunk = branches.find(branch => TRUNKS.has(branch.toLowerCase()));
    if (trunk) {
        deny(`Deleting ${trunk} removes the trunk.`);
    }
    const inUse = checkedOut(branches, folder, cwd);
    if (inUse.length > 0) {
        ask(`Deleting a branch checked out in a worktree, such as a project's primary, is the owner's call: ${inUse.join(', ')}.`);
    }
    const unmerged = branches.filter(branch => {
        const tip = tipOf(branch);
        return !tip || !inATrunk(tip, folder, cwd);
    });
    if (unmerged.length > 0 && gitWasSlow) {
        ask(`git did not answer in time whether the trunk holds ${unmerged.join(', ')}, so deleting it is the owner's call.`);
    }
    if (unmerged.length > 0 || branches.length === 0) {
        ask(`Deleting ${where} branch whose work is not in the trunk is the owner's call: ${unmerged.join(', ') || 'no branch named'}.`);
    }
}

function checkPush(rest, folder, cwd) {
    const options = rest.filter(word => word.startsWith('-'));
    const positional = rest.filter(word => !word.startsWith('-'));
    const remote = positional[0] || 'origin';
    const refs = positional.slice(1);
    const forced = options.some(option => /^(--force(-with-lease)?(=.*)?|--force-if-includes|-[a-z]*f[a-z]*)$/.test(option))
        || refs.some(ref => ref.startsWith('+'));
    const deleting = options.some(option => option === '--delete' || /^-[a-z]*d[a-z]*$/.test(option));
    const deleted = deleting ? refs.map(branchOf) : refs.filter(ref => ref.startsWith(':')).map(ref => branchOf(ref.slice(1)));
    const pushed = deleting ? [] : refs.filter(ref => !ref.startsWith(':'));

    if (deleted.length > 0 || deleting) {
        checkDeletion(deleted, branch => remoteTip(remote, branch, folder, cwd), folder, cwd, 'a remote');
        if (pushed.length === 0) {
            return;
        }
    }
    if (options.some(option => option === '--mirror' || option === '--all')) {
        deny('A push of every branch at once can reach the trunk.');
    }

    const targets = pushed.length > 0 ? pushed.map(branchOf) : [currentBranch(folder, cwd)];
    if (targets[0] === '' && gitWasSlow) {
        ask('git did not answer in time which branch this push is on, so it may be the trunk: the owner decides.');
    }
    const trunk = targets.find(target => TRUNKS.has(target.toLowerCase()));

    if (trunk) {
        deny(`Pushing to ${trunk} goes through a pull request that the owner completes.`);
    }
    if (forced) {
        ask('A force-push rewrites history others may have built on.');
    }
}

function checkGit(words, cwd) {
    const git = gitArguments(words);
    if (!git || git.rest.length === 0) {
        return;
    }
    const [verb, ...rest] = git.rest;

    if (verb === 'push') {
        checkPush(rest, git.folder, cwd);
    }
    if (verb === 'branch' && rest.some(word => /^(-[a-zA-Z]*[dD][a-zA-Z]*|--delete)$/.test(word))) {
        const branches = rest.filter(word => !word.startsWith('-'));
        checkDeletion(branches, branch => `refs/heads/${branch}`, git.folder, cwd, 'a');
    }
}

function checkPullRequestCli(words) {
    const line = words.join(' ').toLowerCase();

    if (/\bgh\s+pr\s+merge\b/.test(line) || /\bgh\s+pr\s+review\b.*--approve\b/.test(line)
        || /\bgh\s+api\b.*\/pulls\/\d+\/merge\b/.test(line)) {
        deny('Merging or approving a pull request is the owner\'s.');
    }
    if (/\baz\s+repos\s+pr\s+set-vote\b/.test(line)) {
        deny('Voting on a pull request is the owner\'s.');
    }
    if (/\baz\s+repos\s+pr\s+update\b/.test(line)
        && /--status\s+(completed|abandoned)|--auto-complete\s+(true|yes)|--bypass-policy\s+(true|yes)/.test(line)) {
        deny('Completing, abandoning or auto-completing a pull request, or bypassing its policy, is the owner\'s.');
    }
}

// A REST call, by any client, that completes, abandons, auto-completes or force-merges a pull request.
function checkRest(line) {
    const lower = line.toLowerCase();
    if (!/pullrequests|\/pulls\//.test(lower)) {
        return;
    }
    if (/"status"\s*:\s*\\?"?(completed|abandoned)|autocompletesetby|bypasspolicy|\/merge\b|\bvote\b/.test(lower)) {
        deny('Completing, abandoning, merging or voting on a pull request is the owner\'s.');
    }
}

let raw = '';
process.stdin.on('data', chunk => { raw += chunk; });
process.stdin.on('end', () => {
    let tool = '';
    let input = {};
    let cwd = '';
    try {
        const parsed = JSON.parse(raw);
        tool = parsed.tool_name || '';
        input = parsed.tool_input || {};
        cwd = typeof parsed.cwd === 'string' ? parsed.cwd : '';
    } catch {
        process.exit(0);
    }

    if (/(merge|complete|approve|abandon)_?pull_?request|pull_?request_?(merge|complete|approve|abandon)/i.test(tool)) {
        deny(`${tool} acts on a pull request in a way only the owner does.`);
    }

    if (SHELLS.has(tool) && typeof input.command === 'string') {
        for (const words of commands(input.command)) {
            checkGit(words, cwd);
            checkPullRequestCli(words);
        }
        checkRest(input.command);
    }

    process.exit(0);
});
