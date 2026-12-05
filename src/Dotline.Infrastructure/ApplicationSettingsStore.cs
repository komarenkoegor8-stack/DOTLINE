using System.Text.Json;

namespace Dotline.Infrastructure;

public sealed class ApplicationSettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DOTLINE", "settings.json");

    public ApplicationSettings Load()
    {
        try
        {
            if (!File.Exists(path)) return new ApplicationSettings();
            return (JsonSerializer.Deserialize<ApplicationSettings>(File.ReadAllText(path)) ?? new ApplicationSettings()).Normalize();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new ApplicationSettings();
        }
    }

    public void Save(ApplicationSettings settings)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings.Normalize(), Options));
        File.Move(temporaryPath, path, overwrite: true);
    }
}
