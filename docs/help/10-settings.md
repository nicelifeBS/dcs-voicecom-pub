---
title: Settings
group: Reference
---
# Settings

![The Settings window](images/settings.png)

Settings has three tabs.

## Speech

- **Push-to-talk.** *Rebind*, then press a HOTAS button within 15 seconds. One button for every aircraft.
- **Microphone.** Search, then pick one.
- **Test Coms.** Checks your microphone. Click *Test Coms*, hold push-to-talk, say the phrase shown, release. You
  get a grade (**GOOD**, **FAIR** or **POOR**), what the speech engine heard, the match score and the mic level,
  and you hear your clip played back. It uses the microphone picked above, before you save. While it runs,
  push-to-talk runs no commands.
- **Speech engine.** The app understands English.
  - **Whistle** (default) is small and fast. **Whistle model folder** shows only with Whistle; leave it empty to
    use the built-in model.
  - **Zipformer** is better at odd words like "Jester", "AWACS" or "Shkval". It comes with the installer and uses
    about 150 MB more memory.
  - **Word boost** (Zipformer only, default 1.5): how strongly it leans towards your profile's words. Higher can
    help an odd word, but can also turn other speech into a command word.
- **Matching.** The score a command needs (85) and a critical command needs (95), 50 to 100. For every profile.

## Voice Reply

Turns the *Say* step on or off and sets the language, voice, output device, speed and volume. Type a text and
press *Play* to hear it with the settings shown, before you save. The voices come from Windows. If none is
installed for your language, a note says so; add one in Windows Settings › Time & language › Speech › Manage
voices, then reopen Settings.

## Configuration

- **DCS hook.** *Install* puts a small script into `Saved Games\DCS\Scripts\Hooks`. It tells the app which
  multiplayer server you're on, for [server profiles](11-server-profiles.md). *Remove* takes it out again.
- **DCS-BIOS connection.** Host, ports and the folder with the aircraft definitions. The defaults fit a normal
  install.
- **Profiles and keys.** Where the profile files are kept, how long a key is held, and the sounds for accepted,
  no match and refused.
- **Debug.** *Save the audio of every command* writes each push-to-talk clip to
  `%LOCALAPPDATA%\DcsVoiceCom\debugging` as a `.wav` with a `.txt` note (result, what was heard, mic level). Misses
  start with `Result: MISS` and the reason. Play the clip to tell a bad microphone from weak recognition. Off by
  default; the newest 200 are kept.

Saving restarts the voice engine. All settings are in `%LOCALAPPDATA%\DcsVoiceCom\settings.json`.
