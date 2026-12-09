using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Data;
using OmenCore.Localization;
using OmenCore.Models;

namespace OmenCore.Utils
{
    public sealed class LocalizedDisplayConverter : IValueConverter
    {
        private static readonly Regex DisplaySeparators = new(@"[\s_-]+");

        private static readonly Dictionary<string, Func<string>> DisplayValues = new(StringComparer.OrdinalIgnoreCase)
        {
            ["auto"] = static () => Strings.CsTray_ValueAuto,
            ["max"] = static () => Strings.CsTray_ValueMax,
            ["silent"] = static () => Strings.CsTray_ValueSilent,
            ["quiet"] = static () => Strings.CsTray_ValueQuiet,
            ["balanced"] = static () => Strings.CsTray_ValueBalanced,
            ["performance"] = static () => Strings.CsTray_ValuePerformance,
            ["gaming"] = static () => Strings.CsTray_ValueGaming,
            ["extreme"] = static () => Strings.CsTray_ValueExtreme,
            ["custom"] = static () => Strings.CsTray_ValueCustom,
            ["default"] = static () => Strings.CsTray_ValueDefault,
            ["minimum"] = static () => Strings.CsTray_ValueMinimum,
            ["medium"] = static () => Strings.CsTray_ValueMedium,
            ["maximum"] = static () => Strings.CsTray_ValueMaximum,
            ["extended"] = static () => Strings.CsTray_ValueExtended,
            ["off"] = static () => Strings.CsTray_ValueOff,
            ["cooldown"] = static () => Strings.CsTray_ValueCooldown,
            ["timer"] = static () => Strings.CsTray_ValueTimer,
            ["displayoff"] = static () => Strings.CsTray_ValueDisplayOff,
            ["lockwindows"] = static () => Strings.CsTray_ValueLockWindows,
            ["disabled"] = static () => Strings.CsTray_ValueDisabled,
            ["compact"] = static () => Strings.CsTray_ValueCompact,
            ["comfortable"] = static () => Strings.CsTray_ValueComfortable,
            ["topleft"] = static () => Strings.CsTray_ValueTopLeft,
            ["topcenter"] = static () => Strings.CsTray_ValueTopCenter,
            ["topright"] = static () => Strings.CsTray_ValueTopRight,
            ["bottomleft"] = static () => Strings.CsTray_ValueBottomLeft,
            ["bottomcenter"] = static () => Strings.CsTray_ValueBottomCenter,
            ["bottomright"] = static () => Strings.CsTray_ValueBottomRight,
            ["primary"] = static () => Strings.CsTray_ValuePrimary,
            ["active"] = static () => Strings.CsTray_ValueActive,
            ["auto(active)"] = static () => Strings.CsTray_ValueAutoActive,
            ["cyan"] = static () => Strings.CsTray_ValueCyan,
            ["orange"] = static () => Strings.CsTray_ValueOrange,
            ["teal"] = static () => Strings.CsTray_ValueTeal,
            ["magenta"] = static () => Strings.CsTray_ValueMagenta,
            ["hybrid"] = static () => Strings.CsTray_ValueHybrid,
            ["discrete"] = static () => Strings.CsTray_ValueDiscrete,
            ["discreteonly"] = static () => Strings.CsTray_ValueDiscreteOnly,
            ["integrated"] = static () => Strings.CsTray_ValueIntegrated,
            ["optimus"] = static () => Strings.CsTray_ValueOptimus,
            ["healthy"] = static () => Strings.CsTray_ValueHealthy,
            ["degraded"] = static () => Strings.CsTray_ValueDegraded,
            ["stale"] = static () => Strings.CsTray_ValueStale,
            ["unknown"] = static () => Strings.CsTray_ValueUnknown,
            ["all"] = static () => Strings.CsTray_ValueAll,
            ["low"] = static () => Strings.CsTray_ValueLow,
            ["high"] = static () => Strings.CsTray_ValueHigh,
            ["installed"] = static () => Strings.CsTray_ValueInstalled,
            ["removed"] = static () => Strings.CsTray_ValueRemoved,
            ["normal"] = static () => Strings.CsTray_ValueNormal,
            ["highpriority"] = static () => Strings.CsTray_ValueHighPriority,
            ["aggressive"] = static () => Strings.CsTray_ValueAggressive,
            ["conservative"] = static () => Strings.CsTray_ValueConservative,
            ["safe"] = static () => Strings.CsTray_ValueSafe,
            ["standard"] = static () => Strings.CsTray_ValueStandard,
            ["deep"] = static () => Strings.CsTray_ValueDeep,
            ["wmi"] = static () => Strings.CsTray_ValueWmi,
            ["ec"] = static () => Strings.CsTray_ValueEc,
            ["hid"] = static () => Strings.CsTray_ValueHid,
            ["static"] = static () => Strings.CsTray_ValueStatic,
            ["breathing"] = static () => Strings.CsTray_ValueBreathing,
            ["wave"] = static () => Strings.CsTray_ValueWave,
            ["colorcycle"] = static () => Strings.CsTray_ValueColorCycle,
            ["comfort"] = static () => Strings.CsTray_ValueComfort,
            ["turbo"] = static () => Strings.CsTray_ValueTurbo,
            ["wmibios"] = static () => Strings.CsTray_ValueWmiBios,
            ["activewindow"] = static () => Strings.CsTray_ValueActiveWindow,
            ["mousecursor"] = static () => Strings.CsTray_ValueMouseCursor,
            ["offpeakonly"] = static () => Strings.CsTray_ValueOffPeakOnly,
            ["manual"] = static () => Strings.CsTray_ValueManual,
            ["powersaver"] = static () => Strings.CsTray_ValuePowerSaver,
            ["firmwaredefault"] = static () => Strings.CsTray_ValueFirmwareDefault,
            ["maximumcooling"] = static () => Strings.CsTray_ValueMaximumCooling,
            ["auto(bioscontrol)"] = static () => Strings.CsTray_ValueAutoBiosControl,
            ["fanmode"] = static () => Strings.CsTray_ValueFanMode,
            ["profile"] = static () => Strings.CsTray_ValueProfile,
            ["boost"] = static () => Strings.CsTray_ValueBoost,
            ["quietmode"] = static () => Strings.CsTray_ValueQuietMode,
            ["omenkey"] = static () => Strings.CsTray_ValueOmenKey,
            ["tray"] = static () => Strings.CsTray_ValueTray,
            ["left"] = static () => Strings.CsTray_ValueLeft,
            ["middlel"] = static () => Strings.CsTray_ValueMiddleL,
            ["middler"] = static () => Strings.CsTray_ValueMiddleR,
            ["right"] = static () => Strings.CsTray_ValueRight,
            ["farright"] = static () => Strings.CsTray_ValueFarRight,
            ["autoactive"] = static () => Strings.CsTray_ValueAutoActive,
        };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value switch
            {
                string text => Localize(text),
                GpuSwitchMode mode when Strings.IsChineseUi() => Translate(mode.ToString()),
                _ => value
            };

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;

        internal static string Localize(string value) =>
            Strings.IsChineseUi() ? Translate(value) : value;

        internal static string Translate(string value)
        {
            var normalized = DisplaySeparators.Replace(value, "");
            return DisplayValues.TryGetValue(normalized, out var translation) ? translation() : value;
        }

    }
}
