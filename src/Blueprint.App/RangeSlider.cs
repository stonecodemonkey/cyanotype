using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Blueprint.App;

/// <summary>
/// The game's slider with two handles (Set request's minimum and maximum, m4-design §4.7): a track of
/// <see cref="Steps"/> steps, the part between the handles lit. Dragging a handle moves it by whole steps and
/// keeps the low one at or below the high one.
/// </summary>
public sealed class RangeSlider : Grid
{
    private readonly Canvas _canvas = new() { Height = 22 };
    private readonly Rectangle _fill = new() { Height = 6, Fill = new SolidColorBrush(Color.FromRgb(0xF0, 0xA0, 0x30)) };
    private readonly Thumb _low = MakeThumb(), _high = MakeThumb();
    private const double ThumbWidth = 12;

    public RangeSlider(int steps, int low, int high)
    {
        Steps = Math.Max(1, steps);
        Low = Math.Clamp(low, 0, Steps);
        High = Math.Clamp(high, Low, Steps);
        var track = new Rectangle { Height = 6, Fill = (Brush)Application.Current.FindResource("NormalBorderBrush") };
        _canvas.Children.Add(track);
        _canvas.Children.Add(_fill);
        for (int k = 0; k <= Steps; k++)
            _canvas.Children.Add(new Rectangle { Width = 1, Height = 4, Fill = (Brush)Application.Current.FindResource("MutedForegroundBrush"), Tag = k });
        _canvas.Children.Add(_low);
        _canvas.Children.Add(_high);
        Children.Add(_canvas);
        _low.DragDelta += (_, _) => Drag(low: true);
        _high.DragDelta += (_, _) => Drag(low: false);
        _low.DragCompleted += (_, _) => Committed?.Invoke(Low, High);
        _high.DragCompleted += (_, _) => Committed?.Invoke(Low, High);
        SizeChanged += (_, _) =>
        {
            track.Width = Math.Max(0, ActualWidth - ThumbWidth);
            Canvas.SetLeft(track, ThumbWidth / 2);
            Canvas.SetTop(track, 8);
            Place();
        };
    }

    public int Steps { get; }
    public int Low { get; private set; }
    public int High { get; private set; }

    /// <summary>While a handle moves.</summary>
    public event Action<int, int>? Moved;

    /// <summary>When a handle is let go.</summary>
    public event Action<int, int>? Committed;

    /// <summary>Moves the handles without raising events (the boxes were typed in).</summary>
    public void Set(int low, int high)
    {
        Low = Math.Clamp(low, 0, Steps);
        High = Math.Clamp(high, Low, Steps);
        Place();
    }

    private double X(int step) => ThumbWidth / 2 + step * Math.Max(0, ActualWidth - ThumbWidth) / Steps;

    private void Drag(bool low)
    {
        double x = Mouse.GetPosition(_canvas).X;
        int step = (int)Math.Round((x - ThumbWidth / 2) / Math.Max(1, ActualWidth - ThumbWidth) * Steps);
        step = Math.Clamp(step, 0, Steps);
        if (low) Low = Math.Min(step, High);
        else High = Math.Max(step, Low);
        Place();
        Moved?.Invoke(Low, High);
    }

    private void Place()
    {
        Canvas.SetLeft(_low, X(Low) - ThumbWidth / 2);
        Canvas.SetLeft(_high, X(High) - ThumbWidth / 2);
        Canvas.SetTop(_low, 2);
        Canvas.SetTop(_high, 2);
        Canvas.SetLeft(_fill, X(Low));
        Canvas.SetTop(_fill, 8);
        _fill.Width = Math.Max(0, X(High) - X(Low));
        foreach (var tick in _canvas.Children.OfType<Rectangle>().Where(r => r.Tag is int))
        {
            Canvas.SetLeft(tick, X((int)tick.Tag));
            Canvas.SetTop(tick, 16);
        }
    }

    private static Thumb MakeThumb()
    {
        var thumb = new Thumb { Width = ThumbWidth, Height = 18, Cursor = Cursors.Hand };
        var template = new ControlTemplate(typeof(Thumb));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8)));
        border.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)));
        border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(2));
        template.VisualTree = border;
        thumb.Template = template;
        return thumb;
    }
}
