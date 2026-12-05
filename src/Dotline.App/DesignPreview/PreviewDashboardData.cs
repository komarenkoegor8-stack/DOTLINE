namespace Dotline.App.DesignPreview;

/// <summary>
/// Illustrative values used only by the Phase 1 visual preview. This is not a hardware source.
/// Replace this preview model with the live monitoring view model in a later phase.
/// </summary>
public sealed class PreviewDashboardData
{
    public static PreviewDashboardData Sample { get; } = new();

    public string CpuName => "12th Gen Intel Core i7-12700K";
    public string CpuUsage => "38.4";
    public string CpuTemperature => "63";
    public string CpuClock => "4.72";
    public string CpuCores => "12 CORES";
    public string CpuThreads => "20 THREADS";

    public string GpuName => "NVIDIA GeForce RTX 4070";
    public string GpuUsage => "67.2";
    public double GpuProgress => 67.2;
    public string GpuTemperature => "58";
    public string GpuClock => "2,415";
    public string GpuMemoryUsed => "6.4";
    public string GpuMemoryTotal => "12.0";

    public string MemoryUsed => "18.6";
    public string MemoryTotal => "32.0";
    public string MemoryPercent => "58.2";
    public double MemoryProgress => 58.2;

    public string StorageUsed => "734";
    public string StorageTotal => "1,000";
    public string StoragePercent => "73.4";
    public double StorageProgress => 73.4;
    public string StorageRead => "246";
    public string StorageWrite => "81";

    public string NetworkDownload => "42.8";
    public string NetworkUpload => "8.6";

    private PreviewDashboardData()
    {
    }
}
