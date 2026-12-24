using System.Collections.ObjectModel;
using DcsVoiceCom.Input;

namespace DcsVoiceCom.ViewModels;

/// <summary>One key other than a modifier, drawn in the Key window.</summary>
public sealed record KeyCap(string Name, bool IsHeld, bool HasPlus);

/// <summary>One modifier button in the Key window; clicking it adds or removes the modifier.</summary>
public sealed class ModifierViewModel(ScanKey key, Action<ScanKey> toggle) : ObservableObject
{
    private bool _isOn;

    public string Name => key.Name;

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (value != _isOn) toggle(key);
        }
    }

    internal void Show(KeyChord? chord) => SetProperty(ref _isOn, chord?.Keys.Contains(key) ?? false, nameof(IsOn));
}

/// <summary>
/// The keys of one key step, recorded or typed. The window installs the keyboard hook while
/// <see cref="IsRecording"/> and passes its events to <see cref="HandleKey"/>.
/// </summary>
public sealed class KeyStepEditorViewModel : ObservableObject
{
    private static readonly string[] ModifierNames = ["LCtrl", "LShift", "LAlt", "LWin", "RCtrl", "RShift", "RAlt", "RWin"];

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
        Modifiers = [.. ModifierNames.Select(n => new ModifierViewModel(KeyChord.Parse(n).Keys[0], k => Change(c => c.Toggle(k))))];
        ClearKeyCommand = new RelayCommand(() => Change(c => c.WithoutMainKeys()));
        RecordCommand = new RelayCommand(() => { if (IsRecording) StopRecording(); else StartRecording(); });
        Check();
        if (record) StartRecording();
    }

    public RelayCommand RecordCommand { get; }

    /// <summary>Takes out the key and leaves the modifiers.</summary>
    public RelayCommand ClearKeyCommand { get; }

    /// <summary>The left modifiers, then the right ones.</summary>
    public IReadOnlyList<ModifierViewModel> Modifiers { get; }

    /// <summary>What a key types on the user's keyboard layout, for <see cref="Note"/>. Set by the window.</summary>
    public Func<ScanKey, char?> LocalCharacter
    {
        set
        {
            _localCharacter = value;
            if (!IsRecording) Check();
        }
    }

    /// <summary>The keys besides the modifiers, normally one.</summary>
    public ObservableCollection<KeyCap> Caps { get; } = [];

    public bool HasKey => Caps.Count > 0;
    public string NoKeyText => IsRecording ? "Press a key" : "No key";

    /// <summary>The buttons can't change text with a {placeholder} or a typing mistake; they would wipe it.</summary>
    public bool CanChange => IsRecording || _chord != null || string.IsNullOrWhiteSpace(Text);

    public bool IsRecording => _recorder != null;
    public string RecordLabel => IsRecording ? "Stop" : "Record";
    public string Status => IsRecording ? "Press the shortcut, then click OK" : "Shortcut";

    public string Hint => IsRecording ? "Click a modifier or × to remove it. Esc twice quickly stops recording." : "DCS must have focus when the step runs.";

    /// <summary>The keys as text: typed, or while recording the keys so far.</summary>
    public string Text
    {
        get => _recorder?.Chord.ToString() ?? _text;
        set
        {
            if (!IsRecording && SetProperty(ref _text, value)) Check();
        }
    }

    /// <summary>Why the keys can't be used, or null.</summary>
    public string? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    /// <summary>Tells the user when a key has another name on their keyboard, e.g. Y and Z on a German one.</summary>
    public string? Note
    {
        get => _note;
        private set => SetProperty(ref _note, value);
    }

    /// <summary>
    /// OK also works while recording; the window then calls <see cref="StopRecording"/> first, which keeps the keys
    /// from before when nothing was pressed.
    /// </summary>
    public bool CanSave => _recorder?.Chord.Keys.Count > 0 || _chord != null || HasPlaceholder;

    /// <summary>The keys as saved in the step, once recording has stopped. Text with a {placeholder} is kept as typed.</summary>
    public string Result => _chord?.ToString() ?? _text.Trim();

    private bool HasPlaceholder => _text.Contains('{');

    public void StartRecording()
    {
        _recorder = new KeyRecorder();
        Error = null;
        Note = null;
        ShowKeys(_recorder.Chord);
        RecordingChanged();
    }

    /// <summary>Stops and takes the recorded keys. When nothing was pressed, the keys from before stay.</summary>
    public void StopRecording(string? error = null)
    {
        if (_recorder is not { } recorder) return;
        _recorder = null;
        if (recorder.Chord is { Keys.Count: > 0 } chord) _text = chord.ToString();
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
                ShowKeys(recorder.Chord);
                break;
            case KeyRecorderResult.Stopped:
                StopRecording();
                break;
        }
    }

    /// <summary>A change by mouse, while recording or not.</summary>
    private void Change(Func<KeyChord, KeyChord> change)
    {
        if (!CanChange) return;
        if (_recorder is { } recorder)
        {
            recorder.Chord = change(recorder.Chord);
            ShowKeys(recorder.Chord);
        }
        else
        {
            Text = change(_chord ?? new KeyChord([])).ToString();
        }
    }

    private void RecordingChanged()
    {
        OnPropertyChanged(nameof(IsRecording));
        OnPropertyChanged(nameof(RecordLabel));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(NoKeyText));
    }

    /// <summary>Reads <see cref="Text"/> into the chord, the buttons, the error and the note.</summary>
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
        ShowKeys(_chord);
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

    private void ShowKeys(KeyChord? chord)
    {
        foreach (var modifier in Modifiers) modifier.Show(chord);
        Caps.Clear();
        foreach (var key in chord?.MainKeys ?? []) Caps.Add(new KeyCap(key.Name, _recorder?.IsHeld(key) ?? false, Caps.Count > 0));
        OnPropertyChanged(nameof(HasKey));
        OnPropertyChanged(nameof(CanChange));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(Text));
    }
}
