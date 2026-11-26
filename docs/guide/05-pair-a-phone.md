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
3. Under **Where is the other device?**, leave **On this network**. The address is filled in.
4. Choose **Add key and show code**.

![Give access: the device name, where the device is, and the address](images/pair-give-dark.png)

Peguwire shows a QR code, the same code as text with *Copy the code*, and numbered steps for the
phone. Below them it says *Waiting for Phone to connect…*.

## On the phone

1. Open Peguwire.
2. Point the phone's camera at the QR code and open the link it offers. Or copy the code and paste
   it in *Pair › Get access*.

The phone connects and shows the computer's terminals.

## Done: the computer says so

As soon as the phone connects, the computer's dialog changes to **Phone is paired**. Choose *Done*.

![Phone is paired](images/pair-arrived-dark.png)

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

## How it connects

By default the phone reaches the computer through the computer's **SSH server**. The phone gets a
key of its own, which may only open Herdr Core's connection: no shell, no files. If the computer has
no SSH server, or you choose to, it can connect through Peguwire's **web gateway** instead, or a
**relay** (*Connect through*, when the computer offers more than one way). *More about this*, in the
dialog, explains the way in use.

On a Windows administrator account, Windows asks for permission once when the key is added, and again
when it is removed.

![Get access, on the phone: steps for the computer and the code box](images/pair-get-dark.png)

Something not working? See [When something does not work](09-troubleshooting.md#pairing).

Next: [Reach your computer from anywhere](06-from-anywhere.md).
