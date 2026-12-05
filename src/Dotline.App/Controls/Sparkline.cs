using System.Windows;
using System.Windows.Media;

namespace Dotline.App.Controls;

public sealed class Sparkline : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(Sparkline),
        new FrameworkPropertyMetadata(Array.Empty<double>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double> Values
    {
        get => (IReadOnlyList<double>)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }

        var guidePen = new Pen(new SolidColorBrush(Color.FromRgb(36, 36, 36)), 1);
        drawingContext.DrawLine(guidePen, new Point(0, height * 0.25), new Point(width, height * 0.25));
        drawingContext.DrawLine(guidePen, new Point(0, height * 0.5), new Point(width, height * 0.5));
        drawingContext.DrawLine(guidePen, new Point(0, height * 0.75), new Point(width, height * 0.75));

        var values = Values.Where(double.IsFinite).TakeLast(600).ToArray();
        if (values.Length < 2)
        {
            return;
        }

        var minimum = values.Min();
        var maximum = values.Max();
        if (maximum - minimum < 0.5)
        {
            minimum -= 0.25;
            maximum += 0.25;
        }

        var range = maximum - minimum;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var index = 0; index < values.Length; index++)
            {
                var x = width * index / (values.Length - 1d);
                var y = height - ((values[index] - minimum) / range * (height * 0.82)) - height * 0.09;
                var point = new Point(x, y);
                if (index == 0)
                {
                    context.BeginFigure(point, isFilled: false, isClosed: false);
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        geometry.Freeze();
        var linePen = new Pen(new SolidColorBrush(Color.FromRgb(242, 242, 242)), 1.6);
        drawingContext.DrawGeometry(null, linePen, geometry);
    }
}
