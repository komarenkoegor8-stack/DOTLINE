using System.Text.Json;

namespace Dotline.Infrastructure;

public sealed class WidgetSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DOTLINE", "widget-settings.json");

    public WidgetSettings Load()
    {
        try
        {
            if (!File.Exists(settingsPath))
            {
                return new WidgetSettings();
            }

            return JsonSerializer.Deserialize<WidgetSettings>(File.ReadAllText(settingsPath)) ?? new WidgetSettings();
        }
        catch (IOException)
        {
            return new WidgetSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new WidgetSettings();
        }
        catch (JsonException)
        {
            return new WidgetSettings();
        }
    }

    public void Save(WidgetSettings settings)
    {
        var directory = Path.GetDirectoryName(settingsPath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = settingsPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, SerializerOptions));
        File.Move(temporaryPath, settingsPath, overwrite: true);
    }
}
