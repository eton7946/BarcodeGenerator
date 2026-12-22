using System;
using System.Collections.Generic;

namespace BarcodeOceanLocal.Models;

public enum GeneratorCategory
{
    Barcode1D,
    QrCode
}

public enum WorkMode
{
    Single,
    Batch
}

public enum Barcode1DFormat
{
    CODE128,
    CODE128A,
    CODE128B,
    CODE128C,
    UCCEAN128,
    EAN13,
    EAN8,
    UPC,
    CODE39,
    ITF14,
    MSI,
    MSI10,
    MSI11,
    MSI1010,
    MSI1110,
    PHARMACODE,
    CODABAR
}

public enum LengthUnit
{
    Px,
    Mm,
    Cm,
    Inch
}

public enum TextAlignMode
{
    Left,
    Center,
    Right
}

public enum VerticalPos
{
    Top,
    Bottom
}

public enum QrEccLevel
{
    L,
    M,
    Q,
    H
}

public enum FileNamingMode
{
    ByData,
    ByOrder
}

public enum PdfPaperMode
{
    OneLabelPerPage,
    SeparateFilePerLabel,
    A4Portrait,
    A4Landscape,
    CustomSize
}

public sealed class ExtraTextOptions
{
    public string Text { get; set; } = string.Empty;
    public string FontFamily { get; set; } = "微軟正黑體";
    public int FontSize { get; set; } = 15;
    public bool Bold { get; set; }
    public bool Italic { get; set; }
    public bool Underline { get; set; }
    public bool Strikethrough { get; set; }
    public int Margin { get; set; } = 0;
    public string ColorHex { get; set; } = "#000000";
    public VerticalPos Position { get; set; } = VerticalPos.Bottom;

    public ExtraTextOptions Clone() => (ExtraTextOptions)MemberwiseClone();
}

public sealed class Barcode1DOptions
{
    public Barcode1DFormat Format { get; set; } = Barcode1DFormat.CODE128;
    public int BarHeight { get; set; } = 100;
    public int BarWidth { get; set; } = 2;
    public int MarginTopBottom { get; set; } = 19;
    public int MarginLeftRight { get; set; } = 19;
    public int FontSize { get; set; } = 24;
    public int TextDistance { get; set; } = 0;
    public VerticalPos TextPosition { get; set; } = VerticalPos.Bottom;
    public TextAlignMode TextAlignment { get; set; } = TextAlignMode.Center;
    public string FontFamily { get; set; } = "Lato";
    public bool FontBold { get; set; }
    public bool FontItalic { get; set; }
    public bool ShowText { get; set; } = true;
    public string ForegroundHex { get; set; } = "#000000";
    public string BackgroundHex { get; set; } = "#FFFFFF";
    public bool TransparentBackground { get; set; }
    public LengthUnit Unit { get; set; } = LengthUnit.Px;
    public ExtraTextOptions ExtraText { get; set; } = new() { FontSize = 15 };

    public static Barcode1DOptions CreateDefault(bool isBatch) => new()
    {
        MarginTopBottom = isBatch ? 15 : 19,
        MarginLeftRight = isBatch ? 15 : 19,
        ExtraText = new ExtraTextOptions { FontSize = 15 }
    };

    public Barcode1DOptions Clone()
    {
        var copy = (Barcode1DOptions)MemberwiseClone();
        copy.ExtraText = ExtraText.Clone();
        return copy;
    }
}

public sealed class QrCodeOptions
{
    public int Size { get; set; } = 200;
    public int MarginTopBottom { get; set; } = 15;
    public int MarginLeftRight { get; set; } = 15;
    public QrEccLevel EccLevel { get; set; } = QrEccLevel.Q;
    public int CornerRadiusPercent { get; set; } = 0; // 0, 50, 100
    public string? LogoFilePath { get; set; }
    public byte[]? LogoBytes { get; set; }
    public string ForegroundHex { get; set; } = "#000000";
    public string BackgroundHex { get; set; } = "#FFFFFF";
    public bool TransparentBackground { get; set; }
    public LengthUnit Unit { get; set; } = LengthUnit.Px;
    public ExtraTextOptions ExtraText { get; set; } = new() { FontSize = 23 };

    public static QrCodeOptions CreateDefault() => new()
    {
        ExtraText = new ExtraTextOptions { FontSize = 23 }
    };

    public QrCodeOptions Clone()
    {
        var copy = (QrCodeOptions)MemberwiseClone();
        copy.ExtraText = ExtraText.Clone();
        return copy;
    }
}

public sealed class PdfLayoutOptions
{
    public PdfPaperMode PaperMode { get; set; } = PdfPaperMode.OneLabelPerPage;
    public double CustomWidthMm { get; set; } = 100;
    public double CustomHeightMm { get; set; } = 60;
    public double PageMarginTopMm { get; set; } = 0;
    public double PageMarginBottomMm { get; set; } = 0;
    public double PageMarginLeftMm { get; set; } = 0;
    public double PageMarginRightMm { get; set; } = 0;
    public double LabelGapVerticalMm { get; set; } = 0;
    public double LabelGapHorizontalMm { get; set; } = 0;
    public bool AddCutLines { get; set; }
    public bool AddCropMarks { get; set; }

    public PdfLayoutOptions Clone() => (PdfLayoutOptions)MemberwiseClone();
}

