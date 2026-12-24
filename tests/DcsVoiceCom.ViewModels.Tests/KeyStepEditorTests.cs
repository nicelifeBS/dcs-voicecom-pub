using DcsVoiceCom.Profiles;

namespace DcsVoiceCom.ViewModels.Tests;

public class KeyStepEditorTests
{
    private static void RecordRightShiftHome(KeyStepEditorViewModel vm)
    {
        vm.HandleKey(0x36, true, up: false);
        vm.HandleKey(0x47, true, up: false);
        vm.HandleKey(0x47, true, up: true);
        vm.HandleKey(0x36, true, up: true);
    }

    [Fact]
    public void Add_records_at_once_and_edit_shows_the_keys()
    {
        var command = new Command { Name = "Gear up", Phrases = ["gear up"] };
        var dialogs = new FakeDialogs();
        var editor = new CommandEditorViewModel(command, dialogs, () => { });
        dialogs.OnKeys = vm =>
        {
            Assert.True(vm.IsRecording);
            Assert.False(vm.CanSave);
            RecordRightShiftHome(vm);
            Assert.True(vm.IsRecording); // letting go does not end it
            Assert.True(vm.CanSave);
            vm.StopRecording(); // what OK does
            return true;
        };
        editor.AddKeyCommand.Execute(null);
        var step = Assert.IsType<KeyStep>(Assert.Single(command.Steps));
        Assert.Equal("RShift+Home", step.Keys);

        dialogs.OnKeys = vm =>
        {
            Assert.False(vm.IsRecording);
            Assert.Equal("RShift+Home", vm.Text);
            vm.StartRecording();
            vm.HandleKey(0x22, false, up: false);
            return false; // Cancel while recording
        };
        editor.EditStepCommand.Execute(editor.Steps[0]);
        Assert.Equal("RShift+Home", step.Keys);
    }

    [Fact]
    public void Keys_show_while_recording()
    {
        var vm = new KeyStepEditorViewModel("", record: true);
        vm.HandleKey(0x36, true, up: false);
        vm.HandleKey(0x47, true, up: false);
        vm.HandleKey(0x47, true, up: true);
        Assert.Equal([new KeyCap("Home", false, false)], vm.Caps);
        Assert.Equal(["RShift"], On(vm));
        Assert.Equal("RShift+Home", vm.Text);
    }

    private static IEnumerable<string> On(KeyStepEditorViewModel vm) => vm.Modifiers.Where(m => m.IsOn).Select(m => m.Name);
    private static ModifierViewModel Button(KeyStepEditorViewModel vm, string name) => vm.Modifiers.Single(m => m.Name == name);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mouse_changes_modifiers_and_clears_the_key(bool recording)
    {
        var vm = new KeyStepEditorViewModel("", record: true);
        RecordRightShiftHome(vm);
        if (!recording) vm.StopRecording();

        Button(vm, "LCtrl").IsOn = true;
        Button(vm, "RShift").IsOn = false;
        Assert.Equal("LCtrl+Home", vm.Text);
        vm.ClearKeyCommand.Execute(null);
        Assert.False(vm.HasKey);
        Assert.Equal(["LCtrl"], On(vm));
        vm.StopRecording();
        Assert.Equal("LCtrl", vm.Result);
        Button(vm, "LCtrl").IsOn = false;
        Assert.False(vm.CanSave);
        Button(vm, "RAlt").IsOn = true;
        Assert.Equal("RAlt", vm.Result);
    }

    [Fact]
    public void Buttons_leave_a_placeholder_alone()
    {
        var vm = new KeyStepEditorViewModel("LCtrl+{digit}", record: false);
        Assert.False(vm.CanChange);
        Button(vm, "RAlt").IsOn = true;
        vm.ClearKeyCommand.Execute(null);
        Assert.Equal("LCtrl+{digit}", vm.Result);
    }

