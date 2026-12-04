# 0017 — Unread clears on a second of focus, not on attach

**Status:** accepted (2026-11-15); built in 0.1.0.

Records what the app has done since M5 (2026-11-08). Amends
[0007](0007-status-only-from-reports.md), whose "viewing a terminal sets `herdr.seen`" it makes
precise.

**Context.** ADR-0007 marks a terminal read by setting label `herdr.seen` to its current turn when
it is viewed. With splits, a terminal is "viewed" whenever its tab is shown: four panes on screen
would clear four terminals' unread turns though the person read one. Attaching is no better: the
app attaches every visible pane, and restoring a layout on start attaches panes nobody has looked
at yet. The label is shared with every other herdr client, so a wrong mark hides the turn there too.

**Decision.** A terminal is marked read when its pane has held keyboard focus for one second
(`SeenTracker.Dwell`) in the active window while it is unread; a turn that ends while it keeps focus
starts the count again. Being shown in a split, attached, or focused in a window in the background
leaves it unread. *Mark read* (palette, Ctrl+Shift+R) marks it at once. The mark is the same label
as before, `herdr.seen=<turn>`, written once per turn: the tracker waits for the label to come back
through the mirror rather than writing it again.

**Consequences.** Unread means what a person expects: a turn stays unread until its terminal was
actually in front of them. Other clients see the same marks. Moving focus quickly across panes marks
nothing; a terminal glanced at for less than a second stays unread, which errs on the side of
showing a turn twice rather than hiding it. The rule is unit-tested (`SeenTrackerTests`, with a
fake scheduler) and seen live (2026-11-15) with scripted programs reporting turns: a second of focus
marks once, a turn ending under focus is marked again, and one ending while the window is in the
background stays unread until it comes to the front.

**Alternatives.** Mark on attach (clears panes nobody read, restored layouts included). Mark on any
visibility (a split clears everything in it). Mark only explicitly (every turn needs a click; other
clients would show everything unread forever). A longer dwell (marks read too late after a quick
answer).
