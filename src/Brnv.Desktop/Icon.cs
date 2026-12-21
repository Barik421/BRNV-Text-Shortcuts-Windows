using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Brnv.Desktop;

// One 24-unit coordinate system for WPF and notification-menu icons.
// No dependency on installed symbol fonts or font baseline metrics.
public sealed class Icon : Control
{
    private static readonly IReadOnlyDictionary<string, Geometry> Shapes = new Dictionary<string, string>
    {
        ["Bold"] = "M6,4 H13 A4,4 0 0 1 13,12 H6 M13,12 H14 A4,4 0 0 1 14,20 H6 V4",
        ["Italic"] = "M10,4 H19 M5,20 H14 M15,4 L9,20",
        ["Underline"] = "M6,4 V10 A6,6 0 0 0 18,10 V4 M5,20 H19",
        ["Highlight"] = "M4,16 L7,13 6,12 15,3 21,9 12,18 11,17 8,20 H3 L6,17 M8,10 L14,16 M13,21 H21",
        ["AlignLeft"] = "M3,5 H21 M3,10 H15 M3,15 H21 M3,20 H15",
        ["AlignCenter"] = "M3,5 H21 M6,10 H18 M3,15 H21 M6,20 H18",
        ["AlignRight"] = "M3,5 H21 M9,10 H21 M3,15 H21 M9,20 H21",
        ["ClearFormat"] = "M3,5 H18 M11,5 L6,19 M3,19 H9 M14,14 L20,20 M20,14 L14,20",
        ["Library"] = "M4,3 L20,3 20,21 4,21 Z M8,7 L16,7 M8,12 L16,12 M8,17 L13,17",
        ["Folder"] = "M3,7 L3,20 21,20 21,7 12,7 9,4 3,4 Z",
        ["Pin"] = "M8,3 L16,3 M9,3 L9,10 5,15 19,15 15,10 15,3 M12,15 L12,22",
        ["Import"] = "M12,3 L12,15 M7,10 L12,15 17,10 M4,15 L4,21 20,21 20,15",
        ["Export"] = "M12,16 L12,4 M7,9 L12,4 17,9 M4,15 L4,21 20,21 20,15",
        ["Star"] = "M12,3 L14.8,8.7 21,9.6 16.5,14 17.6,20.2 12,17.3 6.4,20.2 7.5,14 3,9.6 9.2,8.7 Z",
        ["Clock"] = "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M12,7 L12,12 16,14",
        ["Chart"] = "M4,3 L4,21 22,21 M9,16 L9,11 M14,16 L14,6 M19,16 L19,9",
        ["Settings"] = "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18 M8,3 L8,9 M16,9 L16,15 M10,15 L10,21",
        ["Question"] = "M8,9 C8,4 16,4 16,9 C16,12 12,12 12,14.5 M12,18 L12,18.3",
        ["Plus"] = "M12,4 L12,20 M4,12 L20,12",
        ["Search"] = "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 M15,15 L21,21",
        ["Mail"] = "M3,5 H21 V19 H3 Z M3,6 L12,13 21,6",
        ["Camera"] = "M3,7 L7,7 9,4 15,4 17,7 21,7 21,20 3,20 Z M16,13 A4,4 0 1 1 8,13 A4,4 0 1 1 16,13",
        ["Edit"] = "M4,16 L4,20 8,20 20,8 16,4 Z M13,7 L17,11",
        ["Copy"] = "M8,8 L20,8 20,21 8,21 Z M16,8 L16,3 3,3 3,16 8,16",
        ["Delete"] = "M3,6 L21,6 M9,6 L9,3 15,3 15,6 M6,6 L7,21 17,21 18,6 M10,10 L10,17 M14,10 L14,17",
        ["Power"] = "M12,3 L12,12 M7,6 A8,8 0 1 0 17,6",
        ["Sun"] = "M16,12 A4,4 0 1 1 8,12 A4,4 0 1 1 16,12 M12,2 L12,4 M12,20 L12,22 M2,12 L4,12 M20,12 L22,12 M5,5 L6.5,6.5 M17.5,17.5 L19,19 M5,19 L6.5,17.5 M17.5,6.5 L19,5",
        ["Moon"] = "M20,15 A9,9 0 1 1 9,4 A8,8 0 0 0 20,15 Z",
        ["Monitor"] = "M3,4 L21,4 21,17 3,17 Z M8,21 L16,21 M12,17 L12,21",
        ["Profile"] = "M16,7 A4,4 0 1 1 8,7 A4,4 0 1 1 16,7 M4,21 C4,12 20,12 20,21",
        ["Globe"] = "M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M3,12 L21,12 M12,3 C6,8 6,16 12,21 C18,16 18,8 12,3",
        ["Pause"] = "M8,4 L8,20 M16,4 L16,20",
        ["Play"] = "M7,4 L20,12 7,20 Z",
        ["Close"] = "M5,5 L19,19 M5,19 L19,5",
        ["More"] = "M5,12 L5.1,12 M12,12 L12.1,12 M19,12 L19.1,12",
        ["Check"] = "M4,12 L9,17 20,6",
        ["Back"] = "M20,12 H4 M11,5 L4,12 11,19",
        ["Restore"] = "M9,4 L3,10 9,16 M3,10 H15 A5,5 0 0 1 15,20 H11",
        ["Keyboard"] = "M2,5 H22 V19 H2 Z M6,9 H7 M11,9 H12 M16,9 H17 M6,12 H7 M11,12 H12 M16,12 H17 M8,15.5 H16",
        ["Language"] = "M2,5 H14 M8,2 V5 M12,5 Q11,13 3,17 M5,8 Q7,12 11,14 M12,21 L17,9 22,21 M14,17 H20",
        ["Refresh"] = "M20,10 A8,8 0 1 0 19,16 M20,4 V10 H14",
        ["Logout"] = "M10,4 H4 V20 H10 M10,12 H21 M16,7 L21,12 16,17",
        ["Chevron"] = "M5,9 L12,16 19,9",
        ["Shield"] = "M12,3 L20,6 20,12 Q20,18 12,22 Q4,18 4,12 L4,6 Z M8,12 L11,15 16,9",
        ["Text"] = "M4,4 L20,4 M12,4 L12,20 M8,20 L16,20",
        ["Appearance"] = "M12,3 A9,9 0 1 0 21,12 A9,9 0 0 0 12,3 Z M12,3 L12,21"
    }.ToDictionary(x => x.Key, x => { var geometry = Geometry.Parse(x.Value); geometry.Freeze(); return geometry; });

