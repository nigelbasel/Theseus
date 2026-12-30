# The method

[Help home](index.md)

**File > Method…** (Ctrl+Shift+M) shows the method your workstreams follow: what it is, each rule and why it holds,
each pipeline drawn as a diagram, and what Theseus itself checks. It reads the method's files and changes nothing.

## Where it is read from

Theseus reads a folder that holds `method/` and `plugin/`:

- the folder named in **Options > Folders > Method folder**, such as your clone of Theseus, so an edit you make there
  shows at once; or
- when that is empty, the copy that comes with Theseus, which each update of Theseus replaces; or
- when your team publishes its own method and you have set its marketplace in **Options > Folders > Method marketplace**,
  your team's plugin, named in **Method plugin** below it. That is the copy Claude Code installed, which each update of
  the plugin replaces.

For either copy, the window says that an update replaces it, along with any edits you make there.

If none is there, usually because your team's plugin is not installed yet, the window says so and offers **Choose folder…**.
**Tools > Set up Theseus…** installs the plugin, at its tools step.

The same method is what Theseus applies: the coding rules every Review card is given, the project format an updater
card is given, and the starter a new project begins with all come from it. Only when none of these is found, or the
method has no such file, does Theseus use the files built into the app itself.

## What it shows

The list on the left holds the parts of the method. It opens on **How it hangs together**, one diagram of every part and how
they connect, with a link to each part below it.

| Part | Shows |
|---|---|
| What the method is | The method's README, without its rules |
| Rules | Each rule, the reason it holds, and what it was learnt from, one group per rules file |
| Pipelines | Each pipeline drawn as a diagram, then each stage: who does it, when it runs, what it produces and writes, the gate after it, and whether it can be skipped |
| Project format | What a project file holds, including rounds |
| Writing skills | The skills that write each stage's artefacts, and the stages they serve |
| Templates | The files a new project starts with |
| Hooks and guards | What runs at each moment of a session, and the guards Theseus installs |
| What Theseus enforces | The gates and checks Theseus holds itself, and where a pipeline file says something different |

## The file behind each part

The line above each page names the file it is read from. **Open in editor** opens that file, and **Show in folder**
opens its folder. Links between method files go to the matching part; a link to any other method file opens it.

Save a change to a method file and the window shows it within about a second, keeping the part you were reading. F5
reads it again by hand.

## When a file cannot be read

A pipeline that cannot be read is shown as a part of its own, saying which line and why; a skill or hooks file that
cannot be read is named on its part's page the same way. The rest of the method is still shown.

## Copying

Select text in a page and copy it with Ctrl+C, or Ctrl+A then Ctrl+C for the whole page.
