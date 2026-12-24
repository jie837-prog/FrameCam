using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using FrameCam.Services;

namespace FrameCam.Controls;

/// <summary>参数弹出面板：滑块 + 大数值 + 自动开关。硬件不支持时明确标「软件模拟」。</summary>
public sealed class ParamFlyout : Popup
{
    private readonly TextBlock _valueText = new();
    private readonly TextBlock _hintText = new();
    private readonly Slider _slider = new();
    private readonly QToggle _autoToggle = new();
    private readonly TextBlock _autoText = new();

    private bool _suppress;
    private Func<double, string> _format = v => v.ToString("0.0");

    public event Action<double>? ValueChanged;
    public event Action<bool>? AutoChanged;

    public string Key { get; }
    public double Value => _slider.Value;
    public bool IsAuto { get; private set; }

    public ParamFlyout(string title, string key, Func<double, string> format)
    {
        Key = key;
        _format = format;

        AllowsTransparency = true;
        StaysOpen = false;
        Placement = PlacementMode.Bottom;
        PopupAnimation = PopupAnimation.Fade;

        var root = new Border
        {
            Width = 236,
            CornerRadius = new CornerRadius(16),
            Background = (Brush)Application.Current.FindResource("PanelAltBrush"),
            BorderBrush = (Brush)Application.Current.FindResource("LineBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(15, 13, 15, 13),
            Margin = new Thickness(0, 8, 0, 0),
            Effect = new DropShadowEffect
            {
                BlurRadius = 24,
                ShadowDepth = 5,
                Opacity = 0.4,
                Color = Colors.Black,
            },
        };

        var stack = new StackPanel();

        var head = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 9) };
        var titleText = new TextBlock
        {
            Text = title,
            FontSize = 12,
            Foreground = (Brush)Application.Current.FindResource("DimBrush"),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(titleText, Dock.Left);
        head.Children.Add(titleText);

        _autoToggle.Style = (Style)Application.Current.FindResource("ChipToggle");
        _autoToggle.Width = 30;
        _autoToggle.Height = 22;
        _autoToggle.HorizontalAlignment = HorizontalAlignment.Right;
        _autoText.Text = "A";
        _autoText.FontSize = 11;
        _autoText.FontWeight = FontWeights.SemiBold;
        _autoText.Foreground = (Brush)Application.Current.FindResource("TextBrush");
        _autoText.FontFamily = new FontFamily("Microsoft YaHei UI");
        _autoToggle.Content = _autoText;
        _autoToggle.Checked += (_, _) => { if (!_suppress) { IsAuto = true; Apply(); } };
        _autoToggle.Unchecked += (_, _) => { if (!_suppress) { IsAuto = false; Apply(); } };
        head.Children.Add(_autoToggle);
        stack.Children.Add(head);

        _valueText.FontSize = 23;
        _valueText.FontWeight = FontWeights.SemiBold;
        _valueText.Foreground = (Brush)Application.Current.FindResource("TextBrush");
        _valueText.FontFamily = new FontFamily("Segoe UI Variable Display, Microsoft YaHei UI");
        _valueText.Margin = new Thickness(0, 0, 0, 2);
        stack.Children.Add(_valueText);

        _hintText.FontSize = 10.5;
        _hintText.Foreground = (Brush)Application.Current.FindResource("DimBrush");
        _hintText.FontFamily = new FontFamily("Microsoft YaHei UI");
        _hintText.Margin = new Thickness(0, 0, 0, 8);
        stack.Children.Add(_hintText);

        _slider.Margin = new Thickness(0, 0, 0, 4);
        _slider.IsMoveToPointEnabled = true;
        _slider.ValueChanged += (_, _) =>
        {
            if (_suppress) return;
            _valueText.Text = _format(_slider.Value);
            if (!IsAuto) ValueChanged?.Invoke(_slider.Value);
        };
        stack.Children.Add(_slider);

        root.Child = stack;
        Child = root;
    }

    private void Apply()
    {
        _autoText.Foreground = IsAuto
            ? (Brush)Application.Current.FindResource("AccentBrush")
            : (Brush)Application.Current.FindResource("TextBrush");
        _slider.IsEnabled = !IsAuto;
        _valueText.Text = IsAuto ? "自动" : _format(_slider.Value);
        AutoChanged?.Invoke(IsAuto);
    }

    public void Configure(Knob knob)
    {
        _suppress = true;

        if (knob.Supported || knob.SoftwareSimulated)
        {
            _slider.Minimum = knob.Min;
            _slider.Maximum = knob.Max;
            _slider.SmallChange = knob.Step <= 0 ? 1 : knob.Step;
            _slider.LargeChange = Math.Max(knob.Step, (knob.Max - knob.Min) / 10);
            _slider.TickFrequency = Math.Max(knob.Step, (knob.Max - knob.Min) / 20);
            _slider.IsEnabled = true;
            _slider.Value = Math.Clamp(knob.Current, knob.Min, knob.Max);

            _autoToggle.IsEnabled = knob.AutoSupported;
            _autoToggle.Visibility = knob.AutoSupported ? Visibility.Visible : Visibility.Collapsed;

            IsAuto = knob.IsAuto && knob.AutoSupported;

            if (knob.SoftwareSimulated && !knob.Supported)
            {
                _hintText.Text = "软件模拟（本机硬件不支持）";
                _hintText.Foreground = (Brush)Application.Current.FindResource("AccentBrush");
            }
            else
            {
                _hintText.Text = "硬件直控（UVC）";
                _hintText.Foreground = (Brush)Application.Current.FindResource("DimBrush");
            }
        }
        else
        {
            _slider.Minimum = 0;
            _slider.Maximum = 100;
            _slider.SmallChange = 1;
            _slider.LargeChange = 10;
            _slider.Value = 50;
            _slider.IsEnabled = false;
            _autoToggle.Visibility = Visibility.Collapsed;
            IsAuto = false;
            _hintText.Text = "此设备不支持该参数";
            _hintText.Foreground = (Brush)Application.Current.FindResource("DimBrush");
        }

        _suppress = false;
        Apply();
    }

    public void SetValueSilent(double value)
    {
        _suppress = true;
        _slider.Value = Math.Clamp(value, _slider.Minimum, _slider.Maximum);
        _valueText.Text = IsAuto ? "自动" : _format(_slider.Value);
        _suppress = false;
    }

    public void SetAutoSilent(bool auto)
    {
        _suppress = true;
        IsAuto = auto;
        _autoToggle.IsChecked = auto;
        _valueText.Text = auto ? "自动" : _format(_slider.Value);
        _slider.IsEnabled = !auto && _slider.IsEnabled;
        _autoText.Foreground = auto
            ? (Brush)Application.Current.FindResource("AccentBrush")
            : (Brush)Application.Current.FindResource("TextBrush");
        _suppress = false;
    }
}
