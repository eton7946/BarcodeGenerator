using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using BarcodeOceanLocal.Models;

namespace BarcodeOceanLocal.Views;

public partial class PdfLayoutDialog : Window
{
    public PdfLayoutOptions ResultOptions { get; private set; }

    public PdfLayoutDialog(PdfLayoutOptions current)
    {
        InitializeComponent();
        ResultOptions = current.Clone();
        LoadToUi(ResultOptions);
    }

    private void LoadToUi(PdfLayoutOptions opt)
    {
        CmbPaperMode.SelectedIndex = (int)opt.PaperMode;
        TxtCustomW.Text = opt.CustomWidthMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtCustomH.Text = opt.CustomHeightMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtMarginTop.Text = opt.PageMarginTopMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtMarginBottom.Text = opt.PageMarginBottomMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtMarginLeft.Text = opt.PageMarginLeftMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtMarginRight.Text = opt.PageMarginRightMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtGapV.Text = opt.LabelGapVerticalMm.ToString("0.##", CultureInfo.InvariantCulture);
        TxtGapH.Text = opt.LabelGapHorizontalMm.ToString("0.##", CultureInfo.InvariantCulture);
        ChkCutLines.IsChecked = opt.AddCutLines;
        ChkCropMarks.IsChecked = opt.AddCropMarks;
        UpdateCustomPanelVisibility();
    }

    private void CmbPaperMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateCustomPanelVisibility();
    }

    private void UpdateCustomPanelVisibility()
    {
        if (CustomSizePanel == null || CmbPaperMode == null) return;
        CustomSizePanel.Visibility = CmbPaperMode.SelectedIndex == (int)PdfPaperMode.CustomSize
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        LoadToUi(new PdfLayoutOptions());
    }

    private void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        ResultOptions = new PdfLayoutOptions
        {
            PaperMode = (PdfPaperMode)Math.Clamp(CmbPaperMode.SelectedIndex, 0, 4),
            CustomWidthMm = ParseNonNeg(TxtCustomW.Text, 100, min: 20),
            CustomHeightMm = ParseNonNeg(TxtCustomH.Text, 60, min: 20),
            PageMarginTopMm = ParseNonNeg(TxtMarginTop.Text, 0),
            PageMarginBottomMm = ParseNonNeg(TxtMarginBottom.Text, 0),
            PageMarginLeftMm = ParseNonNeg(TxtMarginLeft.Text, 0),
            PageMarginRightMm = ParseNonNeg(TxtMarginRight.Text, 0),
            LabelGapVerticalMm = ParseNonNeg(TxtGapV.Text, 0),
            LabelGapHorizontalMm = ParseNonNeg(TxtGapH.Text, 0),
            AddCutLines = ChkCutLines.IsChecked == true,
            AddCropMarks = ChkCropMarks.IsChecked == true
        };
        DialogResult = true;
        Close();
    }

    private static double ParseNonNeg(string text, double fallback, double min = 0)
    {
        if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ||
            double.TryParse(text.Trim(), out v))
        {
            return Math.Max(min, v);
        }
        return fallback;
    }
}
