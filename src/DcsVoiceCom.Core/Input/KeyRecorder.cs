namespace DcsVoiceCom.Input;

public enum KeyRecorderResult
{
    /// <summary>Nothing new: key repeat, or a key-up that belongs to no recorded key.</summary>
    Ignored,

    /// <summary>A key went down or up; keep recording.</summary>
    Changed,

    /// <summary>A key that can't be sent to DCS; keep recording.</summary>
    Unknown,

    /// <summary>Every key is up again. The next key starts a new chord.</summary>
    Done,
}

/// <summary>
/// Builds a <see cref="KeyChord"/> from key events: everything pressed until all keys are up again. Pressing keys
/// after that replaces it, so the last chord counts.
/// </summary>
public sealed class KeyRecorder
{
    private readonly List<ScanKey> _pressed = [];
    private readonly HashSet<ScanKey> _held = [];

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
            return _held.Count == 0 ? KeyRecorderResult.Done : KeyRecorderResult.Changed;
        }
        if (_held.Count == 0) _pressed.Clear();
        if (!_held.Add(key)) return KeyRecorderResult.Ignored;
        if (!_pressed.Contains(key)) _pressed.Add(key);
        return KeyRecorderResult.Changed;
    }
}
