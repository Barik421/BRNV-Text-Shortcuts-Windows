using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Brnv.Desktop;

// Keep native notification-area dismissal and keyboard behavior while drawing
// the same semantic palette as the WPF interface.
internal sealed class TrayMenu : ContextMenuStrip
{
    private readonly List<Image> images = [];
    public TrayMenu()
    {
        BackColor = Palette("SurfaceBrush");
        ForeColor = Palette("TextBrush");
        Font = new Font("Segoe UI", 10);
        Padding = new Padding(6);
        ShowImageMargin = true;
        ImageScalingSize = new Size(24, 24);
        Renderer = new MenuRenderer();
    }
    public void AddAction(string label, string glyph, Action action)
    {
        var bitmap = new Bitmap(24, 24);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var font = new Font("Segoe MDL2 Assets", 12))
        using (var brush = new SolidBrush(ForeColor))
        {
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            graphics.DrawString(glyph, font, brush, new PointF(1, 2));
        }
        images.Add(bitmap);
        var item = new ToolStripMenuItem(label, bitmap) { Padding = new Padding(10, 7, 12, 7), ImageScaling = ToolStripItemImageScaling.None };
        item.Click += (_, _) => action(); Items.Add(item);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { foreach (var image in images) image.Dispose(); images.Clear(); Font.Dispose(); }
        base.Dispose(disposing);
    }
    private static Color Palette(string key)
    {
        var color = ((System.Windows.Media.SolidColorBrush)System.Windows.Application.Current.Resources[key]).Color;
        return Color.FromArgb(color.R, color.G, color.B);
    }
    private sealed class MenuRenderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(Palette("SurfaceBrush"));
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var brush = new SolidBrush(Palette("MutedBrush"));
            using var path = new GraphicsPath();
            var r = new Rectangle(1, 1, e.Item.Width - 2, e.Item.Height - 2);
            const int d = 12;
            path.AddArc(r.Left, r.Top, d, d, 180, 90); path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); path.CloseFigure();
            e.Graphics.FillPath(brush, path);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Palette("BorderBrush"));
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(Palette("BorderBrush"));
            e.Graphics.DrawLine(pen, 10, e.Item.Height / 2, e.Item.Width - 10, e.Item.Height / 2);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        { e.TextColor = e.ToolStrip?.ForeColor ?? Palette("TextBrush"); base.OnRenderItemText(e); }
    }
}
