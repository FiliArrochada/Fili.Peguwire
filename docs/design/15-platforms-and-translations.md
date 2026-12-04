# 15 — Platform heads and translations

> **Status:** partly built (2026-12-04). Every phase is built: the desktop (Windows, Linux),
> Android and the browser ship, iOS compiles but has never run, and macOS is not packed (both need a
> Mac; [plan.md](../plan.md#platforms)). Phones and the browser reach a core through the web gateway
> or a relay as well as SSH (ADR-0019). Since written, the build scripts are C# file apps
> (`build/pack.cs`, `notices.cs`, `icon.cs`) and the setting `AdminPhones` is `AdminDevices`.

## As built

- **Shared app:** `src/Fili.Peguwire` (library); `PeguwireServices.AddPeguwire` registers what every
  head shares, `BuildSingleView` and `ConfigurePeguwire` set up a single-view head. The app is
  `Shell/MainView`; `MainWindow` hosts it on the desktop. Dialogs open through `IDialogHost`
  (`Shell/DialogHost.cs`: `WindowDialogHost`, `OverlayDialogHost`).
- **Heads:** `src/Fili.Peguwire.Desktop` (`Program`, `VelopackUpdateClient`, `ProcessWindowLauncher`,
  `DesktopSecretStores`), `.Android`, `.iOS`, `.Browser` (`SiteStorageMedium`: settings in
  `localStorage`). A head with no core of its own (`CoreAccess.OnComputer` false) hides the sections
  it cannot use.
- **Reaching a core from a phone or page:** by joining a computer (`Pairing/ComputerPairing`), over
  SSH, the web gateway or a relay (design 17, ADR-0019), not the SSH-only profile of phase 4.
- **Translations:** `src/Fili.Peguwire.Translations` (`IMessages.<letter>.cs`, one class per
  language under `Languages/`, `LanguageCache`, `Localizer`, `Texts`); four languages, switched live.
  Left in English: the settings-file problem notice, logs, command-line errors, and perhaps the
  font-size box's arrow buttons (named by the theme's control; not checked since 2026-11-10).
- **About:** `Shell/AboutView` (`ReadShipped`) shows the licence and the head's own notices, from
  `build/notices.cs --head`.

Asked by the owner (2026-11-09): split the app into a shared base with one project per platform
(desktop, Android, iOS, browser), and add a translation project. Decisions taken with the owner:

- **All four heads, gated.** Desktop keeps everything it does today. Android and iOS reach a core
  over a built-in SSH client that runs `hc connect` on the other machine: a phone cannot start
  `hc` or `ssh`, and the core listens only on a local socket or pipe. The browser builds and runs,
  and says plainly that a browser cannot reach a core yet. The core has no TCP or WebSocket
  endpoint, and a relay would be a new server, which is not part of this work. (Since ADR-0019,
  2026-11-17: the browser reaches a core through a computer's web gateway, which serves it.)
- **Translations as a typed contract**, the pattern used across Fili apps. An `IMessages`
  interface holds every user-facing string, split by initial letter, with one class per language
  split the same way, so the compiler enforces completeness. Languages are discovered by
  reflection; views bind with `{loc:Localize Key}`. English is the source and the fallback;
  Portuguese (Portugal), Spanish and French are the first translations.

## Shape

```
src/Fili.Peguwire               shared UI and logic (library, net10.0): views, view models, connection, settings
src/Fili.Peguwire.Translations  every user-facing string, per language, and the language in use (references nothing)
src/Fili.Peguwire.Desktop       Windows, Linux, macOS: Program (host, arguments), Velopack updates, starting other windows
src/Fili.Peguwire.Android       net10.0-android head
src/Fili.Peguwire.iOS           net10.0-ios head (compiles on Windows; running needs a Mac)
src/Fili.Peguwire.Browser       net10.0-browser head (WebAssembly SDK)
```

Identity stays `com.filiarrochada.peguwire` on every head; app-data folder and Velopack `packId`
stay `Peguwire`.

## Phases

Each phase builds, passes the tests and is checked running before the next one starts.

1. **Split out the desktop head.** The base becomes a library; `Program`, the app manifest,
   Velopack and the licence files move to `Fili.Peguwire.Desktop`. Service registration moves into
   the base (`AddPeguwire`), so every head composes the same services. Desktop behaviour is
   unchanged.
2. **One main view.** `MainWindow`'s content becomes a `MainView` control. The desktop window
   hosts it, and a single-view head shows it directly. Dialogs (new terminal, settings, the
   confirmations, rename, About) open in the window on the desktop and as in-view overlays where
   there are no windows.
3. **Android, iOS and Browser heads**, gated: they show the main view with a notice that says
   what this platform cannot do yet.
4. **SSH for Android and iOS**: a connection profile with host, user and key, and the
   `hc connect` channel as the transport.
5. **Translations**: the project, the localizer, every string moved (views and view models), the
   three languages, a language choice in Settings, and tests for missing keys and placeholders.

## Record

| Phase | Status | Verified |
|---|---|---|
| 1 | done (2026-11-09) | 155 tests pass, build clean. The Desktop head runs on the scratch core as before (same window, title bar, panes, connection). `pack.ps1` and `notices.ps1` point at the head; notices skip the app's own projects. The installed exe is now `Fili.Peguwire.Desktop.exe` (`--mainExe`); nothing is published yet, so no install is affected. `pack.ps1` not run in this phase |
| 2 | done (2026-11-09) | `MainView` holds the app; `MainWindow` hosts it. `IDialogHost` with window and overlay hosts; New terminal, Settings and About are views. Desktop checked on the scratch core: same window; title bar `WM_NCHITTEST` 10 of 10; Settings (now a sized form, 600×680) and New terminal open as windows and close on Cancel. 155 tests pass, no AVLN warnings. Found on the way and fixed: tabs and palette entries had no accessible name (a screen reader read the type, `PaletteCommand { Title = … }`); they now read their titles. **Not checked yet:** About through the palette (it needs a key press), and the overlay host, which only shows on a single-view head (phase 3) |
| 3 | done (2026-11-09) | Android, iOS and Browser heads (ADR-0013), gated by `CoreAccess`: the banner says why, with no button, and the connection never starts. Browser: published, served on localhost, opened in headless Edge: the app draws, the banner reads right, Settings and New terminal open as overlay cards (scrim, title, scrolling) and Cancel closes them, so the overlay host is checked. Android: builds an APK (`com.filiarrochada.peguwire`); not run, as there is no emulator here. iOS: compiles; running needs a Mac. Desktop still connects and lists terminals. 155 tests pass |
| 4 | built, not yet run end to end (2026-11-09) | ADR-0014. Desktop: *Pair a phone* (palette) with key line, QR and text code, Unpair; checked up to the dialog, which states what it adds before adding it. The first try found two faults, both fixed: the server key file is admin-only on Windows (now read from the running server with SSH.NET, as Windows' `ssh-keyscan` cannot negotiate with its own server), and a failure after writing left an orphan line (removed; the line is now written last). Android (BlueStacks, Android 7.1): not paired shows a *Pair…* banner; a `peguwire-pair:` link opens the pairing dialog filled in (`am start`). iOS: Keychain store and URL scheme, compiles. HerdrNet: `HerdrOptions.Carrier` with a test (124 pass). Peguwire: 10 pairing tests, 165 pass. **Open:** a phone pairing and connecting: not done yet (two desktops paired both ways live on 2026-11-11, design 17). adb taps do not reach the app on BlueStacks (a link does), so tapping needs a hand check. The Android minimum went to 7.0 (API 24) for BlueStacks |
| 5a | done (2026-11-09) | `Fili.Peguwire.Translations` (`IMessages` split by initial letter, one class per language split the same way, `LanguageCache` by reflection; English first and the fallback), `Localizer` and `{loc:Localize Key}` in the base, a Language choice in Settings (system's, or one of the four; applied at start and on Save). 78 strings, all of the views' XAML (main view, New terminal, Settings): English, Portuguese (Portugal: definições, separador, ecrã), Spanish, French (no-break space before : and ;). 13 tests: every view key exists, no empty string, the same placeholders as English, preferences and the system fallback, French spacing. 178 pass, no AVLN warnings. Desktop run in Portuguese: sidebar, toolbar, empty panes and Settings read in Portuguese. **Not checked:** switching language live from Settings (labels follow the one property change, by design) |
| 5b | done (2026-11-09) | The strings built in C#, through `Texts` (`Tr`, `Fmt`, `Count` for one/many): state words, endings, agent groups, Unassigned, default workspace and tab names, pane titles and notes, status bar, palette entries, notices, connection banners and buttons, machines, updates, settings errors and choices, shortcut names, theme names, menus, confirmations, pairing (both sides, and the desktop's reasons), About, the browser's gate. 267 keys in all, four languages. A language change re-says the view models' text (`MainViewModel.RefreshLanguage`). Tests: 179 pass, one of them switching to Portuguese and back (run alone). Desktop in Portuguese: sidebar, agents, status bar and palette all Portuguese. English text is unchanged, so earlier tests hold. **Left in English:** the settings-file problem notice (built while the file that holds the language is read), log lines and the desktop's command-line errors (not the UI), and messages from Herdr Core itself (never translated). **Not checked:** a live switch from Settings on screen; Spanish and French on screen (covered by the tests for completeness and placeholders only) |

(As built, phase 4: a phone reaches a computer by joining it, over SSH, the web gateway or a relay
(design 17). Pairing over SSH was seen on BlueStacks (`14` pass 21, 2026-11-13), and a real Android
phone joined over the web gateway on 2026-11-30 (design 22 §L, step 4); no SSH pairing on a real
phone is recorded.)

Open after phase 3: the icon is a placeholder. Closed (2026-11-11): About opened on the desktop
through the palette (Portuguese, scratch core): its own window, 860×560, title, version, the
description, the licence and the notices in one scroll box (unwrapped, so a horizontal bar too),
*Close* at the bottom right; *Close* closes it.

Closed (2026-11-09): **Settings shows only what the head has.** `CoreAccess.OnComputer` is false on
a single-view head (`BuildSingleView`), and Settings then hides the hc executable, connections and
updates sections; their stored values are kept on save (test). **New terminal needs a connected
core**: the command's `CanExecute` follows `ConnectionViewModel.IsConnected` (the core starts the
terminal, so this holds on a paired phone too), the palette leaves the entry out, and the chord does
nothing. Checked in the browser head (headless Edge, Portuguese): the toolbar's terminal icon is
greyed, Settings lists language, theme, font and shortcuts only. Desktop on the scratch core: all
sections still there, *New terminal* enabled. 182 tests pass. Not changed: *New tab* and *New
workspace* stay enabled with no core (they edit the layout document, which then fails with a notice).

Closed (2026-11-09): **the browser keeps its settings across reloads.** `SettingsStore` reads and
writes through `ISettingsMedium`: `FileSettingsMedium` (the file, as before) everywhere but the
browser, whose `SiteStorageMedium` keeps them in `localStorage` under `Peguwire.settings` (frozen once
published), through `wwwroot/storage.js`; an unreadable value is copied to
`Peguwire.settings.unreadable-<time>` and the notice names it. The browser now starts in the saved
language. Storage that is off or full counts as a failed write: the change stays in memory. Two
tests (another medium survives a new store, a refused write, unreadable text kept). Checked in
headless Edge: nothing stored on a first visit; a stored English + light came back after a reload
(the machine is Portuguese); Dark chosen in Settings and saved was in storage and came back after a
reload; a broken value was kept and the notice shown. 184 tests pass.

Closed (2026-11-09): **About shows the licence and the notices of the build it is in, on every
head.** It showed "(LICENSE.txt is missing from this copy.)" in the browser (and would on a phone):
only the desktop has files beside an executable. `AboutView.ReadShipped` reads the file there, else
the copy a head embeds (`Peguwire/LICENSE.txt`, `Peguwire/THIRD-PARTY-NOTICES.md`). `notices.ps1`
takes `-Head` (Desktop, Browser, Android, iOS) and writes each head's own `THIRD-PARTY-NOTICES.md` in
its project folder (the desktop's stays at the root): it finds runtime packs in the dotnet `packs`
folder too (workloads), adds the platform runtime on Android and iOS, and counts SkiaSharp and
HarfBuzz's WebAssembly packages, whose build targets link their libraries into the page. Tests:
each head embeds both, its notices name it, a missing file reads as missing (188 pass). Checked in
headless Edge: About opens from the palette, shows the licence and the browser's notices, *Close*
closes it. **Desktop not checked on screen:** the palette filters to the entry through UI
Automation, but running it takes Enter or a double click, and posted input does not reach the window
while someone holds the foreground; the desktop reads the files beside the executable as before.

Closed (2026-11-09): **an app icon on every head (a placeholder).** `build/icon/peguwire.svg` (two
pegs and a wire on the primary colour) is the source; `build/icon.ps1` renders it with headless Edge
and writes the desktop's `peguwire.ico` (`ApplicationIcon`, and vpk's `--icon` with the PNG for
Linux), the window icon (`Assets/peguwire.png`, also on dialog windows), Android's launcher icon
(adaptive on 8.0+, plain before), iOS's `AppIcon.appiconset` (`XSAppIconAssets`) and the browser's
favicon. Checked: the exe and the window's icon on Windows, the BlueStacks home screen, the favicon
served. Not seen: the adaptive icon on Android 8+, iOS, Linux, macOS (a Mac pack needs an `.icns`).
Swapping the artwork means editing the SVG and running the script again.

The current approved icon is stored separately as `fili-icon` assets and used by the desktop,
installer, notifications, Android, iOS and browser. The older `build/icon.cs` generator and its
original placeholder outputs remain available, but do not regenerate the current icon.

Closed (2026-11-09): **a notice no longer covers the palette's search box**: they share one column
at the top, the notice under the palette (`14`, pass 52).

Closed (2026-11-10): **a language chosen in Settings is kept.** Saving switched the window at once but
never wrote the choice (the save copies only the window's own fields, and `Language` was not among
them), so the next start came back in the system's language; a test now saves through the window and
reads the file as the next start would. Checked live on scratch settings: the window switched to
French on *Save* (sidebar, agents, states, status bar, title), then Spanish, which was in the file and
came back after a restart, then back to the system's (Portuguese). Settings and New terminal seen in
French and Spanish. The same run found fields a screen reader could not name (theme, font, font size,
the sixteen shortcut boxes and their reset buttons, New terminal's template and workspace; its text
boxes were read by their hints): all named now, and a test fails on any drop-down, font box or number
field without `AutomationProperties.Name`, or a text box with neither a name nor a placeholder.
New terminal's folder lost its placeholder, which floated above the filled path as a second label.
Still in English: the font size's arrow buttons (*Increase*, *Decrease*), named by the theme's control.

Found (2026-11-09), pairing on this machine: **the phone's key was written where sshd never reads
it.** The account is in Administrators and `sshd_config` has Windows' default `Match Group
administrators` block, so sshd reads only `administrators_authorized_keys`. ADR-0014 already says such
an account cannot pair, but the check (`IsInRole(Administrator)`) is false in an unelevated process
(UAC leaves the group as deny-only), so *Pair a phone* went ahead and the phone's connection was
refused (on the phone: the banner's *Try again*, its reason squeezed out of sight on the narrow
view). Fixed: membership counts as a group or deny-only SID, and only while an active `Match Group
administrators` block is in `sshd_config` (`SshdConfig`, tested); the message now also names that
block. **Decided (owner, 2026-11-09): being an administrator does not block pairing** (ADR-0014
amended). On such an account *Add key* and *Unpair* run a short PowerShell elevated (one UAC prompt;
`AdminKeysScript`, values as literals, only the phone's tagged line removed, a new file locked to
Administrators and SYSTEM) on `administrators_authorized_keys`, and the phones added there are
recorded in the settings (`AdminPhones`), as the file cannot be read unelevated. The dialog says the
key is accepted for every administrator account, still only for `hc connect`. Tests run the scripts
unelevated on a temporary file. **Not run end to end:** the UAC prompt and a phone connecting
through that file need the person's hands. The dialog now lists paired phones with *Unpair* also when it
cannot pair (it showed only the reason, so a phone paired before the fix could not be removed), and
a dialog that fails to open says so in a notice and the log (`ReportingDialogHost`; callers discard
the task, so a failure vanished). **Not seen on screen:** the dialog itself (posted clicks do not run
a palette entry while someone holds the foreground).

Added (2026-11-09): **a copy button beside the pairing code** (icon, check mark for 2 s), which
marks the clipboard entry for Windows to keep out of clipboard history and cloud sync
(`CanIncludeInClipboardHistory`, `CanUploadToCloudClipboard` = 0): the link carries the phone's
private key. **Dialog windows stay centred on the main window:** one sized to its content was
centred once at its first size and grew off centre when its content changed (pairing's QR code);
it is now centred again on each size change until the person moves it. Not seen on screen yet.

Added (2026-11-09): **a phone keeps a list of paired computers** (ADR-0014 amended). Settings
`Computers` + `ActiveComputer` (an older build's `Paired` moves in on first start); each key in the
encrypted store by its pairing id. Sidebar (the drawer on a phone): *Computers*, the one in use
marked with a check and the word, a tap switches, + pairs another; the palette offers *Use computer
X*; the pairing dialog lists them with *Forget*. Switching needed HerdrNet's new
`ConnectionSupervisor.Reconnect` (leave a live connection and connect again through the transport as
it is now): `RetryNow` only cuts a wait short, so re-pairing while connected used to stay on the old
computer. The last view is now restored per core id. Tests: 5 for the list (add, replace, switch
and restart, forget, an older build's single computer), 1 in HerdrNet for `Reconnect`. **Not seen on
a phone yet.**

Fixed (2026-11-09): **forgetting (or leaving) a computer on a phone left its terminals and
workspaces on screen.** A loss keeps the last view, greyed, by design; a computer that is no longer in
use is not coming back to this view. `MainViewModel` now clears the terminal list and the layout
document (`TerminalListViewModel.Clear`, `WorkspaceStore.Clear`, tested) when the computer in use
changes or none is left.
