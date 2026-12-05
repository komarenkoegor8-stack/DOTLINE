using Dotline.Core.Monitoring;

namespace Dotline.Infrastructure;

public sealed class DotlineFileLogger(ApplicationSettingsStore settingsStore) : IAppLogger
{
    private readonly object gate = new();
    private readonly string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DOTLINE", "logs");

    public void LogError(string area, Exception exception) => Write("ERROR", area, exception.ToString());
    public void LogWarning(string area, string message) => Write("WARN", area, message);

    private void Write(string level, string area, string message)
    {
        if (!settingsStore.Load().EnableLogging) return;
        try
        {
            Directory.CreateDirectory(directory);
            lock (gate)
                File.AppendAllText(Path.Combine(directory, $"dotline-{DateTime.Now:yyyyMMdd}.log"),
                    $"{DateTimeOffset.Now:O} [{level}] {area}: {message}{Environment.NewLine}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Logging is best-effort and must never interrupt monitoring or shutdown.
        }
    }
}
