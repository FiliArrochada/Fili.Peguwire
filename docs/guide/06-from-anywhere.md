# Reach your computer from anywhere

Away from home, your phone is on another network and cannot reach your computer's address on your
Wi-Fi. Two ways fix that.

## A VPN (the easy way)

A VPN such as **ZeroTier** or **Tailscale** puts your devices on one private network wherever they
are.

1. Install the same VPN on the computer and on the phone, join both to the same network, and leave
   it running.
2. On the computer, choose *Pair › Give access*, and under **Where is the other device?** choose
   **Away from home**. Peguwire fills in the computer's VPN address and says which VPN it found.
3. Pair as usual: [Pair a phone](05-pair-a-phone.md).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-away-light.png">
  <img alt="Away from home: the computer's ZeroTier address is filled in" src="images/pair-away-dark.png">
</picture>

Peguwire recognises ZeroTier, Tailscale, WireGuard, NetBird, Nebula and Hamachi. If the computer is
on none of them, *Away from home* says what is needed instead.

**A phone already paired at home** keeps the home address. To use it away, pair it again with
*Away from home*, which adds the computer a second time under its VPN address.

**If the connection hangs over ZeroTier** (it connects, then shows nothing), lower the MTU of the
computer's ZeroTier adapter. On Windows, in an administrator prompt:

```
netsh interface ipv4 set subinterface "<ZeroTier adapter name>" mtu=1400 store=persistent
```

## A relay

A relay is a small server you run yourself, on a machine both devices can reach (a VPS, or a server
at home with a port forwarded). Both the computer and the phone only dial out to it, so nothing
opens on the computer. The relay passes encrypted bytes it cannot read.

Setting one up takes a domain name and a reverse proxy. See [Running a relay](../relay.md). Then:

1. On the computer, choose *Pair › Give access*, then *Connect through › Relay*.
2. Enter the relay's address (`https://relay.example.org`) and the relay key you set when you
   deployed it.
3. Pair as usual. The phone reaches the computer through the relay from anywhere, while Peguwire is
   open on the computer.

## Another way: a connection

A computer you already reach with your own SSH setup (a jump host, WSL, a script) can be added
without pairing: *Settings › Connections*, a name, and a command that runs Herdr Core's connection,
such as `ssh box hc connect --session work`. If ssh asks for a password or to trust a new computer,
Peguwire shows its question and keeps no copy of your answer.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-connections-light.png">
  <img alt="Settings › Connections" src="images/settings-connections-dark.png">
</picture>

Next: [A web browser, or Remote Desktop](07-browser-and-remote-desktop.md).
