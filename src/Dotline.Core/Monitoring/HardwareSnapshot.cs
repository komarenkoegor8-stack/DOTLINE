namespace Dotline.Core.Monitoring;

public sealed record HardwareSnapshot(
    DateTimeOffset CapturedAt,
    CpuMetrics Cpu,
    GpuMetrics Gpu,
    MemoryMetrics Memory,
    StorageMetrics Storage,
    NetworkMetrics Network,
    BatteryMetrics Battery,
    SystemMetrics System);

public sealed record CpuMetrics(
    MetricReading Name,
    MetricReading Utilization,
    IReadOnlyList<CpuCoreMetric> PerCoreUtilization,
    MetricReading Temperature,
    MetricReading Clock,
    MetricReading CoreCount,
    MetricReading ThreadCount,
    MetricReading Power);

public sealed record CpuCoreMetric(string Name, MetricReading Utilization);

public sealed record GpuMetrics(
    MetricReading Name,
    MetricReading Utilization,
    MetricReading Temperature,
    MetricReading Clock,
    MetricReading MemoryUsed,
    MetricReading MemoryCapacity,
    MetricReading Power);

public sealed record MemoryMetrics(
    MetricReading Total,
    MetricReading Used,
    MetricReading Available,
    MetricReading Utilization);

public sealed record StorageMetrics(
    MetricReading Name,
    MetricReading ReadSpeed,
    MetricReading WriteSpeed,
    MetricReading Activity,
    MetricReading Temperature,
    MetricReading Used,
    MetricReading Capacity);

public sealed record NetworkMetrics(
    MetricReading Adapter,
    MetricReading DownloadSpeed,
    MetricReading UploadSpeed);

public sealed record BatteryMetrics(
    MetricReading Charge,
    MetricReading State);

public sealed record SystemMetrics(
    MetricReading WindowsVersion,
    MetricReading Uptime,
    MetricReading CpuName,
    MetricReading GpuName);

public static class HardwareSnapshotDefaults
{
    public static HardwareSnapshot Unavailable(DateTimeOffset timestamp, string reason)
    {
        MetricReading Missing(string unit, string source) => MetricReading.Unavailable(unit, source, timestamp, reason);

        var cpuName = Missing(string.Empty, "CPU discovery");
        var gpuName = Missing(string.Empty, "GPU discovery");

        return new HardwareSnapshot(
            timestamp,
            new CpuMetrics(cpuName, Missing("%", "Windows CPU counters"), [], Missing("°C", "LibreHardwareMonitor"),
                Missing("MHz", "LibreHardwareMonitor"), Missing("cores", "Windows system information"),
                Missing("threads", "Windows system information"), Missing("W", "LibreHardwareMonitor")),
            new GpuMetrics(gpuName, Missing("%", "LibreHardwareMonitor"), Missing("°C", "LibreHardwareMonitor"),
                Missing("MHz", "LibreHardwareMonitor"), Missing("GB", "LibreHardwareMonitor"),
                Missing("GB", "LibreHardwareMonitor"), Missing("W", "LibreHardwareMonitor")),
            new MemoryMetrics(Missing("GB", "GlobalMemoryStatusEx"), Missing("GB", "GlobalMemoryStatusEx"),
                Missing("GB", "GlobalMemoryStatusEx"), Missing("%", "GlobalMemoryStatusEx")),
            new StorageMetrics(Missing(string.Empty, "Windows volume information"), Missing("MB/s", "LibreHardwareMonitor"),
                Missing("MB/s", "LibreHardwareMonitor"), Missing("%", "LibreHardwareMonitor"),
                Missing("°C", "LibreHardwareMonitor"), Missing("GB", "Windows volume information"),
                Missing("GB", "Windows volume information")),
            new NetworkMetrics(Missing(string.Empty, "Windows network interfaces"),
                Missing("MB/s", "Windows network interfaces"), Missing("MB/s", "Windows network interfaces")),
            new BatteryMetrics(Missing("%", "GetSystemPowerStatus"), Missing(string.Empty, "GetSystemPowerStatus")),
            new SystemMetrics(Missing(string.Empty, "RtlGetVersion"), Missing("hours", "GetTickCount64"), cpuName, gpuName));
    }
}