    public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(Icon), new FrameworkPropertyMetadata("Library", FrameworkPropertyMetadataOptions.AffectsRender));
    public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(nameof(Filled), typeof(bool), typeof(Icon), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool Filled { get => (bool)GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
    static Icon()
    {
        WidthProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(18.0));
        HeightProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(18.0));
        FocusableProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(false));
        IsHitTestVisibleProperty.OverrideMetadata(typeof(Icon), new FrameworkPropertyMetadata(false));
    }
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        Draw(dc, Kind, Foreground, ActualWidth, ActualHeight, Filled);
    }
    private static void Draw(DrawingContext dc, string kind, Brush brush, double width, double height, bool filled = false)
    {
        var scale = Math.Min(width, height) / 24;
        dc.PushTransform(new TranslateTransform((width - scale * 24) / 2, (height - scale * 24) / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        var pen = new Pen(brush, kind == "Bold" ? 3 : 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(filled ? brush : null, pen, Shapes[kind]);
        dc.Pop(); dc.Pop();
    }
    public static Icon Create(string kind, double size = 18) => new() { Kind = kind, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    public static System.Drawing.Bitmap Bitmap(string kind, System.Drawing.Color color)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) Draw(dc, kind, new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B)), 64, 64);
        var target = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32); target.Render(visual);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(target));
        using var stream = new MemoryStream(); encoder.Save(stream); stream.Position = 0;
        using var image = new System.Drawing.Bitmap(stream); return new System.Drawing.Bitmap(image);
    }
}
