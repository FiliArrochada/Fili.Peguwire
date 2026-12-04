# 0016 — ssh asks its questions through the app

**Status:** accepted (2026-11-12); built in 0.1.0.

Amends [0011](0011-remote-cores-one-per-window.md), whose connections had to log in without asking.
Proven from Windows (the system's OpenSSH for Windows 9.5; 10.0 with a stand-in helper) and from
Debian 13 (OpenSSH 10.0) against the Debian VM's sshd: a new host key, then a password, answered in
the app's dialogs, in a one-computer `--profile` run and in the window showing every computer;
ending ssh during a question closed its dialog on both.

**Context.** A saved connection is a command, usually `ssh box hc connect`, run with its stdio as
the protocol (ADR-0011). ssh asks on a terminal, which that command does not have, so a key it has
not seen or a login by password failed with "Host key verification failed" or "Permission denied",
and the advice was a key or an agent. The person's own ssh, with its config, agent and known hosts,
is what reaches their computers; replacing it with the SSH library a phone uses (ADR-0014) would
drop all of that.

**Decision.**

- **ssh asks through `SSH_ASKPASS`.** Each connection's ssh runs with `SSH_ASKPASS` set to the
  app's own executable and `SSH_ASKPASS_REQUIRE=force` (OpenSSH 8.4 and later), so every question
  (a new or mismatched host key, a password, a key's passphrase, a one-time code) runs it with the
  question as its argument. The variables are the command's alone (HerdrNet's
  `HerdrOptions.CommandEnvironment`): set on the app's own process, a core that `hc connect`
  starts, and every terminal in it, would inherit them.
- **The helper only carries the question.** Started that way (`SshAskpass.IsHelperRun`), the
  executable opens no window: it hands the question to the running app over a pipe only this
  user can open, with a random token per connection that says which one asks, prints the answer for
  ssh and exits; a no or an unreachable app exits 1, which ssh takes as no answer. It watches ssh
  and exits when ssh does: ending ssh does not end its child, and the dialog must not outlive it.
- **The app shows ssh's own words.** A host-key question (ssh's yes/no confirmation) gets *Trust
  and connect* and *Cancel*, with Cancel the default; anything else gets one hidden answer box.
  ssh's text is shown as it is (host, key type, fingerprint) and never translated. One question at
  a time; they wait until the window is on screen. The answer passes through and is not kept;
  logs say only which connection asked, what kind of question, and whether it was answered.
- **A no holds until the person asks again.** A declined question is not shown again for that
  connection (the first attempts would otherwise ask three times) until *Reconnect* or *Try
  again*. ssh going away is not a no: the next attempt asks again.
- **Time to answer.** Such a command gets five minutes for the handshake instead of ten seconds;
  when that runs out the attempt ends, ssh with it, and the dialog closes.

**Consequences.** A connection can log in by password and meet a new computer without a terminal;
a key and an agent still ask nothing. The app's executable has a second, windowless mode. A changed
host key is still refused by ssh with no question (the known_hosts entry has to be fixed by hand),
and the banner shows ssh's words. Avalonia 12 marks no text box as a password for UI Automation:
the hidden box gives automation its bullets only, never the answer (tested). A phone's pairing
(ADR-0014) is unaffected: it never runs ssh.

**Alternatives.** The phone's SSH library for typed connections (loses the person's ssh config,
agent, jump hosts and known hosts); a terminal for ssh (a pseudo-terminal per command, and parsing
ssh's prompts out of it); setting the variables on the app's process (inherited by cores and
terminals, see above); a separate helper executable (one more file per platform for the same
dozen lines).
