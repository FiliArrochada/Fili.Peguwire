# Install

Peguwire is a window onto **Herdr Core** (`hc`), a separate program that runs your terminals and
keeps them alive. Install Herdr Core first, on every computer whose terminals you want to see.
Peguwire never installs or updates it for you.

## 1. Herdr Core

Follow the instructions on [Herdr Core's page](https://github.com/herdrdev/herdr-core). Herdr Core
updates itself (`hc update`).

If Peguwire cannot find Herdr Core, it says *Herdr Core not found*. *Install instructions* opens
that same page. If `hc` is installed somewhere Peguwire does not look, choose *Choose hc…* and pick
it.

## 2. Peguwire

**Windows.** Run `Peguwire-win-Setup.exe` from the release. It installs for your account alone,
with no administrator prompt. A portable zip is there too.

**Linux.** Download the AppImage from the release, make it executable and run it. It needs FUSE:
`fuse3` (on every full desktop) and `libfuse2` (`libfuse2t64` on Debian 13 and Ubuntu 24.04).

**Android.** The app is not in a store yet. Download `Peguwire-android-arm64.apk` from the
[release](https://github.com/FiliArrochada/Fili.Peguwire/releases) and install it, then
[pair the phone](05-pair-a-phone.md) with your computer.

**A web browser** needs nothing installed. See [A web browser](07-browser-and-remote-desktop.md).

## Updates

On Windows and Linux, Peguwire checks for a new version when it starts. When one is ready, the
bottom of the sidebar says so, with two buttons under it: *What's new* shows its notes, and
*Restart to update* (the circular arrow) installs it. Turn that off in *Settings › General › Updates*, or check at any time
with *Check for updates* in the command palette. This updates Peguwire only, never Herdr Core.

Next: [Your first terminal](02-first-terminal.md).
