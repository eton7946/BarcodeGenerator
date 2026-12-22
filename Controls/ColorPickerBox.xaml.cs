using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BarcodeOceanLocal.Models;
using WinForms = System.Windows.Forms;

namespace BarcodeOceanLocal.Controls;

public partial class ColorPickerBox : System.Windows.Controls.UserControl
{
    private bool _suppress;

    public event EventHandler<string>? ColorChanged;

    public ColorPickerBox()
    {
        InitializeComponent();
        BuildPresetSwatches();
        UpdateVisual("#000000");
    }

    public static readonly DependencyProperty ColorHexProperty =
        DependencyProperty.Register(nameof(ColorHex), typeof(string), typeof(ColorPickerBox),
            new FrameworkPropertyMetadata("#000000", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnColorHexChanged));

    public string ColorHex
    {
        get => (string)GetValue(ColorHexProperty);
        set => SetValue(ColorHexProperty, NormalizeHex(value));
    }

    private static void OnColorHexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var box = (ColorPickerBox)d;
        string hex = NormalizeHex(e.NewValue as string);
        box.UpdateVisual(hex);
        if (!box._suppress)
        {
            box.ColorChanged?.Invoke(box, hex);
        }
    }

    public void SetColorSilently(string hex)
    {
        _suppress = true;
        ColorHex = NormalizeHex(hex);
        UpdateVisual(ColorHex);
        _suppress = false;
    }

    private void BuildPresetSwatches()
    {
        SwatchGrid.Children.Clear();
        foreach (string hex in BarcodeCatalog.PresetColors)
        {
            var btn = new System.Windows.Controls.Button
            {
                Width = 26,
                Height = 26,
                Margin = new Thickness(3),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = hex,
                Tag = hex,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(203, 213, 225)),
                Background = TryParseBrush(hex)
            };
            btn.Click += (_, _) =>
            {
                ColorHex = hex;
                PalettePopup.IsOpen = false;
            };
            SwatchGrid.Children.Add(btn);
        }
    }

    private void TriggerButton_Click(object sender, RoutedEventArgs e)
    {
        HexInput.Text = ColorHex;
        PalettePopup.IsOpen = !PalettePopup.IsOpen;
    }

    private void HexInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyHexText();
            PalettePopup.IsOpen = false;
            e.Handled = true;
        }
    }

    private void HexInput_LostFocus(object sender, RoutedEventArgs e) => ApplyHexText();

    private void ApplyHexText()
    {
        string raw = HexInput.Text.Trim();
        if (IsValidHex(raw))
        {
            ColorHex = NormalizeHex(raw);
        }
        else
        {
            HexInput.Text = ColorHex;
        }
    }

    private void BtnCustomDialog_Click(object sender, RoutedEventArgs e)
    {
        PalettePopup.IsOpen = false;
        System.Windows.Media.Color curr = ParseMediaColor(ColorHex);
        using var dlg = new WinForms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(curr.R, curr.G, curr.B)
        };
        if (dlg.ShowDialog() == WinForms.DialogResult.OK)
        {
            ColorHex = $"#{dlg.Color.R:X2}{dlg.Color.G:X2}{dlg.Color.B:X2}";
        }
    }

    private void UpdateVisual(string hex)
    {
        if (SwatchPreview == null || HexLabel == null) return;
        SwatchPreview.Background = TryParseBrush(hex);
        HexLabel.Text = hex;
        if (HexInput != null) HexInput.Text = hex;
    }

    private static bool IsValidHex(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        string clean = s.Trim().TrimStart('#');
        if (clean.Length is not (6 or 3)) return false;
        foreach (char c in clean)
        {
            if (!Uri.IsHexDigit(c)) return false;
        }
        return true;
    }

    private static string NormalizeHex(string? s)
    {
        if (!IsValidHex(s)) return "#000000";
        string clean = s!.Trim().TrimStart('#').ToUpperInvariant();
        if (clean.Length == 3)
            clean = $"{clean[0]}{clean[0]}{clean[1]}{clean[1]}{clean[2]}{clean[2]}";
        return "#" + clean;
    }

    private static System.Windows.Media.Color ParseMediaColor(string hex)
    {
        try
        {
            return (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(NormalizeHex(hex));
        }
        catch
        {
            return Colors.Black;
        }
    }

    private static SolidColorBrush TryParseBrush(string hex)
    {
        return new SolidColorBrush(ParseMediaColor(hex));
    }
}
