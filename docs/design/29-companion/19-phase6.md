# 19 — Phase 6: the phone and the page

**Status:** approved by the owner, 2026-12-08 (D52, as recommended). **Built and committed**; the MVP gate
is reported in § The MVP gate. Roadmap row 6 ([12](12-roadmap.md)); the quality pass per platform is
[11](11-quality.md), the voice cells [07](07-voice-vision-avatar.md).

## What phase 6 meets

Roadmap row 6: the phone with BR5 and BR2 and Android's voice, the page with BR5. Gate: [11](11-quality.md)'s
pass per platform; F5, F6 and F9 on a real phone (D26); the MVP gate ([11](11-quality.md) § Acceptance criteria).

## Decisions (D52)

1. **No real phone:** Android's voice is built and tested on stand-ins; its rows are reported unverified, and the
   phone ships typing and buttons for them ([11](11-quality.md) § Acceptance criteria).
2. **BR2 built, not offered** until a key exists (D15): the phone ships BR5. *Revised by the owner, 2026-12-08:*
   after the free-tier run (§ BR2 tried on a real provider) the owner chose to wire it now, offered with a warning
   that its answers may be slow (§ 6b — BR2 wired).
3. **The companion in development builds through a build property**, `-p:PeguwireCompanion=true`, Debug only (a
   phone and a page have no command line).
4. **The page's store in site storage, capped**, oldest conversations dropped first and said.
5. **Phase 6 ends at a report of the MVP gate**; removing the flag and the first release note stay the owner's.

## Riskiest part first

1. **Android's on-device recognition per language**, offline (a free recogniser matched to a fixed list in code).
   It needs a real phone; with none (decision 1), it is built and its matching tested, and the rows stay unverified.
2. **The page's store**, in site storage shared with the settings and the device's tokens. Measured in Chrome
   before building (2026-12-08): about 5 MB per site, **counted in UTF-8 bytes** ("ã" costs two), a write over
   quota refused with `QuotaExceededError` and **the old value kept**, a 1 MB write 2.8 ms and its read 0.7 ms. So
   a synchronous store with a byte budget works: 2 MB for the companion, the rest left to settings and tokens.

## Checkpoints

