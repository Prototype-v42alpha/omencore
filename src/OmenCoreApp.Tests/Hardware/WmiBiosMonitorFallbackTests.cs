using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using FluentAssertions;
using OmenCore.Hardware;
using Xunit;

namespace OmenCoreApp.Tests.Hardware
{
    public class WmiBiosMonitorFallbackTests
    {
        [Theory]
        [InlineData(0, 30)]
        [InlineData(1, 30)]
        [InlineData(2, 60)]
        [InlineData(3, 120)]
        [InlineData(4, 240)]
        [InlineData(5, 300)]
        [InlineData(8, 300)]
        public void CpuFallbackTimeoutCooldown_UsesCappedBackoff(int timeoutStreak, int expectedSeconds)
        {
            var method = typeof(WmiBiosMonitor).GetMethod(
                "CalculateCpuFallbackReadCooldownSeconds",
                BindingFlags.NonPublic | BindingFlags.Static);

            method.Should().NotBeNull();
            var cooldownSeconds = (int)method!.Invoke(null, new object[] { timeoutStreak })!;

            cooldownSeconds.Should().Be(expectedSeconds);
        }

        [Theory]
        [InlineData(79, 30, true)]
        [InlineData(79, 300, true)]
        [InlineData(79, 301, false)]
        [InlineData(0, 30, false)]
        [InlineData(111, 30, false)]
        public void IsRecentWorkerCpuTemperatureUsable_OnlyAcceptsPlausibleRecentWorkerReadings(
            double cpuTemp,
            int ageSeconds,
            bool expected)
        {
            var method = typeof(WmiBiosMonitor).GetMethod(
                "IsRecentWorkerCpuTemperatureUsable",
                BindingFlags.NonPublic | BindingFlags.Static);

            method.Should().NotBeNull();

            var now = new DateTime(2026, 5, 25, 0, 0, 0, DateTimeKind.Utc);
            var captured = now.AddSeconds(-ageSeconds);
            var usable = (bool)method!.Invoke(null, new object[] { cpuTemp, captured, now })!;

            usable.Should().Be(expected);
        }

        [Theory]
        [InlineData("OMEN by HP Gaming Laptop 16-n0xxx", true)]
        [InlineData("OMEN by HP Laptop 17-ck1xxx", true)]
        [InlineData("OMEN MAX Gaming Laptop 16t-ah000", true)]
        [InlineData("OMEN Laptop 15-en1xxx", true)] // #274, 88D2
        [InlineData("OMEN by HP Gaming Laptop 16-wf0xxx", false)]
        public void ShouldPreferWorkerCpuTemp_UsesModelScopedOverrideList(string model, bool expected)
        {
            var method = typeof(WmiBiosMonitor).GetMethod(
                "ShouldPreferWorkerCpuTemp",
                BindingFlags.NonPublic | BindingFlags.Static);

            method.Should().NotBeNull();
            var shouldPrefer = (bool)method!.Invoke(null, new object[] { model })!;

            shouldPrefer.Should().Be(expected);
        }

        [Theory]
        [InlineData(true, "LHM Worker Override")]
        [InlineData(false, "LHM Fallback")]
        public void CpuFallbackAuthority_PreservesWorkerOverrideIdentity(bool workerOverride, string expected)
        {
            var method = typeof(WmiBiosMonitor).GetMethod(
                "GetCpuFallbackAuthoritySource",
                BindingFlags.NonPublic | BindingFlags.Static);

            method.Should().NotBeNull();
            method!.Invoke(null, new object[] { workerOverride }).Should().Be(expected);
        }

        [Theory]
        [InlineData("OMEN by HP Laptop 17-CK0xxx", null, true)]
        [InlineData("HP Laptop", "88fe", true)]
        [InlineData("HP Laptop (88FE)", null, true)]
        [InlineData("HP Laptop", "88D2", false)]
        public void ShouldPreferWorkerCpuTempForHardware_MatchesModelOrBaseBoard(string model, string? board, bool expected)
        {
            WmiBiosMonitor.ShouldPreferWorkerCpuTempForHardware(model, board).Should().Be(expected);
        }

        [Theory]
        [InlineData(1, 0)]
        [InlineData(2, 0)]
        [InlineData(3, 30)]
        [InlineData(4, 60)]
        [InlineData(5, 120)]
        [InlineData(8, 300)]
        public void EffectiveFallbackCooldown_BeginsWithThirdConsecutiveTimeout(int timeoutStreak, int expectedSeconds)
        {
            WmiBiosMonitor.CalculateEffectiveFallbackCooldownSeconds(timeoutStreak).Should().Be(expectedSeconds);
        }

