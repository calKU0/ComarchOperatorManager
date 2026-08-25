using System.Windows;
using System.Windows.Media;

namespace ComarchOperatorManager.Views;

/// <summary>
/// Clips the content of a control to a rounded rectangle. Needed where a control
/// (a DataGrid, for instance) fills a card that has rounded corners.
/// </summary>
public static class CornerClip
{
    public static readonly DependencyProperty RadiusProperty =
        DependencyProperty.RegisterAttached(
            "Radius",
            typeof(double),
            typeof(CornerClip),
            new PropertyMetadata(0.0, OnRadiusChanged));

    public static double GetRadius(DependencyObject element) => (double)element.GetValue(RadiusProperty);

    public static void SetRadius(DependencyObject element, double value) => element.SetValue(RadiusProperty, value);

    private static void OnRadiusChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement element)
            return;

        element.SizeChanged -= Recalculate;

        if (e.NewValue is double radius && radius > 0)
        {
            element.SizeChanged += Recalculate;
            Apply(element, radius);
        }
        else
        {
            element.Clip = null;
        }
    }

    private static void Recalculate(object sender, SizeChangedEventArgs e)
    {
        var element = (FrameworkElement)sender;
        Apply(element, GetRadius(element));
    }

    private static void Apply(FrameworkElement element, double radius)
    {
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0)
            return;

        element.Clip = new RectangleGeometry(
            new Rect(0, 0, element.ActualWidth, element.ActualHeight), radius, radius);
    }
}
