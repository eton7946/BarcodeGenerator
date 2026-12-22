using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BarcodeOceanLocal.Models;

namespace BarcodeOceanLocal.Services;

public sealed class Encoded1DResult
{
    public required bool[] Modules { get; init; }
    public bool[]? GuardMask { get; init; }
    public required string DisplayText { get; init; }
    public bool HasBearerFrame { get; init; }
}

public static class Barcode1DEncoder
{
    // 標準 Code 128 107 組寬度表 (0..105 為 6 段總和 11, 106 STOP 為 7 段總和 13)
    private static readonly string[] Code128Patterns =
    [
        "212222", "222122", "222221", "121223", "121322", "131222", "122213", "122312", "132212", "221213",
        "221312", "231212", "112232", "122132", "122231", "113222", "123122", "123221", "223211", "221132",
        "221231", "213212", "223112", "312131", "311222", "321122", "321221", "312212", "322112", "322211",
        "212123", "212321", "232121", "111323", "131123", "131321", "112313", "132113", "132311", "211313",
        "231113", "231311", "112133", "112331", "132131", "113123", "113321", "133121", "313121", "211331",
        "231131", "213113", "213311", "213131", "311123", "311321", "331121", "312113", "312311", "332111",
        "314111", "221411", "431111", "111224", "111422", "121124", "121421", "141122", "141221", "112214",
        "112412", "122114", "122411", "142112", "142211", "241211", "221114", "413111", "241112", "134111",
        "111242", "121142", "121241", "114212", "124112", "124211", "411212", "421112", "421211", "212141",
        "214121", "412121", "111143", "111341", "131141", "114113", "114311", "411113", "411311", "113141",
        "114131", "311141", "411131", "211412", "211214", "211232", "2331112"
    ];

    private static readonly string[] EanL =
    [
        "0001101", "0011001", "0010011", "0111101", "0100011",
        "0110001", "0101111", "0111011", "0110111", "0001011"
    ];

    private static readonly string[] EanG =
    [
        "0100111", "0110011", "0011011", "0100001", "0011101",
        "0111001", "0000101", "0010001", "0001001", "0010111"
    ];

    private static readonly string[] EanR =
    [
        "1110010", "1100110", "1101100", "1000010", "1011100",
        "1001110", "1010000", "1000100", "1001000", "1110100"
    ];

    private static readonly string[] Ean13Parity =
    [
        "LLLLLL", "LLGLGG", "LLGGLG", "LLGGGL", "LGLLGG",
        "LGGLLG", "LGGGLL", "LGLGLG", "LGLGGL", "LGGLGL"
    ];

    private static readonly Dictionary<char, string> Code39Map = new()
    {
        ['0'] = "101001101101", ['1'] = "110100101011", ['2'] = "101100101011", ['3'] = "110110010101",
        ['4'] = "101001101011", ['5'] = "110100110101", ['6'] = "101100110101", ['7'] = "101001011011",
        ['8'] = "110100101101", ['9'] = "101100101101", ['A'] = "110101001011", ['B'] = "101101001011",
        ['C'] = "110110100101", ['D'] = "101011001011", ['E'] = "110101100101", ['F'] = "101101100101",
        ['G'] = "101010011011", ['H'] = "110101001101", ['I'] = "101101001101", ['J'] = "101011001101",
        ['K'] = "110101010011", ['L'] = "101101010011", ['M'] = "110110101001", ['N'] = "101011010011",
        ['O'] = "110101101001", ['P'] = "101101101001", ['Q'] = "101010110011", ['R'] = "110101011001",
        ['S'] = "101101011001", ['T'] = "101011011001", ['U'] = "110010101011", ['V'] = "100110101011",
        ['W'] = "110011010101", ['X'] = "100101101011", ['Y'] = "110010110101", ['Z'] = "100110110101",
        ['-'] = "100101011011", ['.'] = "110010101101", [' '] = "100110101101", ['$'] = "100100100101",
        ['/'] = "100100101001", ['+'] = "100101001001", ['%'] = "101001001001", ['*'] = "100101101101"
    };

    private static readonly string[] ItfWeights =
    [
        "11221", "21112", "12112", "22111", "11212",
        "21211", "12211", "11122", "21121", "12121"
    ];