        [Fact]
        public void WorkerReadTimeout_ReusesRecentHighTemperatureAndKeepsPendingTask()
        {
            var monitor = NewMonitorForFallbackTest();
            var pending = new TaskCompletionSource<double>();
            Field("_inFlightCpuFallbackTask").SetValue(monitor, pending.Task);
            Field("_workerBackedCpuTempOverrideEnabled").SetValue(monitor, true);

            InvokeFallback(monitor).Should().BeTrue();

            Field("_cachedCpuTemp").GetValue(monitor).Should().Be(91.0);
            Field("_inFlightCpuFallbackTask").GetValue(monitor).Should().BeSameAs(pending.Task);
            Field("_cpuFallbackReadDisabledUntilUtc").GetValue(monitor).Should().Be(DateTime.MinValue);
            monitor.CpuTemperatureAuthoritySource.Should().Be("LHM Worker Override");

            pending.SetResult(89.0);
            InvokeFallback(monitor).Should().BeTrue();
            Field("_inFlightCpuFallbackTask").GetValue(monitor).Should().BeNull();
            Field("_cachedCpuTemp").GetValue(monitor).Should().Be(89.0);
        }

        [Theory]
        [InlineData("LHM Fallback", false, 55, 91)]
        [InlineData("LHM Worker Override", false, 55, 91)]
        [InlineData("WMI BIOS", true, 96, 96)]
        public void UnusableWorkerReading_UsesHigherTemperatureDuringFallback(string source, bool holdActive, double wmiTemp, double expected)
        {
            var monitor = NewMonitorForFallbackTest();
            Field("_cpuTemperatureAuthoritySource").SetValue(monitor, source);
            Field("_cachedCpuTemp").SetValue(monitor, wmiTemp);
            Field("_cpuFallbackHoldUntilUtc").SetValue(monitor, holdActive ? DateTime.UtcNow.AddMinutes(1) : DateTime.MinValue);
            Field("_cpuFallbackReadDisabledUntilUtc").SetValue(monitor, DateTime.UtcNow.AddSeconds(30));

            InvokeFallback(monitor).Should().BeTrue();

            Field("_cachedCpuTemp").GetValue(monitor).Should().Be(expected);
            monitor.CpuTemperatureAuthoritySource.Should().Be("LHM Fallback");
        }

        [Fact]
        public void WorkerOverrideWithoutRecentReading_MarksTemperatureUnavailableUntilRecovery()
        {
            var monitor = NewMonitorForFallbackTest();
            Field("_workerBackedCpuTempOverrideEnabled").SetValue(monitor, true);
            Field("_lastWorkerCpuTempReadingUtc").SetValue(monitor, DateTime.UtcNow.AddMinutes(-6));
            Field("_inFlightCpuFallbackTask").SetValue(monitor, Task.FromResult(0.0));

            InvokeFallback(monitor).Should().BeFalse();
            Field("_workerCpuTempUnavailable").GetValue(monitor).Should().Be(true);

            Field("_inFlightCpuFallbackTask").SetValue(monitor, Task.FromResult(89.0));
            InvokeFallback(monitor).Should().BeTrue();
            Field("_workerCpuTempUnavailable").GetValue(monitor).Should().Be(false);
        }

        private static WmiBiosMonitor NewMonitorForFallbackTest()
        {
            var monitor = (WmiBiosMonitor)RuntimeHelpers.GetUninitializedObject(typeof(WmiBiosMonitor));
            Field("_cachedCpuTemp").SetValue(monitor, 55.0);
            Field("_lastWorkerCpuTempReading").SetValue(monitor, 91.0);
            Field("_lastWorkerCpuTempReadingUtc").SetValue(monitor, DateTime.UtcNow);
            Field("_cpuTemperatureAuthoritySource").SetValue(monitor, "WMI BIOS");
            return monitor;
        }

        private static FieldInfo Field(string name) =>
            typeof(WmiBiosMonitor).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!;

        private static bool InvokeFallback(WmiBiosMonitor monitor) =>
            (bool)typeof(WmiBiosMonitor).GetMethod("TryApplyCpuTemperatureFallback", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(monitor, null)!;
    }
}
