---
title: Actions and steps
group: Commands
---
# Actions and steps

Actions run in order, top to bottom, when the command is recognised.

![The actions of a command](images/actions.png)

- **DCS-BIOS step.** Sets a cockpit control. Add one from the *Add DCS-BIOS command* panel.
  *skip if already* does nothing when the switch is already there.
- **Button press.** Tick *button press* to push, hold and release (default 50 ms).
- **+ Key.** Presses a shortcut, such as `RShift+Home`. DCS must have focus. Press the keys, together or one by one,
  then click **OK**. A shortcut is any number of modifiers (left or right Ctrl, Shift, Alt, Win) and one key. A new key
  replaces the old one. Click a modifier to add or remove it, and **×** to remove the key. If DCS uses another key as a
  modifier, hold both: `CapsLock+Home`. You can also type the names. A note tells you when a key has another name on
  your keyboard, like Y and Z on a German one.
- **+ Wait.** Waits a number of milliseconds.
- **+ Say.** The app answers with a voice, such as "Gear up". Use `{slot}` for a spoken value, for example
  `Radio set to {freq}`. **Insert value…** adds a live cockpit value, like `Time is {clock}`. See
  [TTS values](13-tts-values.md). **Play** previews it. It doesn't hold up the other steps, and does nothing when no
  Windows voice is installed. See [Settings](10-settings.md).
- **+ Enter value.** Dials a spoken number into a radio. See [Enter value](06-enter-value.md).
- **Edit as JSON.** For conditions and waits on cockpit state.

![The Key window, recording a shortcut](images/key-step.png)

Use ↑ ↓ to reorder. Double-click a step to edit it.

> **Tip:** Tick *Dry run* in the Log to see the steps without sending them.
