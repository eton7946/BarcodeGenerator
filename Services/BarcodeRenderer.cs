using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using BarcodeOceanLocal.Models;
using QRCoder;
using SkiaSharp;

namespace BarcodeOceanLocal.Services;

public sealed class RenderedBarcode
{
    public required byte[] PngBytes { get; init; }
    public required string SvgContent { get; init; }
    public required int WidthPx { get; init; }
    public required int HeightPx { get; init; }
    public required Action<SKCanvas, float, float> DrawVectorAction { get; init; }

    public BitmapImage ToWpfBitmap()
    {
        var bmp = new BitmapImage();
        using var ms = new MemoryStream(PngBytes);
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}

public static class BarcodeRenderer
{
    private static readonly Dictionary<string, string> FontAliasMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["黑体"] = "SimHei",
        ["微軟正黑體"] = "Microsoft JhengHei",
        ["思源黑體"] = "Noto Sans CJK TC",
        ["思源宋體"] = "Noto Serif CJK TC",
        ["蘋方"] = "PingFang TC",
        ["楷書"] = "DFKai-SB",
        ["宋體"] = "PMingLiU",
        ["OCR-B"] = "Consolas"
    };

    public static RenderedBarcode Render1D(string content, Barcode1DOptions opt, bool includeExtraText)
    {
        Encoded1DResult encoded = Barcode1DEncoder.Encode(content, opt.Format);

        SKColor fgColor = ParseSkColor(opt.ForegroundHex, SKColors.Black);
        SKColor bgColor = ParseSkColor(opt.BackgroundHex, SKColors.White);

        int barWidth = Math.Clamp(opt.BarWidth, 1, 10);
        int barHeight = Math.Clamp(opt.BarHeight, 2, 800);
        int barsTotalWidth = encoded.Modules.Length * barWidth;

        bool hasMainText = opt.ShowText && opt.FontSize > 0 && !string.IsNullOrEmpty(encoded.DisplayText);
        using SKTypeface mainTypeface = ResolveTypeface(opt.FontFamily, opt.FontBold, opt.FontItalic);
        using var mainFont = new SKFont(mainTypeface, Math.Max(1, opt.FontSize));

        float mainTextWidth = hasMainText ? mainFont.MeasureText(encoded.DisplayText) : 0f;
        float mainTextHeight = hasMainText ? opt.FontSize * 1.15f : 0f;

        ExtraTextOptions extra = opt.ExtraText;
        bool hasExtraText = includeExtraText && !string.IsNullOrWhiteSpace(extra.Text);
        using SKTypeface extraTypeface = ResolveTypeface(extra.FontFamily, extra.Bold, extra.Italic);
        using var extraFont = new SKFont(extraTypeface, Math.Max(4, extra.FontSize));
        SKColor extraColor = ParseSkColor(extra.ColorHex, SKColors.Black);

        float extraTextWidth = hasExtraText ? extraFont.MeasureText(extra.Text) : 0f;
        float extraTextHeight = hasExtraText ? extra.FontSize * 1.25f : 0f;

        int guardExtend = (encoded.GuardMask != null && hasMainText && opt.TextPosition == VerticalPos.Bottom)
            ? Math.Clamp(opt.FontSize / 3, 3, 10)
            : 0;

        int contentWidth = Math.Max(barsTotalWidth,
            Math.Max((int)Math.Ceiling(mainTextWidth), (int)Math.Ceiling(extraTextWidth)));

        float topExtraSpace = (hasExtraText && extra.Position == VerticalPos.Top)
            ? Math.Max(0, extraTextHeight + extra.Margin)
            : 0f;
        float bottomExtraSpace = (hasExtraText && extra.Position == VerticalPos.Bottom)
            ? Math.Max(0, extraTextHeight + extra.Margin)
            : 0f;

        float topMainTextSpace = (hasMainText && opt.TextPosition == VerticalPos.Top)
            ? Math.Max(0, mainTextHeight + opt.TextDistance)
            : 0f;
        float bottomMainTextSpace = (hasMainText && opt.TextPosition == VerticalPos.Bottom)
            ? Math.Max(guardExtend, mainTextHeight + opt.TextDistance)
            : 0f;

        int marginLR = Math.Clamp(opt.MarginLeftRight, 0, 500);
        int marginTB = Math.Clamp(opt.MarginTopBottom, 0, 500);

        int totalWidth = Math.Max(4, contentWidth + marginLR * 2);
        int totalHeight = Math.Max(4, (int)Math.Ceiling(marginTB * 2 + topExtraSpace + topMainTextSpace + barHeight + bottomMainTextSpace + bottomExtraSpace));

        float barsX = marginLR + (contentWidth - barsTotalWidth) / 2f;
        float barsY = marginTB + topExtraSpace + topMainTextSpace;

        // 預先合併連續線條區段 (startModule, count, isGuard)
        var runs = BuildBarRuns(encoded.Modules, encoded.GuardMask);

        string mainFontName = opt.FontFamily;
        int mainFontSize = opt.FontSize;
        bool mainBold = opt.FontBold;
        bool mainItalic = opt.FontItalic;
        TextAlignMode mainAlign = opt.TextAlignment;
        VerticalPos mainPos = opt.TextPosition;
        int mainDist = opt.TextDistance;
        string displayText = encoded.DisplayText;
        bool hasBearer = encoded.HasBearerFrame;
        bool transparent = opt.TransparentBackground;
        ExtraTextOptions extraSnap = extra.Clone();

        void DrawOnCanvas(SKCanvas canvas, float offsetX, float offsetY)
        {
            canvas.Save();
            canvas.Translate(offsetX, offsetY);

            if (!transparent)
            {
                using var bgPaint = new SKPaint { Color = bgColor, Style = SKPaintStyle.Fill, IsAntialias = false };
                canvas.DrawRect(0, 0, totalWidth, totalHeight, bgPaint);
            }

            using var barPaint = new SKPaint { Color = fgColor, Style = SKPaintStyle.Fill, IsAntialias = false };
            foreach (var (start, len, isGuard) in runs)
            {
                float rx = barsX + start * barWidth;
                float rw = len * barWidth;
                float rh = barHeight + (isGuard ? guardExtend : 0);
                canvas.DrawRect(rx, barsY, rw, rh, barPaint);
            }

            if (hasBearer)
            {
                float bearerThickness = Math.Max(2f, barWidth * 1.5f);
                using var framePaint = new SKPaint
                {
                    Color = fgColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = bearerThickness,
                    IsAntialias = false
                };
                canvas.DrawLine(barsX, barsY, barsX + barsTotalWidth, barsY, framePaint);
                canvas.DrawLine(barsX, barsY + barHeight, barsX + barsTotalWidth, barsY + barHeight, framePaint);
            }

            if (hasMainText)
            {
                using SKTypeface tf = ResolveTypeface(mainFontName, mainBold, mainItalic);
                using var f = new SKFont(tf, mainFontSize);
                using var tp = new SKPaint { Color = fgColor, IsAntialias = true };

                SKFontMetrics fm = f.Metrics;
                float textY = mainPos == VerticalPos.Top
                    ? barsY - mainDist - fm.Descent
                    : barsY + barHeight + mainDist - fm.Ascent;

                (float textX, SKTextAlign skAlign) = mainAlign switch
                {
                    TextAlignMode.Left => (barsX, SKTextAlign.Left),
                    TextAlignMode.Right => (barsX + barsTotalWidth, SKTextAlign.Right),
                    _ => (totalWidth / 2f, SKTextAlign.Center)
                };

                canvas.DrawText(displayText, textX, textY, skAlign, f, tp);
            }

            if (hasExtraText)
            {
                DrawExtraTextSkia(canvas, extraSnap, extraColor, totalWidth, marginTB, totalHeight - marginTB);
            }

            canvas.Restore();
        }

        byte[] pngBytes = RenderToPngBytes(totalWidth, totalHeight, transparent, DrawOnCanvas);
        string svg = Build1DSvg(
            totalWidth, totalHeight, barsX, barsY, barWidth, barHeight, barsTotalWidth,
            guardExtend, hasBearer, runs, opt, displayText, hasMainText, hasExtraText,
            marginTB);

        return new RenderedBarcode
        {
            PngBytes = pngBytes,
            SvgContent = svg,
            WidthPx = totalWidth,
            HeightPx = totalHeight,
            DrawVectorAction = DrawOnCanvas
        };
    }

