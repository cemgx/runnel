using System.IO;
using System.Text.Json;
using Runnel.Models;

namespace Runnel.Services;

public static class HistoryStore
{
    private const int MaxStoredItems = 100;

    private static readonly string HistoryPath = Path.Combine(SettingsStore.AppDataDir, "history.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static List<HistoryItem> Load()
    {
        SettingsStore.MigrateLegacyDataIfNeeded();

        try
        {
            if (File.Exists(HistoryPath))
            {
                var json = File.ReadAllText(HistoryPath);
                var items = JsonSerializer.Deserialize<List<HistoryItem>>(json, JsonOptions);
                if (items is not null)
                    return items.Take(MaxStoredItems).ToList();
            }
        }
        catch { }

        return [];
    }

    public static void Save(IEnumerable<HistoryItem> items)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.AppDataDir);
            var trimmed = items.Take(MaxStoredItems).ToList();
            var json = JsonSerializer.Serialize(trimmed, JsonOptions);
            var tempPath = HistoryPath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, HistoryPath, overwrite: true);
        }
        catch { }
    }
}
