using Microsoft.Win32;
using System.Reflection;
using System.Security;
using System.Runtime.Versioning;

namespace Dotline.Infrastructure;

[SupportedOSPlatform("windows")]
public sealed class WindowsStartupManager
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string SettingsKeyPath = @"Software\DOTLINE";
    private const string RunValueName = "DOTLINE";

    public bool IsStartWithWindowsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                return key?.GetValue(RunValueName) is string;
            }
            catch (Exception exception) when (IsRegistryException(exception))
            {
                return false;
            }
        }
    }

    public bool MinimizeToTrayEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(SettingsKeyPath, writable: false);
                var value = key?.GetValue("MinimizeToTray");
                return value is not int enabled || enabled != 0;
            }
            catch (Exception exception) when (IsRegistryException(exception))
            {
                return true;
            }
        }
    }

    public bool TrySetMinimizeToTray(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKeyPath, writable: true);
            key?.SetValue("MinimizeToTray", enabled ? 1 : 0, RegistryValueKind.DWord);
            return key is not null;
        }
        catch (Exception exception) when (IsRegistryException(exception))
        {
            return false;
        }
    }

    public bool TrySetStartWithWindows(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                return false;
            }

            if (!enabled)
            {
                key.DeleteValue(RunValueName, throwOnMissingValue: false);
                return true;
            }

            var processPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(processPath))
            {
                return false;
            }

            var assemblyFileName = $"{Assembly.GetExecutingAssembly().GetName().Name}.dll";
            var command = Path.GetFileNameWithoutExtension(processPath).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
                ? $"{Quote(processPath)} {Quote(Path.Combine(AppContext.BaseDirectory, assemblyFileName))}"
                : Quote(processPath);
            key.SetValue(RunValueName, command, RegistryValueKind.String);
            return true;
        }
        catch (Exception exception) when (IsRegistryException(exception))
        {
            return false;
        }
    }

    private static string Quote(string value) => $"\"{value.Replace("\"", "\\\"")}\"";

    private static bool IsRegistryException(Exception exception) =>
        exception is UnauthorizedAccessException or SecurityException or IOException or ArgumentException or
            InvalidOperationException or PlatformNotSupportedException;
}