    public static RenderedBarcode RenderQrCode(string content, QrCodeOptions opt, bool includeExtraText)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("請輸入 QR Code 內容。");

        QRCodeGenerator.ECCLevel ecc = opt.EccLevel switch
        {
            QrEccLevel.L => QRCodeGenerator.ECCLevel.L,
            QrEccLevel.M => QRCodeGenerator.ECCLevel.M,
            QrEccLevel.Q => QRCodeGenerator.ECCLevel.Q,
            QrEccLevel.H => QRCodeGenerator.ECCLevel.H,
            _ => QRCodeGenerator.ECCLevel.Q
        };

        using var generator = new QRCodeGenerator();
        using QRCodeData qrData = generator.CreateQrCode(content, ecc, forceUtf8: true);
        bool[,] matrix = ExtractCoreQrMatrix(qrData);
        int moduleCount = matrix.GetLength(0);

        SKColor fgColor = ParseSkColor(opt.ForegroundHex, SKColors.Black);
        SKColor bgColor = ParseSkColor(opt.BackgroundHex, SKColors.White);

        int qrSize = Math.Clamp(opt.Size, 16, 1000);
        int marginLR = Math.Clamp(opt.MarginLeftRight, 0, 500);
        int marginTB = Math.Clamp(opt.MarginTopBottom, 0, 500);

