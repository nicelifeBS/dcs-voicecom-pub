using DcsVoiceCom.Input;

namespace DcsVoiceCom.Tests;

public class KeyRecorderTests
{
    private readonly KeyRecorder _recorder = new();

    private KeyRecorderResult Down(ushort code, bool extended = false) => _recorder.Handle(code, extended, up: false);
    private KeyRecorderResult Up(ushort code, bool extended = false) => _recorder.Handle(code, extended, up: true);

    /// <summary>What a Windows keyboard hook reports for the key: the same as what is sent, except for three keys.</summary>
    private static (ushort Code, bool Extended) Reported(ScanKey key) =>
        key.Name is "RShift" or "NumLock" or "Pause" ? (key.ScanCode, !key.Extended) : (key.ScanCode, key.Extended);

    [Fact]
    public void Every_key_records_as_itself()
    {
        foreach (var key in KeyTable.Names.Select(n => KeyChord.Parse(n).Keys[0]).Distinct())
        {
            var recorder = new KeyRecorder();
            var (code, extended) = Reported(key);
            Assert.Equal(KeyRecorderResult.Changed, recorder.Handle(code, extended, up: false));
            Assert.Equal(KeyRecorderResult.Done, recorder.Handle(code, extended, up: true));
            Assert.Equal([key], recorder.Chord.Keys);
        }
    }

    [Fact]
    public void Right_shift_home_in_any_release_order()
    {
        Down(0x36, true);
        Down(0x47, true);
        Assert.Equal(KeyRecorderResult.Changed, Up(0x36, true));
        Assert.Equal(KeyRecorderResult.Done, Up(0x47, true));
        Assert.Equal("RShift+Home", _recorder.Chord.ToString());
    }

    [Fact]
    public void Keys_pressed_after_all_were_up_replace_the_chord()
    {
        Down(0x36, true);
        Up(0x36, true);
        Assert.Equal("RShift", _recorder.Chord.ToString());
        Down(0x1D);
        Down(0x22);
        Assert.Equal("LCtrl+G", _recorder.Chord.ToString());
    }

    [Fact]
    public void Same_code_differs_by_extended_flag()
    {
        Down(0x47);
        Assert.Equal("Num7", _recorder.Chord.ToString());
        Down(0x1C, true);
        Assert.Equal("Num7+NumEnter", _recorder.Chord.ToString());
    }

    [Fact]
    public void Modifiers_come_first_even_when_pressed_last()
    {
        Down(0x22);
        Down(0x1D, true);
        Down(0x2A);
        Assert.Equal("RCtrl+LShift+G", _recorder.Chord.ToString());
    }

    [Fact]
    public void Repeat_counts_once_and_a_modifier_alone_is_fine()
    {
        Down(0x36, true);
        Assert.Equal(KeyRecorderResult.Ignored, Down(0x36, true));
        Assert.Equal(KeyRecorderResult.Done, Up(0x36, true));
        Assert.Equal("RShift", _recorder.Chord.ToString());
    }

    [Fact]
    public void AltGr_is_right_alt_without_the_added_ctrl()
    {
        Assert.Equal(KeyRecorderResult.Ignored, Down(0x21D));
        Down(0x38, true);
        Assert.Equal(KeyRecorderResult.Ignored, Up(0x21D));
        Assert.Equal(KeyRecorderResult.Done, Up(0x38, true));
        Assert.Equal("RAlt", _recorder.Chord.ToString());
    }

    [Fact]
    public void Shift_with_a_numpad_key_ignores_the_added_shift_events()
    {
        Down(0x2A);
        Assert.Equal(KeyRecorderResult.Ignored, Up(0x22A));
        Down(0x47);
        Up(0x47);
        Assert.Equal(KeyRecorderResult.Ignored, Down(0x22A));
        Assert.Equal(KeyRecorderResult.Done, Up(0x2A));
        Assert.Equal("LShift+Num7", _recorder.Chord.ToString());
    }

    [Fact]
    public void Ctrl_pause_and_alt_print_screen_keep_their_names()
    {
        Down(0x46, true);
        Down(0x54);
        Assert.Equal("Pause+PrintScreen", _recorder.Chord.ToString());
    }

    [Fact]
    public void Unknown_keys_and_stray_key_ups_do_not_end_the_recording()
    {
        Assert.Equal(KeyRecorderResult.Unknown, Down(0x7A));
        Assert.Equal(KeyRecorderResult.Ignored, Up(0x7A));
        Assert.Equal(KeyRecorderResult.Ignored, Up(0x1C));
        Assert.Empty(_recorder.Chord.Keys);
    }
}
