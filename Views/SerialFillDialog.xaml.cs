using System;
using System.Collections.Generic;
using System.Windows;
using BarcodeOceanLocal.Models;
using BarcodeOceanLocal.Services;

namespace BarcodeOceanLocal.Views;

public partial class SerialFillDialog : Window
{
    private SerialNumberRecord? _lastRecord;

    public List<string> GeneratedItems { get; private set; } = [];
    public bool AppendToExisting => ChkAppend.IsChecked == true;

    public SerialFillDialog()
    {
        InitializeComponent();
        LoadHistory();
        UpdatePreview();
    }

    private void LoadHistory()
    {
        _lastRecord = SerialGeneratorService.LoadLastRecord();
        if (_lastRecord != null)
        {
            HistoryBanner.Visibility = Visibility.Visible;
            string suf = string.IsNullOrEmpty(_lastRecord.Suffix) ? "" : $" | 字尾: {_lastRecord.Suffix}";
            HistoryText.Text = $"上次記錄：{_lastRecord.StartText}{suf}（{_lastRecord.Count} 筆）";
        }
    }

    private void BtnApplyHistory_Click(object sender, RoutedEventArgs e)
    {
        if (_lastRecord == null) return;
        TxtStart.Text = _lastRecord.StartText;
        TxtSuffix.Text = _lastRecord.Suffix;
        TxtCount.Text = _lastRecord.Count.ToString();
        UpdatePreview();
    }

    private void QuickCount_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Content != null)
        {
            TxtCount.Text = btn.Content.ToString();
        }
    }

    private void Input_Changed(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        if (PreviewText == null || TxtStart == null || TxtSuffix == null || TxtCount == null) return;

        string start = TxtStart.Text.Trim();
        if (string.IsNullOrEmpty(start))
        {
            PreviewText.Text = "請輸入起始字元（例如：SN000000001）";
            return;
        }
        if (!int.TryParse(TxtCount.Text.Trim(), out int count) || count < 1 || count > 2000)
        {
            PreviewText.Text = "數量需為 1 ~ 2000 的整數";
            return;
        }

        try
        {
            string suffix = TxtSuffix.Text.Trim();
            // 僅計算首尾預覽，不寫入歷史檔案
            int digitStart = start.Length;
            while (digitStart > 0 && char.IsAsciiDigit(start[digitStart - 1])) digitStart--;

            string prefix = digitStart < start.Length ? start[..digitStart] : start;
            int pad = digitStart < start.Length ? start.Length - digitStart : 1;
            var n0 = digitStart < start.Length ? System.Numerics.BigInteger.Parse(start[digitStart..]) : System.Numerics.BigInteger.One;

            string first = $"{prefix}{n0.ToString().PadLeft(pad, '0')}{suffix}";
            if (count == 1)
            {
                PreviewText.Text = first;
            }
            else
            {
                string second = $"{prefix}{(n0 + 1).ToString().PadLeft(pad, '0')}{suffix}";
                string last = $"{prefix}{(n0 + count - 1).ToString().PadLeft(pad, '0')}{suffix}";
                PreviewText.Text = count == 2
                    ? $"{first}, {last}"
                    : $"{first}, {second} ... {last}（共 {count} 筆）";
            }
        }
        catch
        {
            PreviewText.Text = "起始格式無法解析";
        }
    }

    private void BtnConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(TxtCount.Text.Trim(), out int count) || count < 1 || count > 2000)
        {
            System.Windows.MessageBox.Show(this, "產生數量請輸入 1 ~ 2000 之間的整數。", "輸入提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            GeneratedItems = SerialGeneratorService.Generate(TxtStart.Text, TxtSuffix.Text, count);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, ex.Message, "自動填入錯誤", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