        ExtraTextOptions extra = opt.ExtraText;
        bool hasExtraText = includeExtraText && !string.IsNullOrWhiteSpace(extra.Text);
        using SKTypeface extraTypeface = ResolveTypeface(extra.FontFamily, extra.Bold, extra.Italic);
        using var extraFont = new SKFont(extraTypeface, Math.Max(4, extra.FontSize));
        SKColor extraColor = ParseSkColor(extra.ColorHex, SKColors.Black);

        float extraTextWidth = hasExtraText ? extraFont.MeasureText(extra.Text) : 0f;
        float extraTextHeight = hasExtraText ? extra.FontSize * 1.25f : 0f;

        float topExtraSpace = (hasExtraText && extra.Position == VerticalPos.Top)
            ? Math.Max(0, extraTextHeight + extra.Margin)
            : 0f;
        float bottomExtraSpace = (hasExtraText && extra.Position == VerticalPos.Bottom)
            ? Math.Max(0, extraTextHeight + extra.Margin)
            : 0f;

        int contentWidth = Math.Max(qrSize, (int)Math.Ceiling(extraTextWidth));
        int totalWidth = Math.Max(16, contentWidth + marginLR * 2);
        int totalHeight = Math.Max(16, (int)Math.Ceiling(marginTB * 2 + topExtraSpace + qrSize + bottomExtraSpace));

        float qrX = marginLR + (contentWidth - qrSize) / 2f;
        float qrY = marginTB + topExtraSpace;
        float cellSize = (float)qrSize / moduleCount;

        int cornerPct = opt.CornerRadiusPercent;
        bool transparent = opt.TransparentBackground;
        byte[]? logoBytes = opt.LogoBytes;
        ExtraTextOptions extraSnap = extra.Clone();

