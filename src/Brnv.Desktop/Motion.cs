using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Brnv.Desktop;

public static class Motion
{
    public static void Initialize()
    {
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Primitives.ButtonBase), UIElement.MouseEnterEvent, new System.Windows.Input.MouseEventHandler(Enter));
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.Primitives.ButtonBase), UIElement.MouseLeaveEvent, new System.Windows.Input.MouseEventHandler(Leave));
    }
    private static void Enter(object sender, System.Windows.Input.MouseEventArgs e) => Fade((UIElement)sender, .85);
    private static void Leave(object sender, System.Windows.Input.MouseEventArgs e) => Fade((UIElement)sender, 1);
    private static void Fade(UIElement element, double opacity)
    {
        if (Enabled) element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(opacity, TimeSpan.FromMilliseconds(140)));
    }
    public static bool Enabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;
    public static void Reveal(UIElement element)
    {
        if (!Enabled) return;
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
        var transform = new TranslateTransform();
        element.RenderTransform = transform;
        transform.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(7, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
}
