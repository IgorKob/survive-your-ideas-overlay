using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SyiOverlay;

internal sealed class AppSettings
{
    public bool SendEnter { get; set; } = true;
    public bool PrefixSlash { get; set; }
    public bool PreOpenChat { get; set; }
    public bool TopMost { get; set; } = true;
    public bool FavoriteHotkeys { get; set; } = true;
    public int CharDelayMs { get; set; } = 150;
    public bool SmoothScroll { get; set; } = true;
    public bool Transitions { get; set; } = true;
    public bool Vignette { get; set; } = false;
    public bool AsciiArt { get; set; } = false;
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public List<string> Favorites { get; set; } = new();
    public List<string> Recent { get; set; } = new();
    public int Opacity { get; set; } = 100;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
                if (loaded != null)
                {
                    loaded.Favorites ??= new List<string>();
                    loaded.Recent ??= new List<string>();
                    return loaded;
                }
            }
        }
        catch
        {
            // битый settings.json — просто начинаем с настроек по умолчанию
        }

        return new AppSettings();
    }

    public void Save(string path)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
        }
        catch
        {
            // не критично
        }
    }

    public bool IsFavorite(string word) => Favorites.Contains(word);

    public void PushRecent(string word)
    {
        Recent.RemoveAll(w => string.Equals(w, word, StringComparison.OrdinalIgnoreCase));
        Recent.Insert(0, word);
        if (Recent.Count > 10) Recent.RemoveRange(10, Recent.Count - 10);
    }

    public void ToggleFavorite(string word)
    {
        if (!Favorites.Remove(word)) Favorites.Add(word);
    }
}