- **6a — the store and the heads:** the store over an `IStoreMedium` (a folder on the desktop and the phone, the
  site's storage on the page), the build property, registration in both heads, store-location tests per head.
- **6b — BR2 on the phone:** built in phase 4 ([17](17-phase4.md)), not offered (decision 2); wired on the phone and
  the desktop on 2026-12-08 (decision 2 revised).
- **6c — Android's voice:** local text-to-speech, the on-device recogniser, the microphone asked at the first press;
  spoken alerts while the app is hidden, shown too once it is back.
- **6d — acceptance and the record:** the page in headless Chrome, the phone's non-voice checks on an emulator, the
  MVP gate, an independent review, a git script.

## Record

### 6a — built (2026-12-08)

- **`IStoreMedium`** (`Fili.Peguwire.Companion/Store/StoreMedium.cs`): `FolderMedium` is the desktop's store as it
  was (same file names, the `.lock`, whole-file replace), now also the phone's; `KeyValueMedium` keeps each item
  under `Peguwire.companion.<name>` (frozen once published) within a UTF-8 byte budget, a refused write raising
  `StoreFullException` with nothing changed. `CompanionStore` takes either: a conversation that finds no room drops
  the oldest other conversations (the panel says so, `Companion_StoreDropped`); a note is never dropped, and one
  with no room is refused in words (`Companion_StoreFull`).
- **The phone:** `no_backup/companion` in the app's sandbox (`CompanionSetup.PhoneRoot`), out of backups and device
  transfer. **The page:** `SiteKeyValueStorage` over `storage.js` (a new `keys`), budget 2 MB, "this site's storage
  in this browser" as its place.
- **`PeguwireCompanion`** in the Android and browser projects defines `PEGUWIRE_COMPANION` only in Debug (checked:
  set in Debug, absent in Release); each head registers `CompanionOptions` under it, and the app builds the panel
  as on the desktop. BR5 only: no agent brain where no process can start.
- Tests: `StoreMediumTests` (budget, the site refusing, delete all sparing settings and tokens, oldest first,
  notes never dropped, the phone's folder, the words), each red on its planted bug; two were first too weak (both
  conversations dropped, so order never showed; no other conversation, so notes were never at risk) and were
  strengthened until their bugs turned them red. `CompanionStoreTests` unchanged and green.

### 6b — BR2 wired (2026-12-08)

At first not wired (decision 2). After the free-tier run below, the owner chose to wire it now: **BR2 is offered on
the phone and the desktop**, an exception to NFR-2's "offered only after its measurement meets it", since what
missed the budget was the free tier's queueing. Its declaration adds *answers may be slow: free-tier keys often
take 10 to 30 seconds* (`BrainOffer.MaySlow`).

- **Settings › Companion** gets the provider's address, a model and the key, hidden as typed, and *Use this
  provider*. The key goes only to the secret store (NFR-7), under id `companion-br2`, written once the brain was
  made, so a refused address keeps nothing. The field is emptied and never filled again; a blank key keeps the one
  saved ("a key is saved on this device"). A blank address removes the provider and deletes its key. Settings keep
  only `companionKeyed` (address and model). A store that refuses the key sets nothing. At start the provider is
  made again with the key read back; a key the store lost (a restore onto another phone) leaves BR5.
- **Where the key is kept:** on the desktop, the app's secret store (DPAPI, the Linux keyring); none there, no BR2.
  On the phone, a Keystore key of its own (`peguwire-companion`, apart from pairing's), sealing a file in the
  companion's no-backup folder, made to open only while the phone is unlocked (Android 9 and later; older phones
  lack the setting). Once made, the brain holds the key in memory for the run, as it must to send it.
- **The heads:** both make it through `ModelBrain.Make`; the Android head references the model-brain project only
  in companion builds. A key goes only over HTTPS (FR-29), the path's consent is asked like any other (D28), and a
  new address asks again.
- **Tests:** `CompanionViewModelTests` (a canary key only in the store and never in `settings.json`; made again at
  start from the store; a blank key keeps it; refused without HTTPS, a key or a store; removing deletes the key; the
  declaration's lines), each red on a planted bug.
- **On BlueStacks (Android 7.1, 2026-12-08):** the fields shown, the key masked, the provider set and chosen, the
  declaration naming Google's address, the person's key as the cost and the slowness warning, the path's consent
  asked. With a made-up key, Google's address ended as *an error of its own* and a host that does not exist as *not
  found*: so the transport (its own name resolution and TLS) runs inside the Android app and reached Google, which
  refused the key. **A full answer on a phone has not been seen**: it needs a real key typed into the phone.

### 6c — built (2026-12-08)

- **`AndroidSpeechOut`:** the phone's text-to-speech, only voices installed on the phone that need no network, in
  the app's language or silence and a notice naming Android's text-to-speech settings (`Speech_AddVoiceAndroid`).
- **`AndroidSpeechIn`:** only `SpeechRecognizer.createOnDeviceSpeechRecognizer` (Android 12+), offline preferred;
  Android 13+ is asked once at start which languages are installed on the device, and only those listen (Android
  12 cannot say, so it tries). The microphone is asked for at the first press (`MainActivity.AskAsync`); a refusal
  is said as on the desktop. **`RECORD_AUDIO` is declared only in a companion build** (an assembly attribute under
  the define): checked absent from the plain build's manifest.
- **`ChoiceMatch`:** Android takes no list of words, so a free result counts only when the **whole** result is a
  choice, without case, accents or punctuation ("don't stop" is not "stop"), best result first, under the 0.5 floor
  (Windows' measurement; unmeasured on a phone). Tests red on four planted bugs.
- **Spoken alerts while hidden** (the phase 5 review's latent finding): `AlertDesk` keeps the hidden look's notice
  for the window's first look once the app is back (test red on its planted bug).

### 6d — acceptance (2026-12-08)

| Platform | Machine | Checked | Result |
|---|---|---|---|
| Page | headless Chrome, this machine, the browser head published (Debug, companion on) and served on loopback | the panel; BR5 (*Who needs me?*); F1 in one step (*What happened while I was away?*); the microphone; the store in site storage, after a full browser restart | all as designed: BR5 and the briefing answered in Portuguese (the browser's language); voice said unavailable in words; one conversation under `Peguwire.companion.conversations/<id>`, still there after the restart |
| Android | BlueStacks (Android 7.1), an x64 APK with the companion on | the panel; BR5; the microphone; the store's place; only BR5 offered | as designed: BR5 answered; voice unavailable in words (no on-device recogniser before Android 12); the store at `/data/user/0/com.filiarrochada.peguwire/no_backup/companion` (the panel's own words) |
| Android | a real phone (D26) | F5, F6, F9 per language; F6 in 2 steps | **unverified**: no phone (decision 1) |
| Page | not reached | BR5 about real terminals | the page was not paired with a core: BR5 answered from no computers |

**Found on the phone and fixed:** the panel's settings cut their checkbox labels off and pushed *Delete all* past
the panel's edge at a phone's width; labels now wrap and the buttons wrap (view tests 89/89). **Found, not fixed:**
with the sidebar and the panel both open on a 1280-pixel-wide screen, the main view's connection notice is squeezed
to a narrow column and cut off (the main view's layout, not the panel's). *Elsewhere kept* names agents and
providers on heads that offer neither. (Both fixed 2026-12-13: a narrow banner puts its buttons under its words,
`MainView.PlaceBannerActions`; the line shows only where an agent or a provider can be a brain,
`CompanionViewModel.OffersOthers`.)

Full suites green after the review's fixes: unit 1943 (1 skipped, as before), view 89; the Android head built
with and without the property, the browser head with it, no warnings. No package added in phase 6, so the heads'
notices are unchanged.

### Independent review (2026-12-08)

A reviewer read the phase's changes without this record. Fixed:

- **Spanish and French never listened on Android 13+:** the installed languages were compared as written
  (`es-ES` against `es`); now through `VoiceMatch.Pick`, as voices are.
- **The microphone button greyed out while listening**, so a second press could not stop it: `TalkAsync` allows
  concurrent runs (its own first lines end a press).
- **A conversation too big for the whole budget dropped every other conversation and was refused anyway:** one is
  dropped only when the conversation would fit with all others gone (`IStoreMedium.FitsWithout`); a delete that
  removes nothing ends it, and *dropped* is said only after a write that worked. Test red on its planted bug; the
  notes test's other conversation was made big enough for dropping it to make room.
- **Confidences all zero** (some recognisers send zeros rather than none) refused every result: they count as not
  given. Test red on two planted bugs.
- **The permission request cancelled** (the activity gone) threw out of a press: it is a refusal of nothing, null.
- **A line Android's speech never finished held the voice for ever:** each line waits at most 30 s plus a second per
  five characters, then is stopped and logged.
- **The hidden looks' notices grew without end** over a long absence: the newest three are kept (test red on its
  planted bug).

Accepted and recorded ([09](09-security-and-privacy.md)): a second permission request while one is open is
answered as refused, as Android answers only one.

## The MVP gate

[11](11-quality.md) § Acceptance criteria, as of 2026-12-08:

| # | Criterion | State |
|---|---|---|
| 1 | Every MVP row's live test | Desktop: F1–F9 passed (phases 3–5). Page: F1 and BR5. Phone (2026-12-09, below): BR5 and **F5 passed** in English and pt-PT; F6 heard by voice in English on a second phone, by tap and by hold (no computer paired: BR5's answer over a core unseen); **F9 unverified** (pt-PT has no recogniser) |
| 2 | Steps beat the baseline | F1 in 1 (desktop, page); F3 ≤ 2 and F4 in 2 (phase 3); F6 in 2 on a phone (press, speak), **over a paired computer unseen** |
| 3 | Time targets per brain | Met for both offered brains over 20 turns: the model server ([17](17-phase4.md)) and Claude Code (§ Claude Code measured, below: median 3.10 s, p90 3.99 s). Copilot not offered. BR2 offered by the owner's decision though a free-tier key missed the budget (§ 6b), with its warning; a paid key is unmeasured |
| 4 | Every Must requirement | Passing on the desktop; FR-7 on the phone passed (2026-12-09); **FR-8 on the phone unverified**; FR-20's BR2 wired and reached on an emulator, a full answer on a phone unseen (no key typed there). The phone no longer holds the desktop's release (D71) |
| 5 | Threat and failure tests | Each red once on a planted bug (phase records) |
| 6 | The data rule | The canary and log-call tests in the suite, green; `AgentContractTests` unchanged |
| 7 | Four languages | Every string in four (the build insists); voice cells tested on the desktop; pt-PT recognition on Windows built and checked with a real microphone (D75) |
| 8 | No local model; BR5 with no brain | Yes, on desktop, page and phone |
| 9 | Nothing regresses | Unit and view suites green |
| 10 | Packages | System.Speech (phase 5) in the desktop's notices; none copyleft |
| 11 | Release notes | The check runs; nothing reachable yet, so no line (every companion commit carries `no-release-note`) |

**Verdict: not passed yet.** The desktop passes (criterion 3 met on 2026-12-08, below) and so does the page
(BR5, F1, its store). The phone's F5 passed on the D26 phone (2026-12-09); F6 was heard by voice on a second phone
(below), but not yet over a paired computer, and F9 on a phone is unseen; a full BR2 answer on it needs a real key; per
[11](11-quality.md) the phone would ship BR5 and BR2 with typing and buttons. Removing the flag is the owner's.

### The release build, end to end (2026-12-17)

A Release build of the desktop with the companion on and no flag, in Portuguese, on the demo core (made-up
terminals), its own settings and companion folder; driven through UI Automation. Claude Code 2.1.352 on the owner's
subscription: **9 real turns** (the self-test and 8 questions), by the owner's leave.

| Check | Seen |
|---|---|
| F1, BR5 | *Who needs me?* and the briefing answered in one press each, from code |
| F7 | Claude Code offered only after its self-test passed; chosen and saved; with the path off, the question was answered by BR5 and nothing was sent; the path on, it answered |
| F2 | a usage question answered right from the demo's numbers (6 to 10 s a turn, each figure with up to 2 s of the driver's own) |
| F3 | the proposal opened *New terminal* with the task, the folder of the terminal named, and the agent picked by code (Claude, not Codex at 97%); *Cancel* started nothing |
| F4 | *Answer codex-tests* showed the suggested "yes"; *Answer in the terminal* closed it and typed nothing (the terminal still waiting, its screen unchanged) |
| F9 | *Stop* about 2 s into a turn: "stopped", no usage, no answer later, no Claude Code or helper left running |
| F8 | a note copied from an answer (marked so) and one typed; both back after a restart; the conversations kept as time, kind and words, tool entries with no text; *Delete all* left the empty `.lock` only |

Not tried on it: spoken alerts (F5) and the talk button (F6), both seen on debug builds; export.

**Found, for the owner:**

- **Each question stands alone.** A turn carries only the new words, and Claude Code ends answers with "tell me which
  and I'll propose it"; the follow-up then starts from nothing (seen three times: it asked again for the task). Asking
  everything in one message worked.
- **The companion does not know the names in the sidebar.** FR-30 gives it "terminal 35", never the core's name
  (`build-watch`), which an agent could set; asked about `build-watch`, it could not find it.

**Both fixed before the release (D77), seen on a new Release build (2026-12-18, 4 real turns: the self-test and
three questions).** "Start a new agent to fix the failing build" was answered with a question, its terminals shown
as "build-watch (Terminal 35)"; the reply "Beside build-watch." alone gave the proposal beside terminal 35, the
dialog filled (*Cancel* started nothing); a usage question in the same conversation answered in 10 s. The store held
the three questions as typed and the answers without the sidebar's names; nothing was left running.

### Claude Code measured (2026-12-08, the owner's request)

Claude Code 2.1.339 on the owner's subscription, on this computer, driven by the real `ClaudeCodeBrain`
(its self-test, containment, a new session each turn) with fixture tools (a harness outside the repo, as BR3's;
the person's data never went); its own self-test first (passed, 5.0 s) and one warm-up turn not counted.

| Turns | Median (first text = whole turn: not streamed) | p90 | Range | NFR-2 |
|---|---|---|---|---|
| 20, all answered | 3.10 s | 3.99 s | 1.94–4.73 s | **passes** (≤ 5 s / 8 s; ≤ 10 s / 15 s) |

33 tool calls (one to three a turn). Reported usage: about 9,400 input and 175 output tokens a turn (187,000 and
3,500 in all), Claude's own estimate of cost $0.08 for the 20 (it fell from about $0.007 to $0.002 a turn as its
cache warmed). Real turns spent: 22 (the self-test, the warm-up and the 20).

### Copilot CLI measured (2026-12-15, D72)

Copilot CLI 1.0.125 on the owner's subscription, on this computer (Windows), its default model (Claude Sonnet
5.5, medium effort), driven by the real `CopilotBrain` (its self-test, containment, a new session each turn) with
fixture tools in four languages (a harness outside the repo; the person's data never went).

| Turns | Median (first text = whole turn: not streamed) | p90 | Range | NFR-2 |
|---|---|---|---|---|
| 17, all answered | 5.97 s | 8.26 s | 3.39–8.36 s | **misses** first text at the median (≤ 5 s); meets the other three (≤ 10 s; ≤ 8 s / 15 s) |

24 tool calls (one to three a turn). About 1.9 s of each turn is Copilot starting. A turn costs one premium request.
**Seventeen turns, not NFR-2's twenty:** of the owner's 20 requests, three went to finding why the self-test failed.
So it stays unoffered. What could change that: showing its text as it comes (ACP sends it in pieces; the
brain waits for the whole), or a lower effort. Neither is measured.

**Found and fixed, each with a test red on a planted bug:**

- **The self-test refused a contained Copilot.** 1.0.125's `session.tool_baseline` carries each tool's whole
  definition, and the reader took every string of every list in it for a tool, a schema's `required` fields too. It
  failed closed. It now reads only the tools' entries, the names in their definitions and `toolOrigins`; an entry it
  cannot read fails the check. The real self-test then passed: exactly the seven tools, the sentinel untouched.
- **The turn's words stayed in Copilot's home.** Beside the session folder, 1.0.125 keeps an index of its sessions,
  `session-store.db`, with the words in it. It now goes with the session when the turn ends; seen gone after the
  real turns. Nobody was affected: Copilot was never offered.

Two risks recorded in [17](17-phase4.md) are settled by this run: how the baseline lists tools, and whether a real
Copilot's permission titles are exactly the tools' names (they are).

### Voice input in Portuguese (2026-12-16, D75)

Windows has no European Portuguese recogniser, so Whisper small (q5_1, whisper.cpp through Whisper.net, MIT) was
tried on the owner's voice: one phone recording, the panel's eight choices said twice (16) and six other phrases
that must not be taken. Timed on a desktop Ryzen 5 7600.

| Setup | Choices right | Other phrases taken | A choice taken for another | Median |
|---|---|---|---|---|
| Whisper alone | 7 of 16 | 0 of 6 | 0 | 2.5 s |
| Told the phrases | 15 of 16 | 0 of 6 | 0 | 2.7 s |
| Told the phrases, looking at 10 s in place of 30 | 13 of 16 | 0 of 6 | 0 | 0.8 s |
| **As built:** the last, long phrases one letter off, through the app's own capture | **14 of 16** | 0 of 6 | 0 | 1.0 s, after 0.7 s of quiet |

The misses as built: "Utilização e reposições" once and "parar" once (heard as "parada" in the runs above).
The one-letter rule was chosen after seeing these results, so a second recording had to confirm it.

**The second recording (2026-12-17):** the same 22 phrases, said once more by the owner into a headset microphone
on that desktop, through the app's own microphone, capture and engine. **15 of 16 choices right, 0 of 6 other
phrases taken, no choice taken for another**, about 0.8 s after the capture ended. The miss is "parar" again (heard
as "para dar"; 2 of its 4 tries over both recordings). The rule let nothing wrong through, but every right answer
matched without it, so this shows it did no harm, not that it helps.

- **Built:** `Fili.Peguwire.Voice.Whisper` (`WhisperSpeechIn`: Windows' recogniser first, else Whisper;
  `PhraseCapture`: where a phrase starts and ends; `WhisperEngine`), `ChoiceMatch.PickNear`, the panel's offer with
  its size, progress, cancel and removal. The model loads while the person speaks and is freed after each press:
  436 MB at the peak, 68 MB after. Offered only on a 64-bit Intel or AMD processor with AVX2 and FMA.
- **Riskiest part, proven first:** whisper.cpp's Windows files need Microsoft's C++ runtime, which a computer
  without Visual Studio may lack. `pack.cs` ships it beside them, and the published files were seen to load that copy.
  Not yet seen on a computer that has none.
- **Seen live** in a debug build, in Portuguese, with recorded phrases for a microphone
  (`--companion-microphone <folder>`): the offer, the real download, a question heard and answered, "não" heard,
  "Abre o terminal" refused.
- **Tests:** `WhisperSpeechInTests`, `VoiceTests`, `CompanionViewModelTests` and a view test, red on sixteen
  planted bugs and on one real one (the cancel button ran off the panel).
- **The owner's check with a real microphone (2026-12-17), passed:** a debug build in Portuguese, the headset above:
  the offer and the real download, a question answered, "não" heard, "Abre o terminal" refused, silence ended by
  itself. The spoken presses were held and let go, 0.7 to 0.8 s each in Whisper.
- **A computer without Microsoft's C++ runtime (2026-12-17), passed:** a clean Windows 11 test machine, none of the
  four files in System32. The app's own `WhisperEngine`, run by a small probe on the voice files the packed installer
  put there, heard a synthesised English phrase word for word (3.4 s); with the four files taken away the same
  probe failed to load whisper.cpp. Not tried there: the talk button (the machine has no microphone).
- **The installer, same machine:** a pack of v0.10.1's code updated to this one on close; files put in the companion's
  folder were unchanged after the update, `Setup.exe` run again, and an uninstall.
- **Open:** Spanish and French on a real voice; a slower computer's times;
  "parar", missed half the time (a miss does nothing, and the panel's *Stop* button still stops).

### BR2 tried on a real provider (2026-12-08)

The real `ModelBrain` (kind `model.key`) against Gemini's OpenAI-compatible endpoint, model
`gemini-3.5-flash-lite`, on a **free-tier** key from a test machine (set outside the repo; held in memory
only), fixture tools, as above.

| Run | Answered | Median | p90 | Range | NFR-2 |
|---|---|---|---|---|---|
| 20 back to back | 14 | 8.09 s | 19.91 s | 0.09–34.7 s | fails |
| 20, 10 s apart | 20 | 13.26 s | 28.13 s | 1.34–46.6 s | fails |

The same one-line request took 0.6 s at one moment and 9 s at another: the free tier's own queueing, not
the brain. So BR2 works against a real provider (tool calls and answers, 26 calls in the paced run), and
**its timing still needs a paid key**; it stays unoffered (decision 2). **Found:** four of the failed turns
ended in 0.1 s, most likely the provider refusing for its rate limit, and the panel would show them as a
general brain error, not *quota used up* with its reset as S2 ([09](09-security-and-privacy.md)) promises.

**Fixed (2026-12-08):** a 429 from a model brain is now its own state, `BrainFailure.QuotaUsed` (stored as
`quota-used`), said as "*brain*'s quota is used up until *time*" when the provider gave a reset and "for now"
when it did not; BR5 still answers beside it and the chosen brain stays chosen (no automatic switch). The
reset is read only from what the provider said: HTTP's `Retry-After` (seconds or a date), else the
`retryDelay` of a Google `RetryInfo` in the error body, as Gemini sends; a time already past or more than 31
days away counts as none, and nothing else of the body is read or shown. Any other refusal stays a brain
error. Tests: `ModelBrainTests` (the 429 with the usage of the rounds before it, each form of reset, a 503
that stays an error), `CompanionTurnsTests` and `CompanionViewModelTests`, each red on a planted bug. Claude
Code's own limit still arrives as a brain error: its run reports an error with no typed reason, and telling
a limit from it would mean reading its words.

### On a real phone (2026-12-09)

The D26 phone arrived: a B2 Ultra, Android 15 (API 35), arm64, Google's text-to-speech and Android System
Intelligence's on-device recogniser; the companion build installed by adb, paired with the owner's computer
over SSH (the owner's own core: the run typed nothing into any terminal and added only three test terminals,
each removing itself when it ended).

| Row | Result |
|---|---|
| BR5 over the paired computer | "Who needs me?" answered from the core in the panel |
| F5, English | **passes**: a test terminal turned *needs you* while Peguwire was out of sight; spoken about a second later by the local voice `en-us-x-tpf-local` (21 characters, 3.4 s), no network |
| F5, pt-PT | **passes**: the same, by `pt-pt-x-pmj-local` (26 characters, 2.4 s): a Portuguese line in a Portuguese voice |
| F6, F9 | **unverified**: the recogniser has no language installed. It offers en (US, GB, AU, IE, CA, IN, SG), es-ES and fr-FR for download, and **no pt-PT at all** (pt-BR only), so pt-PT voice input stays "unavailable, type or use the buttons", as decided (never another region). The others can now be downloaded from the panel (below) |

F5 out of sight needs *Keep running in the background*: without it Android dropped the connection 5 s after
the app left the screen, and nothing could be announced (by design: the setting's note says so).

**Found and fixed (2026-12-09):** the voice notice said "on this computer" on a phone (now "on this device",
in four languages); Settings showed notifications on while Android blocked them, the permission refused
(now it says so and opens Android's page for the app's notifications: `ISystemNotifications.Blocked`,
`OpenSystemSettings`; `AgentAlertTests`, red on three planted bugs); and Android kept no log at all, so its
voice lines (counts and kinds) went nowhere (now the desktop's always-on log, in the app's no-backup folder,
with *Copy diagnostics*; *Open log folder* is a computer's only). Seen on the phone: the warning and its
button, Android's page opening, the warning gone once allowed, the log file written.

**Download offered (2026-12-09, the owner's call):** when the microphone finds the app's language missing
and Android 13+ can download it for its own recogniser (`SpeechRecognizer.checkRecognitionSupport`'s
downloadable list, matched as voices are: never another region), the panel says so and shows *Download
voice input*; nothing is downloaded unasked. Taken, the system is asked (`triggerModelDownload`, with its
listener on Android 14+), and the panel says what came of it: ready, put off (13, or the system waiting),
or not done. The app downloads nothing itself. `ISpeechIn.CanDownload`/`DownloadAsync`,
`Listener.CanDownload`, `CompanionViewModel.DownloadVoiceCommand`; `VoiceTests` and
`CompanionViewModelTests`, red on five planted bugs. On the phone: in pt-PT nothing is offered (the
notice as before); in Spanish the offer, then "downloading", then Android's own dialog ("49.31 MB",
Cancel/Download), cancelled, then "didn't download, press the microphone to be offered it again". The
earlier spike downloaded English the same way with no dialog in 57 s. So Android may ask first, by
language; the app's text says it may.

**Voice input spoken to (2026-12-09).** The D26 phone heard nothing at all: every audio source it has read
silence (−49 to −60 dBFS) and tapping the microphone's hole moved nothing, so its one microphone is faulty, not
the app. A second phone, an Honor on Android 17 (BVL-N49), took over:

- **Found and fixed:** its recogniser refused the app's bare `en` as *LanguageNotSupported* within 0.2 s, though
  English was installed, so a press ended before anyone could speak; it is now asked for the installed pack's
  own tag (`en-US`). And the recogniser gives up after about 5 s without speech, so a press starts it again until
  its 15 s are spent.
- **Tap or hold (the owner's call):** a tap listens until the person has spoken; a hold of half a second or more
  listens until let go (`CompanionViewModel.LetGo`, `Listener.FinishPress`, `ISpeechIn.ListenAsync`'s `finish`;
  Android stops its recogniser, SAPI its recognition). `CompanionViewModelTests`, red on two planted bugs.
- **Heard by the owner:** by tap and by hold, choices heard and asked; three listens of seven heard words that
  were no choice. Why is now logged as a kind, never the words (`ChoiceMatch.Why`: below the confidence floor,
  a choice inside longer words, or other words), to tell a strict floor from a mumble next time.
- **A press while the language downloads** said voice was unavailable; it now says it is still downloading.
- The Honor's permission dialogs took no tap, adb's included: `pm grant` stood in.

**Still open:** F6 over a paired computer (BR5's answer from a core, by voice); F9 on a phone; a proposal read
aloud (needs a brain that proposes, on the phone BR2 with a key).

## Not in this phase

Voice on the page (07: not in the MVP); macOS and iOS; cloud dictation; the flag's removal and the first release
note (the owner's).