        void DrawOnCanvas(SKCanvas canvas, float offsetX, float offsetY)
        {
            canvas.Save();
            canvas.Translate(offsetX, offsetY);

            if (!transparent)
            {
                using var bgPaint = new SKPaint { Color = bgColor, Style = SKPaintStyle.Fill, IsAntialias = false };
                canvas.DrawRect(0, 0, totalWidth, totalHeight, bgPaint);
            }

            using var fgPaint = new SKPaint
            {
                Color = fgColor,
                Style = SKPaintStyle.Fill,
                IsAntialias = cornerPct > 0
            };

            // 繪製三個 7x7 定位眼框 (左上, 右上, 左下)
            DrawFinderPatternSkia(canvas, qrX, qrY, cellSize, cornerPct, fgColor);
            DrawFinderPatternSkia(canvas, qrX + (moduleCount - 7) * cellSize, qrY, cellSize, cornerPct, fgColor);
            DrawFinderPatternSkia(canvas, qrX, qrY + (moduleCount - 7) * cellSize, cellSize, cornerPct, fgColor);

            float radius = cornerPct switch
            {
                >= 100 => cellSize * 0.5f,
                >= 50 => cellSize * 0.28f,
                _ => 0f
            };

            for (int r = 0; r < moduleCount; r++)
            {
                for (int c = 0; c < moduleCount; c++)
                {
                    if (!matrix[r, c] || IsInFinderZone(r, c, moduleCount))
                        continue;

                    float x = qrX + c * cellSize;
                    float y = qrY + r * cellSize;

                    if (cornerPct >= 100)
                    {
                        canvas.DrawCircle(x + cellSize * 0.5f, y + cellSize * 0.5f, cellSize * 0.48f, fgPaint);
                    }
                    else if (cornerPct >= 50)
                    {
                        var rect = new SKRect(x + 0.02f * cellSize, y + 0.02f * cellSize, x + 0.98f * cellSize, y + 0.98f * cellSize);
                        canvas.DrawRoundRect(rect, radius, radius, fgPaint);
                    }
                    else
                    {
                        // 稍微擴展 0.35px 消除縮放接縫
                        float x2 = (c + 1 == moduleCount) ? qrX + qrSize : qrX + (c + 1) * cellSize + 0.35f;
                        float y2 = (r + 1 == moduleCount) ? qrY + qrSize : qrY + (r + 1) * cellSize + 0.35f;
                        canvas.DrawRect(new SKRect(x, y, x2, y2), fgPaint);
                    }
                }
            }

            // 中心標誌 (Logo)
            if (logoBytes is { Length: > 0 })
            {
                using SKBitmap? logoBmp = SKBitmap.Decode(logoBytes);
                if (logoBmp != null && logoBmp.Width > 0 && logoBmp.Height > 0)
                {
                    float maxLogoBox = qrSize * 0.22f;
                    float pad = Math.Max(2f, qrSize * 0.018f);
                    float boxSize = maxLogoBox + pad * 2f;
                    float boxX = qrX + (qrSize - boxSize) / 2f;
                    float boxY = qrY + (qrSize - boxSize) / 2f;

                    using var logoBgPaint = new SKPaint
                    {
                        Color = transparent ? SKColors.White : bgColor,
                        Style = SKPaintStyle.Fill,
                        IsAntialias = true
                    };
                    float boxR = Math.Max(4f, boxSize * 0.16f);
                    canvas.DrawRoundRect(new SKRect(boxX, boxY, boxX + boxSize, boxY + boxSize), boxR, boxR, logoBgPaint);

                    float scale = Math.Min(maxLogoBox / logoBmp.Width, maxLogoBox / logoBmp.Height);
                    float dw = logoBmp.Width * scale;
                    float dh = logoBmp.Height * scale;
                    float dx = qrX + (qrSize - dw) / 2f;
                    float dy = qrY + (qrSize - dh) / 2f;

                    using SKImage logoImg = SKImage.FromBitmap(logoBmp);
                    canvas.DrawImage(logoImg, new SKRect(dx, dy, dx + dw, dy + dh),
                        new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
                }
            }

            if (hasExtraText)
            {
                DrawExtraTextSkia(canvas, extraSnap, extraColor, totalWidth, marginTB, totalHeight - marginTB);
            }

            canvas.Restore();
        }

        byte[] pngBytes = RenderToPngBytes(totalWidth, totalHeight, transparent, DrawOnCanvas);
        string svg = BuildQrSvg(totalWidth, totalHeight, qrX, qrY, qrSize, cellSize, moduleCount, matrix, opt, hasExtraText, marginTB);

        return new RenderedBarcode
        {
            PngBytes = pngBytes,
            SvgContent = svg,
            WidthPx = totalWidth,
            HeightPx = totalHeight,
            DrawVectorAction = DrawOnCanvas
        };
    }

    #region Helpers & SVG Builders

