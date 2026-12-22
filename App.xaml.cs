using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using BarcodeOceanLocal.Models;
using BarcodeOceanLocal.Services;

namespace BarcodeOceanLocal;

public partial class App : System.Windows.Application
{
    private const string MutexName = @"Local\BarcodeOceanLocal_SingleInstance_Mutex";
    private const string ActivateEventName = @"Local\BarcodeOceanLocal_Activate_Event";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateEvent;
    private CancellationTokenSource? _ipcCts;
    private MainWindow? _mainWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Length >= 1 && e.Args[0] == "--self-test")
        {
            int code = await RunSelfTestAsync(e.Args.Length >= 2 ? e.Args[1] : Path.Combine(Path.GetTempPath(), "BarcodeOceanSelfTest"));
            Environment.Exit(code);
            return;
        }

        _instanceMutex = new Mutex(true, MutexName, out bool createdNew);
        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);

        if (!createdNew)
        {
            // 已有實例在系統匣或背景執行，通知其喚醒主視窗後結束自己
            _activateEvent.Set();
            Shutdown();
            return;
        }

        _mainWindow = new MainWindow();
        MainWindow = _mainWindow;
        _mainWindow.Show();

        _ipcCts = new CancellationTokenSource();
        StartActivationListener(_ipcCts.Token);
    }

    private void StartActivationListener(CancellationToken token)
    {
        Task.Run(() =>
        {
            while (!token.IsCancellationRequested && _activateEvent != null)
            {
                if (_activateEvent.WaitOne(500))
                {
                    if (token.IsCancellationRequested) break;
                    Dispatcher.Invoke(() => _mainWindow?.RestoreFromTray());
                }
            }
        }, token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _ipcCts?.Cancel();
        _activateEvent?.Dispose();
        try
        {
            _instanceMutex?.ReleaseMutex();
            _instanceMutex?.Dispose();
        }
        catch
        {
            // 忽略非擁有者釋放例外
        }
        base.OnExit(e);
    }

    private static async Task<int> RunSelfTestAsync(string testDir)
    {
        try
        {
            if (Directory.Exists(testDir)) Directory.Delete(testDir, true);
            Directory.CreateDirectory(testDir);

            // 1. 驗證全部 17 種一維條碼格式
            foreach (var fmt in BarcodeCatalog.Formats)
            {
                var opt = Barcode1DOptions.CreateDefault(false);
                opt.Format = fmt.Format;
                opt.ExtraText.Text = "測試附加標題";
                RenderedBarcode rb = BarcodeRenderer.Render1D(fmt.Sample, opt, includeExtraText: true);
                if (rb.PngBytes.Length < 100 || !rb.SvgContent.Contains("<svg"))
                    throw new InvalidOperationException($"{fmt.DisplayName} 渲染失敗");
            }

            // 2. 驗證 QR Code (0%, 50%, 100% 圓角 + Logo + 透明背景)
            var (trayIcon, _) = TrayIconHelper.CreateAppIcons();
            trayIcon.Dispose();

            byte[] sampleLogo = BarcodeRenderer.Render1D("LOGO", Barcode1DOptions.CreateDefault(false), false).PngBytes;
            foreach (int corner in new[] { 0, 50, 100 })
            {
                var qOpt = QrCodeOptions.CreateDefault();
                qOpt.CornerRadiusPercent = corner;
                qOpt.LogoBytes = sampleLogo;
                qOpt.TransparentBackground = corner == 50;
                qOpt.ExtraText.Text = "QR 測試文字";
                RenderedBarcode qRb = BarcodeRenderer.RenderQrCode("https://www.barcodeocean.com/zh", qOpt, includeExtraText: true);
                if (qRb.PngBytes.Length < 100 || !qRb.SvgContent.Contains("<svg"))
                    throw new InvalidOperationException($"QR Code 圓角 {corner}% 渲染失敗");
            }

            // 3. 驗證序號產生器與批次四格式匯出 (PDF A4 + PNG + SVG + XLSX)
            var serials = SerialGeneratorService.Generate("SN00001", "-TW", 5);
            if (serials.Count != 5 || serials[0] != "SN00001-TW" || serials[4] != "SN00005-TW")
                throw new InvalidOperationException("序號產生結果不符預期");

            var batchOpt = new BatchExportOptions
            {
                ExportPdf = true,
                ExportPng = true,
                ExportSvg = true,
                ExportXlsx = true,
                PdfLayout = new PdfLayoutOptions
                {
                    PaperMode = PdfPaperMode.A4Portrait,
                    PageMarginTopMm = 10,
                    PageMarginLeftMm = 10,
                    LabelGapHorizontalMm = 4,
                    LabelGapVerticalMm = 4,
                    AddCutLines = true,
                    AddCropMarks = true
                }
            };

            var summary = await BatchExportService.ExecuteBatchAsync(
                serials, GeneratorCategory.Barcode1D,
                Barcode1DOptions.CreateDefault(true), QrCodeOptions.CreateDefault(),
                batchOpt, testDir);

            if (summary.SuccessCount != 5 || summary.Errors.Count > 0)
                throw new InvalidOperationException("批次匯出筆數不符");

            if (!File.Exists(Path.Combine(testDir, "Barcodes_1D.pdf")) ||
                !File.Exists(Path.Combine(testDir, "Barcodes_1D.xlsx")) ||
                Directory.GetFiles(Path.Combine(testDir, "PNG"), "*.png").Length != 5 ||
                Directory.GetFiles(Path.Combine(testDir, "SVG"), "*.svg").Length != 5)
            {
                throw new InvalidOperationException("批次匯出檔案不完整");
            }

            Directory.Delete(testDir, true);
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "selftest.ok"), "SELF_TEST_PASSED");
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "selftest.err"), ex.ToString());
            return 1;
        }
    }
}
