using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Navigation;
using OmenCore.Services;
using OmenCore.Utils;
using OmenCore.Localization;

namespace OmenCore.Views
{
    public partial class AboutWindow : Window
    {
        private readonly AutoUpdateService _updateService;
        private bool _isCheckingUpdates;

        public AboutWindow()
        {
            InitializeComponent();
            _updateService = new AutoUpdateService(App.Logging, "https://api.github.com/repos/theantipopau/omencore/releases/latest");
            VersionText.Text = string.Format(Strings.CsTray_AboutVersion, AppVersionProvider.GetVersionString());
        }

        private async void CheckUpdatesClicked(object sender, RoutedEventArgs e)
        {
            if (_isCheckingUpdates) return;
            
            _isCheckingUpdates = true;
            CheckUpdatesButton.IsEnabled = false;
            SetStatus(Strings.CsTray_UpdatesChecking, "TextSecondaryBrush");
            
            try
            {
                var result = await _updateService.CheckForUpdatesAsync();
                
                if (result.UpdateAvailable && result.LatestVersion != null)
                {
                    var latest = result.LatestVersion;
                    SetStatus(string.Format(Strings.CsTray_UpdatesAvailableStatus, latest.VersionString), "SuccessBrush");

                    if (string.IsNullOrWhiteSpace(latest.DownloadUrl))
                    {
                        var openRelease = MessageBox.Show(
                            Strings.CsTray_UpdatesReleasePrompt,
                            Strings.CsTray_UpdatesAvailableTitle,
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Information);

                        if (openRelease == MessageBoxResult.Yes)
                        {
                            OpenUrl(latest.ChangelogUrl);
                        }

                        return;
                    }

                    var msgResult = MessageBox.Show(
                        string.Format(Strings.CsTray_UpdatesInstallPrompt, result.CurrentVersion.VersionString, latest.VersionString),
                        Strings.CsTray_UpdatesAvailableTitle,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (msgResult == MessageBoxResult.Yes)
                    {
                        SetStatus(Strings.CsTray_UpdatesDownloading, "TextSecondaryBrush");
                        var installerPath = await _updateService.DownloadUpdateAsync(latest);

                        if (installerPath != null)
                        {
                            SetStatus(Strings.CsTray_UpdatesInstalling, "TextSecondaryBrush");
                            var installResult = await _updateService.InstallUpdateAsync(installerPath);
                            if (!installResult.Success)
                            {
                                SetStatus(LocalizeUpdateResult(installResult.Message), "AccentBrush");
                            }
                        }
                        else
                        {
                                SetStatus(Strings.CsTray_UpdatesDownloadFailedHint, "AccentBrush");
                                if (!string.IsNullOrWhiteSpace(latest.ChangelogUrl))
                                {
                                    var openGitHub = MessageBox.Show(
                                        Strings.CsTray_UpdatesDownloadFailedPrompt,
                                        Strings.CsTray_UpdatesDownloadFailedTitle,
                                        MessageBoxButton.YesNo,
                                        MessageBoxImage.Warning);
                                    if (openGitHub == MessageBoxResult.Yes)
                                        OpenUrl(latest.ChangelogUrl);
                                }
                        }
                    }
                }
                else
                {
                    SetStatus(LocalizeUpdateResult(result.Message), "TextSecondaryBrush");
                }
            }
            catch (Exception ex)
            {
                SetStatus(string.Format(Strings.CsTray_UpdatesCheckFailed, ex.Message), "AccentBrush");
            }
            finally
            {
                _isCheckingUpdates = false;
                CheckUpdatesButton.IsEnabled = true;
            }
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = e.Uri.AbsoluteUri,
                UseShellExecute = true
            });
            e.Handled = true;
        }

        private void CloseClicked(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                Close();
            }
        }

        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
            }
        }

        private const string PortableUpdatePrefix = "This is the portable version of OmenCore, which can't replace itself while it's running. The update has been downloaded to ";
        private const string PortableUpdateSuffix = ". Close OmenCore, then extract that zip over your current OmenCore folder.";

        private static string LocalizeUpdateResult(string message)
        {
            if (!Strings.IsChineseUi())
            {
                return message;
            }

            return message switch
            {
                "No release data returned from GitHub." => Strings.CsTray_UpdatesNoRelease,
                "Invalid release data from server." => Strings.CsTray_UpdatesInvalidRelease,
                "You are running the latest version." => Strings.CsTray_UpdatesLatest,
                "Installer file not found." => Strings.CsTray_UpdatesInstallerMissing,
                "Downloaded file is not a valid Windows executable. The download may have been corrupted. Please try again or download manually from GitHub." => Strings.CsTray_UpdatesInvalidInstaller,
                "Update installer launched. Application will restart after installation." => Strings.CsTray_UpdatesInstallerLaunched,
                _ when message.StartsWith("Invalid version format: ", StringComparison.Ordinal) =>
                    string.Format(Strings.CsTray_UpdatesInvalidVersion, message[24..]),
                _ when message.StartsWith("Network error: ", StringComparison.Ordinal) =>
                    string.Format(Strings.CsTray_UpdatesNetworkError, message[15..]),
                _ when message.StartsWith("Update check failed: ", StringComparison.Ordinal) =>
                    string.Format(Strings.CsTray_UpdatesCheckFailed, message[21..]),
                _ when message.StartsWith("Installation failed: ", StringComparison.Ordinal) =>
                    string.Format(Strings.CsTray_UpdatesInstallFailed, message[21..]),
                _ when message.StartsWith(PortableUpdatePrefix, StringComparison.Ordinal) &&
                       message.EndsWith(PortableUpdateSuffix, StringComparison.Ordinal) =>
                    string.Format(Strings.CsTray_UpdatesPortable, message[PortableUpdatePrefix.Length..^PortableUpdateSuffix.Length]),
                _ => message
            };
        }

        private void SetStatus(string message, string brushResourceKey)
        {
            UpdateStatusText.Text = message;
            if (FindResource(brushResourceKey) is Brush brush)
            {
                UpdateStatusText.Foreground = brush;
            }
        }

        private void OpenUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
        }
    }
}