    private static byte[] RenderToPngBytes(int width, int height, bool transparent, Action<SKCanvas, float, float> draw)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKSurface surface = SKSurface.Create(info);
        SKCanvas canvas = surface.Canvas;
        canvas.Clear(transparent ? SKColors.Transparent : SKColors.Empty);
        draw(canvas, 0f, 0f);
        using SKImage image = surface.Snapshot();
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static List<(int Start, int Length, bool IsGuard)> BuildBarRuns(bool[] modules, bool[]? guards)
    {
        var list = new List<(int, int, bool)>();
        int i = 0;
        while (i < modules.Length)
        {
            if (!modules[i])
            {
                i++;
                continue;
            }
            bool g = guards != null && guards[i];
            int start = i;
            while (i < modules.Length && modules[i] && ((guards != null && guards[i]) == g))
            {
                i++;
            }
            list.Add((start, i - start, g));
        }
        return list;
    }

    private static bool[,] ExtractCoreQrMatrix(QRCodeData qrData)
    {
        var list = qrData.ModuleMatrix;
        int rawCount = list.Count;
        int min = rawCount, max = -1;

        for (int r = 0; r < rawCount; r++)
        {
            var row = list[r];
            for (int c = 0; c < row.Count; c++)
            {
                if (row[c])
                {
                    if (r < min) min = r;
                    if (c < min) min = c;
                    if (r > max) max = r;
                    if (c > max) max = c;
                }
            }
        }

        if (max < min)
        {
            return new bool[21, 21];
        }

        int coreSize = max - min + 1;
        var matrix = new bool[coreSize, coreSize];
        for (int r = 0; r < coreSize; r++)
        {
            var row = list[min + r];
            for (int c = 0; c < coreSize; c++)
            {
                matrix[r, c] = row[min + c];
            }
        }
        return matrix;
    }

    private static bool IsInFinderZone(int r, int c, int count)
    {
        if (r < 7 && c < 7) return true;
        if (r < 7 && c >= count - 7) return true;
        if (r >= count - 7 && c < 7) return true;
        return false;
    }

    private static void DrawFinderPatternSkia(SKCanvas canvas, float ox, float oy, float cell, int cornerPct, SKColor fgColor)
    {
        float outerSize = 7f * cell;
        float outerR = cornerPct switch
        {
            >= 100 => 2.2f * cell,
            >= 50 => 1.1f * cell,
            _ => 0f
        };

        using var strokePaint = new SKPaint
        {
            Color = fgColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = cell,
            IsAntialias = cornerPct > 0
        };

        // 7x7 外框中心線落在 0.5*cell ~ 6.5*cell
        var outerRect = new SKRect(ox + 0.5f * cell, oy + 0.5f * cell, ox + outerSize - 0.5f * cell, oy + outerSize - 0.5f * cell);
        if (outerR > 0)
            canvas.DrawRoundRect(outerRect, outerR, outerR, strokePaint);
        else
            canvas.DrawRect(outerRect, strokePaint);

        // 3x3 實心內核 (2*cell ~ 5*cell)
        using var fillPaint = new SKPaint
        {
            Color = fgColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = cornerPct > 0
        };
        var innerRect = new SKRect(ox + 2f * cell, oy + 2f * cell, ox + 5f * cell, oy + 5f * cell);
        float innerR = cornerPct switch
        {
            >= 100 => 1.5f * cell,
            >= 50 => 0.65f * cell,
            _ => 0f
        };

        if (innerR > 0)
            canvas.DrawRoundRect(innerRect, innerR, innerR, fillPaint);
        else
            canvas.DrawRect(innerRect, fillPaint);
    }

