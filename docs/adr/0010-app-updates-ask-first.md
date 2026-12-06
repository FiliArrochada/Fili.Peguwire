# 0010 — The app updates itself only when the person restarts or closes it

**Status:** accepted (2026-11-08); built in 0.1.0.

Proven in a portable copy against a local feed: 0.1.0 found and
downloaded 0.1.1, *Restart to update* detached both panes, the new version started with the same
arguments and reattached; 0.1.1 then found 0.1.2, the window was closed, and 0.1.2 was in place
afterwards with nothing relaunched. No terminal ended in either case.

**Context.** Peguwire ships with Velopack (installer, deltas, self-update). Velopack's default is
to apply a downloaded update at the next start, which restarts the app during its own start-up,
and its restart drops the command line unless it is passed back (a `--session` run then came back
on another core: found before the first live restart). Herdr Core updates itself
(`hc update`) and is never Peguwire's to update (ADR-0003).

**Decision.**

- One check 20 s after start (never competing with attaching), plus *Check for updates* in the
  palette; a setting turns the automatic check off. A newer version downloads in the background.
- Nothing restarts on its own: a sidebar line offers *Restart to update*. A download left alone
  applies quietly after the window closes, without relaunching. Start-up auto-apply is off.
- Updating closes the window the usual way first (every pane detaches, ADR-0009), and the new
  version starts with this run's arguments.
- The feed is set at build time (`PeguwireUpdateUrl`: a GitHub repository's releases, or any
  Velopack feed); a build without one, or a copy not installed by Velopack, never checks.

**Consequences.** An update can wait until the person is ready; closing the app is enough to take
it. The updater's progress window shows only on a requested restart.
2026-12-04: this is the desktop's (Velopack). The other heads have no self-update (`IUpdateClient`'s
stand-in): Android takes the signed APK attached to each release since 0.3.1, and the browser page
is whatever the gateway or relay serving it carries.

**Amendment (2026-12-06, owner: "All platforms must check update and allow updates").** Every head
checks, at the same time and under the same setting, and applies only on the person's request; how is
the head's (`IUpdateClient.Apply`), which also names the button. Android (`ApkUpdateClient`): the
release feed's latest release (`PeguwireUpdateUrl` again, now also passed to the APK build), its
`Peguwire-android-<arch>.apk` downloaded and checked against GitHub's stated size and SHA-256,
then handed to Android's `PackageInstaller` on *Install update*; Android asks the person and refuses a
package not signed with the installed app's key. Installing ends the process the way any close does
(programs keep running), and Android does not start it again. The browser (`PageUpdateClient`): its
server holds the new files once that server is updated, so the page compares itself with
`peguwire-version.json` beside it and offers *Reload to update*. iOS (`StoreUpdateClient`): the App
Store is the only way in, so it asks the store's lookup and opens the store's page. Nothing applies
after close except on the desktop.

**Alternatives.** Velopack's apply-at-start (an unasked restart, and a lost `--session`); applying
at once after download (a restart in the middle of work).
