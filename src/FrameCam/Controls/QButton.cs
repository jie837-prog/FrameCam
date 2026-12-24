using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FrameCam.Controls;

/// <summary>Q 弹按钮：按下缩到 0.94，松开用 ElasticEase 弹回 1.0。</summary>
public class QButton : Button
{
    private readonly ScaleTransform _scale = new(1, 1);

    public QButton()
    {
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = _scale;
        Focusable = false;
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Press();
        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        Release();
        base.OnPreviewMouseLeftButtonUp(e);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        Release();
        base.OnMouseLeave(e);
    }

    internal void Press()
    {
        var a = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(70))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    internal void Release()
    {
        var a = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = new ElasticEase { Oscillations = 3, Springiness = 6, EasingMode = EasingMode.EaseOut }
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}

/// <summary>Q 弹开关按钮。</summary>
public class QToggle : ToggleButton
{
    private readonly ScaleTransform _scale = new(1, 1);

    public QToggle()
    {
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderTransform = _scale;
        Focusable = false;
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var a = new DoubleAnimation(0.94, TimeSpan.FromMilliseconds(70))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var a = new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(420))
        {
            EasingFunction = new ElasticEase { Oscillations = 3, Springiness = 6, EasingMode = EasingMode.EaseOut }
        };
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        base.OnPreviewMouseLeftButtonUp(e);
    }
}

/// <summary>强调色圆点，用于设备状态指示。</summary>
public class StatusDot : FrameworkElement
{
    public static readonly DependencyProperty DotBrushProperty =
        DependencyProperty.Register(nameof(DotBrush), typeof(Brush), typeof(StatusDot),
            new FrameworkPropertyMetadata(Brushes.LimeGreen, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush DotBrush
    {
        get => (Brush)GetValue(DotBrushProperty);
        set => SetValue(DotBrushProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double r = Math.Min(ActualWidth, ActualHeight) / 2;
        if (r <= 0) return;
        dc.DrawEllipse(DotBrush, null, new Point(ActualWidth / 2, ActualHeight / 2), r, r);
    }
}
