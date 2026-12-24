# Plan: Record keys

Status: built on branch `claude/record-keys`. Still to check on Windows: step 0, sending `NumLock` and `Pause`, and the by-hand tests.
Wine adds an extra left Ctrl/Shift/Alt to every right one, so right-hand keys can only be judged on Windows.

Issue: https://github.com/nicelifeBS/dcs-voicecom-pub/issues/36

## Goal

Press the keys instead of typing their names. The app shows what it saw, such as `RShift+Home`, and saves it in the
key step.

## Why the issue happens

`RShift+Home` is already a valid key step. The user has to know that exact spelling: "right shift-home" fails, because
only `+` separates keys and `right shift` is not a known name. This was read from the code. Whether DCS then reacts
to `RShift+Home` still has to be checked on Windows (step 0).

## Proposed decisions

| Topic | Decision |
|---|---|
| Where | A new Key window for **+ Key** and for *Edit* on a key step. It replaces the text prompt. |
| Start | **+ Key** starts recording at once. *Edit* shows the current keys; press **Record** to change them. |
| End | Click **OK** (takes the keys and closes), **Cancel** (keeps the old keys and closes) or **Stop** (stays open), or press Esc twice within half a second (those two are not recorded). |
| Shortcut | Modifiers (left/right Ctrl, Shift, Alt, Win) plus one key, as DCS stores it. Modifiers add up, held or one by one. A new key replaces the old one. |
| Next shortcut | Once a key is set, pressing a modifier starts over: Shift+F, then Shift+G gives `LShift+G`. |
| Custom DCS modifiers | DCS can use any key as a modifier. Normal keys held together are kept: `CapsLock+Home`. When sent, the first is held before the last is tapped. |
| Removing | Mouse: click the modifier, or × next to the key. |
| Modifier only | Allowed (`RShift` alone). |
| Esc, Enter, Tab, Space | Recorded like any other key while recording. Record and Stop are mouse only. Enter presses OK when not recording. |
| Nothing pressed | The old keys stay. |
| Switching windows | Same as **Stop**. |
| Typing | Still possible, for keys the user's keyboard doesn't have. |
| Keyboard layout | Keys are saved by position with US names, as today. On a German keyboard the `Z` key records as `Y`. The window says so when the names differ. |
| File format | No change. Old profiles keep working. |

## Window

```
+- Key step -------------------------------+
|  Press the shortcut, then click OK       |
|  Modifiers                               |
|  [LCtrl]  [LShift]  [LAlt]  [LWin]       |
|  [RCtrl]  [RShift]  [RAlt]  [RWin]       |
|  Key                                     |
|  [ Home ]                            [x] |
|                                          |
|  Or type: [ RShift+Home               ]  |
|  [ Stop ]             [ Cancel ] [ OK ]  |
+------------------------------------------+
```

The key lights up while held. A bad typed name shows a message in the window and turns **OK** off.

## How it works

Use a low-level keyboard hook (`WH_KEYBOARD_LL`), only while recording. Normal WPF key events are not enough:
they can't tell Enter from NumEnter, and Windows takes Alt+F4, the Win key and Print Screen first.

- The hook gives the scan code and the extended flag, the same pair `KeyTable` uses for sending.
- While recording, keys are swallowed so they don't trigger anything else.
- Ctrl+Alt+Del can't be recorded. Windows keeps it.

Cases to handle:

| Case | What to do |
|---|---|
| Right Shift | The hook marks it as extended, `KeyTable` doesn't. Ignore the flag for `0x36`. |
| Home / Num7 and similar | Same scan code; the extended flag tells them apart. |
| Fake Shift events (Shift + numpad with NumLock on) | Ignore. Their scan code has bit `0x200` set. |
| AltGr | Windows adds a fake LCtrl (`0x21D`). Ignore it and record `RAlt`. |
| Key repeat | Count a held key once. |
| Injected keys | Ignore, so a running command is not recorded. |
| Unknown key | Show "This key can't be used" and keep recording. |

## Steps

0. **Check on Windows:** type `RShift+Home` in a key step and see if DCS reacts, with NumLock on and off. If not,
   `SendInputKeySender` needs a fix too, and recording alone won't close the issue.
1. **Core, `KeyChord.cs`:**
   - `KeyTable.TryGet(scanCode, extended)`: scan code to key.
   - Add missing keys: `NumLock`, `Pause`, `PrintScreen`, `Menu`, `F13`-`F15`, and `Oem102` (the `<` key on European
     keyboards). `NumLock` and `Pause` share a scan code, so check sending them on Windows.
   - More forgiving typing: `Right Shift`, `Left Ctrl`, `Page Up`, and `-` between keys. `-` alone stays the minus key.
2. **Core, `KeyRecorder`:** takes key down/up events and builds the chord. No Windows code, so it is fully testable.
3. **Windows, `KeyboardHook`:** installs the hook, passes events on, removes it on stop, close or lost focus.
4. **View model, `KeyStepEditorViewModel`:** record, stop, typed text, error, OK. `IDialogs.ShowKeys` opens it.
   `AddKey` and `Edit` use it instead of `PromptKeys`. Text with a `{placeholder}` is accepted; today's prompt
   refuses it.
5. **App, `KeyWindow.xaml`:** the window above.
6. **Help and docs:** `docs/help/04-actions.md` (+ Key), a row in `08-troubleshooting.md`, and the key names in
   `docs/profiles.md`.

## Tests

- Every key in `KeyTable` maps from scan code back to the same name.
- Recorder: left and right Shift/Ctrl/Alt, `RShift+Home`, Home against Num7, Enter against NumEnter, repeat, fake
  Shift, AltGr, release order, modifier only.
- Typing: `right shift-home` gives `RShift+Home`; `LCtrl+-` still works; unknown names still fail.
- View model: add, edit, cancel, bad text.
- By hand on Windows: the hook, Alt+F4, the Win key, no key stuck after closing the window. Wine is not enough here.

## Not included

- Joystick buttons as a key step.
- Sequences of several chords in one recording. Use one key step for each.
