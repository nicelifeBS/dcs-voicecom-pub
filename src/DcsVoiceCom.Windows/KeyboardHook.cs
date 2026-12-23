using System.ComponentModel;
using System.Runtime.InteropServices;
using DcsVoiceCom.Input;
using static DcsVoiceCom.Windows.NativeMethods;

namespace DcsVoiceCom.Windows;

/// <summary>
/// Reads the keyboard with a low-level hook to record a key chord. Window key events are not enough: they don't tell
/// Enter from NumEnter, and Windows acts on Alt+F4 or the Win key first. While started, keys reach nothing else, so
/// keep it running only while recording. Start it on a thread with a message loop; events arrive there.
/// </summary>
public sealed class KeyboardHook(Action<ushort, bool, bool> onKey) : IDisposable
{
    private readonly HashSet<uint> _heldBefore = [];
    private HookProc? _proc; // kept alive while Windows holds the pointer
    private nint _hook;

    /// <summary>Throws <see cref="Win32Exception"/> when Windows refuses the hook.</summary>
    public void Start()
    {
        if (_hook != 0) return;
        // Keys already down, e.g. the Enter that pressed the Record button, are not part of the recording.
        _heldBefore.Clear();
        for (var key = 1; key < 255; key++)
            if (GetAsyncKeyState(key) < 0) _heldBefore.Add((uint)key);
        _proc = OnEvent;
        _hook = SetWindowsHookEx(WhKeyboardLowLevel, _proc, GetModuleHandle(null), 0);
        if (_hook == 0) throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Stop()
    {
        if (_hook == 0) return;
        UnhookWindowsHookEx(_hook);
        _hook = 0;
    }

    public void Dispose() => Stop();

    /// <summary>What a key types on the current keyboard layout, or null when it types nothing.</summary>
    public static char? LocalCharacter(ScanKey key)
    {
        var virtualKey = MapVirtualKey(key.ScanCode | (key.Extended ? 0xE000u : 0), MapScanToVirtualKey);
        // The top bit marks a dead key such as ^; the character is in the low word.
        var character = (char)(MapVirtualKey(virtualKey, MapVirtualKeyToChar) & 0xFFFF);
        return character > ' ' ? character : null;
    }

    private nint OnEvent(int code, nint wParam, nint lParam)
    {
        if (code < 0 || _hook == 0) return CallNextHookEx(0, code, wParam, lParam);
        var e = Marshal.PtrToStructure<KeyboardHookEvent>(lParam);
        var up = (e.Flags & HookKeyUp) != 0;
        // Injected: a command that is running right now, not the user's fingers.
        if ((e.Flags & HookInjected) != 0) return CallNextHookEx(0, code, wParam, lParam);
        if (_heldBefore.Contains(e.VirtualKey))
        {
            if (up) _heldBefore.Remove(e.VirtualKey);
            return CallNextHookEx(0, code, wParam, lParam);
        }
        onKey((ushort)e.ScanCode, (e.Flags & HookExtended) != 0, up);
        return 1; // swallow it
    }
}
