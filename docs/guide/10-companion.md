# The companion

The **companion** is a panel beside your terminals that tells you what your agents have been doing. It
works with no AI model at all. If you want to ask in your own words, give it a *brain*: Claude Code, a
model server you run, or a provider you have a key for.

It can suggest, never act. It does not type into a terminal, start an agent or approve anything
without your click. It is on computers only, for now.

Open it with the shepherd button at the top of the window, or `Ctrl+Shift+K`. A mark on the button
means something happened since you last looked.

## Ask with the buttons

These answers come from what Peguwire already knows. Nothing is sent anywhere, and they cost nothing:

- **Who needs me?**: the terminals waiting for you, and for how long.
- **What finished?**: the turns and terminals that ended since you last looked.
- **Any advice?**: what Peguwire suggests, such as [starting fresh](03-agents.md#start-fresh).
- **Usage and resets**: usage limits that are full or were reset.
- **What happened while I was away?**: all of it, in short.

## Choose a brain

To type questions of your own, choose *Companion settings* in the panel, or open *Settings ›
Companion*. Changes there act at once, not on *Save*.

| Brain | What you need | Who gets your words | Cost |
|---|---|---|---|
| **Peguwire (no model)** | Nothing | No one | None |
| **Claude Code** | Claude Code installed and signed in | Anthropic | Your own plan |
| **Your model server** | An OpenAI-compatible server, its address (ending in `/v1`) and a model | That server | Depends on the server |
| **Your provider (your key)** | An OpenAI-compatible provider's https address, a model and your key | That provider | Billed to your key |

1. **Set it up.** For Claude Code, choose *Test Claude Code before offering it*: a safety check that
   uses one turn of your plan. For the other two, fill in the boxes and choose *Use this server* or
   *Use this provider*.
2. **Choose it** in the list at the top. The page then says where your words go and what it costs.
3. **Tick *Let the companion send to …***. Until you do, nothing is sent.

**Start your model server before you ask.** A server that has just started loads its model first, and
the first question may run out of time. Send it any request to load the model, or ask again a minute
later.

A provider's free keys are often slow: 10 to 30 seconds for an answer.

## What a brain can see

- **Your question**, and your last three questions in this conversation with its answers.
- **What Peguwire shows about your agents**: states, waiting times, advice and usage limits, with
  the names you gave terminals, or else "terminal 35". A name an agent gave a terminal is never sent;
  when you use one, Peguwire tells the brain which terminal you mean, and its answers show the name
  beside "terminal 35".
- **Your notes and your agents' past sessions**, only if you allow them to be asked for in the
  settings, and then only the ones on a card where you choose *Share these*.

It never sees what your terminals show. To keep everything on this computer, tick *Local only*.

## When it suggests something

- **Starting an agent** opens *New terminal* filled in. Nothing runs until you press *Start*.
- **An answer for an agent** is shown to you, word for word. *Answer in the terminal* takes you there,
  and you type it yourself.

*Stop* in the panel, or `Ctrl+Shift+.` anywhere, ends the answer and withdraws its suggestions. Your
terminals are not touched.

## Talk to it

On Windows and Linux, press the microphone button or `Ctrl+Shift+M` and say one of the button questions, *yes*,
*no* or *stop*. Tap the button and it listens until you have spoken, or hold it while you speak. It
understands those phrases only. For anything else, type.

A spoken *no* refuses the card on screen. A spoken *yes* approves nothing: press the card's button.

If Windows cannot recognise your language, as with European Portuguese, or on Linux, which has no
recogniser of its own, the panel offers to download
voice input (190 MB). It runs on your computer, and what you say is never saved or sent. A phrase it
does not catch does nothing, so say it again or use the buttons.

**To have it speak**, tick *Speak* in its settings. It reads alerts aloud while Peguwire is not in
front, and its suggestions as they open. This works on Windows and Linux, with a voice your system has
for the app's language.

## Notes and conversations

*Notes* in the panel keeps short notes that you write or copy from an answer. Conversations and notes
stay on this computer, in the folder the settings page names.

- **Export a readable copy…** saves them to a file. It is not encrypted.
- **Delete all conversations and notes…** removes them from this computer. What you already sent to a
  provider stays with that provider.

**Uninstalling Peguwire** keeps them on the computer. To remove them too, use *Delete all conversations
and notes…* first.

Back to the [guide](README.md).
