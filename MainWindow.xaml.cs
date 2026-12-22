using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BarcodeOceanLocal.Models;
using BarcodeOceanLocal.Services;
using BarcodeOceanLocal.Views;
using WinForms = System.Windows.Forms;

namespace BarcodeOceanLocal;

public partial class MainWindow : Window
{
    private readonly Barcode1DOptions _opt1D = Barcode1DOptions.CreateDefault(isBatch: false);
    private readonly QrCodeOptions _optQr = QrCodeOptions.CreateDefault();
    private readonly BatchExportOptions _batchOpt = new();

    private GeneratorCategory _category = GeneratorCategory.Barcode1D;
    private WorkMode _workMode = WorkMode.Single;

    private RenderedBarcode? _currentRendered;
    private List<string> _batchLines = ["1234567890ABC", "1234567890XYZ"];
    private int _batchPreviewIndex = 0;
    private string _lastSingle1DSample = "1234567890ABC";
    private string? _lastBatchOutputDir;

    private bool _isInitializing = true;
    private bool _suppressUiEvents;
    private bool _forceExit;
    private bool _shownTrayBalloonOnce;

    private WinForms.NotifyIcon? _notifyIcon;
    private System.Drawing.Icon? _trayDrawingIcon;
    private readonly DispatcherTimer _copyFeedbackTimer;

    public MainWindow()
    {
        InitializeComponent();

        _copyFeedbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
        _copyFeedbackTimer.Tick += (_, _) =>
        {
            _copyFeedbackTimer.Stop();
            BtnCopyClipboard.Content = "📋 一鍵複製條碼圖片至剪貼簿";
        };

        InitializeDropdowns();
        InitializeSystemTray();

        TxtBatchData.Text = "1234567890ABC" + Environment.NewLine + "1234567890XYZ";
        SyncUiFromOptions();

        _isInitializing = false;
        RefreshPreview();
    }

    #region 初始化與系統匣 (System Tray)

    private void InitializeDropdowns()
    {
        CmbFormat1D.Items.Clear();
        foreach (var item in BarcodeCatalog.Formats)
        {
            CmbFormat1D.Items.Add(item.DisplayName);
        }
        CmbFormat1D.SelectedIndex = 0;

        Cmb1DFontFamily.ItemsSource = BarcodeCatalog.BarcodeFonts;
        Cmb1DFontFamily.SelectedItem = "Lato";

        CmbExtraFont.ItemsSource = BarcodeCatalog.ExtraTextFonts;
        CmbExtraFont.SelectedItem = "微軟正黑體";
    }

