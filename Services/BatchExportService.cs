using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BarcodeOceanLocal.Models;
using ClosedXML.Excel;
using SkiaSharp;

namespace BarcodeOceanLocal.Services;

public sealed class BatchItemResult
{
    public required int Index { get; init; }
    public required string RawData { get; init; }
    public required string SafeFileName { get; init; }
    public required RenderedBarcode Rendered { get; init; }
}

public sealed class BatchExportSummary
{
    public int TotalInputCount { get; init; }
    public int SuccessCount { get; init; }
    public List<string> Errors { get; init; } = [];
    public string OutputDirectory { get; init; } = string.Empty;
}

public static class BatchExportService
{
    private const float MmToPt = 72f / 25.4f;
    private const float PxToPt = 72f / 96f;

    public static List<string> ParseBatchLines(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput)) return [];

        return rawInput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Take(2000)
            .ToList();
    }

    public static Task<BatchExportSummary> ExecuteBatchAsync(
        IReadOnlyList<string> lines,
        GeneratorCategory category,
        Barcode1DOptions opt1D,
        QrCodeOptions optQr,
        BatchExportOptions exportOpt,
        string outputRootDir,
        IProgress<(int Current, int Total, string Status)>? progress = null,
        CancellationToken ct = default)
    {
        Barcode1DOptions snap1D = opt1D.Clone();
        QrCodeOptions snapQr = optQr.Clone();

        return Task.Run(() =>
        {
            if (lines.Count == 0)
                throw new ArgumentException("請至少輸入一筆資料。");

            if (!exportOpt.ExportPng && !exportOpt.ExportSvg && !exportOpt.ExportPdf && !exportOpt.ExportXlsx)
                throw new ArgumentException("請至少勾選一種輸出檔案類型（PDF / PNG / SVG / XLSX）。");

            Directory.CreateDirectory(outputRootDir);

            var errors = new List<string>();
            var renderedItems = new List<BatchItemResult>(lines.Count);
            var usedNames = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < lines.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                string data = lines[i];
                progress?.Report((i + 1, lines.Count, $"正在產生第 {i + 1} / {lines.Count} 筆條碼..."));

                try
                {
                    RenderedBarcode rendered = category == GeneratorCategory.Barcode1D
                        ? BarcodeRenderer.Render1D(data, snap1D, includeExtraText: true)
                        : BarcodeRenderer.RenderQrCode(data, snapQr, includeExtraText: true);

                    string baseName = exportOpt.NamingMode == FileNamingMode.ByOrder
                        ? (i + 1).ToString("D4")
                        : SanitizeFileName(data, i + 1);

                    if (usedNames.TryGetValue(baseName, out int count))
                    {
                        usedNames[baseName] = count + 1;
                        baseName = $"{baseName}_{count + 1}";
                    }
                    else
                    {
                        usedNames[baseName] = 1;
                    }

                    renderedItems.Add(new BatchItemResult
                    {
                        Index = i + 1,
                        RawData = data,
                        SafeFileName = baseName,
                        Rendered = rendered
                    });
                }
                catch (Exception ex)
                {
                    errors.Add($"第 {i + 1} 行 [{data}]：{ex.Message}");
                }
            }

            if (renderedItems.Count == 0)
            {
                return new BatchExportSummary
                {
                    TotalInputCount = lines.Count,
                    SuccessCount = 0,
                    Errors = errors,
                    OutputDirectory = outputRootDir
                };
            }

            // 1. 輸出 PNG
            if (exportOpt.ExportPng)
            {
                string pngDir = Path.Combine(outputRootDir, "PNG");
                Directory.CreateDirectory(pngDir);
                foreach (var item in renderedItems)
                {
                    ct.ThrowIfCancellationRequested();
                    File.WriteAllBytes(Path.Combine(pngDir, item.SafeFileName + ".png"), item.Rendered.PngBytes);
                }
            }

            // 2. 輸出 SVG
            if (exportOpt.ExportSvg)
            {
                string svgDir = Path.Combine(outputRootDir, "SVG");
                Directory.CreateDirectory(svgDir);
                foreach (var item in renderedItems)
                {
                    ct.ThrowIfCancellationRequested();
                    File.WriteAllText(Path.Combine(svgDir, item.SafeFileName + ".svg"), item.Rendered.SvgContent, Encoding.UTF8);
                }
            }

            // 3. 輸出 PDF
            if (exportOpt.ExportPdf)
            {
                progress?.Report((lines.Count, lines.Count, "正在排版並輸出 PDF 檔案..."));
                ExportPdfFiles(renderedItems, exportOpt.PdfLayout, outputRootDir, category, ct);
            }

            // 4. 輸出 Excel (XLSX)
            if (exportOpt.ExportXlsx)
            {
                progress?.Report((lines.Count, lines.Count, "正在建立內嵌條碼圖片的 Excel (XLSX) 檔案..."));
                string xlsxName = category == GeneratorCategory.Barcode1D ? "Barcodes_1D.xlsx" : "Barcodes_QRCode.xlsx";
                string formatLabel = category == GeneratorCategory.Barcode1D
                    ? BarcodeCatalog.Formats.First(f => f.Format == snap1D.Format).DisplayName
                    : $"QR Code ({snapQr.EccLevel})";
                ExportExcelFile(renderedItems, Path.Combine(outputRootDir, xlsxName), formatLabel, ct);
            }

            return new BatchExportSummary
            {
                TotalInputCount = lines.Count,
                SuccessCount = renderedItems.Count,
                Errors = errors,
                OutputDirectory = outputRootDir
            };
        }, ct);
    }

    private static void ExportPdfFiles(
        IReadOnlyList<BatchItemResult> items,
        PdfLayoutOptions pdfOpt,
        string outputRootDir,
        GeneratorCategory category,
        CancellationToken ct)
    {
        float mTop = (float)Math.Max(0, pdfOpt.PageMarginTopMm) * MmToPt;
        float mBottom = (float)Math.Max(0, pdfOpt.PageMarginBottomMm) * MmToPt;
        float mLeft = (float)Math.Max(0, pdfOpt.PageMarginLeftMm) * MmToPt;
        float mRight = (float)Math.Max(0, pdfOpt.PageMarginRightMm) * MmToPt;

        if (pdfOpt.PaperMode == PdfPaperMode.SeparateFilePerLabel)
        {
            string pdfDir = Path.Combine(outputRootDir, "PDF");
            Directory.CreateDirectory(pdfDir);
            foreach (var item in items)
            {
                ct.ThrowIfCancellationRequested();
                string filePath = Path.Combine(pdfDir, item.SafeFileName + ".pdf");
                using var stream = File.Create(filePath);
                using SKDocument doc = SKDocument.CreatePdf(stream);
                DrawSingleLabelPage(doc, item.Rendered, mLeft, mTop, mRight, mBottom, pdfOpt);
                doc.Close();
            }
            return;
        }

        string singlePdfName = category == GeneratorCategory.Barcode1D ? "Barcodes_1D.pdf" : "Barcodes_QRCode.pdf";
        string singlePdfPath = Path.Combine(outputRootDir, singlePdfName);
        using var outStream = File.Create(singlePdfPath);
        using SKDocument document = SKDocument.CreatePdf(outStream);

        if (pdfOpt.PaperMode == PdfPaperMode.OneLabelPerPage)
        {
            foreach (var item in items)
            {
                ct.ThrowIfCancellationRequested();
                DrawSingleLabelPage(document, item.Rendered, mLeft, mTop, mRight, mBottom, pdfOpt);
            }
            document.Close();
            return;
        }

        // 固定紙張多欄多列自動網格排版 (A4 縱向 / A4 橫向 / 自訂紙張)
        (double pageWmm, double pageHmm) = pdfOpt.PaperMode switch
        {
            PdfPaperMode.A4Portrait => (210.0, 297.0),
            PdfPaperMode.A4Landscape => (297.0, 210.0),
            PdfPaperMode.CustomSize => (Math.Max(20.0, pdfOpt.CustomWidthMm), Math.Max(20.0, pdfOpt.CustomHeightMm)),
            _ => (210.0, 297.0)
        };

        float pageW = (float)pageWmm * MmToPt;
        float pageH = (float)pageHmm * MmToPt;
        float gapX = (float)Math.Max(0, pdfOpt.LabelGapHorizontalMm) * MmToPt;
        float gapY = (float)Math.Max(0, pdfOpt.LabelGapVerticalMm) * MmToPt;

        float usableW = Math.Max(20f, pageW - mLeft - mRight);
        float usableH = Math.Max(20f, pageH - mTop - mBottom);

        // 以所有條碼的最大寬高作為標準格子，確保整齊網格排列
        float maxItemW = items.Max(x => x.Rendered.WidthPx * PxToPt);
        float maxItemH = items.Max(x => x.Rendered.HeightPx * PxToPt);

        float scale = 1f;
        if (maxItemW > usableW || maxItemH > usableH)
        {
            scale = Math.Min(usableW / maxItemW, usableH / maxItemH);
        }

        float cellW = maxItemW * scale;
        float cellH = maxItemH * scale;

        int cols = Math.Max(1, (int)Math.Floor((usableW + gapX) / (cellW + gapX)));
        int rows = Math.Max(1, (int)Math.Floor((usableH + gapY) / (cellH + gapY)));
        int perPage = cols * rows;

        int index = 0;
        while (index < items.Count)
        {
            ct.ThrowIfCancellationRequested();
            using SKCanvas pageCanvas = document.BeginPage(pageW, pageH);

            for (int slot = 0; slot < perPage && index < items.Count; slot++, index++)
            {
                int r = slot / cols;
                int c = slot % cols;

                float cellX = mLeft + c * (cellW + gapX);
                float cellY = mTop + r * (cellH + gapY);

                RenderedBarcode rb = items[index].Rendered;
                float itemW = rb.WidthPx * PxToPt;
                float itemH = rb.HeightPx * PxToPt;
                float itemScale = Math.Min(cellW / itemW, cellH / itemH);

                float drawW = itemW * itemScale;
                float drawH = itemH * itemScale;
                float drawX = cellX + (cellW - drawW) / 2f;
                float drawY = cellY + (cellH - drawH) / 2f;

                pageCanvas.Save();
                pageCanvas.Translate(drawX, drawY);
                pageCanvas.Scale(PxToPt * itemScale);
                rb.DrawVectorAction(pageCanvas, 0f, 0f);
                pageCanvas.Restore();

                DrawCutGuides(pageCanvas, cellX, cellY, cellW, cellH, pdfOpt);
            }

            document.EndPage();
        }

        document.Close();
    }

    private static void DrawSingleLabelPage(
        SKDocument doc,
        RenderedBarcode rb,
        float mLeft, float mTop, float mRight, float mBottom,
        PdfLayoutOptions pdfOpt)
    {
        float itemW = rb.WidthPx * PxToPt;
        float itemH = rb.HeightPx * PxToPt;
        float cropPad = (pdfOpt.AddCropMarks || pdfOpt.AddCutLines) ? 10f : 0f;

        float pageW = itemW + mLeft + mRight + cropPad * 2f;
        float pageH = itemH + mTop + mBottom + cropPad * 2f;

        using SKCanvas canvas = doc.BeginPage(pageW, pageH);
        float ox = mLeft + cropPad;
        float oy = mTop + cropPad;

        canvas.Save();
        canvas.Translate(ox, oy);
        canvas.Scale(PxToPt);
        rb.DrawVectorAction(canvas, 0f, 0f);
        canvas.Restore();

        DrawCutGuides(canvas, ox, oy, itemW, itemH, pdfOpt);
        doc.EndPage();
    }

    private static void DrawCutGuides(SKCanvas canvas, float x, float y, float w, float h, PdfLayoutOptions pdfOpt)
    {
        if (pdfOpt.AddCutLines)
        {
            using var dashEffect = SKPathEffect.CreateDash([3f, 3f], 0);
            using var cutPaint = new SKPaint
            {
                Color = new SKColor(150, 150, 150),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 0.5f,
                PathEffect = dashEffect,
                IsAntialias = true
            };
            canvas.DrawRect(x, y, w, h, cutPaint);
        }

        if (pdfOpt.AddCropMarks)
        {
            using var markPaint = new SKPaint
            {
                Color = new SKColor(100, 100, 100),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 0.6f,
                IsAntialias = true
            };
            const float len = 5f;
            const float off = 2f;
            // 左上
            canvas.DrawLine(x - off - len, y, x - off, y, markPaint);
            canvas.DrawLine(x, y - off - len, x, y - off, markPaint);
            // 右上
            canvas.DrawLine(x + w + off, y, x + w + off + len, y, markPaint);
            canvas.DrawLine(x + w, y - off - len, x + w, y - off, markPaint);
            // 左下
            canvas.DrawLine(x - off - len, y + h, x - off, y + h, markPaint);
            canvas.DrawLine(x, y + h + off, x, y + h + off + len, markPaint);
            // 右下
            canvas.DrawLine(x + w + off, y + h, x + w + off + len, y + h, markPaint);
            canvas.DrawLine(x + w, y + h + off, x + w, y + h + off + len, markPaint);
        }
    }

    private static void ExportExcelFile(
        IReadOnlyList<BatchItemResult> items,
        string filePath,
        string formatName,
        CancellationToken ct)
    {
        using var wb = new XLWorkbook();
        IXLWorksheet ws = wb.Worksheets.Add("條碼清單");

        ws.Cell(1, 1).Value = "序號";
        ws.Cell(1, 2).Value = "條碼內容";
        ws.Cell(1, 3).Value = "條碼格式";
        ws.Cell(1, 4).Value = "像素尺寸";
        ws.Cell(1, 5).Value = "條碼圖片";

        IXLRange header = ws.Range(1, 1, 1, 5);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2FF");
        header.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 26;

        ws.Column(1).Width = 10;
        ws.Column(2).Width = 32;
        ws.Column(3).Width = 18;
        ws.Column(4).Width = 16;
        ws.Column(5).Width = 42;

        for (int i = 0; i < items.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            BatchItemResult item = items[i];
            int row = i + 2;

            ws.Cell(row, 1).Value = item.Index;
            ws.Cell(row, 2).SetValue(item.RawData); // 保留前導 0 純文字
            ws.Cell(row, 3).Value = formatName;
            ws.Cell(row, 4).Value = $"{item.Rendered.WidthPx} × {item.Rendered.HeightPx} px";

            ws.Range(row, 1, row, 4).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

            // 嵌入圖片並縮放至合適列高
            int targetHeightPx = Math.Clamp(item.Rendered.HeightPx, 48, 120);
            double scale = (double)targetHeightPx / item.Rendered.HeightPx;
            ws.Row(row).Height = targetHeightPx * 0.75 + 10; // px to Excel row points

            using var ms = new MemoryStream(item.Rendered.PngBytes);
            var pic = ws.AddPicture(ms)
                        .MoveTo(ws.Cell(row, 5), 4, 4);
            pic.Scale(scale);
        }

        wb.SaveAs(filePath);
    }

    private static string SanitizeFileName(string raw, int fallbackIndex)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
        }
        string clean = sb.ToString().Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(clean))
            return $"barcode_{fallbackIndex:D4}";
        return clean.Length > 80 ? clean[..80] : clean;
    }
}
