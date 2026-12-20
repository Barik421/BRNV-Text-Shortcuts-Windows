using System.Runtime.InteropServices;
using Brnv.Core;

namespace Brnv.Desktop;

internal static class WordPaste
{
    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        public int Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(nint hwnd, uint objectId, ref Guid iid,
        [MarshalAs(UnmanagedType.IDispatch)] out object window);

    // Use the focused Word pane only. Never edit a global ActiveDocument or delete a line.
    internal static void Align(nint target, string text, Alignment alignment, Func<bool> current)
    {
        object? window = null, selection = null, range = null, format = null;
        try
        {
            var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
            if (!current() || !GetGUIThreadInfo(0, ref info) || info.Active != target || info.Focus == 0) return;
            var dispatch = new Guid("00020400-0000-0000-C000-000000000046");
            const uint nativeObjectModel = 0xfffffff0;
            if (AccessibleObjectFromWindow(info.Focus, nativeObjectModel, ref dispatch, out window) != 0) return;
            selection = ((dynamic)window).Selection;
            range = ((dynamic)selection).Range;
            dynamic pasted = range;
            int end = pasted.End;
            if (end != pasted.Start) return;
            // Word character offsets can differ from UTF-16. Compare a bounded suffix.
            var tail = text[(Math.Max(text.LastIndexOf('\n') + 1, text.Length - 64))..];
            if (tail.Length == 0) return;
            pasted.Start = Math.Max(0, end - tail.Length);
            if (pasted.Text is not string actual || !actual.EndsWith(tail, StringComparison.Ordinal)) return;
            format = pasted.ParagraphFormat;
            if (current()) ((dynamic)format).Alignment = alignment == Alignment.Right ? 2 : 1;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Word can reject automation while busy. Keep the successful inline paste.
        }
        finally
        {
            foreach (var obj in new[] {format, range, selection, window})
                if (obj != null && Marshal.IsComObject(obj)) Marshal.ReleaseComObject(obj);
        }
    }
}
