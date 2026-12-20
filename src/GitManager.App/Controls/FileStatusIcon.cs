using System.Windows;
using System.Windows.Media;

namespace GitManager.App.Controls;

public sealed class FileStatusIcon : FrameworkElement
{
    public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(nameof(Status), typeof(char), typeof(FileStatusIcon),
        new FrameworkPropertyMetadata('M', FrameworkPropertyMetadataOptions.AffectsRender));
    public char Status { get => (char)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }
    private static readonly Brush Added = CreateBrush("#15803D");
    private static readonly Brush AddedBg = CreateBrush("#ECFDF5");
    private static readonly Brush Modified = CreateBrush("#B45309");
    private static readonly Brush ModifiedBg = CreateBrush("#FFFBEB");
    private static readonly Brush Removed = CreateBrush("#CF222E");
    private static readonly Brush RemovedBg = CreateBrush("#FEF2F2");
    private static Brush CreateBrush(string value)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(value)!;
        brush.Freeze();
        return brush;
    }
    protected override void OnRender(DrawingContext dc)
    {
        var (color, fill) = Status is 'A' or 'C' ? (Added, AddedBg) : Status is 'D' or 'U' ? (Removed, RemovedBg) : (Modified, ModifiedBg);
        var x = (ActualWidth - 13) / 2;
        var y = (ActualHeight - 13) / 2;
        dc.DrawRoundedRectangle(fill, new Pen(color, 1), new Rect(x + .5, y + .5, 12, 12), 3, 3);
        var center = new Point(x + 6.5, y + 6.5);
        var pen = new Pen(color, 1.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        if (Status is 'A' or 'C')
        {
            dc.DrawLine(pen, new Point(center.X - 3, center.Y), new Point(center.X + 3, center.Y));
            dc.DrawLine(pen, new Point(center.X, center.Y - 3), new Point(center.X, center.Y + 3));
        }
        else if (Status == 'D') dc.DrawLine(pen, new Point(center.X - 3, center.Y), new Point(center.X + 3, center.Y));
        else if (Status == 'U')
        {
            dc.DrawLine(pen, new Point(center.X, center.Y - 3), new Point(center.X, center.Y + .2));
            dc.DrawEllipse(color, null, new Point(center.X, center.Y + 2.8), .95, .95);
        }
        else dc.DrawEllipse(color, null, center, 1.75, 1.75);
    }
}
