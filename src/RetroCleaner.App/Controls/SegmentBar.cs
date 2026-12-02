using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace RetroCleaner.App.Controls;

/// <summary>
/// Barra de progresso segmentada (visual retro). Determinada por <see cref="Value"/>
/// ou animada quando <see cref="IsIndeterminate"/> está ativo.
/// </summary>
public sealed class SegmentBar : FrameworkElement
{
    private readonly DispatcherTimer _timer;
    private int _offset;

    public SegmentBar()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(70)
        };
        _timer.Tick += (_, _) =>
        {
            _offset = (_offset + 1) % Math.Max(1, Segments);
            InvalidateVisual();
        };
    }

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(SegmentBar),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(
        nameof(Segments), typeof(int), typeof(SegmentBar),
        new FrameworkPropertyMetadata(32, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush), typeof(Brush), typeof(SegmentBar),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(SegmentBar),
        new FrameworkPropertyMetadata(Brushes.DimGray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsIndeterminateProperty = DependencyProperty.Register(
        nameof(IsIndeterminate), typeof(bool), typeof(SegmentBar),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender, OnIndeterminateChanged));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public int Segments
    {
        get => (int)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public Brush FillBrush
    {
        get => (Brush)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public bool IsIndeterminate
    {
        get => (bool)GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    private static void OnIndeterminateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var bar = (SegmentBar)d;
        if (e.NewValue is true)
            bar._timer.Start();
        else
            bar._timer.Stop();

        bar.InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double width = ActualWidth;
        double height = ActualHeight;
        if (width <= 0 || height <= 0)
            return;

        int count = Math.Max(1, Segments);
        const double gap = 2.0;
        double segmentWidth = Math.Max(1.0, (width - gap * (count - 1)) / count);
        int filled = (int)Math.Round(Math.Clamp(Value, 0.0, 1.0) * count);

        for (int i = 0; i < count; i++)
        {
            bool on;
            if (IsIndeterminate)
            {
                int head = _offset % count;
                int span = Math.Max(1, count / 4);
                int distance = (i - head + count) % count;
                on = distance < span;
            }
            else
            {
                on = i < filled;
            }

            var brush = on ? FillBrush : TrackBrush;
            if (brush is null)
                continue;

            dc.DrawRectangle(brush, null,
                new Rect(i * (segmentWidth + gap), 0, segmentWidth, height));
        }
    }
}
