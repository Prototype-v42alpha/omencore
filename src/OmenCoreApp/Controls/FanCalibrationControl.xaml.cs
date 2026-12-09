using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OmenCore.Services;
using OmenCore.Localization;

namespace OmenCore.Controls
{
    /// <summary>
    /// Control for calibrating fan RPM curves for accurate speed control.
    /// </summary>
    public partial class FanCalibrationControl : UserControl, INotifyPropertyChanged
    {
        private readonly LoggingService _logging;
        private readonly IFanVerificationService? _fanVerifier;
        private readonly FanCalibrationStorageService _calibrationStorage;

        private CancellationTokenSource? _calibrationCts;
        private string _currentModelId = "";
        private int _selectedFanIndex = 0;
        private FanCalibrationResult? _lastCalibrationResult;

        public event PropertyChangedEventHandler? PropertyChanged;

        public FanCalibrationControl(IFanVerificationService fanVerifier, LoggingService logging)
        {
            InitializeComponent();

            _fanVerifier = fanVerifier ?? throw new ArgumentNullException(nameof(fanVerifier));
            _logging = logging ?? throw new ArgumentNullException(nameof(logging));
            _calibrationStorage = new FanCalibrationStorageService(_logging);

            Loaded += FanCalibrationControl_Loaded;
        }

        public FanCalibrationControl()
        {
            InitializeComponent();

            // Legacy constructor for XAML designer/standalone use.
            // Runtime wizard now injects dependencies directly from FanControlViewModel.
            var services = App.ServiceProvider;
            _logging = (services?.GetService(typeof(LoggingService)) as LoggingService) ?? App.Logging;
            _fanVerifier = services?.GetService(typeof(IFanVerificationService)) as IFanVerificationService;
            _calibrationStorage = new FanCalibrationStorageService(_logging);

            Loaded += FanCalibrationControl_Loaded;
        }

        private async void FanCalibrationControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (_fanVerifier == null)
            {
                ModelInfoText.Text = Strings.CsVmTools_FanCalibrationControl_Unavailable;
                CalibrationStatusText.Text = Strings.CsVmTools_FanCalibrationControl_VerificationUnavailable;
                CalibrationStatusText.Foreground = System.Windows.Media.Brushes.OrangeRed;
                StartCalibrationButton.IsEnabled = false;
                LoadCalibrationButton.IsEnabled = false;
                return;
            }

            await LoadModelInformationAsync();
            UpdateCalibrationStatus();
        }

