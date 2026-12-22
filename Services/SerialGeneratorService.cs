using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using BarcodeOceanLocal.Models;

namespace BarcodeOceanLocal.Services;

public static class SerialGeneratorService
{
    private static readonly string ConfigDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BarcodeOceanLocal");

    private static readonly string HistoryPath = Path.Combine(ConfigDir, "serial_history.json");

    public static List<string> Generate(string startText, string fixedSuffix, int count)
    {
        if (string.IsNullOrWhiteSpace(startText))
            throw new ArgumentException("請輸入起始字元（例如：SN000000001）。");
        if (count < 1 || count > 2000)
            throw new ArgumentException("產生數量需介於 1 ~ 2000 之間。");

        string trimmed = startText.Trim();
        string suffix = fixedSuffix?.Trim() ?? string.Empty;

        int digitStart = trimmed.Length;
        while (digitStart > 0 && char.IsAsciiDigit(trimmed[digitStart - 1]))
        {
            digitStart--;
        }

        string prefix;
        BigInteger startNumber;
        int padWidth;

        if (digitStart < trimmed.Length)
        {
            prefix = trimmed[..digitStart];
            string numPart = trimmed[digitStart..];
            padWidth = numPart.Length;
            startNumber = BigInteger.Parse(numPart);
        }
        else
        {
            prefix = trimmed;
            startNumber = BigInteger.One;
            padWidth = 1;
        }

        var results = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            BigInteger current = startNumber + i;
            string numStr = current.ToString().PadLeft(padWidth, '0');
            results.Add($"{prefix}{numStr}{suffix}");
        }

        SaveLastRecord(new SerialNumberRecord
        {
            StartText = trimmed,
            Suffix = suffix,
            Count = count,
            SavedAt = DateTime.Now
        });

        return results;
    }

    public static SerialNumberRecord? LoadLastRecord()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return null;
            string json = File.ReadAllText(HistoryPath);
            return JsonSerializer.Deserialize<SerialNumberRecord>(json);
        }
        catch
        {
            return null;
        }
    }

    private static void SaveLastRecord(SerialNumberRecord record)
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            string json = JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(HistoryPath, json);
        }
        catch
        {
            // 忽略寫入快取失敗
        }
    }
}
