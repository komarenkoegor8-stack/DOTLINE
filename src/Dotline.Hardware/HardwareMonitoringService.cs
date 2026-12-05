using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Management;
using Dotline.Core.Monitoring;
using LibreHardwareMonitor.Hardware;

namespace Dotline.Hardware;

[SupportedOSPlatform("windows")]
public sealed class HardwareMonitoringService : IHardwareMonitoringService
{
    private const double BytesPerGigabyte = 1024d * 1024d * 1024d;
    private const double BytesPerMegabyte = 1024d * 1024d;
    private TimeSpan pollingInterval;
    private PeriodicTimer? pollingTimer;
    private readonly IAppLogger? logger;
    private string? lastLoggedHardwareError;
    private readonly CancellationTokenSource stopSource = new();
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Computer computer = new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsStorageEnabled = true,
        IsBatteryEnabled = true
    };

    private HardwareSnapshot currentSnapshot;
    private Task? worker;
    private bool computerOpened;
    private string? hardwareOpenError;
    private HardwareMetadata metadata = HardwareMetadata.Empty;
    private CpuTimes? previousCpuTimes;
    private NetworkTotals? previousNetworkTotals;
    private DateTimeOffset? previousNetworkTime;
    private int startRequested;
    private int disposed;

    public HardwareMonitoringService(TimeSpan? pollingInterval = null, IAppLogger? logger = null)
    {
        this.pollingInterval = pollingInterval ?? TimeSpan.FromSeconds(1);
        this.logger = logger;
        if (this.pollingInterval < TimeSpan.FromMilliseconds(250))
        {
            throw new ArgumentOutOfRangeException(nameof(pollingInterval), "Polling must be at least 250 ms.");
        }

        currentSnapshot = HardwareSnapshotDefaults.Unavailable(DateTimeOffset.UtcNow, "Monitoring has not started.");
    }

    public HardwareSnapshot CurrentSnapshot => Volatile.Read(ref currentSnapshot);
    public TimeSpan PollingInterval => pollingInterval;
    public event EventHandler<HardwareSnapshot>? SnapshotUpdated;

    public void SetPollingInterval(TimeSpan interval)
    {
        if (interval < TimeSpan.FromMilliseconds(250) || interval > TimeSpan.FromSeconds(5))
            throw new ArgumentOutOfRangeException(nameof(interval), "Polling interval must be between 250 ms and 5 seconds.");
        pollingInterval = interval;
        if (pollingTimer is not null) pollingTimer.Period = interval;
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref startRequested, 1) == 0)
        {
            worker = Task.Run(() => PollAsync(stopSource.Token), CancellationToken.None);
        }

        await started.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task PollAsync(CancellationToken cancellationToken)
    {
        try
        {
            try
            {
                computer.Open();
                computerOpened = true;
            }
            catch (Exception exception)
            {
                RecordHardwareError(DescribeSensorFailure(exception));
            }

            try
            {
                metadata = ReadHardwareMetadata();
            }
            catch (Exception)
            {
                metadata = HardwareMetadata.Empty;
            }

            using var timer = new PeriodicTimer(pollingInterval);
            pollingTimer = timer;
            do
            {
                HardwareSnapshot snapshot;
                try
                {
                    snapshot = CaptureSnapshot(DateTimeOffset.UtcNow);
                }
                catch (Exception exception)
                {
                    RecordHardwareError(exception.Message);
                    snapshot = HardwareSnapshotDefaults.Unavailable(DateTimeOffset.UtcNow,
                        $"A system metric source failed: {exception.Message}");
                }

                Volatile.Write(ref currentSnapshot, snapshot);
                SnapshotUpdated?.Invoke(this, snapshot);
                started.TrySetResult();
            }
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false));
            pollingTimer = null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            started.TrySetCanceled(cancellationToken);
        }
        catch (Exception exception)
        {
            logger?.LogError("Hardware monitoring", exception);
            var snapshot = HardwareSnapshotDefaults.Unavailable(DateTimeOffset.UtcNow,
                $"Monitoring stopped after an error: {exception.Message}");
            Volatile.Write(ref currentSnapshot, snapshot);
            started.TrySetResult();
        }
        finally
        {
            pollingTimer = null;
            if (computerOpened)
            {
                try
                {
                    computer.Close();
                }
                catch
                {
                    // Closing hardware providers must not prevent application shutdown.
                }
            }
        }
    }

    private void RecordHardwareError(string error)
    {
        hardwareOpenError = error;
        if (string.Equals(lastLoggedHardwareError, error, StringComparison.Ordinal)) return;
        lastLoggedHardwareError = error;
        logger?.LogWarning("Hardware sensors", error);
    }

    private HardwareSnapshot CaptureSnapshot(DateTimeOffset timestamp)
    {
        var allHardware = computerOpened
            ? computer.Hardware.SelectMany(Flatten).ToArray()
            : [];

        if (computerOpened)
        {
            try
            {
                computer.Accept(new UpdateVisitor(exception => RecordHardwareError(DescribeSensorFailure(exception))));
            }
            catch (Exception exception)
            {
                RecordHardwareError(DescribeSensorFailure(exception));
            }
        }

        var sensors = allHardware.SelectMany(hardware => hardware.Sensors.Select(sensor => (Hardware: hardware, Sensor: sensor))).ToArray();
        var cpuHardware = allHardware.Where(hardware => hardware.HardwareType == HardwareType.Cpu).ToArray();
        var gpuHardware = allHardware.Where(hardware => hardware.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel).ToArray();
        var storageHardware = allHardware.Where(hardware => hardware.HardwareType == HardwareType.Storage).ToArray();

        return new HardwareSnapshot(
            timestamp,
            ReadCpu(timestamp, cpuHardware, sensors),
            ReadGpu(timestamp, gpuHardware, sensors),
            ReadMemory(timestamp),
            ReadStorage(timestamp, storageHardware, sensors),
            ReadNetwork(timestamp),
            ReadBattery(timestamp),
            ReadSystem(timestamp, cpuHardware, gpuHardware));
    }

    private CpuMetrics ReadCpu(DateTimeOffset timestamp, IHardware[] cpuHardware,
        (IHardware Hardware, ISensor Sensor)[] sensors)
    {
        var cpuSensors = sensors.Where(item => item.Hardware.HardwareType == HardwareType.Cpu).ToArray();
        var name = metadata.CpuName ?? cpuHardware.FirstOrDefault()?.Name;
        var nameMetric = name is null
            ? Missing(string.Empty, "CPU discovery", timestamp, "The CPU name is not available from WMI or LibreHardwareMonitor.")
            : MetricReading.Text(name, metadata.CpuName is null ? "LibreHardwareMonitor / CPU" : "WMI / Win32_Processor.Name", timestamp);

        var perCore = cpuSensors
            .Where(item => item.Sensor.SensorType == SensorType.Load
                && item.Sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)
                && !item.Sensor.Name.Contains("Max", StringComparison.OrdinalIgnoreCase))
            .Select(item => new CpuCoreMetric(item.Sensor.Name, ReadSensor(item, "%", timestamp)))
            .Where(core => core.Utilization.IsAvailable)
            .OrderBy(core => cpuSensors.First(item => item.Sensor.Name == core.Name).Sensor.Index)
            .ToArray();

        var temperature = SelectSensor(cpuSensors, SensorType.Temperature,
            sensor => sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase)
                || sensor.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase)
                || sensor.Name.Contains("Tdie", StringComparison.OrdinalIgnoreCase),
            preferMatch: true, unit: "°C", timestamp, selectMaximum: true,
            isValid: value => value > 0 && value <= 150);
        var clock = SelectSensor(cpuSensors, SensorType.Clock,
            sensor => sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase),
            preferMatch: true, unit: "MHz", timestamp, selectMaximum: true,
            isValid: value => value >= 100 && value <= 10_000);
        var power = SelectSensor(cpuSensors, SensorType.Power,
            sensor => sensor.Name.Contains("Package", StringComparison.OrdinalIgnoreCase),
            preferMatch: true, unit: "W", timestamp, selectMaximum: true,
            isValid: value => value > 0 && value <= 1_000);

        return new CpuMetrics(
            nameMetric,
            ReadCpuUtilization(timestamp),
            perCore,
            temperature,
            clock,
            metadata.CoreCount > 0
                ? MetricReading.Numeric(metadata.CoreCount, "cores", "WMI / Win32_Processor.NumberOfCores", timestamp)
                : Missing("cores", "WMI / Win32_Processor.NumberOfCores", timestamp, "Core count is unavailable."),
            metadata.ThreadCount > 0
                ? MetricReading.Numeric(metadata.ThreadCount, "threads", "WMI / Win32_Processor.NumberOfLogicalProcessors", timestamp)
                : MetricReading.Numeric(Environment.ProcessorCount, "threads", "Environment.ProcessorCount", timestamp),
            power);
    }

    private MetricReading ReadCpuUtilization(DateTimeOffset timestamp)
    {
        if (!WindowsNativeMetrics.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            previousCpuTimes = null;
            return Missing("%", "Windows / GetSystemTimes", timestamp, "Windows CPU counters could not be read.");
        }

        var current = new CpuTimes(idle.ToUInt64(), kernel.ToUInt64(), user.ToUInt64());
        var previous = previousCpuTimes;
        previousCpuTimes = current;

        if (previous is null || current.Idle < previous.Idle || current.Kernel < previous.Kernel || current.User < previous.User)
        {
            return Missing("%", "Windows / GetSystemTimes", timestamp, "Waiting for the first CPU counter interval.");
        }

        var utilization = MetricCalculations.CalculateCpuUtilization(
            current.Idle - previous.Idle,
            current.Kernel - previous.Kernel,
            current.User - previous.User);

        return utilization is double value
            ? MetricReading.Numeric(value, "%", "Windows / GetSystemTimes", timestamp)
            : Missing("%", "Windows / GetSystemTimes", timestamp, "The CPU counters did not provide a valid interval.");
    }

    private GpuMetrics ReadGpu(DateTimeOffset timestamp, IHardware[] gpuHardware,
        (IHardware Hardware, ISensor Sensor)[] sensors)
    {
        var gpuSensors = sensors.Where(item => item.Hardware.HardwareType is HardwareType.GpuAmd or HardwareType.GpuNvidia or HardwareType.GpuIntel).ToArray();
        var firstGpu = gpuHardware.FirstOrDefault();
        var gpuName = firstGpu?.Name ?? metadata.GpuName;
        var nameMetric = gpuName is null
            ? Missing(string.Empty, "GPU discovery", timestamp, "No display adapter name was returned by WMI or LibreHardwareMonitor.")
            : MetricReading.Text(gpuName, firstGpu is null ? "WMI / Win32_VideoController.Name" : $"LibreHardwareMonitor / {firstGpu.Identifier}", timestamp);

        var usage = SelectSensor(gpuSensors, SensorType.Load,
            sensor => sensor.Name.Contains("GPU Core", StringComparison.OrdinalIgnoreCase)
                || sensor.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase),
            preferMatch: true, unit: "%", timestamp, selectMaximum: true);
        var temperature = SelectSensor(gpuSensors, SensorType.Temperature, _ => false,
            preferMatch: false, unit: "°C", timestamp, selectMaximum: true,
            isValid: value => value > 0 && value <= 150);
        var clock = SelectSensor(gpuSensors, SensorType.Clock, _ => false,
            preferMatch: false, unit: "MHz", timestamp, selectMaximum: true,
            isValid: value => value >= 100 && value <= 10_000);
        var power = SelectSensor(gpuSensors, SensorType.Power,
            sensor => sensor.Name.Contains("GPU", StringComparison.OrdinalIgnoreCase),
            preferMatch: false, unit: "W", timestamp, selectMaximum: true,
            isValid: value => value > 0 && value <= 2_000);
        var memoryUsed = SelectDataSensor(gpuSensors, new[] { "memory used", "used memory" }, timestamp);
        var memoryCapacity = SelectDataSensor(gpuSensors, new[] { "memory total", "total memory", "memory capacity" }, timestamp);

        return new GpuMetrics(nameMetric, usage, temperature, clock, memoryUsed, memoryCapacity, power);
    }

    private MemoryMetrics ReadMemory(DateTimeOffset timestamp)
    {
        var memory = WindowsNativeMetrics.MemoryStatusEx.Create();
        if (!WindowsNativeMetrics.GlobalMemoryStatusEx(ref memory) || memory.TotalPhysical == 0)
        {
            var reason = "Windows could not read physical-memory totals.";
            return new MemoryMetrics(Missing("GB", "Windows / GlobalMemoryStatusEx", timestamp, reason),
                Missing("GB", "Windows / GlobalMemoryStatusEx", timestamp, reason),
                Missing("GB", "Windows / GlobalMemoryStatusEx", timestamp, reason),
                Missing("%", "Windows / GlobalMemoryStatusEx", timestamp, reason));
        }

        var total = memory.TotalPhysical / BytesPerGigabyte;
        var available = Math.Min(memory.AvailablePhysical, memory.TotalPhysical) / BytesPerGigabyte;
        var used = total - available;
        var source = "Windows / GlobalMemoryStatusEx";
        return new MemoryMetrics(
            MetricReading.Numeric(total, "GB", source, timestamp),
            MetricReading.Numeric(used, "GB", source, timestamp),
            MetricReading.Numeric(available, "GB", source, timestamp),
            MetricReading.Numeric(used * 100d / total, "%", source, timestamp));
    }

    private StorageMetrics ReadStorage(DateTimeOffset timestamp, IHardware[] storageHardware,
        (IHardware Hardware, ISensor Sensor)[] sensors)
    {
        var volumes = DriveInfo.GetDrives()
            .Where(drive => drive.DriveType == DriveType.Fixed)
            .Select(drive => TryReadDrive(drive))
            .Where(drive => drive is not null)
            .Cast<DriveReading>()
            .OrderByDescending(drive => string.Equals(drive.Name, Environment.GetEnvironmentVariable("SystemDrive"), StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var selectedVolume = volumes.FirstOrDefault();
        var name = selectedVolume is null
            ? Missing(string.Empty, "Windows / DriveInfo", timestamp, "No ready fixed volume is available.")
            : MetricReading.Text(selectedVolume.Name, "Windows / DriveInfo.Name", timestamp);
        var used = selectedVolume is null
            ? Missing("GB", "Windows / DriveInfo", timestamp, "No ready fixed volume is available.")
            : MetricReading.Numeric(selectedVolume.UsedBytes / BytesPerGigabyte, "GB", $"Windows / DriveInfo {selectedVolume.Name}", timestamp);
        var capacity = selectedVolume is null
            ? Missing("GB", "Windows / DriveInfo", timestamp, "No ready fixed volume is available.")
            : MetricReading.Numeric(selectedVolume.TotalBytes / BytesPerGigabyte, "GB", $"Windows / DriveInfo {selectedVolume.Name}", timestamp);

        var storageSensors = sensors.Where(item => item.Hardware.HardwareType == HardwareType.Storage).ToArray();
        var read = SelectSensor(storageSensors, SensorType.Throughput,
            sensor => sensor.Name.Contains("read", StringComparison.OrdinalIgnoreCase), true, "MB/s", timestamp,
            selectMaximum: false, scale: 1d / BytesPerMegabyte);
        var write = SelectSensor(storageSensors, SensorType.Throughput,
            sensor => sensor.Name.Contains("write", StringComparison.OrdinalIgnoreCase), true, "MB/s", timestamp,
            selectMaximum: false, scale: 1d / BytesPerMegabyte);
        var activity = SelectSensor(storageSensors, SensorType.Load,
            sensor => sensor.Name.Contains("activity", StringComparison.OrdinalIgnoreCase)
                || sensor.Name.Contains("load", StringComparison.OrdinalIgnoreCase),
            true, "%", timestamp, selectMaximum: false);
        var temperature = SelectSensor(storageSensors, SensorType.Temperature, _ => false,
            false, "°C", timestamp, selectMaximum: true,
            isValid: value => value > 0 && value <= 100);

        var discoveredStorage = storageHardware.FirstOrDefault();
        var fallbackName = discoveredStorage?.Name;
        if (!name.IsAvailable && fallbackName is not null)
        {
            name = MetricReading.Text(fallbackName, $"LibreHardwareMonitor / {discoveredStorage!.Identifier}", timestamp);
        }

        return new StorageMetrics(name, read, write, activity, temperature, used, capacity);
    }

    private NetworkMetrics ReadNetwork(DateTimeOffset timestamp)
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up
                && network.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Select(TryReadNetwork)
            .Where(network => network is not null)
            .Cast<NetworkReading>()
            .ToArray();

        if (interfaces.Length == 0)
        {
            previousNetworkTotals = null;
            previousNetworkTime = null;
            const string reason = "No active network interface is available.";
            return new NetworkMetrics(Missing(string.Empty, "Windows / NetworkInterface", timestamp, reason),
                Missing("MB/s", "Windows / NetworkInterface", timestamp, reason),
                Missing("MB/s", "Windows / NetworkInterface", timestamp, reason));
        }

        var current = new NetworkTotals(
            interfaces.Aggregate(0UL, (sum, item) => SaturatingAdd(sum, item.BytesReceived)),
            interfaces.Aggregate(0UL, (sum, item) => SaturatingAdd(sum, item.BytesSent)));
        var adapterNames = string.Join(", ", interfaces.Select(item => item.Name));
        var adapterMetric = MetricReading.Text(adapterNames, "Windows / NetworkInterface.GetAllNetworkInterfaces", timestamp);
        var previous = previousNetworkTotals;
        var previousTime = previousNetworkTime;
        previousNetworkTotals = current;
        previousNetworkTime = timestamp;

        if (previous is null || previousTime is null)
        {
            const string reason = "Waiting for the first network counter interval.";
            return new NetworkMetrics(adapterMetric,
                Missing("MB/s", adapterNames, timestamp, reason),
                Missing("MB/s", adapterNames, timestamp, reason));
        }

        var elapsed = timestamp - previousTime.Value;
        var download = MetricCalculations.CalculateBytesPerSecond(previous.BytesReceived, current.BytesReceived, elapsed);
        var upload = MetricCalculations.CalculateBytesPerSecond(previous.BytesSent, current.BytesSent, elapsed);
        return new NetworkMetrics(adapterMetric,
            download is double receiveRate
                ? MetricReading.Numeric(receiveRate / BytesPerMegabyte, "MB/s", $"Windows network adapters / {adapterNames}", timestamp)
                : Missing("MB/s", adapterNames, timestamp, "Network counters reset or the interval was invalid."),
            upload is double sendRate
                ? MetricReading.Numeric(sendRate / BytesPerMegabyte, "MB/s", $"Windows network adapters / {adapterNames}", timestamp)
                : Missing("MB/s", adapterNames, timestamp, "Network counters reset or the interval was invalid."));
    }

    private BatteryMetrics ReadBattery(DateTimeOffset timestamp)
    {
        if (!WindowsNativeMetrics.GetSystemPowerStatus(out var powerStatus))
        {
            const string reason = "Windows could not read battery status.";
            return new BatteryMetrics(Missing("%", "Windows / GetSystemPowerStatus", timestamp, reason),
                Missing(string.Empty, "Windows / GetSystemPowerStatus", timestamp, reason));
        }

        if ((powerStatus.BatteryFlag & 128) != 0)
        {
            const string reason = "No battery is present.";
            return new BatteryMetrics(Missing("%", "Windows / GetSystemPowerStatus", timestamp, reason),
                Missing(string.Empty, "Windows / GetSystemPowerStatus", timestamp, reason));
        }

        var charge = powerStatus.BatteryLifePercent <= 100
            ? MetricReading.Numeric(powerStatus.BatteryLifePercent, "%", "Windows / GetSystemPowerStatus.BatteryLifePercent", timestamp)
            : Missing("%", "Windows / GetSystemPowerStatus.BatteryLifePercent", timestamp, "Windows did not provide a charge percentage.");

        var state = powerStatus.BatteryFlag == 255
            ? Missing(string.Empty, "Windows / GetSystemPowerStatus.BatteryFlag", timestamp, "Windows did not provide a charging state.")
            : MetricReading.Text((powerStatus.BatteryFlag & 8) != 0
                ? "Charging"
                : powerStatus.AcLineStatus == 1 ? "Plugged in" : "Discharging",
                "Windows / GetSystemPowerStatus", timestamp);

        return new BatteryMetrics(charge, state);
    }

    private SystemMetrics ReadSystem(DateTimeOffset timestamp, IHardware[] cpuHardware, IHardware[] gpuHardware)
    {
        MetricReading windows;
        try
        {
            var version = WindowsNativeMetrics.OsVersionInfo.Create();
            var status = WindowsNativeMetrics.RtlGetVersion(ref version);
            windows = status == 0
                ? MetricReading.Text($"Windows {version.MajorVersion}.{version.MinorVersion} (build {version.BuildNumber})",
                    "Windows / RtlGetVersion", timestamp)
                : Missing(string.Empty, "Windows / RtlGetVersion", timestamp, $"Windows version query returned status {status}.");
        }
        catch (Exception exception)
        {
            windows = Missing(string.Empty, "Windows / RtlGetVersion", timestamp, exception.Message);
        }

        MetricReading uptime;
        try
        {
            uptime = MetricReading.Numeric(WindowsNativeMetrics.GetTickCount64() / 3_600_000d,
                "hours", "Windows / GetTickCount64", timestamp);
        }
        catch (Exception exception)
        {
            uptime = Missing("hours", "Windows / GetTickCount64", timestamp, exception.Message);
        }
        var cpuName = metadata.CpuName ?? cpuHardware.FirstOrDefault()?.Name;
        var gpuName = metadata.GpuName ?? string.Join(", ", gpuHardware.Select(hardware => hardware.Name).Distinct());

        return new SystemMetrics(
            windows,
            uptime,
            cpuName is null ? Missing(string.Empty, "WMI / Win32_Processor.Name", timestamp, "CPU name is unavailable.")
                : MetricReading.Text(cpuName, "WMI / Win32_Processor.Name or LibreHardwareMonitor", timestamp),
            string.IsNullOrWhiteSpace(gpuName) ? Missing(string.Empty, "WMI / Win32_VideoController.Name", timestamp, "GPU name is unavailable.")
                : MetricReading.Text(gpuName, "WMI / Win32_VideoController.Name or LibreHardwareMonitor", timestamp));
    }

    private MetricReading SelectDataSensor((IHardware Hardware, ISensor Sensor)[] sensors, IReadOnlyList<string> nameTokens,
        DateTimeOffset timestamp)
    {
        var match = sensors.FirstOrDefault(item => item.Sensor.SensorType == SensorType.Data
            && nameTokens.Any(token => item.Sensor.Name.Contains(token, StringComparison.OrdinalIgnoreCase))
            && item.Sensor.Value.HasValue);
        return match.Sensor is null
            ? Missing("GB", "LibreHardwareMonitor / GPU memory", timestamp, "This GPU does not expose a matching memory sensor.")
            : ReadSensor(match, "GB", timestamp);
    }

    private MetricReading SelectSensor((IHardware Hardware, ISensor Sensor)[] sensors, SensorType sensorType,
        Func<ISensor, bool> preferredName, bool preferMatch, string unit, DateTimeOffset timestamp,
        bool selectMaximum, double scale = 1d, Func<float, bool>? isValid = null)
    {
        var matching = sensors.Where(item => item.Sensor.SensorType == sensorType && item.Sensor.Value.HasValue
                && float.IsFinite(item.Sensor.Value.Value)
                && (isValid is null || isValid(item.Sensor.Value.Value)))
            .ToArray();

        if (matching.Length == 0)
        {
            return Missing(unit, $"LibreHardwareMonitor / {sensorType}", timestamp,
                hardwareOpenError ?? $"No {sensorType} sensor is available for this device.");
        }

        var preferred = preferMatch ? matching.Where(item => preferredName(item.Sensor)).ToArray() : [];
        var candidates = preferred.Length > 0 ? preferred : matching;
        var selected = selectMaximum
            ? candidates.MaxBy(item => item.Sensor.Value!.Value)
            : candidates[0];
        return ReadSensor(selected, unit, timestamp, scale);
    }

    private static MetricReading ReadSensor((IHardware Hardware, ISensor Sensor) item, string unit,
        DateTimeOffset timestamp, double scale = 1d)
    {
        var value = item.Sensor.Value;
        if (value is not float sensorValue || !float.IsFinite(sensorValue))
        {
            return Missing(unit, $"LibreHardwareMonitor / {item.Hardware.Name} / {item.Sensor.Name}", timestamp,
                "The sensor has not returned a value.");
        }

        var source = $"LibreHardwareMonitor / {item.Hardware.Name} / {item.Sensor.Name} ({item.Sensor.Identifier})";
        return MetricReading.Numeric(sensorValue * scale, unit, source, timestamp);
    }

    private static MetricReading Missing(string unit, string source, DateTimeOffset timestamp, string reason) =>
        MetricReading.Unavailable(unit, source, timestamp, reason);

    private static DriveReading? TryReadDrive(DriveInfo drive)
    {
        try
        {
            return drive.IsReady
                ? new DriveReading(drive.Name.TrimEnd('\\'), drive.TotalSize - drive.AvailableFreeSpace, drive.TotalSize)
                : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static NetworkReading? TryReadNetwork(NetworkInterface network)
    {
        try
        {
            var statistics = network.GetIPStatistics();
            if (statistics.BytesReceived < 0 || statistics.BytesSent < 0)
            {
                return null;
            }

            return new NetworkReading(network.Name, (ulong)statistics.BytesReceived, (ulong)statistics.BytesSent);
        }
        catch (NetworkInformationException)
        {
            return null;
        }
        catch (PlatformNotSupportedException)
        {
            return null;
        }
    }

    private static IEnumerable<IHardware> Flatten(IHardware hardware)
    {
        yield return hardware;
        foreach (var child in hardware.SubHardware)
        {
            foreach (var item in Flatten(child))
            {
                yield return item;
            }
        }
    }

    private static HardwareMetadata ReadHardwareMetadata()
    {
        string? cpuName = null;
        var coreCount = 0;
        var threadCount = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
            using var processors = searcher.Get();
            foreach (ManagementObject processor in processors)
            {
                cpuName ??= processor["Name"] as string;
                coreCount += Convert.ToInt32(processor["NumberOfCores"] ?? 0, System.Globalization.CultureInfo.InvariantCulture);
                threadCount += Convert.ToInt32(processor["NumberOfLogicalProcessors"] ?? 0, System.Globalization.CultureInfo.InvariantCulture);
            }
        }
        catch (ManagementException)
        {
            // WMI can be disabled or restricted; LibreHardwareMonitor and Environment remain fallbacks.
        }
        catch (UnauthorizedAccessException)
        {
            // WMI metadata is optional and does not require the application to elevate.
        }

        string? gpuName = null;
        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
            using var adapters = searcher.Get();
            var names = adapters.Cast<ManagementObject>()
                .Select(adapter => adapter["Name"] as string)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            gpuName = names.FirstOrDefault(name => !name!.Contains("DisplayLink", StringComparison.OrdinalIgnoreCase))
                ?? names.FirstOrDefault();
        }
        catch (ManagementException)
        {
            // WMI adapter names are optional; sensor hardware names remain a fallback.
        }
        catch (UnauthorizedAccessException)
        {
            // Metadata access remains best-effort.
        }

        return new HardwareMetadata(cpuName, coreCount, threadCount, gpuName);
    }

    private static string DescribeSensorFailure(Exception exception) =>
        $"Sensor access failed: {exception.Message} Sensor drivers may be unavailable or require additional permissions.";

    private static ulong SaturatingAdd(ulong sum, ulong value) => ulong.MaxValue - sum < value ? ulong.MaxValue : sum + value;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        stopSource.Cancel();
        if (worker is not null)
        {
            try
            {
                await worker.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        stopSource.Dispose();
    }

    private sealed class UpdateVisitor(Action<Exception> onError) : IVisitor
    {
        public void VisitComputer(IComputer computer) => computer.Traverse(this);

        public void VisitHardware(IHardware hardware)
        {
            try
            {
                hardware.Update();
            }
            catch (Exception exception)
            {
                onError(exception);
            }

            foreach (var child in hardware.SubHardware)
            {
                child.Accept(this);
            }
        }

        public void VisitSensor(ISensor sensor) { }
        public void VisitParameter(IParameter parameter) { }
    }

    private sealed record CpuTimes(ulong Idle, ulong Kernel, ulong User);
    private sealed record NetworkTotals(ulong BytesReceived, ulong BytesSent);
    private sealed record NetworkReading(string Name, ulong BytesReceived, ulong BytesSent);
    private sealed record DriveReading(string Name, long UsedBytes, long TotalBytes);
    private sealed record HardwareMetadata(string? CpuName, int CoreCount, int ThreadCount, string? GpuName)
    {
        public static HardwareMetadata Empty { get; } = new(null, 0, 0, null);
    }
}