public sealed class BatchExportOptions
{
    public FileNamingMode NamingMode { get; set; } = FileNamingMode.ByData;
    public bool ExportPdf { get; set; } = true;
    public bool ExportPng { get; set; } = true;
    public bool ExportSvg { get; set; } = true;
    public bool ExportXlsx { get; set; } = true;
    public PdfLayoutOptions PdfLayout { get; set; } = new();
}

public sealed class SerialNumberRecord
{
    public string StartText { get; set; } = "SN000000001";
    public string Suffix { get; set; } = string.Empty;
    public int Count { get; set; } = 10;
    public DateTime SavedAt { get; set; } = DateTime.Now;
}

public static class BarcodeCatalog
{
    public static readonly IReadOnlyList<(Barcode1DFormat Format, string DisplayName, string Hint, string Sample)> Formats =
    [
        (Barcode1DFormat.CODE128, "CODE-128", "支援所有 ASCII 英數字與符號（自動最佳化編碼）", "1234567890ABC"),
        (Barcode1DFormat.CODE128A, "CODE-128 A", "支援大寫英文字母、數字與控制字元（不含小寫字母）", "1234567890ABC"),
        (Barcode1DFormat.CODE128B, "CODE-128 B", "支援大小寫英文字母、數字與一般符號", "BarcodeOcean128"),
        (Barcode1DFormat.CODE128C, "CODE-128 C", "僅支援偶數位數的純數字（高密度壓縮編碼）", "123456789012"),
        (Barcode1DFormat.UCCEAN128, "UCC/EAN-128", "GS1-128 物流條碼，自動帶有 FNC1 起始識別碼", "0101234567890128"),
        (Barcode1DFormat.EAN13, "GTIN-13/EAN-13", "需輸入 12 位數字（自動計算第 13 位檢核碼）或完整 13 位數字", "471008841234"),
        (Barcode1DFormat.EAN8, "GTIN-8/EAN-8", "需輸入 7 位數字（自動計算第 8 位檢核碼）或完整 8 位數字", "4710088"),
        (Barcode1DFormat.UPC, "UPC", "UPC-A 格式，需輸入 11 位數字（自動計算檢核碼）或完整 12 位數字", "01234567890"),
        (Barcode1DFormat.CODE39, "CODE-39", "支援大寫英文字母 A-Z、數字 0-9 及 - . $ / + % 與空白", "CODE-39-TEST"),
        (Barcode1DFormat.ITF14, "ITF-14", "外箱物流條碼，需輸入 13 位數字（自動計算第 14 位檢核碼）或 14 位數字", "1471008841234"),
        (Barcode1DFormat.MSI, "MSI", "僅支援純數字 0-9（不含自動校驗碼）", "12345678"),
        (Barcode1DFormat.MSI10, "MSI-10", "僅支援純數字 0-9（自動附加 Mod 10 校驗碼）", "12345678"),
        (Barcode1DFormat.MSI11, "MSI-11", "僅支援純數字 0-9（自動附加 Mod 11 校驗碼）", "12345678"),
        (Barcode1DFormat.MSI1010, "MSI-1010", "僅支援純數字 0-9（自動附加雙重 Mod 10 校驗碼）", "12345678"),
        (Barcode1DFormat.MSI1110, "MSI-1110", "僅支援純數字 0-9（自動附加 Mod 11 + Mod 10 校驗碼）", "12345678"),
        (Barcode1DFormat.PHARMACODE, "PHARMACODE", "醫藥包裝條碼，需輸入 3 ~ 131070 之間的純整數", "12345"),
        (Barcode1DFormat.CODABAR, "CODABAR", "支援數字 0-9、符號 - $ : / . +，可選 A/B/C/D 起訖字元", "A12345678B")
    ];

    public static readonly IReadOnlyList<string> BarcodeFonts =
    [
        "Lato", "Arial", "Roboto", "OCR-B", "Noto Sans",
        "Helvetica", "Times New Roman", "Courier New", "Verdana"
    ];

    public static readonly IReadOnlyList<string> ExtraTextFonts =
    [
        "微軟正黑體", "黑体", "思源黑體", "思源宋體", "蘋方",
        "Noto Sans JP", "Noto Serif JP", "楷書", "宋體",
        "Arial", "Roboto", "Lato", "Noto Sans",
        "Helvetica", "Times New Roman", "Courier New", "Verdana"
    ];

    public static readonly IReadOnlyList<string> PresetColors =
    [
        "#000000", "#333333", "#666666", "#999999", "#CCCCCC", "#FFFFFF",
        "#E53935", "#D81B60", "#8E24AA", "#5E35B1", "#3949AB", "#1E88E5",
        "#039BE5", "#00ACC1", "#00897B", "#43A047", "#7CB342", "#C0CA33",
        "#FDD835", "#FFB300", "#FB8C00", "#F4511E", "#6D4C41", "#546E7A"
    ];

    public static string FormatDimension(int px, LengthUnit unit)
    {
        return unit switch
        {
            LengthUnit.Px => $"{px} px",
            LengthUnit.Mm => $"{px * 25.4 / 96.0:F1} mm",
            LengthUnit.Cm => $"{px * 2.54 / 96.0:F2} cm",
            LengthUnit.Inch => $"{px / 96.0:F2} in",
            _ => $"{px} px"
        };
    }
}
