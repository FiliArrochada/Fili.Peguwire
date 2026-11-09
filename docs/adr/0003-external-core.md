# 0003 — Use the installed `hc`; never bundle a core in the MVP

**Status:** accepted (2026-11-08).

**Context.** `hc` installs itself (official installer), updates itself, and serves the user's CLI
and agents as well as any viewer. Its licence (Apache-2.0) would allow bundling with notices.

**Decision.** Peguwire connects to the core the user already runs. It finds `hc` (configured path,
PATH, the installer's folder) only to offer `hc connect` as a fallback transport and to show the
version; when no core and no `hc` are found it shows install guidance. It never installs, starts
as a service, updates, stops or restarts a core.

**Consequences.** One core per user and session, shared with the CLI, herdr-app and agents; no
version split. First-run needs `hc` installed. A guided install (run the official installer on
explicit consent) can come later.

**Alternatives.** Bundle `hc` (two cores and two versions fighting over the same session names);
start a private session per app (terminals would not be shared with the user's CLI).
