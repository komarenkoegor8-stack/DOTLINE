namespace Dotline.Core.Monitoring;

public interface IAppLogger
{
    void LogError(string area, Exception exception);
    void LogWarning(string area, string message);
}
