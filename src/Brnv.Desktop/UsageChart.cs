using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brnv.Core;

namespace Brnv.Desktop;

// Native WPF chart: real local totals, visible zero baseline, keyboard-focusable buckets.
public sealed class UsageChart : Grid
{
    public UsageChart(IReadOnlyList<UsageBucket> points, bool monthly)
    {
        Height = 250;
        Margin = new Thickness(0, 18, 0, 0);
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        ColumnDefinitions.Add(new ColumnDefinition());
        var maximum = Math.Max(4, Math.Ceiling(points.Max(x => x.Count) / 4.0) * 4);
        const double plotHeight = 192;
        var axis = new Canvas { Height = plotHeight, VerticalAlignment = VerticalAlignment.Top };
        Children.Add(axis);
        var plot = new Grid { Height = plotHeight, VerticalAlignment = VerticalAlignment.Top };
        SetColumn(plot, 1); Children.Add(plot);
        for (var i = 0; i <= 4; i++)
        {
            var label = new TextBlock { Text = (maximum * (4 - i) / 4).ToString("N0"), FontSize = 11 };
            label.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush");
            Canvas.SetTop(label, i * plotHeight / 4 - 7); axis.Children.Add(label);
            var line = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, i * plotHeight / 4, 0, 0) };
            line.SetResourceReference(Border.BackgroundProperty, "BorderBrush"); plot.Children.Add(line);
        }
        var columns = new UniformGrid { Columns = points.Count };
        SetColumn(columns, 1); Children.Add(columns);
        foreach (var (point, index) in points.Select((point, index) => (point, index)))
        {
            var bucket = new Grid { Background = Brushes.Transparent, Margin = new Thickness(points.Count > 12 ? 2 : 5, 0, points.Count > 12 ? 2 : 5, 0), Focusable = true };
            bucket.RowDefinitions.Add(new RowDefinition { Height = new GridLength(plotHeight) });
            bucket.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var date = point.Start.ToString(monthly ? "MMM yyyy" : "dd MMM", CultureInfo.CurrentCulture);
            var tooltip = date + " · " + point.Count.ToString("N0") + " " + Localization.Current["ExpansionsUnit"];
            bucket.ToolTip = tooltip;
            System.Windows.Automation.AutomationProperties.SetName(bucket, tooltip);
            var bar = new Border { Height = Math.Max(2, plotHeight * point.Count / maximum), CornerRadius = new CornerRadius(5, 5, 0, 0), VerticalAlignment = VerticalAlignment.Bottom, MaxWidth = 48 };
            bar.SetResourceReference(Border.BackgroundProperty, point.Count == 0 ? "BorderBrush" : "AccentBrush");
            bucket.Children.Add(bar);
            var showLabel = points.Count <= 12 || index % 5 == 0 || index == points.Count - 1;
            var caption = new TextBlock { Text = showLabel ? point.Start.ToString(monthly ? "MMM" : "dd.MM", CultureInfo.CurrentCulture) : "", FontSize = 10, Width = 48, TextAlignment = TextAlignment.Center };
            caption.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryBrush");
            var captionHost = new Canvas { Height = 32, Margin = new Thickness(0, 12, 0, 0), IsHitTestVisible = false };
            captionHost.Children.Add(caption); captionHost.SizeChanged += (_, _) => Canvas.SetLeft(caption, (captionHost.ActualWidth - caption.Width) / 2);
            SetRow(captionHost, 1); bucket.Children.Add(captionHost); columns.Children.Add(bucket);
            bucket.MouseEnter += (_, _) => bar.Opacity = 0.7;
            bucket.MouseLeave += (_, _) => bar.Opacity = 1;
            bucket.GotKeyboardFocus += (_, _) => { bar.Opacity = 0.7; ToolTipService.SetIsEnabled(bucket, true); };
            bucket.LostKeyboardFocus += (_, _) => bar.Opacity = 1;
            if (point.Count > 0 && Motion.Enabled)
                bar.BeginAnimation(HeightProperty, new DoubleAnimation(0, bar.Height, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
    }
}
