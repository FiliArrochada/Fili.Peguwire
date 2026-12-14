# 19 — Tutorial and onboarding

> **Status:** partly built (2026-12-04). B (guided pairing) shipped in 0.2.0, and E (the guide's
> nine pages, English) is in `docs/guide/`. Not started: A (the checklist, waiting on §6 question 2),
> C (short empty states with *Learn more*, waiting on a public address for the guide), D (tips) and
> the guide's translations; all four are in [plan.md](../plan.md#onboarding-design-19). §1 describes
> the app as of 2026-11-21, before B and E. *Since:* D and the translations built; A built
> 2026-12-14 (built.md *Get started*). There is no help menu, so the palette alone brings it back.
> *Show me with the demo* shows each state as the sidebar draws it rather than starting the demo
> core: the demo is a debug-build run, and the app never starts Herdr Core. Both confirmed by the
> owner (2026-12-14).

The owner asked for a tutorial on how to use Peguwire and how to pair, intuitive, after looking at
how the best apps of this kind teach; they chose the pairing flow first and the guide in the repo.

## As built

- **B, pairing as a guided flow** (0.2.0): numbered steps for the other device
  (`PairingOffer.Steps`), explanations under *More about this*, the own-computer line on both sides
  (`Pair_OnlyYourOwn`, `Pair_JoinOnlyYourOwn`); *Where is the other device?* (this network, or away
  from home through a VPN found by name, `LocalNetwork.VirtualNetworks`); both screens confirm
  (`Pairing/DeviceArrival.cs`: *Waiting for X…*, then *X is paired*); failures named with their fix
  (`Unreachable`, for SSH and the web gateway; the relay and Remote Desktop keep their own words).
- **E, the guide:** nine task pages in `docs/guide/`, pictures from `ViewTests` captures (dark,
  2026-11-26). Not linked from the app yet.

## 1. What Peguwire has today

- **No guide for people at all.** `README.md` is for developers (run, build, package);
  `docs/relay.md` is the only page for a person, and only about running a relay.