    private static void DrawExtraTextSkia(SKCanvas canvas, ExtraTextOptions extra, SKColor color, int totalWidth, float topEdge, float bottomEdge)
    {
        using SKTypeface tf = ResolveTypeface(extra.FontFamily, extra.Bold, extra.Italic);
        using var font = new SKFont(tf, Math.Max(4, extra.FontSize));
        using var paint = new SKPaint { Color = color, IsAntialias = true };

        SKFontMetrics fm = font.Metrics;
        float centerX = totalWidth / 2f;
        float baselineY = extra.Position == VerticalPos.Top
            ? topEdge - fm.Ascent
            : bottomEdge - fm.Descent;

        canvas.DrawText(extra.Text, centerX, baselineY, SKTextAlign.Center, font, paint);

        if (extra.Underline || extra.Strikethrough)
        {
            float w = font.MeasureText(extra.Text);
            float x1 = centerX - w / 2f;
            float x2 = centerX + w / 2f;
            using var linePaint = new SKPaint
            {
                Color = color,
                StrokeWidth = Math.Max(1f, extra.FontSize / 14f),
                IsAntialias = true
            };
            if (extra.Underline)
            {
                float uy = baselineY + Math.Max(2f, extra.FontSize * 0.12f);
                canvas.DrawLine(x1, uy, x2, uy, linePaint);
            }
            if (extra.Strikethrough)
            {
                float sy = baselineY + fm.Ascent * 0.38f;
                canvas.DrawLine(x1, sy, x2, sy, linePaint);
            }
        }
    }

