// Makes, in the folder it is run in, what the secrets guard's check pushes: two repositories, each with a bare remote of
// its own and a commit that remote does not have. "planted" adds a made-up GitHub token, "clean" an ordinary line.
// Nothing is pushed by the check itself; the guard only reads what each push would send.

const { execFileSync } = require('child_process');
const fs = require('fs');
const path = require('path');

// Put together here so no scanner takes this file for a leak.
const PLANTED = 'gh' + 'p_' + '0Check'.repeat(7);

function git(folder, ...args) {
    execFileSync('git', args, { cwd: folder, stdio: ['ignore', 'ignore', 'pipe'], timeout: 120000 });
}

function commit(repository, message) {
    git(repository, 'add', '--all');
    git(repository, '-c', 'user.name=Theseus', '-c', 'user.email=theseus@localhost', '-c', 'commit.gpgsign=false',
        'commit', '--quiet', '--no-verify', '-m', message);
}

const folder = process.cwd();

for (const name of ['clean', 'planted']) {
    const repository = path.join(folder, name);
    git(folder, 'init', '--quiet', '--bare', `${name}.git`);
    git(folder, 'init', '--quiet', '-b', 'work', name);
    git(repository, 'remote', 'add', 'origin', path.join(folder, `${name}.git`));
    fs.writeFileSync(path.join(repository, 'README.md'), "A fixture for the secrets guard's check.\n");
    commit(repository, 'The fixture');
    git(repository, 'push', '--quiet', 'origin', 'work');
}

fs.appendFileSync(path.join(folder, 'clean', 'README.md'), 'And a line more.\n');
commit(path.join(folder, 'clean'), 'An ordinary change');
fs.writeFileSync(path.join(folder, 'planted', 'config.js'), `const token = "${PLANTED}";\n`);
commit(path.join(folder, 'planted'), 'A planted test secret');