    private void InitializeSystemTray()
    {
        var (trayIcon, windowIcon) = TrayIconHelper.CreateAppIcons();
        _trayDrawingIcon = trayIcon;
        Icon = windowIcon;

        var menu = new WinForms.ContextMenuStrip();
        var itemOpen = new WinForms.ToolStripMenuItem("開啟 BarcodeOcean 主視窗")
        {
            Font = new System.Drawing.Font("Microsoft JhengHei UI", 9f, System.Drawing.FontStyle.Bold)
        };
        itemOpen.Click += (_, _) => Dispatcher.Invoke(RestoreFromTray);

        var item1D = new WinForms.ToolStripMenuItem("切換至：一維條碼產生器");
        item1D.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            RestoreFromTray();
            RbCat1D.IsChecked = true;
        });

        var itemQr = new WinForms.ToolStripMenuItem("切換至：QR Code 產生器");
        itemQr.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            RestoreFromTray();
            RbCatQr.IsChecked = true;
        });

        var itemClipboardToQr = new WinForms.ToolStripMenuItem("將剪貼簿文字轉為 QR Code");
        itemClipboardToQr.Click += (_, _) => Dispatcher.Invoke(() =>
        {
            RestoreFromTray();
            RbModeSingle.IsChecked = true;
            RbCatQr.IsChecked = true;
            if (System.Windows.Clipboard.ContainsText())
            {
                string clip = System.Windows.Clipboard.GetText().Trim();
                if (!string.IsNullOrEmpty(clip))
                {
                    TxtSingleQr.Text = clip;
                }
            }
        });

        var itemExit = new WinForms.ToolStripMenuItem("結束程式");
        itemExit.Click += (_, _) => Dispatcher.Invoke(ExitApplication);

        menu.Items.Add(itemOpen);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(item1D);
        menu.Items.Add(itemQr);
        menu.Items.Add(itemClipboardToQr);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(itemExit);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _trayDrawingIcon,
            Text = "BarcodeOcean — 本地一維條碼與 QR Code 產生器",
            Visible = true,
            ContextMenuStrip = menu
        };
        _notifyIcon.DoubleClick += (_, _) => Dispatcher.Invoke(RestoreFromTray);
    }

    public void HideToTray()
    {
        Hide();
        if (!_shownTrayBalloonOnce && _notifyIcon != null)
        {
            _shownTrayBalloonOnce = true;
            _notifyIcon.ShowBalloonTip(
                2500,
                "BarcodeOcean 已縮小至系統匣",
                "雙擊右下角系統匣圖示可隨時喚醒視窗；於圖示按右鍵可選擇「結束程式」。",
                WinForms.ToolTipIcon.Info);
        }
    }

    public void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ExitApplication()
    {
        _forceExit = true;
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
        _trayDrawingIcon?.Dispose();
        _trayDrawingIcon = null;
        System.Windows.Application.Current.Shutdown();
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        if (!_forceExit && ChkCloseToTray.IsChecked == true)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
        _trayDrawingIcon?.Dispose();
        System.Windows.Application.Current.Shutdown();
    }

    private void BtnHideToTray_Click(object sender, RoutedEventArgs e) => HideToTray();

    #endregion

    #region 導覽切換與資料同步

    private void NavCategory_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _category = RbCatQr.IsChecked == true ? GeneratorCategory.QrCode : GeneratorCategory.Barcode1D;

        if (_workMode == WorkMode.Batch)
        {
            // 若批次框仍是另一模式的預設範例，貼心切換為對應預設範例
            string curr = TxtBatchData.Text.Trim();
            if (_category == GeneratorCategory.QrCode && curr == "1234567890ABC\r\n1234567890XYZ".Replace("\r\n", Environment.NewLine))
            {
                TxtBatchData.Text = $"https://www.barcodeocean.com{Environment.NewLine}https://www.barcodeocean.com/zh";
            }
            else if (_category == GeneratorCategory.Barcode1D && curr.StartsWith("https://www.barcodeocean.com"))
            {
                var fmtInfo = BarcodeCatalog.Formats[(int)_opt1D.Format];
                TxtBatchData.Text = fmtInfo.Sample;
            }
        }

        UpdatePanelsVisibility();
        SyncUiFromOptions();
        RefreshPreview();
    }

    private void NavMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _workMode = RbModeBatch.IsChecked == true ? WorkMode.Batch : WorkMode.Single;

        UpdatePanelsVisibility();
        RefreshPreview();
    }

    private void UpdatePanelsVisibility()
    {
        bool is1D = _category == GeneratorCategory.Barcode1D;
        bool isSingle = _workMode == WorkMode.Single;

        Single1DInputPanel.Visibility = (isSingle && is1D) ? Visibility.Visible : Visibility.Collapsed;
        SingleQrInputPanel.Visibility = (isSingle && !is1D) ? Visibility.Visible : Visibility.Collapsed;
        BatchInputPanel.Visibility = !isSingle ? Visibility.Visible : Visibility.Collapsed;

        PanelBasic1D.Visibility = is1D ? Visibility.Visible : Visibility.Collapsed;
        PanelBasicQr.Visibility = !is1D ? Visibility.Visible : Visibility.Collapsed;
        PanelAdv1DText.Visibility = is1D ? Visibility.Visible : Visibility.Collapsed;

        SingleExportPanel.Visibility = isSingle ? Visibility.Visible : Visibility.Collapsed;
        BatchExportPanel.Visibility = !isSingle ? Visibility.Visible : Visibility.Collapsed;
        BatchPreviewNavBar.Visibility = !isSingle ? Visibility.Visible : Visibility.Collapsed;

        BtnStartBatch.Content = is1D ? "🚀 開始批次產生條碼" : "🚀 開始批次產生 QR Code";
    }

    private void SyncUiFromOptions()
    {
        _suppressUiEvents = true;

        bool is1D = _category == GeneratorCategory.Barcode1D;
        if (is1D)
        {
            CmbFormat1D.SelectedIndex = (int)_opt1D.Format;
            Sld1DHeight.SetValueSilently(_opt1D.BarHeight);
            Sld1DWidth.SetValueSilently(_opt1D.BarWidth);
            Sld1DMarginTB.SetValueSilently(_opt1D.MarginTopBottom);
            Sld1DMarginLR.SetValueSilently(_opt1D.MarginLeftRight);
            Sld1DFontSize.SetValueSilently(_opt1D.FontSize);
            Sld1DTextDist.SetValueSilently(_opt1D.TextDistance);

            Cmb1DFontFamily.SelectedItem = _opt1D.FontFamily;
            Tgl1DBold.IsChecked = _opt1D.FontBold;
            Tgl1DItalic.IsChecked = _opt1D.FontItalic;
            Tgl1DShowText.IsChecked = _opt1D.ShowText;

            TglPosTop.IsChecked = _opt1D.TextPosition == VerticalPos.Top;
            TglPosBottom.IsChecked = _opt1D.TextPosition == VerticalPos.Bottom;

            TglAlignLeft.IsChecked = _opt1D.TextAlignment == TextAlignMode.Left;
            TglAlignCenter.IsChecked = _opt1D.TextAlignment == TextAlignMode.Center;
            TglAlignRight.IsChecked = _opt1D.TextAlignment == TextAlignMode.Right;

            PickerFgColor.SetColorSilently(_opt1D.ForegroundHex);
            PickerBgColor.SetColorSilently(_opt1D.BackgroundHex);
            ChkTransparentBg.IsChecked = _opt1D.TransparentBackground;
            CmbLengthUnit.SelectedIndex = (int)_opt1D.Unit;

            SyncExtraTextToUi(_opt1D.ExtraText);
            UpdateFormatHint1D();
        }
        else
        {
            SldQrSize.SetValueSilently(_optQr.Size);
            SldQrMarginTB.SetValueSilently(_optQr.MarginTopBottom);
            SldQrMarginLR.SetValueSilently(_optQr.MarginLeftRight);
            CmbQrEcc.SelectedIndex = (int)_optQr.EccLevel;
            CmbQrCorner.SelectedIndex = _optQr.CornerRadiusPercent switch { >= 100 => 2, >= 50 => 1, _ => 0 };

            bool hasLogo = !string.IsNullOrEmpty(_optQr.LogoFilePath) && _optQr.LogoBytes != null;
            TxtQrLogoName.Text = hasLogo ? Path.GetFileName(_optQr.LogoFilePath) : "未選擇圖片";
            BtnClearQrLogo.Visibility = hasLogo ? Visibility.Visible : Visibility.Collapsed;

            PickerFgColor.SetColorSilently(_optQr.ForegroundHex);
            PickerBgColor.SetColorSilently(_optQr.BackgroundHex);
            ChkTransparentBg.IsChecked = _optQr.TransparentBackground;
            CmbLengthUnit.SelectedIndex = (int)_optQr.Unit;

            SyncExtraTextToUi(_optQr.ExtraText);
        }

        UpdatePdfSummaryLabel();
        _suppressUiEvents = false;
    }

    private void SyncExtraTextToUi(ExtraTextOptions extra)
    {
        TxtExtraContent.Text = extra.Text;
        CmbExtraFont.SelectedItem = extra.FontFamily;
        SldExtraSize.SetValueSilently(extra.FontSize);
        SldExtraMargin.SetValueSilently(extra.Margin);
        TglExtraBold.IsChecked = extra.Bold;
        TglExtraItalic.IsChecked = extra.Italic;
        TglExtraUnderline.IsChecked = extra.Underline;
        TglExtraStrike.IsChecked = extra.Strikethrough;
        PickerExtraColor.SetColorSilently(extra.ColorHex);
        TglExtraTop.IsChecked = extra.Position == VerticalPos.Top;
        TglExtraBottom.IsChecked = extra.Position == VerticalPos.Bottom;
    }

    private ExtraTextOptions ActiveExtra => _category == GeneratorCategory.Barcode1D ? _opt1D.ExtraText : _optQr.ExtraText;

    #endregion

    #region 即時預覽與標尺更新

    private void RefreshPreview()
    {
        if (_isInitializing || _suppressUiEvents) return;

        string activeText;
        if (_workMode == WorkMode.Single)
        {
            activeText = _category == GeneratorCategory.Barcode1D ? TxtSingle1D.Text : TxtSingleQr.Text;
        }
        else
        {
            _batchLines = BatchExportService.ParseBatchLines(TxtBatchData.Text);
            TxtBatchCountBadge.Text = $"共 {_batchLines.Count} 筆資料 (上限 2,000 筆)";

            if (_batchLines.Count == 0)
            {
                _batchPreviewIndex = 0;
                TxtBatchPreviewIndex.Text = "尚無資料（請於右側貼上或自動填入）";
                ShowRenderError("請在右側輸入至少一行條碼資料。");
                return;
            }

            _batchPreviewIndex = Math.Clamp(_batchPreviewIndex, 0, _batchLines.Count - 1);
            activeText = _batchLines[_batchPreviewIndex];
            TxtBatchPreviewIndex.Text = $"第 {_batchPreviewIndex + 1} / {_batchLines.Count} 筆：[{activeText}]";
        }

        // 更新格式徽章
        if (_category == GeneratorCategory.Barcode1D)
        {
            TxtActiveFormatBadge.Text = BarcodeCatalog.Formats[(int)_opt1D.Format].DisplayName;
        }
        else
        {
            TxtActiveFormatBadge.Text = $"QR Code · {_optQr.EccLevel}";
        }

        try
        {
            bool hasExtra = !string.IsNullOrWhiteSpace(ActiveExtra.Text);
            RenderedBarcode rendered = _category == GeneratorCategory.Barcode1D
                ? BarcodeRenderer.Render1D(activeText, _opt1D, includeExtraText: hasExtra)
                : BarcodeRenderer.RenderQrCode(activeText, _optQr, includeExtraText: hasExtra);

            _currentRendered = rendered;
            PreviewImage.Source = rendered.ToWpfBitmap();
            ErrorBanner.Visibility = Visibility.Collapsed;
            TopRulerGrid.Visibility = Visibility.Visible;
            LeftRulerGrid.Visibility = Visibility.Visible;

            LengthUnit unit = _category == GeneratorCategory.Barcode1D ? _opt1D.Unit : _optQr.Unit;
            string wStr = BarcodeCatalog.FormatDimension(rendered.WidthPx, unit);
            string hStr = BarcodeCatalog.FormatDimension(rendered.HeightPx, unit);

            TxtRulerWidth.Text = wStr;
            TxtRulerHeight.Text = hStr;
            TxtTotalDimensionBadge.Text = $"{wStr} × {hStr}";
        }
        catch (Exception ex)
        {
            ShowRenderError(ex.Message);
        }
    }

    private void ShowRenderError(string message)
    {
        _currentRendered = null;
        PreviewImage.Source = null;
        TopRulerGrid.Visibility = Visibility.Collapsed;
        LeftRulerGrid.Visibility = Visibility.Collapsed;
        TxtTotalDimensionBadge.Text = "-- × --";
        TxtErrorMessage.Text = "⚠ " + message;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    #endregion

    #region 輸入與設定控制項事件

    private void TxtSingle1D_TextChanged(object sender, TextChangedEventArgs e) => RefreshPreview();
    private void TxtSingleQr_TextChanged(object sender, TextChangedEventArgs e) => RefreshPreview();

    private void TxtBatchData_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        RefreshPreview();
    }

    private void BtnPrevBatchItem_Click(object sender, RoutedEventArgs e)
    {
        if (_batchLines.Count == 0) return;
        _batchPreviewIndex = (_batchPreviewIndex - 1 + _batchLines.Count) % _batchLines.Count;
        RefreshPreview();
    }

    private void BtnNextBatchItem_Click(object sender, RoutedEventArgs e)
    {
        if (_batchLines.Count == 0) return;
        _batchPreviewIndex = (_batchPreviewIndex + 1) % _batchLines.Count;
        RefreshPreview();
    }

    private void CmbFormat1D_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || CmbFormat1D.SelectedIndex < 0) return;

        var selected = BarcodeCatalog.Formats[CmbFormat1D.SelectedIndex];
        _opt1D.Format = selected.Format;
        UpdateFormatHint1D();

        // 若輸入框內仍是前一個格式的預設範例，自動帶入新格式的合法範例，體驗更順暢
        if (_workMode == WorkMode.Single &&
            (string.IsNullOrWhiteSpace(TxtSingle1D.Text) || TxtSingle1D.Text.Trim() == _lastSingle1DSample))
        {
            _suppressUiEvents = true;
            TxtSingle1D.Text = selected.Sample;
            _suppressUiEvents = false;
        }
        _lastSingle1DSample = selected.Sample;

        RefreshPreview();
    }

    private void UpdateFormatHint1D()
    {
        var info = BarcodeCatalog.Formats[(int)_opt1D.Format];
        TxtFormatHint1D.Text = $"[{info.DisplayName}] {info.Hint}（範例：{info.Sample}）";
    }

    private void BtnFillSample1D_Click(object sender, RoutedEventArgs e)
    {
        var info = BarcodeCatalog.Formats[(int)_opt1D.Format];
        _lastSingle1DSample = info.Sample;
        TxtSingle1D.Text = info.Sample;
    }

    private void BtnReset_Click(object sender, RoutedEventArgs e)
    {
        if (_category == GeneratorCategory.Barcode1D)
        {
            var def = Barcode1DOptions.CreateDefault(_workMode == WorkMode.Batch);
            Copy1DOptions(def, _opt1D);
            _lastSingle1DSample = "1234567890ABC";
            if (_workMode == WorkMode.Single)
                TxtSingle1D.Text = "1234567890ABC";
        }
        else
        {
            var def = QrCodeOptions.CreateDefault();
            CopyQrOptions(def, _optQr);
            if (_workMode == WorkMode.Single)
                TxtSingleQr.Text = "https://www.barcodeocean.com";
        }

        SyncUiFromOptions();
        RefreshPreview();
    }

    private static void Copy1DOptions(Barcode1DOptions src, Barcode1DOptions dst)
    {
        dst.Format = src.Format;
        dst.BarHeight = src.BarHeight;
        dst.BarWidth = src.BarWidth;
        dst.MarginTopBottom = src.MarginTopBottom;
        dst.MarginLeftRight = src.MarginLeftRight;
        dst.FontSize = src.FontSize;
        dst.TextDistance = src.TextDistance;
        dst.TextPosition = src.TextPosition;
        dst.TextAlignment = src.TextAlignment;
        dst.FontFamily = src.FontFamily;
        dst.FontBold = src.FontBold;
        dst.FontItalic = src.FontItalic;
        dst.ShowText = src.ShowText;
        dst.ForegroundHex = src.ForegroundHex;
        dst.BackgroundHex = src.BackgroundHex;
        dst.TransparentBackground = src.TransparentBackground;
        dst.Unit = src.Unit;
        dst.ExtraText = src.ExtraText.Clone();
    }

    private static void CopyQrOptions(QrCodeOptions src, QrCodeOptions dst)
    {
        dst.Size = src.Size;
        dst.MarginTopBottom = src.MarginTopBottom;
        dst.MarginLeftRight = src.MarginLeftRight;
        dst.EccLevel = src.EccLevel;
        dst.CornerRadiusPercent = src.CornerRadiusPercent;
        dst.LogoFilePath = src.LogoFilePath;
        dst.LogoBytes = src.LogoBytes;
        dst.ForegroundHex = src.ForegroundHex;
        dst.BackgroundHex = src.BackgroundHex;
        dst.TransparentBackground = src.TransparentBackground;
        dst.Unit = src.Unit;
        dst.ExtraText = src.ExtraText.Clone();
    }

    private void Opt1D_SliderChanged(object? sender, int val)
    {
        if (_isInitializing || _suppressUiEvents) return;
        _opt1D.BarHeight = Sld1DHeight.Value;
        _opt1D.BarWidth = Sld1DWidth.Value;
        _opt1D.MarginTopBottom = Sld1DMarginTB.Value;
        _opt1D.MarginLeftRight = Sld1DMarginLR.Value;
        _opt1D.FontSize = Sld1DFontSize.Value;
        _opt1D.TextDistance = Sld1DTextDist.Value;
        RefreshPreview();
    }

    private void OptQr_SliderChanged(object? sender, int val)
    {
        if (_isInitializing || _suppressUiEvents) return;
        _optQr.Size = SldQrSize.Value;
        _optQr.MarginTopBottom = SldQrMarginTB.Value;
        _optQr.MarginLeftRight = SldQrMarginLR.Value;
        RefreshPreview();
    }

    private void CmbQrEcc_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || CmbQrEcc.SelectedIndex < 0) return;
        _optQr.EccLevel = (QrEccLevel)CmbQrEcc.SelectedIndex;
        RefreshPreview();
    }

    private void CmbQrCorner_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || CmbQrCorner.SelectedIndex < 0) return;
        _optQr.CornerRadiusPercent = CmbQrCorner.SelectedIndex switch { 2 => 100, 1 => 50, _ => 0 };
        RefreshPreview();
    }

    private void BtnSelectQrLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "選擇 QR Code 中心標誌 (Logo) 圖片",
            Filter = "圖片檔案 (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp|所有檔案 (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                _optQr.LogoBytes = File.ReadAllBytes(dlg.FileName);
                _optQr.LogoFilePath = dlg.FileName;
                TxtQrLogoName.Text = Path.GetFileName(dlg.FileName);
                BtnClearQrLogo.Visibility = Visibility.Visible;
                RefreshPreview();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, $"讀取圖片失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void BtnClearQrLogo_Click(object sender, RoutedEventArgs e)
    {
        _optQr.LogoBytes = null;
        _optQr.LogoFilePath = null;
        TxtQrLogoName.Text = "未選擇圖片";
        BtnClearQrLogo.Visibility = Visibility.Collapsed;
        RefreshPreview();
    }

    private void CmbLengthUnit_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || CmbLengthUnit.SelectedIndex < 0) return;
        var unit = (LengthUnit)CmbLengthUnit.SelectedIndex;
        if (_category == GeneratorCategory.Barcode1D)
            _opt1D.Unit = unit;
        else
            _optQr.Unit = unit;
        RefreshPreview();
    }

    private void Cmb1DFontFamily_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || Cmb1DFontFamily.SelectedItem is not string f) return;
        _opt1D.FontFamily = f;
        RefreshPreview();
    }

    private void Adv1DToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        _opt1D.FontBold = Tgl1DBold.IsChecked == true;
        _opt1D.FontItalic = Tgl1DItalic.IsChecked == true;
        _opt1D.ShowText = Tgl1DShowText.IsChecked == true;
        RefreshPreview();
    }

    private void Pos1D_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        bool isTop = ReferenceEquals(sender, TglPosTop);
        _opt1D.TextPosition = isTop ? VerticalPos.Top : VerticalPos.Bottom;
        _suppressUiEvents = true;
        TglPosTop.IsChecked = isTop;
        TglPosBottom.IsChecked = !isTop;
        _suppressUiEvents = false;
        RefreshPreview();
    }

    private void Align1D_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        TextAlignMode mode = ReferenceEquals(sender, TglAlignLeft) ? TextAlignMode.Left
            : ReferenceEquals(sender, TglAlignRight) ? TextAlignMode.Right
            : TextAlignMode.Center;
        _opt1D.TextAlignment = mode;
        _suppressUiEvents = true;
        TglAlignLeft.IsChecked = mode == TextAlignMode.Left;
        TglAlignCenter.IsChecked = mode == TextAlignMode.Center;
        TglAlignRight.IsChecked = mode == TextAlignMode.Right;
        _suppressUiEvents = false;
        RefreshPreview();
    }

    private void PickerFgColor_Changed(object? sender, string hex)
    {
        if (_isInitializing || _suppressUiEvents) return;
        if (_category == GeneratorCategory.Barcode1D) _opt1D.ForegroundHex = hex;
        else _optQr.ForegroundHex = hex;
        RefreshPreview();
    }

    private void PickerBgColor_Changed(object? sender, string hex)
    {
        if (_isInitializing || _suppressUiEvents) return;
        if (_category == GeneratorCategory.Barcode1D) _opt1D.BackgroundHex = hex;
        else _optQr.BackgroundHex = hex;
        RefreshPreview();
    }

    private void ChkTransparentBg_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        bool trans = ChkTransparentBg.IsChecked == true;
        if (_category == GeneratorCategory.Barcode1D) _opt1D.TransparentBackground = trans;
        else _optQr.TransparentBackground = trans;
        RefreshPreview();
    }

    // 附加文字事件
    private void ExtraText_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        ActiveExtra.Text = TxtExtraContent.Text;
        RefreshPreview();
    }

    private void BtnClearExtraText_Click(object sender, RoutedEventArgs e)
    {
        TxtExtraContent.Text = string.Empty;
    }

    private void ExtraFont_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents || CmbExtraFont.SelectedItem is not string f) return;
        ActiveExtra.FontFamily = f;
        RefreshPreview();
    }

    private void ExtraStyle_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        ActiveExtra.Bold = TglExtraBold.IsChecked == true;
        ActiveExtra.Italic = TglExtraItalic.IsChecked == true;
        ActiveExtra.Underline = TglExtraUnderline.IsChecked == true;
        ActiveExtra.Strikethrough = TglExtraStrike.IsChecked == true;
        RefreshPreview();
    }

    private void ExtraSlider_Changed(object? sender, int val)
    {
        if (_isInitializing || _suppressUiEvents) return;
        ActiveExtra.FontSize = SldExtraSize.Value;
        ActiveExtra.Margin = SldExtraMargin.Value;
        RefreshPreview();
    }

    private void PickerExtraColor_Changed(object? sender, string hex)
    {
        if (_isInitializing || _suppressUiEvents) return;
        ActiveExtra.ColorHex = hex;
        RefreshPreview();
    }

    private void ExtraPos_Click(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || _suppressUiEvents) return;
        bool isTop = ReferenceEquals(sender, TglExtraTop);
        ActiveExtra.Position = isTop ? VerticalPos.Top : VerticalPos.Bottom;
        _suppressUiEvents = true;
        TglExtraTop.IsChecked = isTop;
        TglExtraBottom.IsChecked = !isTop;
        _suppressUiEvents = false;
        RefreshPreview();
    }

    #endregion

    #region 剪貼簿複製、單筆下載與批次作業

    private void BtnCopyClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (_currentRendered == null)
        {
            System.Windows.MessageBox.Show(this, "目前沒有可複製的有效條碼圖片。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var dataObj = new System.Windows.DataObject();
            dataObj.SetImage(_currentRendered.ToWpfBitmap());
            dataObj.SetData("PNG", new MemoryStream(_currentRendered.PngBytes));
            System.Windows.Clipboard.SetDataObject(dataObj, true);

            BtnCopyClipboard.Content = "✓ 已複製圖片至剪貼簿！";
            _copyFeedbackTimer.Stop();
            _copyFeedbackTimer.Start();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"寫入剪貼簿時發生錯誤：{ex.Message}", "剪貼簿錯誤", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BtnDownloadPng_Click(object sender, RoutedEventArgs e)
    {
        if (_currentRendered == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "儲存 PNG 條碼圖片",
            Filter = "PNG 圖片 (*.png)|*.png",
            FileName = GetSuggestedSingleFileName() + ".png"
        };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllBytes(dlg.FileName, _currentRendered.PngBytes);
        }
    }

    private void BtnDownloadSvg_Click(object sender, RoutedEventArgs e)
    {
        if (_currentRendered == null) return;
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            Title = "儲存 SVG 向量條碼圖",
            Filter = "SVG 向量圖 (*.svg)|*.svg",
            FileName = GetSuggestedSingleFileName() + ".svg"
        };
        if (dlg.ShowDialog(this) == true)
        {
            File.WriteAllText(dlg.FileName, _currentRendered.SvgContent, Encoding.UTF8);
        }
    }

    private string GetSuggestedSingleFileName()
    {
        string raw = _category == GeneratorCategory.Barcode1D ? TxtSingle1D.Text.Trim() : TxtSingleQr.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return "barcode";

        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (char c in raw)
        {
            if (c is '\r' or '\n') break;
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }
        string clean = sb.ToString().Trim('_').Trim();
        if (string.IsNullOrEmpty(clean)) return _category == GeneratorCategory.Barcode1D ? "barcode" : "qrcode";
        return clean.Length > 40 ? clean[..40] : clean;
    }

    private void BtnImportFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "匯入條碼資料檔案 (一行一條)",
            Filter = "文字與 CSV 檔案 (*.txt;*.csv)|*.txt;*.csv|所有檔案 (*.*)|*.*"
        };
        if (dlg.ShowDialog(this) == true)
        {
            try
            {
                var lines = File.ReadAllLines(dlg.FileName)
                    .Select(l => l.Trim())
                    .Where(l => l.Length > 0)
                    .Take(2000)
                    .ToList();

                TxtBatchData.Text = string.Join(Environment.NewLine, lines);
                _batchPreviewIndex = 0;
                RefreshPreview();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(this, $"匯入檔案失敗：{ex.Message}", "匯入錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void BtnAutoFillSerial_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SerialFillDialog { Owner = this };
        if (dlg.ShowDialog() == true && dlg.GeneratedItems.Count > 0)
        {
            if (dlg.AppendToExisting && !string.IsNullOrWhiteSpace(TxtBatchData.Text))
            {
                var merged = BatchExportService.ParseBatchLines(TxtBatchData.Text);
                merged.AddRange(dlg.GeneratedItems);
                if (merged.Count > 2000) merged = merged.Take(2000).ToList();
                TxtBatchData.Text = string.Join(Environment.NewLine, merged);
            }
            else
            {
                TxtBatchData.Text = string.Join(Environment.NewLine, dlg.GeneratedItems);
            }
            _batchPreviewIndex = 0;
            RefreshPreview();
        }
    }

    private void BtnClearBatch_Click(object sender, RoutedEventArgs e)
    {
        TxtBatchData.Clear();
    }

    private void BtnOpenPdfLayout_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new PdfLayoutDialog(_batchOpt.PdfLayout) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            _batchOpt.PdfLayout = dlg.ResultOptions;
            UpdatePdfSummaryLabel();
        }
    }

    private void UpdatePdfSummaryLabel()
    {
        string paper = _batchOpt.PdfLayout.PaperMode switch
        {
            PdfPaperMode.OneLabelPerPage => "每頁一個標籤（標籤印表機）",
            PdfPaperMode.SeparateFilePerLabel => "每個標籤獨立 PDF 檔案",
            PdfPaperMode.A4Portrait => "A4 縱向 (210×297 mm)",
            PdfPaperMode.A4Landscape => "A4 橫向 (297×210 mm)",
            PdfPaperMode.CustomSize => $"自訂 ({_batchOpt.PdfLayout.CustomWidthMm}×{_batchOpt.PdfLayout.CustomHeightMm} mm)",
            _ => "每頁一個標籤"
        };
        TxtPdfLayoutSummary.Text = $"目前：{paper}";
    }

    private async void BtnStartBatch_Click(object sender, RoutedEventArgs e)
    {
        List<string> lines = BatchExportService.ParseBatchLines(TxtBatchData.Text);
        if (lines.Count == 0)
        {
            System.Windows.MessageBox.Show(this, "請先輸入或匯入至少一筆條碼資料。", "批次產生", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _batchOpt.NamingMode = CmbBatchNaming.SelectedIndex == 1 ? FileNamingMode.ByOrder : FileNamingMode.ByData;
        _batchOpt.ExportPdf = ChkExportPdf.IsChecked == true;
        _batchOpt.ExportPng = ChkExportPng.IsChecked == true;
        _batchOpt.ExportSvg = ChkExportSvg.IsChecked == true;
        _batchOpt.ExportXlsx = ChkExportXlsx.IsChecked == true;

        if (!_batchOpt.ExportPdf && !_batchOpt.ExportPng && !_batchOpt.ExportSvg && !_batchOpt.ExportXlsx)
        {
            System.Windows.MessageBox.Show(this, "請於「高級設定」分頁中至少勾選一種輸出檔案類型（PDF / PNG / SVG / XLSX）。",
                "未選擇輸出格式", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        using var folderDlg = new WinForms.FolderBrowserDialog
        {
            Description = "選擇批次條碼輸出資料夾",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };

        if (folderDlg.ShowDialog() != WinForms.DialogResult.OK || string.IsNullOrWhiteSpace(folderDlg.SelectedPath))
            return;

        string subFolderName = (_category == GeneratorCategory.Barcode1D ? "Barcode1D_" : "QRCode_") + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string targetDir = Path.Combine(folderDlg.SelectedPath, subFolderName);

        BtnStartBatch.IsEnabled = false;
        BatchProgressPanel.Visibility = Visibility.Visible;
        BarBatchProgress.Value = 0;

        var progress = new Progress<(int Current, int Total, string Status)>(p =>
        {
            TxtBatchProgress.Text = p.Status;
            BarBatchProgress.Maximum = Math.Max(1, p.Total);
            BarBatchProgress.Value = p.Current;
        });

        try
        {
            BatchExportSummary summary = await BatchExportService.ExecuteBatchAsync(
                lines, _category, _opt1D, _optQr, _batchOpt, targetDir, progress);

            _lastBatchOutputDir = summary.OutputDirectory;
            BtnOpenLastDir.Visibility = Visibility.Visible;
            TxtBatchProgress.Text = $"完成！成功產生 {summary.SuccessCount} / {summary.TotalInputCount} 筆。";

            var msg = new StringBuilder();
            msg.AppendLine($"批次產生完成！");
            msg.AppendLine($"• 成功筆數：{summary.SuccessCount} / {summary.TotalInputCount} 筆");
            msg.AppendLine($"• 輸出路徑：{summary.OutputDirectory}");

            if (summary.Errors.Count > 0)
            {
                msg.AppendLine();
                msg.AppendLine($"⚠ 有 {summary.Errors.Count} 筆資料因格式不符略過：");
                foreach (string err in summary.Errors.Take(8))
                    msg.AppendLine("  - " + err);
                if (summary.Errors.Count > 8)
                    msg.AppendLine($"  ...及其他 {summary.Errors.Count - 8} 筆");
            }

            msg.AppendLine();
            msg.Append("是否立即開啟輸出資料夾？");

            if (System.Windows.MessageBox.Show(this, msg.ToString(), "批次產生完成",
                    MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
            {
                OpenDirectoryInExplorer(summary.OutputDirectory);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, $"批次匯出失敗：{ex.Message}", "錯誤", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            BtnStartBatch.IsEnabled = true;
        }
    }

    private void BtnOpenLastDir_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrEmpty(_lastBatchOutputDir) && Directory.Exists(_lastBatchOutputDir))
        {
            OpenDirectoryInExplorer(_lastBatchOutputDir);
        }
    }

    private static void OpenDirectoryInExplorer(string dir)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = dir,
                UseShellExecute = true
            });
        }
        catch
        {
            // 忽略開啟失敗
        }
    }

    #endregion
}
