using System.Collections.ObjectModel;
using DcsVoiceCom.Input;

namespace DcsVoiceCom.ViewModels;

/// <summary>One key drawn in the Key window.</summary>
public sealed record KeyCap(string Name, bool IsHeld, bool HasPlus);

/// <summary>
/// The keys of one key step, recorded or typed. The window installs the keyboard hook while
/// <see cref="IsRecording"/> and passes its events to <see cref="HandleKey"/>.
/// </summary>
public sealed class KeyStepEditorViewModel : ObservableObject
{
    private Func<ScanKey, char?> _localCharacter = _ => null;
    private KeyRecorder? _recorder;
    private KeyChord? _chord;
    private string _text;
    private string? _error;
    private string? _note;

    /// <param name="initial">The step's keys, empty for a new step.</param>
    /// <param name="record">Start recording at once.</param>
    public KeyStepEditorViewModel(string initial, bool record)
    {
        _text = initial;
        RecordCommand = new RelayCommand(() => { if (IsRecording) StopRecording(); else StartRecording(); });
        Check();
        if (record) StartRecording();
    }

    public RelayCommand RecordCommand { get; }

    /// <summary>What a key types on the user's keyboard layout, for <see cref="Note"/>. Set by the window.</summary>
    public Func<ScanKey, char?> LocalCharacter
    {
        set
        {
            _localCharacter = value;
            if (!IsRecording) Check();
        }
    }

    public ObservableCollection<KeyCap> Caps { get; } = [];

    public bool IsRecording => _recorder != null;
    public bool IsNotRecording => !IsRecording;
    public string RecordLabel => IsRecording ? "Stop" : "Record";
    public string Status => IsRecording ? "Press keys, together or one by one, then click Stop" : "Keys to press";

    public string Hint => IsRecording ? "Press a key again to remove it. Esc twice quickly also stops." : "DCS must have focus when the step runs.";

    public string Text
    {
        get => _text;
        set
        {
            if (SetProperty(ref _text, value)) Check();
        }
    }

    /// <summary>Why the keys can't be used, or null.</summary>
    public string? Error
    {
        get => _error;
        private set
        {
            if (SetProperty(ref _error, value)) OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => Error != null;

    /// <summary>Tells the user when a key has another name on their keyboard, e.g. Y and Z on a German one.</summary>
    public string? Note
    {
        get => _note;
        private set
        {
            if (SetProperty(ref _note, value)) OnPropertyChanged(nameof(HasNote));
        }
    }

    public bool HasNote => Note != null;

    public bool CanSave => !IsRecording && (_chord != null || HasPlaceholder);

    /// <summary>The keys as saved in the step. Text with a {placeholder} is kept as typed.</summary>
    public string Result => _chord?.ToString() ?? Text.Trim();

    private bool HasPlaceholder => Text.Contains('{');

    public void StartRecording()
    {
        _recorder = new KeyRecorder();
        Error = null;
        Note = null;
        ShowCaps(_recorder.Chord);
        RecordingChanged();
    }

    /// <summary>Stops and takes the recorded keys. When nothing was pressed, the keys from before stay.</summary>
    public void StopRecording(string? error = null)
    {
        if (_recorder is not { } recorder) return;
        _recorder = null;
        if (recorder.Chord is { Keys.Count: > 0 } chord)
        {
            _text = chord.ToString();
            OnPropertyChanged(nameof(Text));
        }
        Check();
        if (error != null) Error = error;
        RecordingChanged();
    }

    /// <summary>One key event while recording, as a Windows keyboard hook reports it.</summary>
    public void HandleKey(ushort scanCode, bool extended, bool up)
    {
        if (_recorder is not { } recorder) return;
        switch (recorder.Handle(scanCode, extended, up))
        {
            case KeyRecorderResult.Unknown:
                Error = "This key can't be used. Try another one.";
                break;
            case KeyRecorderResult.Changed:
                if (!up) Error = null;
                ShowCaps(recorder.Chord);
                break;
            case KeyRecorderResult.Stopped:
                StopRecording();
                break;
        }
    }

    private void RecordingChanged()
    {
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(IsNotRecording));
        OnPropertyChanged(nameof(RecordLabel));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(CanSave));
    }

    /// <summary>Reads <see cref="Text"/> into the chord, the caps, the error and the note.</summary>
    private void Check()
    {
        _chord = null;
        string? error = null;
        if (!string.IsNullOrWhiteSpace(Text) && !HasPlaceholder)
        {
            try
            {
                _chord = KeyChord.Parse(Text.Trim());
            }
            catch (FormatException ex)
            {
                error = ex.Message;
            }
        }
        Error = error;
        Note = _chord is null ? null : LayoutNote(_chord);
        ShowCaps(_chord);
        OnPropertyChanged(nameof(CanSave));
    }

    private string? LayoutNote(KeyChord chord)
    {
        var differ = new List<string>();
        foreach (var key in chord.Keys)
        {
            if (KeyTable.UsCharacter(key) is { } us && _localCharacter(key) is { } local && char.ToUpperInvariant(local) != us)
                differ.Add($"{key.Name} is the {char.ToUpperInvariant(local)} key on your keyboard");
        }
        return differ.Count == 0 ? null : $"DCS uses US key names: {string.Join(", ", differ)}.";
    }

    private void ShowCaps(KeyChord? chord)
    {
        Caps.Clear();
        if (chord is null) return;
        foreach (var key in chord.Keys) Caps.Add(new KeyCap(key.Name, _recorder?.IsHeld(key) ?? false, Caps.Count > 0));
    }
}
