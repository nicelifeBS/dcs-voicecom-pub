namespace DcsVoiceCom.Input;

public enum KeyRecorderResult
{
    /// <summary>Nothing new: key repeat, or a key-up that belongs to no recorded key.</summary>
    Ignored,

    /// <summary>A key went down or up; keep recording.</summary>
    Changed,

    /// <summary>A key that can't be sent to DCS; keep recording.</summary>
    Unknown,

    /// <summary>Esc was pressed twice quickly: stop recording. Those two are not in the chord.</summary>
    Stopped,
}

/// <summary>
/// Builds a <see cref="KeyChord"/> from key events: modifiers (Ctrl, Shift, Alt, Win) plus one other key.
/// Modifiers add up, held or pressed one by one. The other key replaces the one before, unless that one is still held:
/// DCS can use any key as a modifier, so CapsLock+Home stays together. A modifier pressed after a finished shortcut
/// starts a new one.
/// </summary>
public sealed class KeyRecorder(TimeProvider? time = null)
{
    /// <summary>Two Esc presses at most this far apart stop the recording.</summary>
    public static readonly TimeSpan DoubleEscape = TimeSpan.FromMilliseconds(500);

    private const ushort Escape = 0x01;

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly List<ScanKey> _pressed = [];
    private readonly HashSet<ScanKey> _held = [];
    private long? _lastEscape;
    private List<ScanKey> _beforeEscape = [];
    private bool _stopping;

    /// <summary>The keys so far, modifiers first, each group in the order pressed. Set it to change them by mouse.</summary>
    public KeyChord Chord
    {
        get => new([.. _pressed.Where(k => k.IsModifier), .. _pressed.Where(k => !k.IsModifier)]);
        set
        {
            _pressed.Clear();
            _pressed.AddRange(value.Keys);
        }
    }

    public bool IsHeld(ScanKey key) => _held.Contains(key);

    /// <summary>Takes one key event with the scan code and extended flag of a Windows keyboard hook.</summary>
    public KeyRecorderResult Handle(ushort scanCode, bool extended, bool up)
    {
        // Windows adds these itself, with bit 0x200 set: Shift around numpad keys, and left Ctrl with AltGr.
        if ((scanCode & 0x200) != 0) return KeyRecorderResult.Ignored;
        if (!KeyTable.TryGetPressed(scanCode, extended, out var key))
            return up ? KeyRecorderResult.Ignored : KeyRecorderResult.Unknown;

        if (up)
        {
            if (!_held.Remove(key)) return KeyRecorderResult.Ignored;
            // Stop on the key-up: a held Esc would otherwise repeat into the window and close it.
            if (key.ScanCode != Escape || !_stopping) return KeyRecorderResult.Changed;
            _pressed.Clear();
            _pressed.AddRange(_beforeEscape);
            return KeyRecorderResult.Stopped;
        }
        if (_held.Contains(key)) return KeyRecorderResult.Ignored;
        CountEscape(key);
        if (!key.IsModifier) _pressed.RemoveAll(k => !k.IsModifier && !IsHeld(k));
        else if (IsFinished) _pressed.RemoveAll(k => !IsHeld(k));
        _held.Add(key);
        if (!_pressed.Contains(key)) _pressed.Add(key);
        return KeyRecorderResult.Changed;
    }

    /// <summary>There is a key besides the modifiers, and it was let go.</summary>
    private bool IsFinished => _pressed.Any(k => !k.IsModifier) && !_pressed.Any(k => !k.IsModifier && IsHeld(k));

    private void CountEscape(ScanKey key)
    {
        if (key.ScanCode != Escape)
        {
            _lastEscape = null;
            _stopping = false;
            return;
        }
        _stopping = _lastEscape is { } last && _time.GetElapsedTime(last) <= DoubleEscape;
        if (!_stopping) _beforeEscape = [.. _pressed];
        _lastEscape = _time.GetTimestamp();
    }
}
