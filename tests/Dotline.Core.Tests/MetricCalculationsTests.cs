using Dotline.Core.Monitoring;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Dotline.Core.Tests;

[TestClass]
public sealed class MetricCalculationsTests
{
    [TestMethod]
    public void CpuUtilization_UsesBusyTimeAndClampsToPercent()
    {
        var typicalLoad = MetricCalculations.CalculateCpuUtilization(60, 90, 10);
        var fullLoad = MetricCalculations.CalculateCpuUtilization(0, 100, 0);
        Assert.IsNotNull(typicalLoad);
        Assert.IsNotNull(fullLoad);
        Assert.AreEqual(40d, typicalLoad.Value, 0.0001);
        Assert.AreEqual(100d, fullLoad.Value, 0.0001);
    }

    [TestMethod]
    public void CpuUtilization_ReturnsUnavailableForInvalidDeltas()
    {
        Assert.IsNull(MetricCalculations.CalculateCpuUtilization(0, 0, 0));
        Assert.IsNull(MetricCalculations.CalculateCpuUtilization(11, 5, 5));
    }

    [TestMethod]
    public void NetworkRate_ReturnsBytesPerSecond()
    {
        var rate = MetricCalculations.CalculateBytesPerSecond(1024, 3072, TimeSpan.FromSeconds(2));
        Assert.IsNotNull(rate);
        Assert.AreEqual(1024d, rate.Value, 0.0001);
    }

    [TestMethod]
    public void NetworkRate_ReturnsUnavailableForCounterResetOrInvalidTime()
    {
        Assert.IsNull(MetricCalculations.CalculateBytesPerSecond(10, 5, TimeSpan.FromSeconds(1)));
        Assert.IsNull(MetricCalculations.CalculateBytesPerSecond(0, 10, TimeSpan.Zero));
    }

    [TestMethod]
    public void UnavailableMetric_HasNoNumericValueAndNeverDisplaysZero()
    {
        var metric = MetricReading.Unavailable("%", "unit test", DateTimeOffset.UtcNow, "No sensor detected.");

        Assert.IsNull(metric.NumericValue);
        Assert.AreEqual(MetricAvailability.Unavailable, metric.Availability);
        Assert.AreEqual("—", metric.DisplayValue);
    }

    [TestMethod]
    public void TemperatureFormatter_ConvertsAvailableCelsiusToFahrenheit()
    {
        var reading = MetricReading.Numeric(25, "°C", "test sensor", DateTimeOffset.UtcNow);
        Assert.AreEqual("77.0 °F", TemperatureFormatter.Format(reading, TemperatureUnit.Fahrenheit,
            System.Globalization.CultureInfo.InvariantCulture));
        Assert.AreEqual("25.0 °C", TemperatureFormatter.Format(reading, TemperatureUnit.Celsius,
            System.Globalization.CultureInfo.InvariantCulture));
    }

    [TestMethod]
    public void TemperatureFormatter_PreservesUnavailableState()
    {
        var reading = MetricReading.Unavailable("°C", "test sensor", DateTimeOffset.UtcNow, "No sensor detected.");
        Assert.AreEqual("—", TemperatureFormatter.Format(reading, TemperatureUnit.Fahrenheit));
    }
}