    private static string Build1DSvg(
        int totalWidth, int totalHeight,
        float barsX, float barsY, int barWidth, int barHeight, int barsTotalWidth,
        int guardExtend, bool hasBearer,
        List<(int Start, int Length, bool IsGuard)> runs,
        Barcode1DOptions opt, string displayText, bool hasMainText, bool hasExtraText,
        int marginTB)
    {
        var sb = new StringBuilder(4096);
        string inv(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{totalWidth}\" height=\"{totalHeight}\" viewBox=\"0 0 {totalWidth} {totalHeight}\">");
        if (!opt.TransparentBackground)
        {
            sb.AppendLine($"  <rect width=\"{totalWidth}\" height=\"{totalHeight}\" fill=\"{EscapeXml(opt.BackgroundHex)}\" />");
        }

        string fg = EscapeXml(opt.ForegroundHex);
        sb.AppendLine($"  <g fill=\"{fg}\">");
        foreach (var (start, len, isGuard) in runs)
        {
            float rx = barsX + start * barWidth;
            int rw = len * barWidth;
            int rh = barHeight + (isGuard ? guardExtend : 0);
            sb.AppendLine($"    <rect x=\"{inv(rx)}\" y=\"{inv(barsY)}\" width=\"{rw}\" height=\"{rh}\" />");
        }
        sb.AppendLine("  </g>");

        if (hasBearer)
        {
            float bt = Math.Max(2f, barWidth * 1.5f);
            sb.AppendLine($"  <line x1=\"{inv(barsX)}\" y1=\"{inv(barsY)}\" x2=\"{inv(barsX + barsTotalWidth)}\" y2=\"{inv(barsY)}\" stroke=\"{fg}\" stroke-width=\"{inv(bt)}\" />");
            sb.AppendLine($"  <line x1=\"{inv(barsX)}\" y1=\"{inv(barsY + barHeight)}\" x2=\"{inv(barsX + barsTotalWidth)}\" y2=\"{inv(barsY + barHeight)}\" stroke=\"{fg}\" stroke-width=\"{inv(bt)}\" />");
        }

        if (hasMainText)
        {
            (float tx, string anchor) = opt.TextAlignment switch
            {
                TextAlignMode.Left => (barsX, "start"),
                TextAlignMode.Right => (barsX + barsTotalWidth, "end"),
                _ => (totalWidth / 2f, "middle")
            };
            float ty = opt.TextPosition == VerticalPos.Top
                ? barsY - opt.TextDistance - opt.FontSize * 0.2f
                : barsY + barHeight + opt.TextDistance + opt.FontSize * 0.92f;

            string weight = opt.FontBold ? " font-weight=\"bold\"" : "";
            string style = opt.FontItalic ? " font-style=\"italic\"" : "";
            sb.AppendLine($"  <text x=\"{inv(tx)}\" y=\"{inv(ty)}\" fill=\"{fg}\" font-family=\"{EscapeXml(opt.FontFamily)}, sans-serif\" font-size=\"{opt.FontSize}\" text-anchor=\"{anchor}\"{weight}{style}>{EscapeXml(displayText)}</text>");
        }

        if (hasExtraText)
        {
            AppendExtraTextSvg(sb, opt.ExtraText, totalWidth, marginTB, totalHeight - marginTB);
        }

        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    private static string BuildQrSvg(
        int totalWidth, int totalHeight,
        float qrX, float qrY, int qrSize, float cellSize, int moduleCount,
        bool[,] matrix, QrCodeOptions opt, bool hasExtraText, int marginTB)
    {
        var sb = new StringBuilder(16384);
        string inv(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{totalWidth}\" height=\"{totalHeight}\" viewBox=\"0 0 {totalWidth} {totalHeight}\">");
        if (!opt.TransparentBackground)
        {
            sb.AppendLine($"  <rect width=\"{totalWidth}\" height=\"{totalHeight}\" fill=\"{EscapeXml(opt.BackgroundHex)}\" />");
        }

        string fg = EscapeXml(opt.ForegroundHex);
        int cornerPct = opt.CornerRadiusPercent;

        AppendFinderSvg(sb, qrX, qrY, cellSize, cornerPct, fg);
        AppendFinderSvg(sb, qrX + (moduleCount - 7) * cellSize, qrY, cellSize, cornerPct, fg);
        AppendFinderSvg(sb, qrX, qrY + (moduleCount - 7) * cellSize, cellSize, cornerPct, fg);

        sb.AppendLine($"  <g fill=\"{fg}\">");
        for (int r = 0; r < moduleCount; r++)
        {
            for (int c = 0; c < moduleCount; c++)
            {
                if (!matrix[r, c] || IsInFinderZone(r, c, moduleCount))
                    continue;

                float x = qrX + c * cellSize;
                float y = qrY + r * cellSize;

                if (cornerPct >= 100)
                {
                    sb.AppendLine($"    <circle cx=\"{inv(x + cellSize * 0.5f)}\" cy=\"{inv(y + cellSize * 0.5f)}\" r=\"{inv(cellSize * 0.48f)}\" />");
                }
                else if (cornerPct >= 50)
                {
                    float rad = cellSize * 0.28f;
                    sb.AppendLine($"    <rect x=\"{inv(x + 0.02f * cellSize)}\" y=\"{inv(y + 0.02f * cellSize)}\" width=\"{inv(cellSize * 0.96f)}\" height=\"{inv(cellSize * 0.96f)}\" rx=\"{inv(rad)}\" ry=\"{inv(rad)}\" />");
                }
                else
                {
                    sb.AppendLine($"    <rect x=\"{inv(x)}\" y=\"{inv(y)}\" width=\"{inv(cellSize + 0.2f)}\" height=\"{inv(cellSize + 0.2f)}\" />");
                }
            }
        }
        sb.AppendLine("  </g>");

        if (opt.LogoBytes is { Length: > 0 })
        {
            using SKBitmap? logoBmp = SKBitmap.Decode(opt.LogoBytes);
            if (logoBmp != null && logoBmp.Width > 0 && logoBmp.Height > 0)
            {
                float maxLogoBox = qrSize * 0.22f;
                float pad = Math.Max(2f, qrSize * 0.018f);
                float boxSize = maxLogoBox + pad * 2f;
                float boxX = qrX + (qrSize - boxSize) / 2f;
                float boxY = qrY + (qrSize - boxSize) / 2f;
                float boxR = Math.Max(4f, boxSize * 0.16f);
                string logoBg = opt.TransparentBackground ? "#FFFFFF" : EscapeXml(opt.BackgroundHex);

                sb.AppendLine($"  <rect x=\"{inv(boxX)}\" y=\"{inv(boxY)}\" width=\"{inv(boxSize)}\" height=\"{inv(boxSize)}\" rx=\"{inv(boxR)}\" fill=\"{logoBg}\" />");

                float scale = Math.Min(maxLogoBox / logoBmp.Width, maxLogoBox / logoBmp.Height);
                float dw = logoBmp.Width * scale;
                float dh = logoBmp.Height * scale;
                float dx = qrX + (qrSize - dw) / 2f;
                float dy = qrY + (qrSize - dh) / 2f;

                string b64 = Convert.ToBase64String(opt.LogoBytes);
                sb.AppendLine($"  <image x=\"{inv(dx)}\" y=\"{inv(dy)}\" width=\"{inv(dw)}\" height=\"{inv(dh)}\" href=\"data:image/png;base64,{b64}\" />");
            }
        }

        if (hasExtraText)
        {
            AppendExtraTextSvg(sb, opt.ExtraText, totalWidth, marginTB, totalHeight - marginTB);
        }

        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    private static void AppendFinderSvg(StringBuilder sb, float ox, float oy, float cell, int cornerPct, string fg)
    {
        string inv(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        float outerR = cornerPct switch { >= 100 => 2.2f * cell, >= 50 => 1.1f * cell, _ => 0f };
        float innerR = cornerPct switch { >= 100 => 1.5f * cell, >= 50 => 0.65f * cell, _ => 0f };

        string rxOuter = outerR > 0 ? $" rx=\"{inv(outerR)}\"" : "";
        string rxInner = innerR > 0 ? $" rx=\"{inv(innerR)}\"" : "";

        sb.AppendLine($"  <rect x=\"{inv(ox + 0.5f * cell)}\" y=\"{inv(oy + 0.5f * cell)}\" width=\"{inv(6f * cell)}\" height=\"{inv(6f * cell)}\" fill=\"none\" stroke=\"{fg}\" stroke-width=\"{inv(cell)}\"{rxOuter} />");
        sb.AppendLine($"  <rect x=\"{inv(ox + 2f * cell)}\" y=\"{inv(oy + 2f * cell)}\" width=\"{inv(3f * cell)}\" height=\"{inv(3f * cell)}\" fill=\"{fg}\"{rxInner} />");
    }

    private static void AppendExtraTextSvg(StringBuilder sb, ExtraTextOptions extra, int totalWidth, float topEdge, float bottomEdge)
    {
        string inv(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        float ty = extra.Position == VerticalPos.Top
            ? topEdge + extra.FontSize * 0.88f
            : bottomEdge - extra.FontSize * 0.2f;

        string weight = extra.Bold ? " font-weight=\"bold\"" : "";
        string style = extra.Italic ? " font-style=\"italic\"" : "";

        var decoList = new List<string>();
        if (extra.Underline) decoList.Add("underline");
        if (extra.Strikethrough) decoList.Add("line-through");
        string deco = decoList.Count > 0 ? $" text-decoration=\"{string.Join(" ", decoList)}\"" : "";

        sb.AppendLine($"  <text x=\"{inv(totalWidth / 2f)}\" y=\"{inv(ty)}\" fill=\"{EscapeXml(extra.ColorHex)}\" font-family=\"{EscapeXml(extra.FontFamily)}, sans-serif\" font-size=\"{extra.FontSize}\" text-anchor=\"middle\"{weight}{style}{deco}>{EscapeXml(extra.Text)}</text>");
    }

    private static SKTypeface ResolveTypeface(string familyName, bool bold, bool italic)
    {
        SKFontStyle fontStyle = (bold, italic) switch
        {
            (true, true) => SKFontStyle.BoldItalic,
            (true, false) => SKFontStyle.Bold,
            (false, true) => SKFontStyle.Italic,
            _ => SKFontStyle.Normal
        };

        string lookup = FontAliasMap.TryGetValue(familyName, out string? mapped) ? mapped : familyName;
        SKTypeface? tf = SKTypeface.FromFamilyName(lookup, fontStyle);
        if (tf != null && !string.Equals(tf.FamilyName, lookup, StringComparison.OrdinalIgnoreCase))
        {
            // 若沒對到指定英文名稱，再嘗試微軟正黑體以確保中文字元正常渲染
            SKTypeface? fallback = SKTypeface.FromFamilyName("Microsoft JhengHei", fontStyle);
            if (fallback != null)
            {
                tf.Dispose();
                return fallback;
            }
        }
        return tf ?? SKTypeface.FromFamilyName("Microsoft JhengHei", fontStyle) ?? SKTypeface.Default;
    }

    public static SKColor ParseSkColor(string hex, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string clean = hex.Trim();
        if (!clean.StartsWith('#')) clean = "#" + clean;
        return SKColor.TryParse(clean, out SKColor c) ? c : fallback;
    }

    private static string EscapeXml(string s)
    {
        return s.Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
    }

    #endregion
}
