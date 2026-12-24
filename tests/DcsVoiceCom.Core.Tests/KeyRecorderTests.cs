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
            Assert.Equal(KeyRecorderResult.Changed, recorder.Handle(code, extended, up: true));
            Assert.Equal([key], recorder.Chord.Keys);
        }
    }

    [Fact]
    public void Right_shift_home_in_any_release_order()
    {
        Down(0x36, true);
        Down(0x47, true);
        Assert.Equal(KeyRecorderResult.Changed, Up(0x36, true));
        Assert.Equal(KeyRecorderResult.Changed, Up(0x47, true));
        Assert.Equal("RShift+Home", _recorder.Chord.ToString());
    }

    /// <summary>Holds the keys of each chord in order, then lets them all go.</summary>
    private string Press(params string[] chords)
    {
        foreach (var chord in chords)
        {
            var keys = KeyChord.Parse(chord).Keys.Select(Reported).ToList();
            foreach (var (code, extended) in keys) Down(code, extended);
            foreach (var (code, extended) in keys) Up(code, extended);
        }
        return _recorder.Chord.ToString();
    }

    [Theory]
    [InlineData("LCtrl+LWin+F", "LCtrl", "LWin", "F")] // one by one
    [InlineData("LShift+G", "LShift+F", "LShift+G")] // next shortcut
    [InlineData("LCtrl+G", "LShift+F", "LCtrl+G")] // other modifier
    [InlineData("LCtrl+G", "LCtrl+F", "G")] // only another key
    [InlineData("LCtrl", "F", "LCtrl")] // a modifier starts over
    [InlineData("LCtrl+F", "LCtrl", "LCtrl", "F", "F")] // twice changes nothing
    [InlineData("CapsLock+Home", "CapsLock+Home")] // held together: a custom DCS modifier
    [InlineData("Home", "CapsLock", "Home")]
    public void Modifiers_add_up_and_the_key_is_replaced(string expected, params string[] pressed) =>
        Assert.Equal(expected, Press(pressed));

    [Fact]
    public void Held_keys_stay_when_the_others_change()
    {
        Down(0x2A); // LShift stays down
        Press("F");
        Assert.Equal("LShift+G", Press("G"));
        Assert.Equal("LShift+LCtrl", Press("LCtrl"));
        Up(0x2A);

        Down(0x3A); // CapsLock stays down
        Press("Home");
        Assert.Equal("LShift+LCtrl+CapsLock+End", Press("End"));
    }

    [Fact]
    public void Chord_changed_by_mouse_is_kept()
    {
        Press("LShift+F");
        _recorder.Chord = _recorder.Chord.Toggle(KeyChord.Parse("RAlt").Keys[0]).Toggle(KeyChord.Parse("LShift").Keys[0]);
        Assert.Equal("RAlt+F", _recorder.Chord.ToString());
        _recorder.Chord = _recorder.Chord.WithoutMainKeys();
        Assert.Equal("RAlt+G", Press("G"));
    }

    private sealed class FakeTime : TimeProvider
    {
        public long Ms { get; set; }
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Ms;
    }

    [Fact]
    public void Esc_twice_quickly_stops_and_leaves_no_esc()
    {
        var time = new FakeTime();
        var recorder = new KeyRecorder(time);
        KeyRecorderResult Tap(ushort code, int waitMs)
        {
            recorder.Handle(code, false, up: false);
            recorder.Handle(code, false, up: false); // key repeat is no second press
            var result = recorder.Handle(code, false, up: true);
            time.Ms += waitMs;
            return result;
        }

        Assert.Equal(KeyRecorderResult.Changed, Tap(0x22, 100));
        Assert.Equal(KeyRecorderResult.Changed, Tap(0x01, 300));
        Assert.Equal(KeyRecorderResult.Stopped, Tap(0x01, 0));
        Assert.Equal("G", recorder.Chord.ToString());
    }

    [Fact]
    public void Esc_twice_slowly_or_with_a_key_between_does_not_stop()
    {
        var time = new FakeTime();
        var recorder = new KeyRecorder(time);
        foreach (var code in new ushort[] { 0x01, 0x22, 0x01 })
        {
            recorder.Handle(code, false, up: false);
            Assert.Equal(KeyRecorderResult.Changed, recorder.Handle(code, false, up: true));
        }
        time.Ms = 600;
        recorder.Handle(0x01, false, up: false);
        Assert.Equal(KeyRecorderResult.Changed, recorder.Handle(0x01, false, up: true));
        Assert.Equal("Esc", recorder.Chord.ToString());

        // A double Esc now stops and leaves the recorded Esc alone.
        time.Ms = 2000;
        recorder.Handle(0x01, false, up: false);
        recorder.Handle(0x01, false, up: true);
        recorder.Handle(0x01, false, up: false);
        Assert.Equal(KeyRecorderResult.Stopped, recorder.Handle(0x01, false, up: true));
        Assert.Equal("Esc", recorder.Chord.ToString());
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
        Assert.Equal(KeyRecorderResult.Changed, Up(0x36, true));
        Assert.Equal("RShift", _recorder.Chord.ToString());
    }

    [Fact]
    public void AltGr_is_right_alt_without_the_added_ctrl()
    {
        Assert.Equal(KeyRecorderResult.Ignored, Down(0x21D));
        Down(0x38, true);
        Assert.Equal(KeyRecorderResult.Ignored, Up(0x21D));
        Assert.Equal(KeyRecorderResult.Changed, Up(0x38, true));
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
        Assert.Equal(KeyRecorderResult.Changed, Up(0x2A));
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
