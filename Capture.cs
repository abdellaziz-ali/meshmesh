using System.Runtime.InteropServices;

namespace AttendanceIsland;

/// <summary>Keeps every window of the widget out of shared screens, recordings and screenshots. The user still sees them.</summary>
public static class Capture
{
    [StructLayout(LayoutKind.Sequential)]
    struct Sent { public nint Result, L, W; public uint Message; public nint Window; }
    delegate nint Hook(int code, nint w, nint l);
    delegate bool WindowFound(nint window, nint data);
    [DllImport("user32.dll")] static extern nint SetWindowsHookEx(int kind, Hook hook, nint module, uint thread);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, WindowFound found, nint data);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(nint window, uint how);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    static readonly Hook created = Created; // kept here, or it would be collected while Windows still calls it
    static nint hook;
    static bool hidden;

    /// <summary>Hide or show the windows that are open, and every one that opens later. Call it on the thread of the windows.</summary>
    public static void Hide(bool hide)
    {
        const int afterEachMessage = 12;
        // Menus, lists and message boxes make windows of their own, so watch for new windows instead of naming each one.
        if (hook == 0 && hide) hook = SetWindowsHookEx(afterEachMessage, created, 0, GetCurrentThreadId());
        if (hidden == hide) return;
        hidden = hide;
        EnumThreadWindows(GetCurrentThreadId(), (window, _) => { Mark(window); return true; }, 0);
    }

    /// <summary>A window is marked after it is made and before it is shown, so it never flashes in a meeting.</summary>
    static nint Created(int code, nint w, nint l)
    {
        const uint create = 1;
        if (code >= 0 && hidden && Marshal.PtrToStructure<Sent>(l) is { Message: create } sent) Mark(sent.Window);
        return CallNextHookEx(hook, code, w, l);
    }

    /// <summary>Windows refuses this for child windows, which follow their parent, and before Windows 10 version 2004.</summary>
    static void Mark(nint window)
    {
        const uint normal = 0, excludeFromCapture = 0x11;
        SetWindowDisplayAffinity(window, hidden ? excludeFromCapture : normal);
    }
}
