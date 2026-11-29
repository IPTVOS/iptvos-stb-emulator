using System.Windows;
using System.Windows.Controls;

namespace IptvOs.StbEmulator.App;

/// <summary>
/// Gives its children the largest centred rectangle with the box screen's
/// aspect ratio; the rest of the panel stays black, like a TV with bars.
/// </summary>
internal sealed class AspectPanel : Panel
{
    public static readonly DependencyProperty AspectRatioProperty = DependencyProperty.Register(
        nameof(AspectRatio), typeof(double), typeof(AspectPanel),
        new FrameworkPropertyMetadata(16.0 / 9.0, FrameworkPropertyMetadataOptions.AffectsArrange));

    public double AspectRatio
    {
        get => (double)GetValue(AspectRatioProperty);
        set => SetValue(AspectRatioProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(availableSize);
        }

        return new Size(
            double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? 0 : availableSize.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var w = finalSize.Width;
        var h = w / AspectRatio;
        if (h > finalSize.Height)
        {
            h = finalSize.Height;
            w = h * AspectRatio;
        }

        var rect = new Rect((finalSize.Width - w) / 2, (finalSize.Height - h) / 2, w, h);
        foreach (UIElement child in InternalChildren)
        {
            child.Arrange(rect);
        }

        return finalSize;
    }
}