    private static readonly Dictionary<char, string> CodabarMap = new()
    {
        ['0'] = "101010011", ['1'] = "101011001", ['2'] = "101001011", ['3'] = "110010101",
        ['4'] = "101101001", ['5'] = "110101001", ['6'] = "100101011", ['7'] = "100101101",
        ['8'] = "100110101", ['9'] = "110100101", ['-'] = "101001101", ['$'] = "101100101",
        [':'] = "1101011011", ['/'] = "1101101011", ['.'] = "1101101101", ['+'] = "1011011011",
        ['A'] = "1011001001", ['B'] = "1001001011", ['C'] = "1010010011", ['D'] = "1010011001"
    };

    public static Encoded1DResult Encode(string rawText, Barcode1DFormat format)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            throw new ArgumentException("請輸入條碼內容。");

        string text = rawText.Trim();

        return format switch
        {
            Barcode1DFormat.CODE128 => EncodeCode128Auto(text, isGs1: false),
            Barcode1DFormat.CODE128A => EncodeCode128A(text),
            Barcode1DFormat.CODE128B => EncodeCode128B(text),
            Barcode1DFormat.CODE128C => EncodeCode128C(text),
            Barcode1DFormat.UCCEAN128 => EncodeCode128Auto(text, isGs1: true),
            Barcode1DFormat.EAN13 => EncodeEan13(text),
            Barcode1DFormat.EAN8 => EncodeEan8(text),
            Barcode1DFormat.UPC => EncodeUpcA(text),
            Barcode1DFormat.CODE39 => EncodeCode39(text),
            Barcode1DFormat.ITF14 => EncodeItf14(text),
            Barcode1DFormat.MSI => EncodeMsi(text, MsiCheckMode.None),
            Barcode1DFormat.MSI10 => EncodeMsi(text, MsiCheckMode.Mod10),
            Barcode1DFormat.MSI11 => EncodeMsi(text, MsiCheckMode.Mod11),
            Barcode1DFormat.MSI1010 => EncodeMsi(text, MsiCheckMode.Mod1010),
            Barcode1DFormat.MSI1110 => EncodeMsi(text, MsiCheckMode.Mod1110),
            Barcode1DFormat.PHARMACODE => EncodePharmacode(text),
            Barcode1DFormat.CODABAR => EncodeCodabar(text),
            _ => throw new NotSupportedException($"尚未支援的條碼格式：{format}")
        };
    }

    #region Code 128 Family

    private static Encoded1DResult EncodeCode128A(string text)
    {
        var codes = new List<int> { 103 }; // START A
        foreach (char c in text)
        {
            int v = Code128ValueA(c);
            if (v < 0)
                throw new ArgumentException($"CODE-128 A 不支援字元 '{c}'（僅支援大寫英文、數字與符號）。");
            codes.Add(v);
        }
        return BuildCode128FromValues(codes, text);
    }

    private static Encoded1DResult EncodeCode128B(string text)
    {
        var codes = new List<int> { 104 }; // START B
        foreach (char c in text)
        {
            int v = Code128ValueB(c);
            if (v < 0)
                throw new ArgumentException($"CODE-128 B 不支援字元 '{c}'（僅支援標準 ASCII 32~127）。");
            codes.Add(v);
        }
        return BuildCode128FromValues(codes, text);
    }

    private static Encoded1DResult EncodeCode128C(string text)
    {
        if (!text.All(char.IsAsciiDigit) || text.Length % 2 != 0)
            throw new ArgumentException("CODE-128 C 僅支援「偶數位數」的純數字（例如 123456）。");

        var codes = new List<int> { 105 }; // START C
        for (int i = 0; i < text.Length; i += 2)
        {
            int pair = (text[i] - '0') * 10 + (text[i + 1] - '0');
            codes.Add(pair);
        }
        return BuildCode128FromValues(codes, text);
    }

    private static Encoded1DResult EncodeCode128Auto(string rawText, bool isGs1)
    {
        string displayText = rawText;
        string clean = isGs1 ? rawText.Replace("(", "").Replace(")", "") : rawText;

        foreach (char c in clean)
        {
            if (c > 127)
                throw new ArgumentException($"CODE-128 不支援非 ASCII 字元 '{c}'（請輸入英數字或標準符號）。");
        }

        var codes = new List<int>();
        int pos = 0;
        int len = clean.Length;

        int initDigits = CountConsecutiveDigits(clean, 0);
        char currentSet;

        if (initDigits >= 4 || (initDigits == len && initDigits >= 2 && initDigits % 2 == 0))
        {
            currentSet = 'C';
            codes.Add(105); // START C
        }
        else if (NeedsSetA(clean, 0))
        {
            currentSet = 'A';
            codes.Add(103); // START A
        }
        else
        {
            currentSet = 'B';
            codes.Add(104); // START B
        }

        if (isGs1)
        {
            codes.Add(102); // FNC1
        }

        while (pos < len)
        {
            if (currentSet == 'C')
            {
                if (pos + 1 < len && char.IsAsciiDigit(clean[pos]) && char.IsAsciiDigit(clean[pos + 1]))
                {
                    codes.Add((clean[pos] - '0') * 10 + (clean[pos + 1] - '0'));
                    pos += 2;
                }
                else
                {
                    if (NeedsSetA(clean, pos))
                    {
                        codes.Add(101); // CODE A
                        currentSet = 'A';
                    }
                    else
                    {
                        codes.Add(100); // CODE B
                        currentSet = 'B';
                    }
                }
            }
            else
            {
                int digits = CountConsecutiveDigits(clean, pos);
                if (digits >= 4 && digits % 2 == 0 || digits >= 6)
                {
                    if (digits % 2 == 1)
                    {
                        // 先用當前集編 1 個數字，讓剩餘偶數個進 Set C
                        codes.Add(currentSet == 'A' ? Code128ValueA(clean[pos]) : Code128ValueB(clean[pos]));
                        pos++;
                    }
                    codes.Add(99); // CODE C
                    currentSet = 'C';
                    continue;
                }

                char ch = clean[pos];
                if (currentSet == 'A')
                {
                    int va = Code128ValueA(ch);
                    if (va >= 0)
                    {
                        codes.Add(va);
                        pos++;
                    }
                    else
                    {
                        codes.Add(100); // CODE B
                        currentSet = 'B';
                    }
                }
                else // Set B
                {
                    int vb = Code128ValueB(ch);
                    if (vb >= 0)
                    {
                        codes.Add(vb);
                        pos++;
                    }
                    else
                    {
                        codes.Add(101); // CODE A
                        currentSet = 'A';
                    }
                }
            }
        }

        return BuildCode128FromValues(codes, displayText);
    }

    private static int Code128ValueA(char c)
    {
        if (c >= 32 && c <= 95) return c - 32;
        if (c >= 0 && c <= 31) return c + 64;
        return -1;
    }

    private static int Code128ValueB(char c)
    {
        if (c >= 32 && c <= 127) return c - 32;
        return -1;
    }

    private static int CountConsecutiveDigits(string s, int start)
    {
        int count = 0;
        while (start + count < s.Length && char.IsAsciiDigit(s[start + count]))
            count++;
        return count;
    }

    private static bool NeedsSetA(string s, int start)
    {
        for (int i = start; i < s.Length; i++)
        {
            if (s[i] < 32) return true;
            if (s[i] >= 96) return false;
        }
        return false;
    }

    private static Encoded1DResult BuildCode128FromValues(List<int> codes, string displayText)
    {
        long checksum = codes[0];
        for (int i = 1; i < codes.Count; i++)
        {
            checksum += (long)i * codes[i];
        }
        codes.Add((int)(checksum % 103));
        codes.Add(106); // STOP

        var modules = new List<bool>(codes.Count * 11 + 2);
        foreach (int code in codes)
        {
            string pat = Code128Patterns[code];
            bool isBar = true;
            foreach (char wChar in pat)
            {
                int width = wChar - '0';
                for (int k = 0; k < width; k++)
                    modules.Add(isBar);
                isBar = !isBar;
            }
        }

        return new Encoded1DResult
        {
            Modules = [.. modules],
            DisplayText = displayText
        };
    }

    #endregion

    #region EAN / UPC Family

    private static int CalcGs1CheckDigit(string digits)
    {
        int sum = 0;
        bool weight3 = true;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            sum += (digits[i] - '0') * (weight3 ? 3 : 1);
            weight3 = !weight3;
        }
        return (10 - (sum % 10)) % 10;
    }

    private static string NormalizeGs1Digits(string input, int dataLen, string formatName)
    {
        if (!input.All(char.IsAsciiDigit))
            throw new ArgumentException($"{formatName} 僅支援純數字 0~9。");

        if (input.Length == dataLen)
        {
            int check = CalcGs1CheckDigit(input);
            return input + (char)('0' + check);
        }
        if (input.Length == dataLen + 1)
        {
            int expected = CalcGs1CheckDigit(input[..dataLen]);
            int actual = input[dataLen] - '0';
            if (expected != actual)
                throw new ArgumentException($"{formatName} 檢核碼不正確：最後一位應為 {expected}（您輸入為 {actual}），或僅輸入前 {dataLen} 位由系統自動計算。");
            return input;
        }

        throw new ArgumentException($"{formatName} 需輸入 {dataLen} 位數字（自動計算檢核碼）或完整 {dataLen + 1} 位數字。");
    }

    private static Encoded1DResult EncodeEan13(string text)
    {
        string full = NormalizeGs1Digits(text, 12, "GTIN-13/EAN-13");
        int first = full[0] - '0';
        string parity = Ean13Parity[first];

        var bits = new StringBuilder(95);
        var guards = new List<bool>(95);

        AppendBits(bits, guards, "101", isGuard: true);
        for (int i = 0; i < 6; i++)
        {
            int d = full[i + 1] - '0';
            AppendBits(bits, guards, parity[i] == 'L' ? EanL[d] : EanG[d], isGuard: false);
        }
        AppendBits(bits, guards, "01010", isGuard: true);
        for (int i = 0; i < 6; i++)
        {
            int d = full[i + 7] - '0';
            AppendBits(bits, guards, EanR[d], isGuard: false);
        }
        AppendBits(bits, guards, "101", isGuard: true);

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(bits.ToString()),
            GuardMask = [.. guards],
            DisplayText = full
        };
    }

    private static Encoded1DResult EncodeEan8(string text)
    {
        string full = NormalizeGs1Digits(text, 7, "GTIN-8/EAN-8");
        var bits = new StringBuilder(67);
        var guards = new List<bool>(67);

        AppendBits(bits, guards, "101", isGuard: true);
        for (int i = 0; i < 4; i++)
            AppendBits(bits, guards, EanL[full[i] - '0'], isGuard: false);
        AppendBits(bits, guards, "01010", isGuard: true);
        for (int i = 4; i < 8; i++)
            AppendBits(bits, guards, EanR[full[i] - '0'], isGuard: false);
        AppendBits(bits, guards, "101", isGuard: true);

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(bits.ToString()),
            GuardMask = [.. guards],
            DisplayText = full
        };
    }

    private static Encoded1DResult EncodeUpcA(string text)
    {
        string full = NormalizeGs1Digits(text, 11, "UPC");
        var bits = new StringBuilder(95);
        var guards = new List<bool>(95);

        AppendBits(bits, guards, "101", isGuard: true);
        for (int i = 0; i < 6; i++)
            AppendBits(bits, guards, EanL[full[i] - '0'], isGuard: i == 0);
        AppendBits(bits, guards, "01010", isGuard: true);
        for (int i = 6; i < 12; i++)
            AppendBits(bits, guards, EanR[full[i] - '0'], isGuard: i == 11);
        AppendBits(bits, guards, "101", isGuard: true);

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(bits.ToString()),
            GuardMask = [.. guards],
            DisplayText = full
        };
    }

    private static void AppendBits(StringBuilder sb, List<bool> guards, string bits, bool isGuard)
    {
        sb.Append(bits);
        for (int i = 0; i < bits.Length; i++)
            guards.Add(isGuard);
    }

    #endregion

    #region Code 39 / ITF-14 / MSI / Pharmacode / Codabar

    private static Encoded1DResult EncodeCode39(string text)
    {
        string upper = text.ToUpperInvariant();
        string core = upper;
        if (core.Length >= 2 && core.StartsWith('*') && core.EndsWith('*'))
            core = core[1..^1];

        if (core.Length == 0)
            throw new ArgumentException("請輸入 CODE-39 條碼內容。");

        foreach (char c in core)
        {
            if (!Code39Map.ContainsKey(c) || c == '*')
                throw new ArgumentException($"CODE-39 不支援字元 '{c}'（支援 A-Z、0-9、空白及 - . $ / + %）。");
        }

        string full = $"*{core}*";
        var sb = new StringBuilder(full.Length * 13);
        for (int i = 0; i < full.Length; i++)
        {
            if (i > 0) sb.Append('0'); // 字元間隙
            sb.Append(Code39Map[full[i]]);
        }

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(sb.ToString()),
            DisplayText = core
        };
    }

    private static Encoded1DResult EncodeItf14(string text)
    {
        string full = NormalizeGs1Digits(text, 13, "ITF-14");
        var modules = new List<bool>(120);

        // Start: 1010
        modules.AddRange([true, false, true, false]);

        for (int i = 0; i < 14; i += 2)
        {
            string barPat = ItfWeights[full[i] - '0'];
            string spacePat = ItfWeights[full[i + 1] - '0'];
            for (int j = 0; j < 5; j++)
            {
                int bw = barPat[j] == '2' ? 2 : 1;
                int sw = spacePat[j] == '2' ? 2 : 1;
                for (int k = 0; k < bw; k++) modules.Add(true);
                for (int k = 0; k < sw; k++) modules.Add(false);
            }
        }

        // End: wide bar (2), narrow space (1), narrow bar (1) -> 1101
        modules.AddRange([true, true, false, true]);

        return new Encoded1DResult
        {
            Modules = [.. modules],
            DisplayText = full,
            HasBearerFrame = true
        };
    }

    private enum MsiCheckMode { None, Mod10, Mod11, Mod1010, Mod1110 }

    private static Encoded1DResult EncodeMsi(string text, MsiCheckMode mode)
    {
        if (!text.All(char.IsAsciiDigit))
            throw new ArgumentException("MSI 系列條碼僅支援純數字 0~9。");

        string data = mode switch
        {
            MsiCheckMode.None => text,
            MsiCheckMode.Mod10 => text + CalcMsiMod10(text),
            MsiCheckMode.Mod11 => text + CalcMsiMod11(text),
            MsiCheckMode.Mod1010 => AppendMod10(text + CalcMsiMod10(text)),
            MsiCheckMode.Mod1110 => AppendMod10(text + CalcMsiMod11(text)),
            _ => text
        };

        var sb = new StringBuilder(data.Length * 12 + 7);
        sb.Append("110"); // Start
        foreach (char c in data)
        {
            int val = c - '0';
            for (int bit = 3; bit >= 0; bit--)
            {
                sb.Append(((val >> bit) & 1) == 1 ? "110" : "100");
            }
        }
        sb.Append("1001"); // End

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(sb.ToString()),
            DisplayText = data
        };
    }

    private static string AppendMod10(string s) => s + CalcMsiMod10(s);

    private static string CalcMsiMod10(string digits)
    {
        int sum = 0;
        bool doubleIt = true;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int d = digits[i] - '0';
            if (doubleIt)
            {
                int doubled = d * 2;
                sum += doubled / 10 + doubled % 10;
            }
            else
            {
                sum += d;
            }
            doubleIt = !doubleIt;
        }
        int check = (10 - (sum % 10)) % 10;
        return check.ToString();
    }

    private static string CalcMsiMod11(string digits)
    {
        int sum = 0;
        int weight = 2;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            sum += (digits[i] - '0') * weight;
            weight = weight == 7 ? 2 : weight + 1;
        }
        int check = (11 - (sum % 11)) % 11;
        return check.ToString();
    }

    private static Encoded1DResult EncodePharmacode(string text)
    {
        if (!int.TryParse(text, out int number) || number < 3 || number > 131070)
            throw new ArgumentException("PHARMACODE 需輸入 3 ~ 131070 之間的純整數。");

        var parts = new List<string>();
        int n = number;
        while (n > 0)
        {
            if (n % 2 == 0)
            {
                parts.Add("111");
                n = (n - 2) / 2;
            }
            else
            {
                parts.Add("1");
                n = (n - 1) / 2;
            }
        }
        parts.Reverse();
        string bits = string.Join("00", parts);

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(bits),
            DisplayText = number.ToString()
        };
    }

    private static Encoded1DResult EncodeCodabar(string text)
    {
        string upper = text.ToUpperInvariant();
        static bool IsStartStop(char c) => c is 'A' or 'B' or 'C' or 'D';

        string display = upper;
        string encodedText = upper;

        if (!IsStartStop(encodedText[0]))
            encodedText = "A" + encodedText;
        if (encodedText.Length < 2 || !IsStartStop(encodedText[^1]))
            encodedText += "A";

        string inner = encodedText[1..^1];
        if (inner.Length == 0)
            throw new ArgumentException("請輸入 CODABAR 條碼資料內容。");

        foreach (char c in inner)
        {
            if (IsStartStop(c) || !CodabarMap.ContainsKey(c))
                throw new ArgumentException($"CODABAR 資料區不支援字元 '{c}'（僅支援 0-9 及 - $ : / . +，起訖字元為 A/B/C/D）。");
        }

        var sb = new StringBuilder(encodedText.Length * 11);
        for (int i = 0; i < encodedText.Length; i++)
        {
            if (i > 0) sb.Append('0');
            sb.Append(CodabarMap[encodedText[i]]);
        }

        return new Encoded1DResult
        {
            Modules = BitsToBoolArray(sb.ToString()),
            DisplayText = display
        };
    }

    #endregion

    private static bool[] BitsToBoolArray(string bits)
    {
        var arr = new bool[bits.Length];
        for (int i = 0; i < bits.Length; i++)
            arr[i] = bits[i] == '1';
        return arr;
    }
}
