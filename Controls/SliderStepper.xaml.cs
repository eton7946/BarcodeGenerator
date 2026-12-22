using System;
using System.Windows;
using System.Windows.Input;

namespace BarcodeOceanLocal.Controls;

public partial class SliderStepper : System.Windows.Controls.UserControl
{
    private bool _suppressEvents;

    public event EventHandler<int>? ValueChanged;

    public SliderStepper()
    {
        InitializeComponent();
        UpdateControls();
    }

    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(SliderStepper),
            new PropertyMetadata("參數", (d, e) => ((SliderStepper)d).LabelBlock.Text = e.NewValue?.ToString() ?? ""));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(int), typeof(SliderStepper),
            new PropertyMetadata(0, (d, _) => ((SliderStepper)d).UpdateControls()));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(int), typeof(SliderStepper),
            new PropertyMetadata(100, (d, _) => ((SliderStepper)d).UpdateControls()));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(int), typeof(SliderStepper),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValuePropertyChanged));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public int Minimum
    {
        get => (int)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public int Maximum
    {
        get => (int)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public int Value
    {
        get => (int)GetValue(ValueProperty);
        set => SetValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));
    }

    private static void OnValuePropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ctrl = (SliderStepper)d;
        ctrl.UpdateControls();
        if (!ctrl._suppressEvents)
        {
            ctrl.ValueChanged?.Invoke(ctrl, (int)e.NewValue);
        }
    }

    public void SetValueSilently(int val)
    {
        _suppressEvents = true;
        Value = Math.Clamp(val, Minimum, Maximum);
        UpdateControls();
        _suppressEvents = false;
    }

    private void UpdateControls()
    {
        if (InnerSlider == null || ValueBox == null) return;
        bool prev = _suppressEvents;
        _suppressEvents = true;
        InnerSlider.Minimum = Minimum;
        InnerSlider.Maximum = Maximum;
        int clamped = Math.Clamp(Value, Minimum, Maximum);
        InnerSlider.Value = clamped;
        ValueBox.Text = clamped.ToString();
        _suppressEvents = prev;
    }

    private void InnerSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressEvents) return;
        int newVal = (int)Math.Round(e.NewValue);
        if (newVal != Value)
        {
            Value = newVal;
        }
        else if (ValueBox != null)
        {
            ValueBox.Text = newVal.ToString();
        }
    }

    private void BtnMinus_Click(object sender, RoutedEventArgs e)
    {
        if (Value > Minimum) Value--;
    }

    private void BtnPlus_Click(object sender, RoutedEventArgs e)
    {
        if (Value < Maximum) Value++;
    }

    private void ValueBox_LostFocus(object sender, RoutedEventArgs e) => CommitTextValue();

    private void ValueBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitTextValue();
            e.Handled = true;
        }
    }

    private void CommitTextValue()
    {
        if (int.TryParse(ValueBox.Text.Trim(), out int parsed))
        {
            Value = Math.Clamp(parsed, Minimum, Maximum);
        }
        UpdateControls();
    }
}