        private async Task LoadModelInformationAsync()
        {
            try
            {
                // Try to get model information from WMI
                var modelInfo = await Task.Run(() =>
                {
                    try
                    {
                        using var searcher = new System.Management.ManagementObjectSearcher("SELECT * FROM Win32_ComputerSystem");
                        foreach (var obj in searcher.Get())
                        {
                            var manufacturer = obj["Manufacturer"]?.ToString() ?? "";
                            var model = obj["Model"]?.ToString() ?? "";
                            return $"{manufacturer} {model}".Trim();
                        }
                    }
                    catch (Exception ex)
                    {
                        _logging.Warn($"[FanCalibrationControl] WMI model query failed: {ex.Message} — using fallback");
                    }
                    return "Unknown Model";
                });

                // Generate model ID from model info
                _currentModelId = GenerateModelId(modelInfo);

                ModelInfoText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_ModelInfo), modelInfo, _currentModelId);
            }
            catch (Exception ex)
            {
                _logging.Error($"Failed to load model information: {ex.Message}", ex);
                ModelInfoText.Text = Strings.CsVmTools_FanCalibrationControl_ModelDetectionFailed;
                _currentModelId = "unknown";
            }
        }

        private void UpdateCalibrationStatus()
        {
            if (_calibrationStorage.HasCalibration(_currentModelId))
            {
                var calibration = _calibrationStorage.GetCalibration(_currentModelId);
                CalibrationStatusText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_CalibrationAvailable), calibration?.CreatedDate.ToShortDateString());
                CalibrationStatusText.Foreground = System.Windows.Media.Brushes.Green;
                LoadCalibrationButton.IsEnabled = true;
            }
            else
            {
                CalibrationStatusText.Text = Strings.CsVmTools_FanCalibrationControl_NoCalibrationData;
                CalibrationStatusText.Foreground = System.Windows.Media.Brushes.Orange;
                LoadCalibrationButton.IsEnabled = false;
            }
        }

        private void FanSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (FanSelector.SelectedItem is ComboBoxItem item && item.Tag is string tag)
            {
                if (int.TryParse(tag, out int fanIndex))
                {
                    _selectedFanIndex = fanIndex;
                    UpdateFanStatus();
                }
            }
        }

        private void UpdateFanStatus()
        {
            if (_fanVerifier == null)
            {
                FanStatusText.Text = Strings.CsVmTools_FanCalibrationControl_FanServiceUnavailable;
                return;
            }

            try
            {
                var (rpm, level, source) = _fanVerifier.GetCurrentFanStateWithSource(_selectedFanIndex);
                var expectedPercent = _calibrationStorage.GetCalibratedPercent(_currentModelId, _selectedFanIndex, rpm);

                FanStatusText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_FanStatus), rpm, level, source, expectedPercent);
            }
            catch (Exception ex)
            {
                FanStatusText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_FanStatusFailed), ex.Message);
                _logging.Error($"Failed to update fan status: {ex.Message}", ex);
            }
        }

        private async void StartCalibrationButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fanVerifier == null || !_fanVerifier.IsAvailable)
            {
                MessageBox.Show(Strings.CsVmTools_FanCalibrationControl_CheckMonitoring,
                              Strings.CsVmTools_FanCalibrationControl_CalibrationUnavailable, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                Strings.CsVmTools_FanCalibrationControl_StartPrompt,
                Strings.CsVmTools_FanCalibrationControl_StartCalibration,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            await StartCalibrationAsync();
        }

        private async Task StartCalibrationAsync()
        {
            if (_fanVerifier == null)
            {
                throw new InvalidOperationException("Fan verification service is unavailable.");
            }

            _calibrationCts = new CancellationTokenSource();

            try
            {
                // Update UI
                StartCalibrationButton.Visibility = Visibility.Collapsed;
                StopCalibrationButton.Visibility = Visibility.Visible;
                ProgressGroup.Visibility = Visibility.Visible;
                ResultsGroup.Visibility = Visibility.Collapsed;
                SaveCalibrationButton.Visibility = Visibility.Collapsed;

                CalibrationProgress.Value = 0;
                ProgressText.Text = Strings.CsVmTools_FanCalibrationControl_Starting;

                // Perform calibration
                var calibrationResult = await _fanVerifier.PerformFanCalibrationAsync(_selectedFanIndex, _calibrationCts.Token);

                // Update progress
                CalibrationProgress.Value = 100;
                ProgressText.Text = Strings.CsVmTools_FanCalibrationControl_Completed;

                // Show results
                await DisplayCalibrationResultsAsync(calibrationResult);
                _lastCalibrationResult = calibrationResult.Success ? calibrationResult : null;

                // Enable save button if successful
                if (calibrationResult.Success)
                {
                    SaveCalibrationButton.Visibility = Visibility.Visible;
                }

                _logging.Info($"Fan calibration completed: {calibrationResult.Success}");
            }
            catch (OperationCanceledException)
            {
                ProgressText.Text = Strings.CsVmTools_FanCalibrationControl_Cancelled;
                _logging.Info("Fan calibration cancelled by user");
            }
            catch (Exception ex)
            {
                ProgressText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_Failed), ex.Message);
                _logging.Error($"Fan calibration failed: {ex.Message}", ex);
                MessageBox.Show(Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_Failed), ex.Message), Strings.CsVmTools_FanCalibrationControl_Error, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                // Reset UI
                StartCalibrationButton.Visibility = Visibility.Visible;
                StopCalibrationButton.Visibility = Visibility.Collapsed;
                _calibrationCts?.Dispose();
                _calibrationCts = null;
            }
        }

        private Task DisplayCalibrationResultsAsync(FanCalibrationResult result)
        {
            ResultsGroup.Visibility = Visibility.Visible;

            if (result.Success)
            {
                ResultsSummaryText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_SuccessSummary), result.CalibrationPoints.Count, result.Duration.TotalSeconds);
                ResultsSummaryText.Foreground = System.Windows.Media.Brushes.Green;
            }
            else
            {
                ResultsSummaryText.Text = Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_IssueSummary), result.CalibrationPoints.Count, result.CalibrationPoints.Count(p => !p.VerificationPassed));
                ResultsSummaryText.Foreground = System.Windows.Media.Brushes.Orange;
            }

            // Convert to display format
            var displayItems = result.CalibrationPoints.Select(p => new CalibrationResultDisplayItem
            {
                RequestedPercent = p.RequestedPercent,
                AppliedLevel = p.AppliedLevel,
                MeasuredRpm = p.MeasuredRpm,
                RpmRange = $"{p.RpmRangeMin}-{p.RpmRangeMax}",
                Status = p.VerificationPassed ? Strings.CsVmTools_FanCalibrationControl_Passed : Strings.CsVmTools_FanCalibrationControl_FailedPoint,
                DurationFormatted = p.Duration.TotalSeconds.ToString("F1") + "s"
            }).ToList();

            CalibrationResultsGrid.ItemsSource = displayItems;

            return Task.CompletedTask;
        }

        private void StopCalibrationButton_Click(object sender, RoutedEventArgs e)
        {
            _calibrationCts?.Cancel();
        }

        private void RestoreAutoButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fanVerifier == null)
            {
                MessageBox.Show(Strings.CsVmTools_FanCalibrationControl_FanServiceUnavailable, Strings.CsVmTools_FanCalibrationControl_RestoreUnavailable, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var restored = _fanVerifier.RestoreFanControlAfterCalibration();
            ProgressText.Text = restored
                ? Strings.CsVmTools_FanCalibrationControl_AutoRestored
                : Strings.CsVmTools_FanCalibrationControl_AutoRestoreFailed;
            ProgressGroup.Visibility = Visibility.Visible;
            UpdateFanStatus();
        }

        private void LoadCalibrationButton_Click(object sender, RoutedEventArgs e)
        {
            UpdateCalibrationStatus();
            UpdateFanStatus();
            var calibration = _calibrationStorage.GetCalibration(_currentModelId);
            var fanCount = calibration?.FanCalibrations.Count ?? 0;
            MessageBox.Show(
                fanCount == 1
                    ? Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_LoadedSingle), _currentModelId, fanCount)
                    : Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_LoadedMultiple), _currentModelId, fanCount),
                Strings.CsVmTools_FanCalibrationControl_Loaded,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private async void SaveCalibrationButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_lastCalibrationResult == null || !_lastCalibrationResult.Success)
                {
                    MessageBox.Show(
                        Strings.CsVmTools_FanCalibrationControl_NoResultToSave,
                        Strings.CsVmTools_FanCalibrationControl_NothingToSave,
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                var calibration = _calibrationStorage.CreateCalibrationFromResults(
                    _currentModelId,
                    new List<FanCalibrationResult> { _lastCalibrationResult },
                    _currentModelId);
                await _calibrationStorage.StoreCalibrationAsync(_currentModelId, calibration);
                UpdateCalibrationStatus();
                SaveCalibrationButton.Visibility = Visibility.Collapsed;

                MessageBox.Show(
                    Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_SavedForModel), _currentModelId),
                    Strings.CsVmTools_FanCalibrationControl_Saved,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _logging.Error($"Failed to save calibration: {ex.Message}", ex);
                MessageBox.Show(Strings.Format(nameof(Strings.CsVmTools_FanCalibrationControl_SaveFailed), ex.Message), Strings.CsVmTools_FanCalibrationControl_SaveError, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearCalibrationButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                Strings.CsVmTools_FanCalibrationControl_ClearPrompt,
                Strings.CsVmTools_FanCalibrationControl_ClearTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                // Clear calibration data
                UpdateCalibrationStatus();
                MessageBox.Show(Strings.CsVmTools_FanCalibrationControl_Cleared, Strings.CsVmTools_FanCalibrationControl_ClearedTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private static string GenerateModelId(string modelInfo)
        {
            return FanCalibrationStorageService.NormalizeModelId(modelInfo);
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// Display item for calibration results DataGrid.
    /// </summary>
    public class CalibrationResultDisplayItem
    {
        public int RequestedPercent { get; set; }
        public int AppliedLevel { get; set; }
        public int MeasuredRpm { get; set; }
        public string RpmRange { get; set; } = "";
        public string Status { get; set; } = "";
        public string DurationFormatted { get; set; } = "";
    }
}
