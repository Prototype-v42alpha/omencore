using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using FluentAssertions;
using OmenCore.Models;
using OmenCore.Services;
using OmenCore.ViewModels;
using Xunit;

namespace OmenCoreApp.Tests.ViewModels
{
    [Collection("Config Isolation")]
    public class UpdateViewModelTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string? _previousConfigDir;

        public UpdateViewModelTests()
        {
            _previousConfigDir = Environment.GetEnvironmentVariable("OMENCORE_CONFIG_DIR");
            _tempDir = Path.Combine(Path.GetTempPath(), "OmenCoreTests", Guid.NewGuid().ToString());
            Directory.CreateDirectory(_tempDir);
            Environment.SetEnvironmentVariable("OMENCORE_CONFIG_DIR", _tempDir);
        }

        public void Dispose()
        {
            Environment.SetEnvironmentVariable("OMENCORE_CONFIG_DIR", _previousConfigDir);
        }

        private static UpdateViewModel CreateViewModel(LoggingService logging, ConfigurationService configService, AppConfig config)
        {
            config.Updates ??= new UpdatePreferences();
            config.Updates.CheckOnStartup = false;
            config.Updates.AutoCheckEnabled = false;
            return new UpdateViewModel(logging, configService, config);
        }

        [Fact]
        public void Constructor_SetsAppVersionLabel_ImmediatelySynchronously()
        {
            var logging = new LoggingService();
            var configService = new ConfigurationService();
            var config = configService.Load();

            using var vm = CreateViewModel(logging, configService, config);

            vm.AppVersionLabel.Should().StartWith("v");
        }

        [Fact]
        public void CanInstallUpdate_IsFalse_WithNoAvailableUpdate()
        {
            var logging = new LoggingService();
            var configService = new ConfigurationService();
            var config = configService.Load();

            using var vm = CreateViewModel(logging, configService, config);

            vm.InstallUpdateCommand.CanExecute(null).Should().BeFalse("no update has been discovered yet");
        }

        [Fact]
        public void CanOpenReleaseNotes_IsFalse_WithNoAvailableUpdate()
        {
            var logging = new LoggingService();
            var configService = new ConfigurationService();
            var config = configService.Load();

            using var vm = CreateViewModel(logging, configService, config);

            vm.OpenReleaseNotesCommand.CanExecute(null).Should().BeFalse("there is no changelog URL to open yet");
        }

        [Theory]
        [InlineData("zh-CN", "（仅提示：自定义 Fork 已禁用自动覆盖更新）")]
        [InlineData("en-US", " (Notify-only: auto-overwrite disabled on custom fork)")]
        public void InstallUpdateCommand_IsBlocked_WhenForkProtectionActive_WhileReleaseNotesRemainAvailable(
            string cultureName, string notice)
        {
            using var logging = new LoggingService();
            var configService = new ConfigurationService();
            using var vm = CreateViewModel(logging, configService, configService.Load());
            var version = new VersionInfo { ChangelogUrl = AutoUpdateService.CustomForkRepositoryUrl + "/releases" };
            // 调用共用的更新提示入口
            var showUpdate = typeof(UpdateViewModel).GetMethod("ShowAvailableUpdate", BindingFlags.NonPublic | BindingFlags.Instance)
                ?? throw new InvalidOperationException("无法找到更新提示入口");
            var previousCulture = CultureInfo.CurrentUICulture;

            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
                showUpdate.Invoke(vm, new object[] { version, "Update available" });

                vm.UpdateBannerVisible.Should().BeTrue();
                vm.UpdateBannerMessage.Should().EndWith(notice);
                vm.InstallUpdateCommand.CanExecute(null).Should().BeFalse();
                vm.OpenReleaseNotesCommand.CanExecute(null).Should().BeTrue();
            }
            finally
            {
                CultureInfo.CurrentUICulture = previousCulture;
            }
        }

        [Fact]
        public void AutoUpdateService_IsExposed_ForExternalCallers()
        {
            var logging = new LoggingService();
            var configService = new ConfigurationService();
            var config = configService.Load();

            using var vm = CreateViewModel(logging, configService, config);

            vm.AutoUpdateService.Should().NotBeNull("MainViewModel.ReportModelAsync reads this directly");
            vm.AutoUpdateService.GetCurrentVersion().Should().NotBeNull();
        }

        [Theory]
        [InlineData(30, "30s")]
        [InlineData(90, "1m 30s")]
        [InlineData(3661, "1h 1m")]
        public void FormatTimeSpan_FormatsHoursMinutesSeconds(int totalSeconds, string expected)
        {
            var method = typeof(UpdateViewModel).GetMethod("FormatTimeSpan", BindingFlags.NonPublic | BindingFlags.Static);
            method.Should().NotBeNull();

            var result = (string)method!.Invoke(null, new object[] { TimeSpan.FromSeconds(totalSeconds) })!;

            result.Should().Be(expected);
        }
    }
}
