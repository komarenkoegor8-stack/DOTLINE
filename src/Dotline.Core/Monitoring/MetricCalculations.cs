namespace Dotline.Core.Monitoring;

public static class MetricCalculations
{
    /// <summary>Calculates busy time from GetSystemTimes deltas. Kernel time includes idle time.</summary>
    public static double? CalculateCpuUtilization(ulong idleDelta, ulong kernelDelta, ulong userDelta)
    {
        if (ulong.MaxValue - kernelDelta < userDelta)
        {
            return null;
        }

        var total = kernelDelta + userDelta;
        if (total == 0 || idleDelta > total)
        {
            return null;
        }

        return Math.Clamp((double)(total - idleDelta) * 100d / total, 0d, 100d);
    }

    public static double? CalculateBytesPerSecond(ulong previousBytes, ulong currentBytes, TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero || currentBytes < previousBytes)
        {
            return null;
        }

        return (currentBytes - previousBytes) / elapsed.TotalSeconds;
    }
}