    [Fact]
    public void Stop_without_a_key_keeps_the_old_keys()
    {
        var vm = new KeyStepEditorViewModel("LAlt+F1", record: false);
        vm.RecordCommand.Execute(null);
        vm.RecordCommand.Execute(null);
        Assert.Equal("LAlt+F1", vm.Result);
        Assert.Equal("LAlt+F1", vm.Text);
        Assert.Equal(["LAlt"], On(vm));
        Assert.Equal(["F1"], vm.Caps.Select(c => c.Name));
        Assert.True(vm.CanSave);

        vm.HandleKey(0x22, false, up: false); // late event
        Assert.Equal("LAlt+F1", vm.Result);
    }

    [Fact]
    public void Ok_while_recording_without_a_key_keeps_the_old_keys()
    {
        var vm = new KeyStepEditorViewModel("LAlt+{digit}", record: false);
        vm.StartRecording();
        Assert.True(vm.CanSave);
        vm.StopRecording();
        Assert.Equal("LAlt+{digit}", vm.Result);

        Assert.False(new KeyStepEditorViewModel("", record: true).CanSave);
    }

    [Fact]
    public void Typed_text_is_checked_and_placeholders_are_kept()
    {
        var vm = new KeyStepEditorViewModel("", record: false);
        Assert.False(vm.CanSave);
        Assert.Null(vm.Error);
        vm.Text = "right shift-home";
        Assert.Equal("RShift+Home", vm.Result);
        vm.Text = "Hyper+G";
        Assert.False(vm.CanSave);
        Assert.Contains("Hyper", vm.Error);
        vm.Text = "LCtrl+{digit}";
        Assert.True(vm.CanSave);
        Assert.Equal("LCtrl+{digit}", vm.Result);
    }

    [Fact]
    public void Unknown_key_says_so_and_keeps_recording()
    {
        var vm = new KeyStepEditorViewModel("", record: true);
        vm.HandleKey(0x7A, false, up: false);
        Assert.NotNull(vm.Error);
        Assert.True(vm.IsRecording);
        RecordRightShiftHome(vm);
        Assert.Null(vm.Error);
        vm.StopRecording();
        Assert.Equal("RShift+Home", vm.Result);
    }

    [Fact]
    public void Esc_twice_stops_like_the_stop_button()
    {
        var vm = new KeyStepEditorViewModel("F1", record: true);
        void EscTwice()
        {
            for (var i = 0; i < 4; i++) vm.HandleKey(0x01, false, up: i % 2 == 1);
        }
        EscTwice();
        Assert.False(vm.IsRecording);
        Assert.Equal("F1", vm.Result); // nothing recorded: the old keys stay

        vm.StartRecording();
        RecordRightShiftHome(vm);
        EscTwice();
        Assert.False(vm.IsRecording);
        Assert.Equal("RShift+Home", vm.Result);
    }

    [Fact]
    public void Enter_is_recorded_and_recording_again_starts_over()
    {
        var vm = new KeyStepEditorViewModel("F1", record: true);
        RecordRightShiftHome(vm);
        vm.HandleKey(0x1C, false, up: false);
        vm.HandleKey(0x1C, false, up: true);
        Assert.True(vm.IsRecording);
        vm.StopRecording();
        Assert.Equal("RShift+Enter", vm.Result);

        vm.StartRecording();
        RecordRightShiftHome(vm);
        vm.StopRecording();
        Assert.Equal("RShift+Home", vm.Result);
    }

    [Fact]
    public void Failed_recording_shows_why()
    {
        var vm = new KeyStepEditorViewModel("", record: true);
        vm.StopRecording("no hook");
        Assert.Equal("no hook", vm.Error);
        Assert.False(vm.IsRecording);
    }

    [Fact]
    public void Notes_keys_that_differ_on_the_users_keyboard()
    {
        var vm = new KeyStepEditorViewModel("LCtrl+Y", record: false) { LocalCharacter = k => k.Name == "Y" ? 'z' : null };
        Assert.Equal("DCS uses US key names: Y is the Z key on your keyboard.", vm.Note);
        vm.Text = "LCtrl+G";
        Assert.Null(vm.Note);
    }
}
