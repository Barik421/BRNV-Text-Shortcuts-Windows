using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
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
    private Task? browserWarmup;
    private Task? wordAlignment;
    private nint lastFocus;
    private long sequence;
    private bool busy;
    private bool disposed;
    public event Action<Guid, string>? Expanded;
    public event Action? Failed;
    public event Action? ClipboardUnavailable;
    public WindowsExpansionEngine(Settings settings, Dispatcher dispatcher)
    {
        this.settings = settings; this.dispatcher = dispatcher; callback = OnKey;
        focusCallback = (_, kind, hwnd, _, _, _, _) =>
        {
            Reset();
            if (kind == 3 && !disposed)
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => PrepareBrowser(hwnd)));
        };
        mouseCallback = (code, message, data) => { if (code >= 0 && message is 0x201 or 0x204 or 0x207 or 0x20A) Reset(); return CallNextHookEx(mouseHook, code, message, data); };
        mouseHook = SetWindowsHookEx(14, mouseCallback, GetModuleHandle(null), 0);
        focusHook = SetWinEventHook(0x8005, 0x8005, 0, focusCallback, 0, 0, 0);
        foregroundHook = SetWinEventHook(3, 3, 0, focusCallback, 0, 0, 0);
        hook = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0);
        if (hook == 0 || mouseHook == 0 || focusHook == 0 || foregroundHook == 0) { Dispose(); throw new System.ComponentModel.Win32Exception(); }
        PrepareBrowser(GetForegroundWindow());
    }
    // The first UIA request in Chrome can itself signal a focus change and
    // invalidate a pending match. Initialize before typing, never relax the stamp check.
    private async void PrepareBrowser(nint target)
    {
        if (target==0 || disposed || !settings.Enabled) return;
        await Task.Delay(150);
        if (disposed || !settings.Enabled || target!=GetForegroundWindow() || browserWarmup is { IsCompleted:false }) return;
        var excluded=settings.ExcludedApps;
        browserWarmup=Task.Run(() =>
        {
            try
            {
                GetWindowThreadProcessId(target,out var pid);
                using var process=Process.GetProcessById((int)pid);
                if (!process.ProcessName.Equals("chrome",StringComparison.OrdinalIgnoreCase) ||
                    excluded.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
                        .Any(s=>Path.GetFileNameWithoutExtension(s).Equals("chrome",StringComparison.OrdinalIgnoreCase))) return;
                if (!disposed && settings.Enabled && target==GetForegroundWindow())
                    _=AutomationElement.FocusedElement?.GetRuntimeId();
            }
            catch { /* Optional warmup. Expansion always performs its own safety check. */ }
        });
    }
    public void Configure(IEnumerable<Shortcut> values) => matcher.Configure(values, settings.IgnoreTriggerCase);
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
            string? pendingTrigger = null;
            if (focusId == null)
            {
                GetWindowThreadProcessId(target, out var targetPid);
                using var owner = Process.GetProcessById((int)targetPid);
                if (owner.ProcessName.Equals("chrome", StringComparison.OrdinalIgnoreCase))
                {
                    // The extension handles input synchronously. Only erase a trigger
                    // that is still present at the collapsed caret after Chrome settles.
                    pendingTrigger = shortcut.Trigger + delimiter;
                    await Task.Delay(85);
                    if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) return;
                }
            }
            var custom = new Dictionary<string, TemplateField>();
            var text = TemplateField.Unpack(shortcut.Text, custom);
            var completedTail = pendingTrigger == null ? null :
                ExpansionTargetPolicy.BrowserReplacementTail(text, pendingTrigger, settings.IgnoreTriggerCase);
            var questions = ShortcutTemplate.Questions(text);
            if (questions.Any(k => k.StartsWith('?') && !custom.ContainsKey(k))) { Failed?.Invoke(); return; }
            var originalFocus = focusId;
            safetyTask = Task.Run(() =>
            {
                if (questions.Length > 0 && originalFocus == null)
                {
                    originalFocus = AutomationElement.FocusedElement?.GetRuntimeId();
                    if (originalFocus is not { Length: > 0 }) return false;
                }
                return IsSafe(target, originalFocus, pendingTrigger, completedTail);
            });
            // Chromium can initialize its accessibility provider on the first request.
            // Keep at most one probe alive; physical input/focus changes still cancel insertion.
            var safe = await safetyTask.WaitAsync(TimeSpan.FromSeconds(2));
            if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) return;
            if (!safe) { if (pendingTrigger == null) Failed?.Invoke(); return; }

            var moveLeft = 0;
            var formatting = shortcut.Formatting;
            if (text.Contains('⟦'))
            {
                var answers = new Dictionary<string, string>();
                if (questions.Length > 0)
                {
                    var prompt = new TemplatePrompt(shortcut.Name, questions, target, custom);
                    if (prompt.ShowDialog() != true) return;
                    answers = prompt.Answers;
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    if (disposed || !settings.Enabled || GetForegroundWindow() != target) return;
                    stamp = sequence;
                    safetyTask = Task.Run(() => IsSafe(target, originalFocus, pendingTrigger, completedTail));
                    if (!await safetyTask.WaitAsync(TimeSpan.FromSeconds(2)) || disposed ||
                        !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) return;
                }
                // Read once, after focus checks and before erasing the trigger or changing the clipboard.
                if (!ShortcutTemplate.TryFillClipboard(text, answers, ReadClipboardText))
                {
                    ClipboardUnavailable?.Invoke();
                    return;
                }
                if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) return;
                var instant = DateTime.Now;
                formatting = RichText.Expand(text, formatting, answers, instant);
                (text, moveLeft) = ShortcutTemplate.PrepareInsertion(text, answers, instant, delimiter);
            }
            else text += delimiter;
            if (text.Length == 0) return;
            var erase = focusId == null ? shortcut.Trigger.Length + delimiter.Length : 0;
            var usesClipboard = shortcut.Text.Contains(ShortcutTemplate.ClipboardToken);
            if (!usesClipboard && (settings.ClipboardInsertion || formatting.Length > 0))
                await PasteAsync(text, erase, target, stamp, moveLeft, formatting);
            else
            {
                var inputs = Backspaces(erase);
                foreach (var batch in TextInsertion.Batches(text))
                {
                    if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) throw new InvalidOperationException();
                    foreach (var stroke in batch)
                    {
                        // Never turn a copied newline into a physical Enter that can submit a message.
                        if (stroke.IsReturn && !usesClipboard && text.Length < 1024) { inputs.Add(Key(13)); inputs.Add(Key(13, 2)); }
                        else { inputs.Add(Key(0, 4, stroke.Value)); inputs.Add(Key(0, 6, stroke.Value)); }
                    }
                    if (SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>()) != inputs.Count) throw new InvalidOperationException();
                    inputs.Clear();
                    await Dispatcher.Yield(DispatcherPriority.Background);
                }
                await MoveCaretAsync(moveLeft, target, stamp);
            }
            Expanded?.Invoke(shortcut.Id, shortcut.Trigger);
        }
        catch { Failed?.Invoke(); }
        finally { busy = false; matcher.Reset(); }
    }
    private bool TriggerAtCaret(AutomationElement focus, string expected, string? completedTail)
    {
        if (!focus.TryGetCurrentPattern(TextPattern.Pattern, out var pattern)) return false;
        var selections = ((TextPattern)pattern).GetSelection();
        if (selections.Length != 1) return false;
        var range = selections[0];
        if (range.CompareEndpoints(TextPatternRangeEndpoint.Start, range, TextPatternRangeEndpoint.End) != 0)
            return false;
        var length = completedTail?.Length ?? expected.Length;
        range.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -length);
        var actual = range.GetText(length + 1).Replace("\r\n", "\n").Replace('\r', '\n');
        var comparison = settings.IgnoreTriggerCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return actual.Length <= length && actual.EndsWith(expected, comparison) &&
            (completedTail == null || !actual.EndsWith(completedTail, comparison));
    }

    private bool IsSafe(nint target, int[]? focusId, string? pendingTrigger = null, string? completedTail = null)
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
            return ExpansionTargetPolicy.Allows(info.IsEnabled, info.IsPassword, target, AncestorRoots()) &&
                (pendingTrigger == null || TriggerAtCaret(focus, pendingTrigger, completedTail));
        }
        catch { return false; }
    }
    private async Task MoveCaretAsync(int remaining, nint target, long stamp)
    {
        // Extended VK_LEFT moves one visible character in standard Windows editors.
        while (remaining > 0)
        {
            if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target)
                throw new InvalidOperationException();
            var count = Math.Min(remaining, 64);
            var events = new Input[count * 2];
            for (var i = 0; i < count; i++)
            {
                events[2 * i] = Key(0x25, 1);
                events[2 * i + 1] = Key(0x25, 3);
            }
            if (SendInput((uint)events.Length, events, Marshal.SizeOf<Input>()) != events.Length)
                throw new InvalidOperationException();
            remaining -= count;
            if (remaining > 0) await Dispatcher.Yield(DispatcherPriority.Background);
        }
    }

    private static string ReadClipboardText()
    {
        try { return Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText); }
        catch (ExternalException) { return ""; }
    }

    private async Task PasteAsync(string text, int erase, nint target, long stamp, int moveLeft, FormatSpan[] formatting)
    {
        var alignment = Alignment.Left;
        var data = new DataObject();
        data.SetData(DataFormats.UnicodeText, text.ReplaceLineEndings("\r\n"), true);
        if (formatting.Length > 0)
        {
            GetWindowThreadProcessId(target, out var pid);
            using var destination = Process.GetProcessById((int)pid);
            var word = destination.ProcessName.Equals("WINWORD", StringComparison.OrdinalIgnoreCase);
            // End inside the last block. Word would otherwise paste an extra paragraph mark.
            if (word) alignment = RichText.LastParagraphAlignment(text, formatting);
            data.SetData(DataFormats.Html, RichText.ClipboardHtml(text, formatting, inlineEnd: word), false);
            data.SetData(DataFormats.Rtf, FormattedEditor.Rtf(text, formatting), false);
        }
        if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target) throw new InvalidOperationException();
        var oldVersion = GetClipboardSequenceNumber();
        var previous = Clipboard.GetDataObject();
        if (GetClipboardSequenceNumber() != oldVersion || GetForegroundWindow() != target) throw new InvalidOperationException();
        Clipboard.SetDataObject(data, true);
        var clipboardVersion = GetClipboardSequenceNumber();
        try
        {
            if (disposed || !settings.Enabled || sequence != stamp || GetForegroundWindow() != target ||
                GetClipboardSequenceNumber() != clipboardVersion) throw new InvalidOperationException();
            var inputs = Backspaces(erase);
            inputs.Add(Key(0x11)); inputs.Add(Key(0x56)); inputs.Add(Key(0x56, 2)); inputs.Add(Key(0x11, 2));
            if (SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>()) != inputs.Count) throw new InvalidOperationException();
            await Task.Delay(Math.Clamp(350 + text.Length / 50, 350, 1500));
            if (alignment != Alignment.Left && wordAlignment is not { IsCompleted: false })
            {
                // A busy Office process must not block clipboard restoration or later expansions.
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                var token = timeout.Token;
                wordAlignment = Task.Run(() => WordPaste.Align(target, text, alignment,
                    () => !token.IsCancellationRequested && !disposed && settings.Enabled &&
                        sequence == stamp && GetForegroundWindow() == target));
                try { await wordAlignment.WaitAsync(token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            }
            await MoveCaretAsync(moveLeft, target, stamp);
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
