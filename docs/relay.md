# Running a relay

A relay lets a device reach a computer running Peguwire when neither can reach the other directly:
a phone on mobile data and a desktop at home behind its router, say. Both only dial out to the relay,
so nothing needs opening at home. You do not need one: SSH and the web gateway work without it on
the same network or over a VPN. How it works and why is in ADR-0019 (step 3).

**What the relay sees.** Each device speaks TLS to its computer *through* the relay, checking the
computer's own certificate by the fingerprint in the pairing code, so the relay passes encrypted
bytes it cannot read. It logs counts and outcomes, never a key, a room or a byte. It also serves
Peguwire's web page, so a browser can join through it (*In a browser*, below).

**Who may use it.** Only computers holding its **relay key** may wait on it. Devices need only their
pairing code. Choose a long random key and keep it like a password, for example:

```bash
openssl rand -base64 32
```

## What you need

- A machine both ends can reach on the internet: a small VPS, or a server at home with port 443
  forwarded to it.
- A domain name pointing at it (`relay.example.org` below).
- A reverse proxy with a certificate for that name. The relay itself listens plain HTTP on
  `127.0.0.1:8080` (the container: `0.0.0.0:8080` inside it); the proxy gives it HTTPS and passes
  WebSockets through. The examples use [Caddy](https://caddyserver.com/), which gets the certificate
  on its own; any proxy that passes WebSockets works.
- The relay at the root of its own name. Under a path (`example.org/relay/`), the proxy must strip
  the path before passing requests on.

## Settings

| Variable | Default | |
|---|---|---|
| `Relay__Key` | (none) | The relay key, at least 16 characters. Required: the relay does not start without it. |
| `Relay__Listen` | `127.0.0.1` (container: `0.0.0.0`) | The address it listens on. |
| `Relay__Port` | `8080` | The port it listens on. |

They can also be given as `--Relay:Key=…` on the command line, or in an `appsettings.json` beside
the program (`{"Relay": {"Key": "…"}}`). An environment variable keeps the key out of your shell
history.

## With Docker

The image is `ghcr.io/filiarrochada/peguwire-relay`, for x64 and ARM64 (a Raspberry Pi 4 or 5, an
ARM VPS), tagged with each Peguwire version and `latest`. With Docker Compose and Caddy beside it:

```yaml
# compose.yaml
services:
  relay:
    image: ghcr.io/filiarrochada/peguwire-relay:latest
    restart: unless-stopped
    environment:
      Relay__Key: ${RELAY_KEY}        # from a .env file beside this one: RELAY_KEY=...
  caddy:
    image: caddy:2
    restart: unless-stopped
    ports: ["80:80", "443:443"]
    volumes:
      - ./Caddyfile:/etc/caddy/Caddyfile:ro
      - caddy-data:/data
volumes:
  caddy-data:
```

```caddyfile
# Caddyfile
relay.example.org {
    reverse_proxy relay:8080
}
```

`docker compose up -d` starts both; `docker compose pull && docker compose up -d` updates them.

## Without Docker

Each release has the relay as a single program: `peguwire-relay-<version>-linux-x64.tar.gz`,
`-linux-arm64.tar.gz` and `-win-x64.zip`. It needs nothing else installed. Keep the `browser`
folder beside the program: it is Peguwire's page, which the relay serves (see *In a browser*).

On Linux, as a systemd service (unpacked into `/opt/peguwire-relay`), with Caddy installed from its
own packages and the same Caddyfile, `reverse_proxy 127.0.0.1:8080`:

```ini
# /etc/systemd/system/peguwire-relay.service
[Unit]
Description=Peguwire relay
After=network-online.target

[Service]
ExecStart=/opt/peguwire-relay/Fili.Peguwire.Transport.Relay.Server
EnvironmentFile=/etc/peguwire-relay.env
DynamicUser=yes
Restart=on-failure

[Install]
WantedBy=multi-user.target
```

`/etc/peguwire-relay.env` holds one line, `Relay__Key=...`, readable only by root
(`chmod 600`). Then `systemctl enable --now peguwire-relay`.

On Windows, run `Fili.Peguwire.Transport.Relay.Server.exe` with `Relay__Key` set, as a service
through your tool of choice, behind your proxy.

## Trying it on one machine

From a clone of the repository, the *Local relay* launch profile runs one on `127.0.0.1:8080` with a
development key, `local-development-key-not-a-secret`:

```bash
dotnet run --project src/Fili.Peguwire.Transport.Relay.Server --launch-profile "Local relay"
```

In Peguwire, set the relay to `http://127.0.0.1:8080` and that key. Plain `http` is accepted only for
this computer's own address. The key is in the repository, so never use it for a relay others can reach.
This relay serves no browser page (the page is in the release's builds, from `build/relay.cs`).

## Building it

`dotnet run build/relay.cs -- [--version <v>] [--site none]` makes the release's programs in
`artifacts/relay`: self-contained single files for win-x64, linux-x64 and linux-arm64. They are
**not trimmed**: trimming removes a type Kestrel loads at start, with no warning. `--site` puts the
browser page (built as `build/pack.cs` builds it) in every archive and leaves it in
`artifacts/relay/browser`, which the image takes as build context `site`; `--site none` skips it and
its wasm-tools workload. The image is built from the relay's Dockerfile by CI.

## In Peguwire

On the computer whose terminals you want to reach: *Pair a device* → *Give access* → *Relay*. The
first time, it asks for the relay's address (`https://relay.example.org`) and the relay key; then it
gives a code for the device, as the other ways do. The computer waits on the relay while Peguwire
is open and a device is paired this way. If the relay refuses the key, the same pane says so, with
*Change* to put it right.

On the device: *Pair a device* → *Get access*, and the code. It shows the computer as
*via relay.example.org*.

## In a browser

The relay also serves Peguwire as a web page, at its own address (`https://relay.example.org/`),
so any browser can reach the computer's terminals with no app installed. The offer names that
address. Open it, choose *Pair* → *Get access*, and paste the relay code. The browser trusts the
page through your proxy's certificate, so there is no warning to accept.

Inside the page, the connection to the computer is encrypted the same way the apps encrypt it,
pinned to the computer's own certificate, so the relay still passes only bytes it cannot read.
But the relay serves the page itself, and a page can do anything with the code pasted into it:
whoever runs the relay must be someone you trust with your terminals. That is why it is your own.
The page keeps its token in that browser's storage for the relay's address; unpair the device on
the computer to take it back.
