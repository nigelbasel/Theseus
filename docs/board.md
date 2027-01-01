# The board

[Help home](index.md)

## While Theseus starts

A small window with the Theseus name and icon shows at once, with one line saying what Theseus is doing, such as
"Reading your cards and projects…". It closes when the board is drawn. If a step takes longer than ten seconds, it
also says how long it has been waiting on that step. A copy of your data is kept in the background once the board is
open, so a large data folder never holds the board up.

The first time Theseus opens with no projects folder, **Set up Theseus** opens by itself. See
[Getting started](getting-started.md#windows-theseus-and-the-plugin).

## Board and projects

The main area shows the **board**, where every card sits in a grid, **All projects**, every project's pieces of work by
stage, or **a project's own view**. The toolbar starts with **Back** and **Forward**, then **Board** and **All
projects**, the one shown pressed. **Ctrl+B** or **Go > Board** opens the board, and **Ctrl+0** or
**Go > All projects** opens All projects, from anywhere.

Over a project's view is a row of tabs, one per project, for moving between them. **Ctrl+1** to **Ctrl+8** opens the
project tab of that number, **Ctrl+9** the last tab, and **Ctrl+Tab** and **Ctrl+Shift+Tab** the next and previous.
**Back** and **Forward** on the toolbar, **Go > Back** and **Go > Forward**, **Alt+Left** and **Alt+Right**, or the
mouse's back and forward buttons, move through the places you have been: the board, All projects, and each project
with what was selected in it. Right-click a
project's tab to start, stop, close or archive that project. See [The project view](project-view.md).

The toolbar is the same in every view, and acts on what is shown. On the board its card commands act on the selected
cards, and in a project on the selected piece of work's card. On All projects they are greyed, as the project commands
are, and say to open a project's tab.

Under the toolbar, every view has the same two lines over its cards: [Find cards](#finding-cards) with the filters that
apply everywhere, then that view's own choices.

## Columns and rows

The board is a grid. **Columns are stages**: how far along a piece of work is. **Rows are areas**: what kind of
work it is. A new board has the columns **Today**, **In flight**, **Parked** and **Done**, and one row, **Unfiled**.
Name and order both in **Tools > Options > Board**, under **Stages** and **Areas**.

Drag a card to move it to another cell. Where a card sits is remembered.

## Resizing columns and rows

Drag the edge between two column headings to make one wider and the other narrower; the rest stay as they are.
Double-click an edge to make every column even again.

Drag the bottom edge of a row to give it a set height, and its cells scroll their cards inside it. Double-click the
edge to let the row fit its cards again.

**View > Make lanes even** does both from the keyboard: every column gets an even share of the width, and every row
fits its cards. Sizes are remembered across restarts, separately for each view.

## Views

The same cards can be laid out in different ways. Choose in **View > Group by**. Theseus remembers your choice, and
what you folded in each view.

| Columns by | Shows |
|---|---|
| **Stage** | The stages above. Drag cards between them. |
| **Session state** | What each session is doing: **Needs you**, **Working**, **Idle**, **Not running**, and **Done** for finished work. Cards move by themselves as their sessions change. |

| Rows by | Shows |
|---|---|
| **Area** | The areas above. Drag cards between them. |
| **Folder** | The folder each workstream works in. A card with no folder set is under **No folder**. |
| **Chain** | Each chain of hand-overs, named after the card it starts from, then **Not in a chain**. See [chains](chains.md). |
| **None** | One row, **All work**, holding everything. |

Columns by session state and rows by area is a good view for the working day: the left column is everything
waiting on you. Columns by stage is the view for planning.

A card is dragged only along what you place by hand: between columns while they show stages, and between rows while
they show areas. With columns by session state and rows by area, cards move up and down between areas only; with
neither, a card cannot be dragged. A card keeps its stage and its area whatever the board shows, so switching back
shows it where you put it. Dropped across a column or row that follows the work, nothing moves that way and the status
bar says so.

## Showing fewer cards

**Show**, over the columns, chooses which cards the board shows:

- **All**: every card.
- **Projects**: only the project cards.
- **Workstreams**: only the workstreams that are in no project.

The same choices are in the **View** menu. While Show hides some cards, a note beside it says so.

**Active only** (**Ctrl+K**), on the line with the search box, hides every card that has no session and nothing waiting on you. A
project stays while any of its cards is active. It combines with everything else on this page, and is remembered.

### Finding cards

**Find cards** (**Ctrl+F**, or **/** when you are not typing in a box) matches any part of a card's title, key,
project, area, Jira key, tag, branch or repository. Type **#** and a tag to match only that tag. The cards it does not
match are dimmed; **Hide the rest** hides them instead, with any row or column left empty. **Enter** or **F3** goes to the next match, **Shift+F3** to
the one before, **Ctrl+Enter** opens the match, and **Esc** or **Clear** clears the search. A folded column or row
says how many of its cards match, so a fold never hides a match.

The box remembers what you searched for: its drop-down lists your recent searches. **Tags ▾** beside the box lists
every tag with how many cards have it. Tick tags to show only the cards that have
them: **Any** shows cards with any of the ticked tags, **All** only cards with every one, and **Clear all** unticks
them. Add tags to a card from its
menu or its Properties; see [Cards](cards.md).

**Worked on** keeps what had a session open in the last day, 3 days, week or month, counted back from now. A session
that is open now always counts.

The search, the tags, **Worked on**, **Active only** and **Hide the rest** are one filter, and it applies everywhere:
to the board, to the boxes of [a project's view](project-view.md), to the project tabs, and to [Chains](chains.md). A tab is dimmed, or hidden,
by the tags on the project's own card; the tab that is open always stays. A note beside **Active only** says how many
projects' tabs are hidden.

While any of it but **Active only** and **Hide the rest** is on, a line over the board says so, so the board never looks complete when it is
not. The status bar says how many cards match, and **Include archived** there searches the archive as well.

## Paused and Blocked

Paused and Blocked are **marks on a card**, not columns, so a card keeps its stage while it waits.

- **Paused**: set aside on purpose.
- **Blocked**: waiting on something outside your control.

Set either from the card's menu, from **Workstream > Mark as paused** or **Mark as blocked** for the selected cards,
or in the card's Properties. **Workstream > Clear paused and blocked** takes both off. The pause button on a card
marks it paused too. A marked card says so in amber under its title. Starting a paused or blocked card asks first
whether the mark still holds:

- **Yes** clears the mark and starts it.
- **No** leaves it marked and does not start it. When you are starting several cards, the rest still start.
- **Cancel** starts nothing.

## Folding

Anything can be folded, and Theseus remembers what you folded when it restarts.

- **A card**: the chevron beside its status folds it to its title, and opens it again. A folded card keeps its status
  dot, which is lit while its session is running.
- **A row**: the chevron beside the row's name. A folded row shows how many cards are at each stage, and how many
  are live when sessions are running in it.
- **A column**: the chevron beside the stage's name folds it to a narrow strip in every row. The strip shows its card
  count and how many have a session running; hover over it for both in words.

**View > Fold cards with no session** folds every card that is not running, leaving live work full size. **View >
Fold all** folds every card. **View > Unfold all** and **View > Unfold all rows and columns** open
everything again. The first three are also on the toolbar.

## The archive

**View > Show archived cards** shows what has been put away instead of the working cards. Archiving takes a workstream off the
board without losing anything: its plan, notes and history stay. **Workstream > Restore selected** puts the selected
cards back. A closed or archived project is listed under **Archived** as well; see
[The project view](project-view.md).

## The side panels

Side panels open beside the board and the project view. Drag a panel's inner edge to make it wider or narrower.

| Panel | Opens with | Where | Shows |
|---|---|---|---|
| **Live sessions** | **F7** | Left | Every running session. |
| **Locks** | **F8** | Right | The machine's shared locks: who holds each, and who waits. See [Locks](locks.md). |
| **Chains** and **Waiting for you** | **F9** | Right | The chains of linked cards, or everything waiting on you. See [Chains and proposals](chains.md). |

Locks, Chains and Waiting for you are three views of one panel on the right, chosen by the bar at its top. **F9** opens
it on Waiting for you when anything waits, otherwise on Chains.

### Waiting for you

**Waiting for you** gathers in one place everything that needs you, in sections that show only when they have
something in them:

- **Did not start**: the starts that were refused, and why, with, as they apply, **Open project.md** to correct the
  card's row, **Start again**, **Open card** and **Dismiss**.
- **Questions**: what sessions have asked you, each with a button for each answer. A question Theseus guessed from the
  end of a session's turn, because the session did not ask it properly, says so and offers **Not a question**.
  A question shows here even while its card or project is paused or stopped: your answer is kept and given to the
  session when it next runs.

**Open card** goes to the card itself: on the board, or, for a project's card, its box in that project's view, selected
and scrolled into sight, where a right-click offers its actions.
- **Proposed**: new workstreams sessions have proposed, with **Review…**, which opens the proposal to approve or reject it, and **Open brief**.
- **Needs you**: reports and hand-overs waiting for you, with **Read the report…** and **Not yet**; and cards
  that ended without handing in their document, with **Ask for the report**, **Accept without a report…**,
  **Not needed…** and, under **More**, **Open handoff**.
- **In projects**: each project with something waiting, with **Open**, which opens the project at what waits.

See [Chains and proposals](chains.md) for reports and proposals, and
[The project view](project-view.md#what-waits-for-you) for a project's own waits.

The toolbar's three panel buttons stay pressed while their panel is open, and each shows a count: the live sessions,
the locks in use and the chains. Beside them, **Waiting for you** shows how many things wait on you and opens that tab
directly; pressed again, it closes the panel. **View > Waiting for you** does the same. Its count, and the locks
count, turn amber with a **⚠** when something needs you: anything in Waiting for you, or a lock held for more than 90
minutes or a test container nobody owns.

## Banners

A banner shows over the board only while there is something to answer. Every banner's text can be selected, and its
copy button copies all of it.

| Banner | Shows when | What you can do |
|---|---|---|
| A newer version | A newer release is published | **Update and restart**, **Skip this version**, or **Cancel** a download under way. See [Updates](updates.md). |
| A file could not be read or saved | One of Theseus's own files is unreadable, so its changes are not being kept | **Restart and read again**, **Restore backup**, or **Start empty…** |
| Stops waiting to finish | Sessions were asked to stop before this Theseus opened and are still open | **Close them**, or **Leave them running** |
| Cards held for their inputs | A start was held back because a card still waits on a document | **Start without their inputs**, or **Skip them** |

While a search or a tag filter is on, a line over the board says so (see [Finding cards](#finding-cards)). While
something takes long enough to notice, such as reading the board again, a thin line under the toolbar says what
Theseus is busy with.

## The menus, toolbar and status bar

Every command is in a menu. The ones you use most also have a toolbar button. Hover over a toolbar button to see its
name and shortcut. A command that cannot act now is greyed, never hidden, and its tooltip says why. Every key is
listed in [Keyboard shortcuts](shortcuts.md).

| Menu | What is in it |
|---|---|
| File | New project, New workstream, Time, Day report, Morning standup, Exit |
| Edit | Select all, Select live, Invert selection, Unselect all, Find cards, Find next, Find previous, Properties |
| View | The panels (Sessions, Locks, Chains, Waiting for you) and Side panels (fold and unfold all chains or locks, Add link); Group by (columns, rows, and how a project's tab is laid out); Show archived cards; Show all cards, only projects, only workstreams, or just active cards; All projects layout (show closed projects, fold and unfold all rows, reset columns, collapse, expand or show the details of every card); Fold all and Unfold all (the board's cards, a project's pieces of work, or All projects' rows); Make lanes even; Toolbar and Status bar; Refresh |
| Go | Back and Forward, then Board, All projects and Open project: the places Theseus shows |
| Workstream | Start and Stop the selected cards, mark them paused or blocked or clear the marks, Archive and Restore them; for the one selected card, or the selected piece's card in a project, every command on its right-click menu, and Delete |
| Project | Start the project, Stop the project, Focus lead session, View spec and Accept spec (for a spec waiting on you in the open project), New workstream in this project, Close project, Archive project, Properties, What needs attention, Rename objective (for the selected objective), Make the overview report and Ask the lead to write its prose: the open project's commands. Open project.md, Add objective, Tags, Reopen project and Not a project act on the open project or, with none open, the one project ticked |
| Window | Arrange windows (tile, cascade or stack the terminal windows), Bring project window forward (the terminal window the open project's sessions run in) |
| Tools | Options, Set up Theseus, Duties, Paused after failing runs, Open logs folder, Open data folder |
| Help | These pages, How your work is laid out, Check for updates, What's new in this version, About Theseus |

The toolbar holds the same buttons in every view, from the left:

- **Back**, **Forward**, **Board** and **All projects**.
- **New** (a workstream; on a project's tab, a workstream in that project) and **New project**.
- **Start card**, **Stop card**, **Pause card**, **Archive card** and **Focus session**: the selected cards, or the
  selected piece of work's card in a project. **Card actions ▾** lists what else that piece of work offers.
- **Start project**, **Stop project…**, **Focus lead session**, **What needs attention** and ⋯ **More**, with the
  overview report, Close, Archive and Properties: the open project.
- The panel buttons: Sessions, Locks, Chains, Waiting for you.
- **Fold cards with no session** on the board, **Fold all** and **Unfold all** for what is shown, and **Reset columns**
  on All projects.
- **Time**, **Morning standup**, **Arrange windows** and **Refresh**.

In a window too narrow for them all, the buttons at the right go under the arrow at the toolbar's end. **Refresh**
(**F5**) reads the board again and checks for a new version. While it runs, the pointer shows it is busy, the status
bar says **Refreshing…** and then what it found, and Refresh is off until it ends.

A selected project starts and stops as a whole; see [Cards](cards.md#projects).

The **status bar** shows the latest notice at the left; click it to see the recent ones, with a button to copy them
all. Then, from left to right as they apply: how many cards the search matches, with **Include archived**, the
headless runs going and waiting, the card counts and what is selected, how busy the machine is (processors used by the machine, by the sessions, by
Microsoft Defender and by Docker; hover for what each means), the plan usage for the current session window and the
week (with a button to read it now), when GitHub was last read for pull requests and CI, the locks in use, the Claude account sessions run as, and
the version of Theseus.

When the machine is under pressure the status bar says so: **The machine is under pressure**, with what is scarce (the
processors nearly all busy, memory nearly gone, or the disks busy with a queue) and what holds the most of it, such as
builds and tests. It appears after about fifteen seconds of strain, so a brief spike does not show, and goes once the
machine has been clear for about thirty. While it shows, Theseus brings the board up to date less often, at most every
ten seconds, so its own reading does not add to the load; nothing is stopped and nothing is lost. The warning and its
end are in the log, and every five seconds Theseus writes the machine's load, and how long its tool and lock calls took,
to a daily load log beside it (`load-YYYYMMDD.log`, the last 14 days kept).

**View > Toolbar** and **View > Status bar** hide or show each. With the toolbar hidden, the search and every view's choices stay.
