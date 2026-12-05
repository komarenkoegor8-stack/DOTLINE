namespace Dotline.Core.Monitoring;

public interface IHardwareMonitoringService : IAsyncDisposable
{
    HardwareSnapshot CurrentSnapshot { get; }
    event EventHandler<HardwareSnapshot>? SnapshotUpdated;
    Task StartAsync(CancellationToken cancellationToken = default);
}
