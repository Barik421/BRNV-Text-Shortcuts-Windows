using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Brnv.Desktop;

public static class Motion
{
    public static readonly DependencyProperty SwitchOnProperty = DependencyProperty.RegisterAttached(
        "SwitchOn", typeof(bool), typeof(Motion), new PropertyMetadata(false, SwitchChanged));
    public static void SetSwitchOn(DependencyObject target, bool value) => target.SetValue(SwitchOnProperty, value);
    public static bool GetSwitchOn(DependencyObject target) => (bool)target.GetValue(SwitchOnProperty);

    private static void SwitchChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        var element = (FrameworkElement)target;
        var on = (bool)args.NewValue;
        var animate = Enabled && element.IsLoaded && element.IsVisible;
        DoubleAnimation? Transition(double from, double to) => animate
            ? new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(165))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }
            : null;
        if (element is System.Windows.Shapes.Ellipse)
        {
            var shift = element.RenderTransform as TranslateTransform ?? new TranslateTransform();
            var from = shift.X;
            element.RenderTransform = shift;
            shift.X = on ? 18 : 0;
            shift.BeginAnimation(TranslateTransform.XProperty, Transition(from, on ? 18 : 0));
        }
        else
        {
            var from = element.Opacity;
            element.Opacity = on ? 1 : 0;
            element.BeginAnimation(UIElement.OpacityProperty, Transition(from, on ? 1 : 0));
        }
    }

    public static void Initialize()
    {
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Primitives.ButtonBase),
            System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(Click), true);
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Primitives.ButtonBase), UIElement.MouseEnterEvent, new System.Windows.Input.MouseEventHandler(Enter));
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Primitives.ButtonBase), UIElement.MouseLeaveEvent, new System.Windows.Input.MouseEventHandler(Leave));
    }
    private static void Click(object sender, RoutedEventArgs e)
    {
        if (!Enabled || sender != e.OriginalSource || sender is not System.Windows.Controls.Button element) return;
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(.8, element.IsMouseOver ? .92 : 1, TimeSpan.FromMilliseconds(140))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    private static void Enter(object sender, System.Windows.Input.MouseEventArgs e) => Fade((UIElement)sender, .92);
    private static void Leave(object sender, System.Windows.Input.MouseEventArgs e) => Fade((UIElement)sender, 1);
    private static void Fade(UIElement element, double opacity)
    {
        if (Enabled && element is System.Windows.Controls.Button) element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(120)));
    }
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    public static void Reveal(UIElement element)
    {
        if (!Enabled) return;
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.65, 1, TimeSpan.FromMilliseconds(150)));
        var transform = new TranslateTransform();
        element.RenderTransform = transform;
        transform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(4, 0, TimeSpan.FromMilliseconds(170)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
