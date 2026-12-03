using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace SyiOverlay;

internal sealed class WordEntry
{
    public string Word { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public bool IsMeta => Word.StartsWith('/');
    public override string ToString() => Word;
}

/// <summary>Читает словарь из того самого .txt: разделы "N. КАТЕГОРИЯ — K" и строки "NN. слово — описание".</summary>
internal static class WordData
{
    private static readonly Regex HeaderRx = new(@"^\s*(\d+)\.\s+(.+?)\s+—\s+(\d+)\s*$", RegexOptions.Compiled);
    private static readonly Regex EntryRx = new(@"^\s*(\d+)\.\s+(\S+)\s+—\s+(.+?)\s*$", RegexOptions.Compiled);

    public static List<WordEntry> Load(string path)
    {
        var result = new List<WordEntry>();
        string category = string.Empty;

        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.TrimEnd();

            Match header = HeaderRx.Match(line);
            if (header.Success && !line.Contains("...."))
            {
                category = CleanCategory(header.Groups[2].Value.Trim());
                continue;
            }

            Match entry = EntryRx.Match(line);
            if (entry.Success && category.Length > 0)
            {
                result.Add(new WordEntry
                {
                    Word = Shorten(entry.Groups[2].Value.Trim()),
                    Description = entry.Groups[3].Value.Trim(),
                    Category = category
                });
            }
        }

        return result;
    }

    private static string CleanCategory(string name)
    {
        if (name.StartsWith("МЕТА", StringComparison.OrdinalIgnoreCase)) return "МЕТА-СЛОВА";
        if (name.StartsWith("ШПАРГАЛКА", StringComparison.OrdinalIgnoreCase)) return "ШПАРГАЛКА";
        return name;
    }

    /// <summary>Убирает служебные приставки: gun:Remington → Remington.</summary>
    private static string Shorten(string word)
    {
        if (word.StartsWith("gun:", StringComparison.OrdinalIgnoreCase)) return word[4..];
        if (word.StartsWith("melee:", StringComparison.OrdinalIgnoreCase)) return word[6..];
        if (word.StartsWith("food:", StringComparison.OrdinalIgnoreCase)) return word[5..];
        return word;
    }
}
