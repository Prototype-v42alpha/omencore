using FluentAssertions;
using OmenCore.Services;
using Xunit;

namespace OmenCoreApp.Tests.Services
{
    public class FanServiceThermalReleaseTests
    {
        [Theory]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void ThermalProtectionRelease_PausesWhileCpuTemperatureIsStale(bool cpuTemperatureStale, bool expected)
        {
            FanService.ShouldBlockThermalProtectionRelease(cpuTemperatureStale).Should().Be(expected);
        }
    }
}
