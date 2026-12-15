using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using Brnv.Core;

namespace Brnv.Desktop;

public sealed class WindowsExpansionEngine : IDisposable
{
    private readonly HookProc callback;
    private readonly Dispatcher dispatcher;
    private readonly TriggerMatcher matcher = new();
    private readonly Settings settings;
    private nint hook;
    private readonly WinEventProc focusCallback;
    private nint focusHook;
    private nint foregroundHook;
    private readonly HookProc mouseCallback;
    private nint mouseHook;
    private Task<bool>? safetyTask;
    private nint lastFocus;
    private long sequence;
    private bool busy;
    private bool disposed;
    public event Action<Guid>? Expanded;
    public event Action? Failed;
    public WindowsExpansionEngine(Settings settings, Dispatcher dispatcher)
    {
        this.settings = settings; this.dispatcher = dispatcher; callback = OnKey;
        focusCallback = (_, _, _, _, _, _, _) => Reset();
        mouseCallback = (code, message, data) => { if (code >= 0 && message is 0x201 or 0x204 or 0x207 or 0x20A) Reset(); return CallNextHookEx(mouseHook, code, message, data); };
        mouseHook = SetWindowsHookEx(14, mouseCallback, GetModuleHandle(null), 0);
        focusHook = SetWinEventHook(0x8005, 0x8005, 0, focusCallback, 0, 0, 0);
        foregroundHook = SetWinEventHook(3, 3, 0, focusCallback, 0, 0, 0);
        hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
        if (hook == 0 || mouseHook == 0 || focusHook == 0 || foregroundHook == 0) { Dispose(); throw new System.ComponentModel.Win32Exception(); }
    }
    public void Configure(IEnumerable<Shortcut> values) => matcher.Configure(values);
    public void Reset() { sequence++; matcher.Reset(); }
    private nint OnKey(int code, nint message, nint data)
    {
        if (code < 0 || disposed) return CallNextHookEx(hook, code, message, data);
        var key = Marshal.PtrToStructure<KeyboardData>(data);
        if ((key.Flags & 0x10) != 0) return CallNextHookEx(hook, code, message, data);
        if (message != 0x100 && message != 0x104) return CallNextHookEx(hook, code, message, data);
        sequence++;
        var foreground = GetForegroundWindow();
        if (foreground != lastFocus) { matcher.Reset(); lastFocus = foreground; }
        if (!settings.Enabled || busy || (GetAsyncKeyState(0x11) & 0x8000) != 0 || (GetAsyncKeyState(0x5B) & 0x8000) != 0 || (GetAsyncKeyState(0x5C) & 0x8000) != 0 || (GetAsyncKeyState(0x12) & 0x8000) != 0)
        { matcher.Reset(); return CallNextHookEx(hook, code, message, data); }
        if (key.Vk is 0x10 or 0xA0 or 0xA1) return CallNextHookEx(hook, code, message, data);
        if (key.Vk is 8 or 27 or 46 || key.Vk is >= 33 and <= 40) { matcher.Reset(); return CallNextHookEx(hook, code, message, data); }
        var state = new byte[256]; GetKeyboardState(state);
        state[0x10] = (byte)(((GetAsyncKeyState(0x10) & 0x8000) != 0) ? 0x80 : 0);
        state[0x14] = (byte)(GetKeyState(0x14) & 1);
        var thread = GetWindowThreadProcessId(foreground, out _);
        var text = new StringBuilder(8);
        // Flag 4 avoids mutating the foreground layout's dead-key state.
        var length = ToUnicodeEx(key.Vk, key.Scan, state, text, 8, 4, GetKeyboardLayout(thread));
        if (length < 0) matcher.Reset();
        if (length > 0)
        {
            foreach (var c in text.ToString().Replace('\r', '\n'))
            {
                var match = matcher.Feed(c, settings.DelimiterMode, settings.Delimiters);
                if (match == null) continue;
                var stamp = sequence;
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => _ = ExpandAsync(match, foreground, stamp, settings.DelimiterMode ? c.ToString() : "")));
            }
        }
        return CallNextHookEx(hook, code, message, data);
    }
    internal async Task<int[]?> CapturePickerFocusAsync(nint target)
    {
        if (busy || disposed || !settings.Enabled || target == 0 || safetyTask is { IsCompleted: false }) return null;
        var stamp = sequence;
        int[]? identity = null;
        safetyTask = Task.Run(() =>
        {
            try { identity = AutomationElement.FocusedElement?.GetRuntimeId(); return identity is { Length: > 0 } && IsSafe(target, identity); }
            catch { return false; }
        });
        try { return await safetyTask.WaitAsync(TimeSpan.FromSeconds(2)) && sequence == stamp && GetForegroundWindow() == target ? identity : null; }
        catch (TimeoutException) { return null; }
    }

    internal Task InsertPickedAsync(Shortcut shortcut, nint target, int[] focusId) =>
        ExpandAsync(shortcut, target, sequence, "", focusId);

    private async Task ExpandAsync(Shortcut shortcut, nint target, long stamp, string delimiter, int[]? focusId = null)
    {
        if (busy || disposed || sequence != stamp || GetForegroundWindow() != target) return;
        busy = true;
        try
        {
            if (safetyTask is { IsCompleted: false }) return;
            if (focusId == null && Environment.GetEnvironmentVariable("BRNV_EXTENSION_OWNS_CHROME") == "1")
            {
                GetWindowThreadProcessId(target,out var targetPid);
                using var owner = Process.GetProcessById((int)targetPid);
                if (owner.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase)) return;
            }
            safetyTask = Task.Run(() => IsSafe(target, focusId));
            // Chromium can initialize its accessibility provider on the first request.
            // Keep at most one probe alive; physical input/focus changes still cancel insertion.
            var safe = await safetyTask.WaitAsync(TimeSpan.FromSeconds(2));
            if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) return;
            if (!safe) { Failed?.Invoke(); return; }
            var text = shortcut.Text + delimiter;
            var erase = focusId == null ? shortcut.Trigger.Length + delimiter.Length : 0;
            if (settings.ClipboardInsertion) await PasteAsync(text, erase, target, stamp);
            else
            {
                var inputs = Backspaces(erase);
                foreach (var batch in TextInsertion.Batches(text))
                {
                    if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) throw new InvalidOperationException();
                    foreach (var stroke in batch)
                    {
                        if (stroke.IsReturn) { inputs.Add(Key(13)); inputs.Add(Key(13, 2)); }
                        else { inputs.Add(Key(0, 4, stroke.Value)); inputs.Add(Key(0, 6, stroke.Value)); }
                    }
                    if (SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>()) != inputs.Count) throw new InvalidOperationException();
                    inputs.Clear();
                    await Dispatcher.Yield(DispatcherPriority.Background);
                }
            }
            Expanded?.Invoke(shortcut.Id);
        }
        catch { Failed?.Invoke(); }
        finally { busy = false; matcher.Reset(); }
    }
    private bool IsSafe(nint target, int[]? focusId)
    {
        try
        {
            GetWindowThreadProcessId(target, out var pid);
            using var process = Process.GetProcessById((int)pid);
            if (pid == Environment.ProcessId || settings.ExcludedApps.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(x => string.Equals(Path.GetFileNameWithoutExtension(x), process.ProcessName, StringComparison.OrdinalIgnoreCase))) return false;
            var focus = AutomationElement.FocusedElement;
            // Fail closed if UIA cannot prove that the focused element belongs to
            // this foreground window. Do not equate renderer PID with browser PID.
            if (focus == null || (focusId != null && !focus.GetRuntimeId().SequenceEqual(focusId))) return false;
            var info = focus.Current;
            IEnumerable<nint> AncestorRoots()
            {
                var current = focus;
                for (var depth = 0; current != null && depth < 64; depth++)
                {
                    if (disposed || GetForegroundWindow() != target) yield break;
                    var handle = (nint)current.Current.NativeWindowHandle;
                    yield return handle == 0 ? 0 : GetAncestor(handle, 2);
                    current = TreeWalker.RawViewWalker.GetParent(current);
                }
            }
            return ExpansionTargetPolicy.Allows(info.IsEnabled, info.IsPassword, target, AncestorRoots());
        }
        catch { return false; }
    }
    private async Task PasteAsync(string text, int erase, nint target, long stamp)
    {
        var previous = Clipboard.GetDataObject();
        Clipboard.SetText(text);
        var clipboardVersion = GetClipboardSequenceNumber();
        try
        {
            if (sequence != stamp || GetForegroundWindow() != target) throw new InvalidOperationException();
            var inputs = Backspaces(erase);
            inputs.Add(Key(0x11)); inputs.Add(Key(0x56)); inputs.Add(Key(0x56, 2)); inputs.Add(Key(0x11, 2));
            if (SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>()) != inputs.Count) throw new InvalidOperationException();
            await Task.Delay(350);
        }
        finally
        {
            if (GetClipboardSequenceNumber() == clipboardVersion)
            { if (previous != null) Clipboard.SetDataObject(previous, true); else Clipboard.Clear(); }
        }
    }
    private static List<Input> Backspaces(int count)
    {
        var result = new List<Input>(); for (var i = 0; i < count; i++) { result.Add(Key(8)); result.Add(Key(8, 2)); } return result;
    }
    private static Input Key(ushort vk, uint flags = 0, char scan = '\0') => new() { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { Vk = vk, Scan = scan, Flags = flags } } };
    public void Dispose() { disposed = true; if (hook != 0) UnhookWindowsHookEx(hook); if (mouseHook != 0) UnhookWindowsHookEx(mouseHook); if (focusHook != 0) UnhookWinEvent(focusHook); if (foregroundHook != 0) UnhookWinEvent(foregroundHook); hook = 0; mouseHook = 0; focusHook = 0; foregroundHook = 0; }
    private delegate void WinEventProc(nint hook, uint type, nint hwnd, int objectId, int childId, uint thread, uint time);
    [DllImport("user32.dll")] private static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(nint hook);
    private delegate nint HookProc(int code, nint message, nint data);
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardData { public uint Vk, Scan, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct Input { public uint Type; public InputUnion Data; }
    [StructLayout(LayoutKind.Explicit)] private struct InputUnion { [FieldOffset(0)] public KeyboardInput Keyboard; [FieldOffset(0)] public MouseInput Mouse; }
    [StructLayout(LayoutKind.Sequential)] private struct KeyboardInput { public ushort Vk, Scan; public uint Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)] private struct MouseInput { public int X, Y; public uint MouseData, Flags, Time; public nuint Extra; }
    [DllImport("user32.dll")] private static extern nint SetWindowsHookEx(int id, HookProc callback, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandle(string? name);
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint pid);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
    [DllImport("user32.dll")] private static extern bool GetKeyboardState(byte[] state);
    [DllImport("user32.dll")] private static extern nint GetKeyboardLayout(uint thread);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, StringBuilder text, int size, uint flags, nint layout);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
}
