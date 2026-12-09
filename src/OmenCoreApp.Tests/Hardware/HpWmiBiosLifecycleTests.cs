using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using FluentAssertions;
using OmenCore.Hardware;
using OmenCore.Services;
using Xunit;

namespace OmenCoreApp.Tests.Hardware
{
    [Collection("NonParallel")]
    public class HpWmiBiosLifecycleTests
    {
        [Fact]
        public void GlobalUseLegacyWmi_PersistsUntilCleared()
        {
            var original = HpWmiBios.GlobalUseLegacyWmi;
            try
            {
                HpWmiBios.ResetGlobalUseLegacyWmiForTests();
                HpWmiBios.GlobalUseLegacyWmi.Should().BeFalse();
                HpWmiBios.SetGlobalUseLegacyWmi(true);
                HpWmiBios.GlobalUseLegacyWmi.Should().BeTrue();
                HpWmiBios.ResetGlobalUseLegacyWmiForTests();
                HpWmiBios.GlobalUseLegacyWmi.Should().BeFalse();
            }
            finally
            {
                HpWmiBios.SetGlobalUseLegacyWmi(original);
            }
        }

        [Fact]
        public void DisposingConsumers_LeavesSharedBiosAlive()
        {
            var bios = (HpWmiBios)RuntimeHelpers.GetUninitializedObject(typeof(HpWmiBios));
            var proxy = (OghServiceProxy)RuntimeHelpers.GetUninitializedObject(typeof(OghServiceProxy));
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HpWmiBios).GetField("_commandLock", fields)!.SetValue(bios, new object());
            using var capabilities = new CapabilityDetectionService(wmiBios: bios);
            using var wmiFan = new WmiFanController(null, injectedWmiBios: bios);
            using var oghFan = new OghFanControllerWrapper(proxy, null, wmiBios: bios);
            using (bios)
            {
                capabilities.Dispose();
                wmiFan.Dispose();
                oghFan.Dispose();

                typeof(HpWmiBios).GetField("_disposed", fields)!.GetValue(bios).Should().Be(false);
            }
        }

        [Fact]
        public void SelectBatteryReading_KeepsFirstActiveValueAndDrainsEntries()
        {
            int enumerated = 0;
            IEnumerable<(int?, bool)> Entries()
            {
                enumerated++;
                yield return (80, false);
                enumerated++;
                yield return (null, true);
                enumerated++;
                yield return (73, true);
                enumerated++;
                yield return (66, true);
            }

            BatteryInfoProvider.SelectBatteryReading(Entries()).Should().Be(73);
            enumerated.Should().Be(4);
        }

        [Fact]
        public void SelectBatteryReading_FallsBackToFirstAvailableValue()
        {
            BatteryInfoProvider.SelectBatteryReading(new (int?, bool)[] { (null, true), (80, false), (65, false) })
                .Should().Be(80);
        }
    }
}
