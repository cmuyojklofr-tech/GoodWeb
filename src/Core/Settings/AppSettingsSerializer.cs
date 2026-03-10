using System.Text.Json;

namespace GoodWeb.Core.Settings;

public static class AppSettingsSerializer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public static AppSettings LoadOrCreate(string path)
    {
        if (!File.Exists(path))
        {
            var defaults = new AppSettings();
            Save(path, defaults);
            return defaults;
        }

        using var stream = File.OpenRead(path);
        var parsed = JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions);
        return parsed ?? new AppSettings();
    }

    public static void Save(string path, AppSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(path, json);
    }
}
