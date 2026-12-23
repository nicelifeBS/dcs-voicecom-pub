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
/// Builds a <see cref="KeyChord"/> from key events: every key pressed so far. It makes no difference whether
/// the keys are held together or pressed and released one by one. Pressing a key again takes it out.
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

    /// <summary>The keys so far, modifiers first, each group in the order pressed.</summary>
    public KeyChord Chord => new([.. _pressed.Where(k => k.IsModifier), .. _pressed.Where(k => !k.IsModifier)]);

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
        if (!_held.Add(key)) return KeyRecorderResult.Ignored;
        CountEscape(key);
        if (!_pressed.Remove(key)) _pressed.Add(key);
        return KeyRecorderResult.Changed;
    }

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
