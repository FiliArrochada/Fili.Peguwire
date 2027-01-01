# Versions

What changed in each release of Peguwire, newest first. Every release, with its files, is on the
[releases page](https://github.com/FiliArrochada/Fili.Peguwire/releases).

| Version | Before you update |
|---|---|
| *[Unreleased](unreleased.md)* | On its page |
| **[0.11.4](0.11.4.md)** | Nothing to do |
| [0.11.3](0.11.3.md) | Nothing to do |
| [0.11.2](0.11.2.md) | Nothing to do |
| [0.11.1](0.11.1.md) | Nothing to do |
| [0.11.0](0.11.0.md) | Nothing to do |
| [0.10.8](0.10.8.md) | Nothing to do |
| [0.10.7](0.10.7.md) | Nothing to do |
| [0.10.6](0.10.6.md) | Nothing to do |
| [0.10.5](0.10.5.md) | Nothing to do |
| [0.10.4](0.10.4.md) | Nothing to do |
| [0.10.3](0.10.3.md) | Nothing to do |
| [0.10.2](0.10.2.md) | Nothing to do |
| [0.10.1](0.10.1.md) | Nothing to do |
| [0.10.0](0.10.0.md) | Nothing to do |
| [0.9.0](0.9.0.md) | Nothing to do |
| [0.8.0](0.8.0.md) | [Read first](0.8.0.md#before-you-update) |
| [0.7.0](0.7.0.md) | Nothing to do |
| [0.6.0](0.6.0.md) | Nothing to do |
| [0.5.2](0.5.2.md) | Nothing to do |
| [0.5.1](0.5.1.md) | Nothing to do |
| [0.5.0](0.5.0.md) | [Read first](0.5.0.md#before-you-update) |
| [0.4.1](0.4.1.md) | [Read first](0.4.1.md#before-you-update) |
| [0.4.0](0.4.0.md) | Nothing to do |
| [0.3.1](0.3.1.md) | Nothing to do |
| [0.3.0](0.3.0.md) | Nothing to do |
| [0.2.3](0.2.3.md) | Never tagged: its changes first shipped in 0.3.0 |
| [0.2.2](0.2.2.md) | Nothing to do |
| [0.2.1](0.2.1.md) | Nothing to do |
| [0.2.0](0.2.0.md) | Nothing to do |
| [0.1.2](0.1.2.md) | [Read first](0.1.2.md#before-you-update) |
| [0.1.1](0.1.1.md) | Nothing to do |
| [0.1.0](0.1.0.md) | Nothing to do |

## Writing the notes

Each version's page is the only copy of its notes. The GitHub release's notes and the notes packed
into the update, which installed copies read, are both made from it by `build/release-notes.cs`.

- **Write as each change lands.** A change to what ships (anything under `src/`) adds its line to
  [unreleased.md](unreleased.md) in the same commit; between `build/bump.cs` and pushing the tag, a
  late change for that version goes on its page (`<version>.md`) instead. CI checks it. A change nobody using Peguwire
  would notice (a refactoring, tests, the build) says so instead, with a line `no-release-note` in a
  commit message or the `no-release-note` label on its pull request.
- **The shape.** The page opens with `# Unreleased` (`# <version>` once released), then a summary in
  a sentence or two. `## What changed` comes next, with its items under `### Added`, `### Improved`
  and `### Fixed`, in that order. Each item is one change with a bold headline, then what it means
  for the person using Peguwire. Empty groups are left out of the notes.
- **`## Before you update`**, when there is something a person must know or do first: the Herdr
  Core version needed, pairing codes or paired devices that stop working, a relay to update first.
  Leave it empty otherwise.
- **Markdown only.** Raw HTML fails, as the notes are shown as Markdown and never as HTML:
  Velopack's `NotesHTML` copy is not sanitised, so the app may only ever show `NotesMarkdown`. Only
  `build/release-notes.cs` reads a page; through `pack.cs` it also writes the update's notes
  (`vpk --releaseNotes`, into the feed). Write only what the history shows.
  Comments (`<!-- -->`) are dropped. A relative link must lead to a file in the repository. It is
  pointed at that file at the release's tag.
- **The bump** (`dotnet run build/bump.cs -- --version <version>`) checks the page, saves it as
  `<version>.md` without its comments and empty groups, adds the row above, raises `<Version>` in
  `Directory.Build.props` and starts a fresh `unreleased.md`. If any step fails, it changes nothing.
  The tag that releases it is pushed by hand. The release fails when the page is missing, lists no
  change, or names another version than the tag.
