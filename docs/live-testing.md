# Trying Peguwire live

How to run the app against a real core and drive it without disturbing anyone. Every live run uses
a scratch core, never the person's own.

## A scratch core

- Run with `--session <scratch>` (or `--profile`/`--local`), plus `--log <file>` and a scratch
  `--settings` file. For looking at the UI, the *Demo* launch profile (`--demo`, debug builds) fills
  session `peguwire-demo` with an agent in every state; its agents are the system's shell printing
  text built in C#, as running the app's own files would lock the build output. Its settings stay in
  gitignored `artifacts/demo/`. `HC_SESSION=peguwire-demo hc server stop` starts it afresh next time.
- Start terminals with `HC_SESSION=<scratch> hc run --name ... --no-parent`. With no program it
  attaches to the new shell and waits, so run it in the background. Leave everything else alone.
- Check what a terminal really shows with `hc read`, before blaming the control. PSReadLine redraws
  from a stale row in a terminal resized while nobody viewed it (the core sets 200×120 when unviewed).
- **Status without a real agent:** print reports from a script in a scratch terminal:
  `ESC ] 7501 ; state=working:progress=40:msg=<base64> BEL`. Fields are `:`-separated; `kind` when
  blocked; `msg` and `title` are base64, and a value that does not decode to UTF-8 drops the whole
  report. The turn rises when the state leaves `working`.
- Settings › Agents in a development build offers no set-up until `build/reporters.cs` has run once.
- A `--session` run never refreshes the reporter in the person's own Peguwire folder (D123); a
  `--profile` or `--local` run still does, as the person's own windows do. So a live run that may meet
  the person's agents uses `--session`.

## A packed build

Unpack the portable zip in a scratch folder: it behaves as installed, updates included, without
touching the machine. Test updates with `pack.cs --update-url` set to the `artifacts/releases`
folder and two versions packed (`--version`). A window started by the updater is not in the
foreground, so posted keys go astray until it is activated by hand. A tar made on Windows drops the
executable bit: `chmod +x Fili.Peguwire` after unpacking. On Linux, `pkill -x` sends SIGTERM, which
closes the window normally.

## Driving the Windows UI

- `SendKeys` from another process is blocked by the foreground lock: post `WM_KEYDOWN` + `WM_CHAR`
  + `WM_KEYUP` to the window handle. The control encodes keys itself (win32-input-mode when the
  program asks), so `WM_CHAR` alone types nothing there. A window restored from minimized has no
  keyboard focus until clicked.
- Text boxes are the opposite: a posted `WM_KEYDOWN` is translated into a second `WM_CHAR`, so every
  letter doubles. Post `WM_CHAR` alone. Ctrl/Shift chords can be posted after sharing keyboard
  state with the app's UI thread (`AttachThreadInput` + `SetKeyboardState`). Popups and dialogs are
  top-level windows of their own.
- Keys posted to a window you did not just start go nowhere while someone works at the machine:
  Windows keeps the foreground with them. Never press Alt or steal focus; UI Automation's Invoke and
  Select work without the foreground. *Invoke* on the companion panel's asynchronous commands
  returns only after automation's 2 s timeout, so time such a step with a posted click.
- The title bar's hit test can be checked with `WM_NCHITTEST` (2 caption, 1 client), with no mouse.
- **Rebuild the desktop head before a live run** (`dotnet build src/Fili.Peguwire.Desktop`): test runs build
  their own projects, and the head's `bin` can hold a copy older than what the tests passed on.
- **The companion with Claude Code, from scratch:** a scratch `--settings` file (its store goes beside it),
  then by UI Automation only: the panel (`CompanionButton`), its settings (`OpenSettingsButton`),
  `TestClaudeButton` (one real turn of fixed words), `BrainBox` › *Claude Code*, the path's check box,
  then `InputBox` and `AskButton`. The app log says each tool call's outcome and item count.
- **`hc run -- cmd.exe /d /c <script>` from Git Bash:** set `MSYS_NO_PATHCONV=1`, or `/d` and `/c` arrive as
  paths and the terminal opens a plain shell. A real agent in a scratch terminal runs from a folder outside
  the workspace, so the workspace's hooks stay out; Claude Code on Windows needs `PowerShell(peguwire *)`
  allowed as well as `Bash(peguwire *)`.

## Linux, SSH and the VMs

- **Driving a Linux desktop over SSH** (`DISPLAY=:0 xdotool type ...` from Git Bash): non-ASCII text
  arrives double-encoded, so the screen looks garbled when the app is fine. Type ASCII only
  (`printf '\303\274'` for ü) and check the bytes with `hc read`.
- **Windows OpenSSH refuses a key file others can read** ("UNPROTECTED PRIVATE KEY FILE"): a key
  made from Git Bash needs `icacls <key> /inheritance:r /grant:r "%USERNAME%:F"`.
- **ssh's questions:** give the profile's ssh `-o UserKnownHostsFile=<scratch file>
  -o PubkeyAuthentication=no` so it must ask for both. In a VM, `pkill -f <path>` inside an
  `ssh vm '…'` command that also contains that path kills its own shell (exit 255): run a script.
- **An elevated SSH login** (ADR-0022): a throwaway key in `administrators_authorized_keys` (the
  person's UAC) whose forced command runs the development build's helper on a scratch session.
  Remove it afterwards.

## Remote Desktop

Use a Windows test VM, set up outside the repo, as the Remote Desktop target: the product's
listener in its session with an echo core, `RdpCarrier` on this machine, and mstsc started with
`Start-Process` (from a hidden shell its window stays hidden). The plug-in logs only when
`PEGUWIRE_RDP_LOG` names a file (events and counts). A development build has no plug-in: only
`pack.cs` builds it. Afterwards remove the add-in key, the saved credential and the plug-in copies.

## The browser head

`dotnet publish src/Fili.Peguwire.Browser -o <scratch>`, copy its `wwwroot` as `pack.cs` does, serve
it with a loopback `WebGateway`, and drive headless Chrome with `--ignore-certificate-errors` standing
in for accepting the warning. It needs WebGL: no `--disable-gpu`.

## Android

- A Debug APK installed by hand (`adb install`) dies at start ("No assemblies found … Fast
  Deployment"): Debug builds leave the assemblies out for `-t:Install` to push. Build with
  `-p:EmbedAssembliesIntoApk=true`, or install with `dotnet build src/Fili.Peguwire.Android -t:Install`.
- A second Release `dotnet publish` on top of the first can ship an APK that dies at launch
  (`UnsatisfiedLinkError … AvaloniaAndroidApplication_1.n_onCreate`): delete `obj/Release` and
  `bin/Release` first. A phone that hides logcat still keeps the trace:
  `adb shell dumpsys dropbox --print data_app_crash`.
- BlueStacks runs an `android-arm64` APK through its ARM translation, which segfaults before .NET
  starts: give it an `android-x64` build.
- `adb shell input tap` is not a finger on an old Android (BlueStacks' 7.1): Avalonia gets a hover
  with no button. Write touchscreen events instead (`getevent -p` for the device and its 0–32767
  axes; `sendevent` position, `SYN_MT_REPORT`, `SYN_REPORT`, then an empty report to lift).
  `input text` and `input keyevent` work.
- A pairing link reaches the app as `am start -a android.intent.action.VIEW -d '<link>'`; from Git
  Bash set `MSYS_NO_PATHCONV=1`, or device paths turn into Windows ones.
- **Updates without a release:** two APKs with the same signing key, built with
  `-p:PeguwireUpdateUrl=http://127.0.0.1:<port>/latest.json`, a loopback server answering GitHub's
  release shape, and `adb reverse`.