- **Empty states already teach a little** (`14` pass 6 and 24): *No terminal shown* ("Pick a terminal
  in the sidebar, or start a new one. Programs keep running when nothing shows them.") with *New
  terminal*; *Waiting for Herdr Core* with *Install instructions* and *Choose hc…*.
- **A phone or page that is not paired** says *Not paired* and a paragraph: "On the computer, choose
  Pair (the + beside Computers, or the command palette), then Give access, and scan its code with this
  phone's camera." The camera app opens the `peguwire-pair:` link (`MainActivity`); the app does not
  scan by itself.
- **The Pair dialog** has two sides, *Give access* and *Get access*, then a choice of way (SSH, Web,
  Relay, Remote Desktop), each with a paragraph of explanation, a note and a warning. Texts run 30–60
  words (`English.P.cs`); people read 3–5 words of a hint (Fluent, below).
- **The giving side never sees the device arrive** (checked in `PairingDialogs.ShowCode`): it shows the
  QR, the warning ("close this once it is paired") and the code, and waits for *Done* or *Cancel*. The
  person has to judge on the phone whether it worked, and nothing on the computer says so.
- Every word is in `Fili.Peguwire.Translations` in four languages; views are drawn for real in
  `ViewTests` (`PEGUWIRE_CAPTURE` saves PNGs per theme), which can make a guide's pictures.

## 2. What the best apps do (research, 2026-11-21)

Sources were checked unless marked *unverified*.

| Pattern | Who | Source |
|---|---|---|
| The real app first, no tour in front; fix the UI before adding onboarding ("tutorials didn't improve task performance") | Warp, NN/g | nngroup.com/articles/mobile-app-onboarding, docs.warp.dev/quickstart |
| A welcome block in the content linking to a checklist that stays reachable | Warp | warp.dev/blog/driving-user-activation |
| Few checklist steps, one verb-first action each, themed pictures, one walkthrough only | VS Code walkthroughs | code.visualstudio.com/api/ux-guidelines/walkthroughs |
| Empty states that say what the area is for and offer one button (and demo data) | NN/g | nngroup.com/articles/empty-state-interface-design |
| Help when the person reaches for it ("pull"), dismissable and findable again | NN/g | nngroup.com/articles/onboarding-tutorials |
| Teaching tips of a few words, spaced out, never for errors or status | Fluent | learn.microsoft.com/…/teaching-tip |
| Upfront steps only for required setup or a new idea; permissions asked when needed, with why | NN/g; Apple HIG, Material (*unverified*) | as above |
| A tutorial that does the real task and stays in the sidebar to revisit | ArcGIS via NN/g | nngroup.com/articles/onboarding-tutorials |

**Pairing in particular:**
- **The trusted side shows the code, the new side takes it**, with a typed code or link beside every
  QR (browser on the same screen, no camera, screen readers): Tailscale (tailscale.com/docs/…/set-up-qr-code),
  WhatsApp linked devices (*unverified*, third-party guides).
- **Numbered steps for the other device**, with the exact menu path ("Settings › Linked devices ›
  Link a device").
- **Live state on both screens**: waiting → connected, then straight into something working
  (Tailscale; OpenClaw's agent gateway pairs phones with a link carrying endpoint, single-use token
  and TLS pin, 10-minute expiry: docs.openclaw.ai/gateway/pairing).
- **A visible expiry**, and **failures named**: not the same network, firewall, code expired, with
  the next step.
- **A security line**: never scan a code someone sent you.

**Avoid:** forced card carousels at launch; tours that ignore what the person is doing; teaching the
obvious; status or errors in a tip; first-run content shown again to a returning person (Warp fixed
that by storing pending/seen/dismissed, warpdotdev/warp#14612); blaming the person for their
environment (Warp lost users whose shells broke on first launch).

## 3. Principles for Peguwire

1. **No tour.** The app opens on the real thing. Teaching lives in empty states, one checklist and a
   guide, each reachable again.
2. **Three ideas are new and worth teaching**, nothing else: programs keep running when Peguwire
   closes; a terminal's state (an agent working or needing you) shows everywhere; another device can
   show the same terminals.
3. **Pairing is the one guided flow**, because it spans two devices: each screen says what to do on
   the other, and both show when it worked.
4. **Few words.** A heading, one line, one button; the long explanation one tap away.
5. **Every platform, every language, every theme, a screen reader.**

## 4. The plan

### A. *Get started* checklist (desktop, and phone/page once paired)

A small card in the *No terminal shown* empty state, and a *Get started* entry in the palette and
the help menu to bring it back. Four steps, each one action, each ticked by doing it (stored in
`settings.json`, so it is never shown again once done or dismissed):

1. **Start a terminal**: *New terminal* (ticked by a terminal starting).
2. **Close Peguwire and open it again**: "your terminal is still there" (ticked on the next start
   with that terminal alive). The core idea, learnt by doing.
3. **Watch an agent**: run Claude Code or another agent in a terminal; its state shows in the sidebar
   (ticked by the first OSC 7501 report). Links to the guide's agent page.
4. **Reach it from your phone**: opens *Pair › Give access* (ticked by a device pairing).

Dismissable, with *Don't show again*. The demo session (`--demo`) can show every state without an
agent installed.

### B. Pairing made into a guided flow

- **Steps, not paragraphs.** Each way opens with numbered steps for *this* screen and *the other*
  ("On your phone: 1. Install Peguwire. 2. Open the camera and point it at this code. 3. Tap the link.").
  The current paragraphs move behind *More about this* (one tap).
- **A recommended way first.** Same network → SSH (or Web without an SSH server); away from home →
  the guide's page on ZeroTier/Tailscale or a relay. Today's choice of four ways shows second.
- **Both screens confirm.** The giving side shows *Waiting for the device…* and turns into *Paired:
  <device>* when it first connects (new: each way must report a device's first connection); the getting side goes
  straight to the computer's terminals.
- **Failures named, with the fix**: no answer → "Is the phone on the same network or VPN?"; refused
  key → "Pair again"; the address is a LAN one and the device is away → offer the VPN address (the
  ZeroTier case of 2026-11-21).
- **A security line** in the code's card: "Only scan a code shown on your own computer."
- Keep the typed code and *Copy* beside every QR; the QR's accessible name says what it is for.

### C. Empty and waiting states, rewritten short

Heading of a few words, one line, one button, then *Learn more* to the guide: *Waiting for Herdr
Core*, *No terminal shown*, *Not paired* (phone and page: "Pair with your computer" + *I have a code*),
an empty sidebar, an empty workspace.

### D. One-time teaching tips (sparingly)

At most three, each shown once when the person first reaches the thing, never on a timer: the state
icons on a sidebar row ("Agents show their state here"), the command palette chord, closing a pane
("The program keeps running"). Never for errors or status.

*Built* (`Shell/Tips.cs`, `MainViewModel.Reached`, `MainView.ShowTip`): a flyout with the words and
*Got it*, beside what it is about. One a run, so they come spaced out; a tip counts as seen only once
shown, in `AppSettings.TipsSeen` (per device; the words `states`, `palette`, `keeps-running` are
frozen). The palette tip only where a keyboard is the usual way in; the states tip goes beside the
first row whose icon shows a state; closing a pane teaches only when its program was still running.

### E. The guide (docs, linked from the app)

`docs/guide/`, Markdown, one page per task, pictures from `ViewTests` captures (light and dark),
linked from the app's *Learn more* buttons and the release notes:

1. Install (Windows, Linux; Herdr Core first)
2. Your first terminal, and why it survives closing Peguwire
3. Agents and their states
4. Workspaces, panes and tabs
5. Pair a phone (same network) — the main page, with the phone's steps
6. Reach your computer from anywhere: a VPN (ZeroTier, Tailscale) or a relay
7. A browser, Remote Desktop
8. Shortcuts and the command palette
9. When something does not work (troubleshooting by symptom)

Written for the person, in the release notes' voice; translated later (the app's four languages),
English first.

## 5. Phases

| Phase | What | Size |
|---|---|---|
| 1 | Guide pages 1, 2, 5, 9 and the *Learn more* links | S |
| 2 | Pairing flow: steps, recommended way, both screens confirm, named failures | M |
| 3 | *Get started* checklist and the empty states | M |
| 4 | Teaching tips, guide pages 3, 4, 6–8, translations of the guide | M |

Each phase adds its lines to the release notes and keeps every string in the four languages.

## 6. For the owner to decide

1. **Where the guide lives**: in the repo (`docs/guide/`, read on GitHub), on a page of its own, or
   shown inside the app.
2. ~~**Checklist step 3**: keep it (needs an agent) or replace it with the demo's states.~~ Decided
   (owner, 2026-12-14): **keep it**, ticked by a real agent's first report, with a *Show me with the
   demo* fallback for someone without an agent.
3. **A recommended way to pair** when away from home: a VPN, or the relay first.
4. **Phase order**: guide first (cheap, useful at once) or pairing flow first (the hardest part today).

(The owner answered 1 and 4 on 2026-11-21: the guide in the repo, `docs/guide/`, and the pairing
flow first. Question 3 was settled by what was built: a VPN found by name (*Away from home*).
Question 2 is still the owner's.)
