# 40. The Pasture shows the work

**Status:** accepted (2027-01-01), D125 ([decisions.md](../decisions.md)). Built with this page; the
agents' side (do leads keep the queue, do workers close their own items) is seen only in use (§7).

## 1. What it is for

The owner named two problems: **losing track of what is left**, and **learning late that something is
blocked**. The Pasture today shows who is running and who needs you; it says nothing about the work
itself. This page adds the work, from the one list Peguwire already has: the lead's queue on the board
(design 38).

What it is **not**:

- **Not a second list.** No repo file (`plan.md` or a task file) is read; the board's queue is the list,
  so it works for anyone's repos. It lives as long as the core does (D125: "Yes, core is enough").
- **Not a status source.** A sheep's state still comes only from what its program reported (ADR-0007).
  An item's state is the board's, written by agents, and never makes a sheep look busy or idle.
- **Not a tracker or an editor.** The app only reads the board. Agents add, give, block and close items
  through `peguwire board`; the person reads.

## 2. What the queue gains

Each addition is a field added to `peguwire.board`, never a rename (frozen once published):

| Field | On | What |
|---|---|---|
| `id` | item | A number for the item that never changes and is never reused on that board (`#7`). Older items get one on the next write. |
| `needs` | item | Ids of items it waits on. A need that is no longer on the board is done, so it no longer holds the item. |
| `blocked` | item | Set by hand: the item is stuck on something outside the board. |
| `done` | lane | How many of the lane's items were marked done. |
| `next_item` | document | The next id to give, so a done item's id is never given again. |

An item is then in one of three states, worked out when read (`BoardDocument.StateOf`):

- **Ready:** queued, not given, nothing it needs still open, not blocked.
- **Given** (in progress): given to someone, not blocked.
- **Blocked:** marked blocked, or something it needs is still on the board.

**Done** is as before: the item leaves the queue, and now the lane's `done` count goes up.

## 3. Who writes what (D125: "Lead adds, any closes")

| Verb | Who |
|---|---|
| `queue <lane> add [--needs 3,5] "<text>"` | the lead |
| `queue <lane> give <n> --to <who>` | the lead |
| `queue <lane> needs <n> [3,5]` (empty clears) | the lead |
| `queue <lane> block <n>` / `unblock <n>` | the lead, or whoever the item is given to |
| `queue <lane> done <n>` | the lead, or whoever the item is given to |

`<n>` is the item's place in the lane, as before, or its id as `#7`. "Given to" matches the caller's
address, or a role the caller holds now (resolved when used, as mail's `to`). This guards against
mistakes, not attacks: any program with access to the core can write the document, as with mail.

`peguwire board` prints each item's id, its state and what it waits on, and each lane's done count.
The MCP tool `peguwire_board_queue` takes the same actions. The skill gains one paragraph: the lead keeps
the queue as the list of what is left, with `--needs` for what waits on what; a worker marks its own
item done or blocked.

## 4. In the Pasture

The queue belongs to a computer, not a workspace, so **the work is a field on that computer's farm**,
under its rooms. This differs from D125's "a room shows its queue": no queue belongs to a room. The
owner's scope still holds: the field shows only while the farm has sheep ("Only with a flock").

- **One row of plots per lane**, under a sign with the lane's name. Each item is one tile:
  - **ready:** tall grass (`GrassTiles`' tufts);
  - **given:** a sheep grazing it (`GrazeRight`);
  - **blocked:** a shut gate (`GateShut`).
- **Haystacks** at the row's end: a hay bale (`HayBale`) with the lane's done count beside it.
- **What waits on what** is said, not drawn as lines: a blocked plot's tooltip and card say
  "Waits on #3, #5". Lines across a wrapping row would cross the yard and other rows; the words alone
  carry the fact, as everywhere in the Pasture.
- **Clicking a plot opens its card:** the item's words (framed "Written by an agent"), its state, who
  it is given to, and what it waits on. A ready item's card offers **Start an agent on this**.
- **Start an agent on this** opens New terminal › Agent on that computer. Its task is filled in as
  "Board item #7 (lane *tests*): <words>", and its folder is the lead's folder when known (else the
  last one used there). The person picks the agent, sees the line word for word, and confirms, as today
  (D125: "Dialog, prefilled"). Nothing is marked given: the lead does that when it hears.
- **High Contrast** shows words alone: each plot as a text button "#7 Tests for the cache", its state
  beside it.
- **Screen readers** hear each plot as its words, its state as the item status. A look is never said;
  a fact always is.
- **No alert.** A blocked item shows only here (D125: "Pasture only").

All art is from sheets already catalogued (`PastureSprites`): no new art.

## 5. Patterns

- **A pure read model** (`PastureWork`, in `Fili.Peguwire`): from a board and a computer's terminals,
  the lanes with their plots, states, holders' names and waits, and the done counts. The view draws it
  and tests check it without Avalonia.
- The rest is what design 38 already has: repository over a core document, command over pure edits.
  No new pattern.

## 6. Riskiest part

The code is low risk: the same document, the same verbs, art already in the catalogue. The risk is in
the agents, as design 38 §7 found: **does a lead keep the queue as the list of what is left, with
`--needs`, and does a worker close or block its own item?** If not, the field shows an empty or stale
yard. What lowers it: the skill names the verbs, `peguwire board` prints the state and the waits, and
a worker can close its own item without going through the lead.

## 7. Not tried

No live run with real agents was made for this page. The first use with a real lead is the test, as
design 38's spike was for the board; note what it shows in this section.
