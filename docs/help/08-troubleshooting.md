---
title: Troubleshooting
group: Speech
---
# Troubleshooting

Look in the **Log** first. It says what was heard and why a command did not run.

> **Tip:** Not sure the microphone is right? Settings → *Test Coms*. Say the phrase, see the grade and hear your clip.

| Log says | Do this |
|---|---|
| No push-to-talk button bound | Settings → Rebind. |
| too short | Hold the button a little longer while you speak. |
| not heard | A word was missing. Say the whole phrase. |
| too close to call | Two commands sound alike. Make their phrases differ more. |
| Windows has no default microphone | Plug one in, or pick one in Settings. |
| no microphone matches | Pick the microphone again in Settings. |
| DCS-BIOS waiting for DCS | Start DCS and check that DCS-BIOS is installed. |
| No profile, wrong profile | The profile name must match the aircraft. Or pin a profile in the top bar. |
| Zipformer can't run ... using Whistle | Zipformer could not start. The log says why. Commands still work with Whistle. |
| Unknown key | Edit the key step, click **Record**, press the keys and click **Stop**. |
| Server profile not active | Settings → DCS hook → Install, then restart DCS. Check its *Servers* list. |

The app does not start? Read `%LOCALAPPDATA%\DcsVoiceCom\crash.log`. Also check the tray: a minimized window
hides there.
