# Draft: herdr-core issue — an elevated SSH autostart before any desktop login locks the desktop out

To file at <https://github.com/herdrdev/herdr-core/issues> (not yet filed). ADR-0022 is Peguwire's
own fix; this asks for the fix where it serves every client.

---

**Title:** Windows: a core autostarted over elevated SSH before anyone logs in locks the desktop out until stopped elevated

**What happens**

1. Windows 11, an account in Administrators, OpenSSH Server on, no core running.
2. Restart the computer and, before logging in at the desktop, connect over SSH with that account
   and run `hc connect` (here: a phone client whose key forces `hc connect --session default`).
3. Log in at the desktop and run `hc ls` in a normal terminal, or open a desktop client.

Expected: the desktop reaches the core the phone started. Actual:

```
{"error":{"kind":"unavailable","message":"the Windows core exists but this process cannot access its pipe: Access is denied. (os error 5)","hint":"if it was started elevated or over SSH, stop it with 'hc server stop' in an elevated terminal on that Windows machine, then open Herdr or run 'hc server start' in a normal desktop terminal"}}
```

Every desktop client stays locked out until someone stops the core from an elevated terminal, which
ends its programs.

**Why**

- Windows OpenSSH gives an administrator's login the full token: UAC filters interactive logons
  only, the token's elevation type is *default* and it has no linked (filtered) token.
- `pipe_security()` labels the pipe of a core whose token is elevated `HI`
  (`S:(ML;;NRNW;;;HI)`), deliberately, so a Medium process can't drive an elevated core.
- `check_autostart()` (`platform/windows_session.rs`) refuses an elevated SSH autostart while the
  same user has a desktop session, but lets it through when there is none, the "headless" case.
  Right after a restart there is no session yet, so the core starts elevated, and the user's later
  desktop login is turned away.

**Proposal**

When an autostart would run elevated from an SSH login (the `SSH_LOGIN` variables set, the token
elevated), start `serve` on an unelevated copy of the token instead, whether or not a desktop
session exists. Then the case above just works, and the existing refusal is no longer needed. A
deliberately elevated core (an elevated desktop terminal) is unchanged.

What we found works (tested on Windows 11 over a real elevated OpenSSH login, hc 0.1.21; the
resulting core labelled its pipe `ME`, kept running after the login ended, answered a normal desktop
`hc`, and ran terminals):

1. `CreateRestrictedToken(own, DISABLE_MAX_PRIVILEGE | LUA_TOKEN, …)` with `BUILTIN\Administrators`
   (S-1-5-32-544) and S-1-5-114 ("local account and member of Administrators") as deny-only SIDs.
2. On the new token: `TokenIntegrityLevel` Medium (S-1-16-8192), `TokenOwner` the user's SID, and a
   `TokenDefaultDacl` granting the user and SYSTEM `GENERIC_ALL`. Without the owner and DACL,
   objects the core creates would be owned by Administrators, which the token now has deny-only.
3. `CreateProcessAsUserW` with that token (a restricted copy of the caller's own token needs no
   `SeAssignPrimaryTokenPrivilege`).

A pitfall: a Safer token (`SaferComputeTokenFromLevel(SAFER_LEVELID_NORMALUSER)`) still reports
`TokenIsElevated`, so `pipe_security()` asks for an `HI` label, which a Medium token may not set,
and `serve` fails with `ERROR_PRIVILEGE_NOT_HELD` (os error 1314) in `core.log`.

Known trade-off (true of any core started over SSH): the core runs in the SSH logon's session, so a
GUI program started in one of its terminals has no visible desktop, and an S4U login has no network
credentials.

**Workaround in the meantime:** a client can do the above itself before `hc connect`: start
`hc server start` on such a token, then run `hc connect`, which finds the running core.
