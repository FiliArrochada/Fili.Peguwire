# Pair a phone

Pairing lets your phone (or another computer, or a browser) show this computer's terminals. The
computer **gives access**, the phone **gets access**. Each screen says what to do on the other.

You need:

- Peguwire on both.
- The phone on the same Wi-Fi as the computer. Away from home, see
  [Reach your computer from anywhere](06-from-anywhere.md).

## On the computer: Give access

1. Choose **Pair**: the link-with-a-+ button beside *Computers* at the top of the sidebar, or *Pair…*
   in the command palette (`Ctrl+Shift+P`).
2. Stay on **Give access**. Give the **Device name**, such as *Phone*.
3. Under **Where is the other device?**, leave **On this network**. The address is filled in. If
   the computer has several, *This computer's addresses* lists them: click one to use it.
4. Read the note under the address (below), then choose **Add key and show code**.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-give-light.png">
  <img alt="Give access: the device name, where the device is, and the address" src="images/pair-give-dark.png">
</picture>

Peguwire shows a QR code, the same code as text with *Copy the code*, and numbered steps for the
phone. Below them it says *Waiting for Phone to connect…*.

### The note under the address

Before you make a code, Peguwire says which network the address is on, such as *192.168.1.20 is on
Wi-Fi, a private network.* On Windows it also reads Windows Firewall, and warns when the phone would
not get through:

- **A public network.** Windows lets no SSH in from a network it counts as public. Make it a private
  network in Windows' network settings, or pick an address on another network.
- **The firewall keeps SSH out** of that network: allow *OpenSSH Server* through Windows Firewall for
  it, or pick another address.

An address that is not this computer's is fine for a forwarded port, as long as it leads here. The
dialog also warns when the SSH server's own settings (*DenyUsers*, *AllowUsers*, *AllowGroups* in
its `sshd_config`) would turn your account away, and says what to change.

### While the code waits (Windows)

Under the code, Peguwire says what the computer's SSH server saw: the phone *reached* it, *logged
in* and is opening Herdr Core, its key *was not accepted* (make a new code), or it asked for an
account this computer does not have (the code may be from another computer). After 20 seconds with
nothing at all, it says *Nothing has reached this computer's SSH server yet*: the connection stops
before it gets here, so check the address and port, that both devices are on the same network, and
Windows Firewall.

## On the phone

1. Open Peguwire.
2. Point the phone's camera at the QR code and open the link it offers. Or copy the code and paste
   it in *Pair › Get access*.
3. Choose **Pair**.

Peguwire connects once before it keeps the computer, and then shows the computer's terminals.

### When Pair cannot connect

If that first connection fails, the phone says what happened and what to check, such as *Is the
computer's SSH server running?* *What was tried* lists each step, *done*, *failed* or *not tried*:
find the computer, reach it, check it is the right computer, be let in, open its terminals. Then:

- **Try again** once you have fixed it.
- **Copy details for help** copies a plain summary, without your account, key or token, to paste
  where you ask for help.
- **Save anyway** keeps the computer without connecting, for one you know is only asleep. Peguwire
  tries to reach it each time it starts. It asks once more first: choose *Save it*.

## Done: the computer says so

As soon as the phone connects, the computer's dialog changes to **Phone is paired**. Choose *Done*.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-arrived-light.png">
  <img alt="Phone is paired" src="images/pair-arrived-dark.png">
</picture>

The phone needs this version of Peguwire for the computer to see it arrive. With an older one, the
code stays on screen until you choose *Done* yourself.

## Keep the code to yourself

Whoever has the code reaches these terminals until you unpair the device. Close the dialog once the
phone is paired. Never scan or paste a code that someone sent you: only one shown on your own
computer.

## Unpair

- **On the computer:** *Pair › Give access* lists *Paired devices*. *Unpair* removes one, and it can
  no longer connect.
- **On the phone:** *Pair › Get access* lists *Computers*. *Forget* removes one from the phone.

## Let one computer's terminals reach another

A computer that joined another the same way lists it in *Pair › Get access* too, with *Let this
computer's terminals reach it*. Peguwire first says what that allows: every terminal on this computer,
and every agent running in one, can then read, type into and start terminals on the other one while
it can be reached. Only do this for your own computers. *Stop letting them* takes it back; the other
computer's terminals keep running. If the link drops, it comes back by itself once the other computer
can be reached again.

## How it connects

By default the phone reaches the computer through the computer's **SSH server**. The phone gets a
key of its own, which may only open Herdr Core's connection: no shell, no files. If the computer has
no SSH server, or you choose to, it can connect through Peguwire's **web gateway** instead, or a
**relay** (*Connect through*, when the computer offers more than one way). *More about this*, in the
dialog, explains the way in use.

On a Windows administrator account, Windows asks for permission once when the key is added, and again
when it is removed. A device paired with an administrator's account before Peguwire 0.4.1 must be
paired again: *Unpair* it under *Give access*, then pair it as above.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-get-light.png">
  <img alt="Get access, on the phone: steps for the computer and the code box" src="images/pair-get-dark.png">
</picture>

Something not working? See [When something does not work](09-troubleshooting.md#pairing).

Next: [Reach your computer from anywhere](06-from-anywhere.md).
