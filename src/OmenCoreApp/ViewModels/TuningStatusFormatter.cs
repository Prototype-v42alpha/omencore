using OmenCore.Localization;
using System;
using OmenCore.Models;

namespace OmenCore.ViewModels
{
    public static class TuningStatusFormatter
    {
        /// <summary>
        /// AMD Curve Optimizer offsets go to the SMU as whole counts of 4 mV-equivalent, truncated toward
        /// zero (AmdUndervoltProvider), so -15 is applied as -12. A difference under one step is the
        /// rounding, not a failed write (GitHub #222).
        /// </summary>
        public const double AmdCoStepMv = 4.0;

        /// <summary>True when the applied offset matches the request, allowing for AMD's step rounding.</summary>
        public static bool UndervoltOffsetMatches(double appliedMv, double requestedMv, bool isAmdCpu) =>
            Math.Abs(appliedMv - requestedMv) <= 0.5 ||
            (isAmdCpu && Math.Abs(appliedMv - requestedMv) < AmdCoStepMv && Math.Abs(appliedMv) <= Math.Abs(requestedMv));

        private static bool UndervoltOffsetIsExact(double appliedMv, double requestedMv) =>
            Math.Abs(appliedMv - requestedMv) <= 0.5;

        public static string BuildUndervoltStatusText(double requestedCoreMv, double requestedCacheMv, UndervoltStatus? status, bool isAmdCpu)
        {
            if (status == null)
            {
                return (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningCpuPending : "Requested: n/a | Applied: n/a | Verified: awaiting telemetry");
            }

            var requested = isAmdCpu
                ? (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningCpuRequestedAmd), requestedCoreMv, requestedCacheMv) : $"Requested: Core {requestedCoreMv:+0;-0;0} mV eq., iGPU {requestedCacheMv:+0;-0;0} mV eq.")
                : (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningCpuRequestedIntel), requestedCoreMv, requestedCacheMv) : $"Requested: Core {requestedCoreMv:+0;-0;0} mV, Cache {requestedCacheMv:+0;-0;0} mV");

            var applied = isAmdCpu
                ? (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningCpuAppliedAmd), status.CurrentCoreOffsetMv, status.CurrentCacheOffsetMv) : $"Applied: Core {status.CurrentCoreOffsetMv:+0;-0;0} mV eq., iGPU {status.CurrentCacheOffsetMv:+0;-0;0} mV eq.")
                : (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningCpuAppliedIntel), status.CurrentCoreOffsetMv, status.CurrentCacheOffsetMv) : $"Applied: Core {status.CurrentCoreOffsetMv:+0;-0;0} mV, Cache {status.CurrentCacheOffsetMv:+0;-0;0} mV");

            string verified;
            if (status.HasExternalController)
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningVerifyExternal), status.ExternalController) : $"Verified: blocked by external controller ({status.ExternalController})");
            }
            else if (!string.IsNullOrWhiteSpace(status.Error))
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningVerifyFailed), status.Error) : $"Verified: failed ({status.Error})");
            }
            else if (!string.IsNullOrWhiteSpace(status.Warning))
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningVerifyWarning), status.Warning) : $"Verified: warning ({status.Warning})");
            }
            else
            {
                var coreMatch = UndervoltOffsetMatches(status.CurrentCoreOffsetMv, requestedCoreMv, isAmdCpu);
                var cacheMatch = UndervoltOffsetMatches(status.CurrentCacheOffsetMv, requestedCacheMv, isAmdCpu);
                var rounded = !UndervoltOffsetIsExact(status.CurrentCoreOffsetMv, requestedCoreMv) ||
                              !UndervoltOffsetIsExact(status.CurrentCacheOffsetMv, requestedCacheMv);
                verified = coreMatch && cacheMatch
                    ? (rounded
                        ? (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningVerifyNearestStep), AmdCoStepMv) : $"Verified: applied at the nearest Curve Optimizer step ({AmdCoStepMv:0} mV eq. per step)")
                        : status.HasIndependentReadback
                        ? (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyMatches : "Verified: readback matches requested")
                        : (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyAcknowledged : "Verified: write acknowledged (no independent hardware readback on this path)"))
                    : status.ControlledByOmenCore
                        ? (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyMismatch : "Verified: mismatch between requested and readback")
                        : (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyNotControlled : "Verified: not controlled by OmenCore");
            }

            return $"{requested} | {applied} | {verified}";
        }

        public static string BuildGpuOcStatusText(
            int requestedCore,
            int requestedMemory,
            int requestedPower,
            int requestedVoltage,
            int appliedCore,
            int appliedMemory,
            int appliedPower,
            int appliedVoltage,
            bool backendAvailable,
            bool allWritesSucceeded)
        {
            if (!backendAvailable)
            {
                return (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningGpuUnavailable : "Requested: n/a | Applied: n/a | Verified: GPU tuning backend unavailable");
            }

            var requested = (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningGpuRequested), FormatSigned(requestedCore, "MHz"), FormatSigned(requestedMemory, "MHz"), requestedPower, FormatSigned(requestedVoltage, "mV")) : $"Requested: Core {FormatSigned(requestedCore, "MHz")}, Mem {FormatSigned(requestedMemory, "MHz")}, Power {requestedPower}%, Voltage {FormatSigned(requestedVoltage, "mV")}");
            var applied = (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_TuningGpuApplied), FormatSigned(appliedCore, "MHz"), FormatSigned(appliedMemory, "MHz"), appliedPower, FormatSigned(appliedVoltage, "mV")) : $"Applied: Core {FormatSigned(appliedCore, "MHz")}, Mem {FormatSigned(appliedMemory, "MHz")}, Power {appliedPower}%, Voltage {FormatSigned(appliedVoltage, "mV")}");

            string verified;
            if (!allWritesSucceeded)
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyWriteFailed : "Verified: one or more writes failed");
            }
            else if (requestedCore == appliedCore && requestedMemory == appliedMemory && requestedPower == appliedPower && requestedVoltage == appliedVoltage)
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyMatches : "Verified: readback matches requested");
            }
            else
            {
                verified = (Strings.IsVmCoreChineseUi ? Strings.CsVmCore_TuningVerifyMismatch : "Verified: mismatch between requested and readback");
            }

            return $"{requested} | {applied} | {verified}";
        }

        private static string FormatSigned(int value, string unit)
        {
            return value >= 0 ? $"+{value} {unit}" : $"{value} {unit}";
        }
    }
}
