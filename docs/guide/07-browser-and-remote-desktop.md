# A web browser, or Remote Desktop

## A web browser

Any browser can show your computer's terminals, with nothing to install. The page is served by
Peguwire's **web gateway** on the computer, which runs while Peguwire is open there.

1. On the computer, choose *Pair › Give access*, then *Connect through › Web*. The gateway listens on
   port 8822 unless you change it. The system's firewall may ask to let it through.
2. Choose *Add key and show code*. The steps say which address to open, such as
   `https://192.168.1.20:8822`.
3. In the browser, open that address. The browser warns about the certificate once: accept it. The
   certificate is your computer's own, made by Peguwire.
4. Copy the code on the computer and paste it in *Get access* on the page.

Through a relay, open the relay's address instead (`https://relay.example.org`), with no certificate
warning, and paste the code the same way.

A browser cannot scan, so it always takes the code by paste.

## Remote Desktop

When you already connect to this computer by Remote Desktop from another Windows computer, Peguwire
can travel inside that connection: no port to open and no server to run. It needs Windows on both
and an installed copy of Peguwire (a development build has no Remote Desktop plug-in).

1. On the computer you connect *to*, choose *Pair › Give access*, then
   *Connect through › Remote Desktop*, and *Add key and show code*.
2. On the computer you connect *from*, open Peguwire and paste the code in *Pair › Get access*.
3. Close Remote Desktop there, and open it again to the first computer, so it loads Peguwire's
   plug-in.

It works while a Remote Desktop window to that computer is open, and Peguwire is open on both.

Next: [Shortcuts and the command palette](08-shortcuts.md).
