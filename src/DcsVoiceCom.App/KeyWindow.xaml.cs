using System.ComponentModel;
using System.Windows;
using DcsVoiceCom.ViewModels;
using DcsVoiceCom.Windows;

namespace DcsVoiceCom.App;

/// <summary>Records or types the keys of one key step. The keyboard hook runs only while recording.</summary>
public partial class KeyWindow : Window
{
    private readonly KeyStepEditorViewModel _editor;
    private readonly KeyboardHook _hook;

    public KeyWindow(KeyStepEditorViewModel editor)
    {
        InitializeComponent();
        DataContext = _editor = editor;
        editor.LocalCharacter = KeyboardHook.LocalCharacter;
        _hook = new KeyboardHook(editor.HandleKey);
        editor.PropertyChanged += Editor_PropertyChanged;
        Loaded += (_, _) =>
        {
            RecordButton.Focus();
            UpdateHook();
        };
        // The hook takes every key on the PC: never leave it on for another window.
        Deactivated += (_, _) => editor.StopRecording();
        Closed += (_, _) =>
        {
            editor.PropertyChanged -= Editor_PropertyChanged;
            _hook.Dispose();
        };
    }

    private void Editor_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(KeyStepEditorViewModel.IsRecording) && IsLoaded) UpdateHook();
        // After a recording, Enter saves it.
        if (e.PropertyName == nameof(KeyStepEditorViewModel.CanSave) && _editor.CanSave && RecordButton.IsFocused) OkButton.Focus();
    }

    private void UpdateHook()
    {
        if (!_editor.IsRecording)
        {
            _hook.Stop();
            return;
        }
        try
        {
            _hook.Start();
        }
        catch (Win32Exception ex)
        {
            _editor.StopRecording($"Recording doesn't work here ({ex.Message}). Type the keys instead.");
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
