using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using OmenCore.Services;
using OmenCore.Services.SystemOptimizer;
using OmenCore.Services.SystemOptimizer.Optimizations;
using OmenCore.Utils;
using OmenCore.Localization;

namespace OmenCore.ViewModels
{
    /// <summary>
    /// ViewModel for the System Optimizer view.
    /// </summary>
    public class SystemOptimizerViewModel : INotifyPropertyChanged
    {
        private readonly LoggingService _logger;
        private readonly SystemOptimizerService _optimizerService;
        
        private bool _isLoading;
        private string _statusMessage = Strings.CsVmTools_SystemOptimizer_Done;
        private OptimizationState? _currentState;
        private bool _hasUnsavedChanges;
        private int _operationCurrentStep;
        private int _operationTotalSteps;
        private string _operationProgressLabel = string.Empty;
        private readonly DispatcherTimer _verificationTimer;
        private DateTime? _lastVerifiedAt;
        private string _verificationSummary = Strings.CsVmTools_SystemOptimizer_VerificationPending;
        private bool _hasStateDrift;
        private OptimizationDriftSummary _lastDriftSummary = new();
        private string _driftWarningRollup = Strings.CsVmTools_SystemOptimizer_NoDriftExplanations;
        private string _lastExportedReportPath = string.Empty;
        private OptimizationState? _expectedStateForDrift;
        private string _preflightSummary = Strings.CsVmTools_SystemOptimizer_PreflightNotLoaded;
        private string _preflightWarningRollup = Strings.CsVmTools_SystemOptimizer_NoPreflightWarnings;
        private bool _preflightHasHighRisk;
        private int _preflightHighRiskCount;
        
        public event PropertyChangedEventHandler? PropertyChanged;

        public SystemOptimizerViewModel(LoggingService logger)
        {
            _logger = logger;
            
            // Initialize optimizer (creates its own backup service internally)
            _optimizerService = new SystemOptimizerService(logger);
            
            // Subscribe to status updates — marshal to UI thread so StatusMessage
            // can be safely set from background threads (avoids cross-thread binding errors).
            _optimizerService.StatusChanged += status => 
            {
                DispatcherHelper.RunOnUiThread(() => HandleServiceStatus(status));
            };
            
            // Initialize collections
            PowerOptimizations = new ObservableCollection<OptimizationItem>();
            ServiceOptimizations = new ObservableCollection<OptimizationItem>();
            NetworkOptimizations = new ObservableCollection<OptimizationItem>();
            InputOptimizations = new ObservableCollection<OptimizationItem>();
            VisualOptimizations = new ObservableCollection<OptimizationItem>();
            StorageOptimizations = new ObservableCollection<OptimizationItem>();
            
            // Initialize commands
            RefreshCommand = new RelayCommand(_ => _ = RefreshStateAsync());
            ApplyGamingMaxCommand = new RelayCommand(_ => _ = ApplyGamingMaxAsync());
            ApplyBalancedCommand = new RelayCommand(_ => _ = ApplyBalancedAsync());
            RevertAllCommand = new RelayCommand(_ => _ = RevertAllAsync());
            ApplyPowerCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_PowerCategory, PowerOptimizations), _ => CanApplyCategory(PowerOptimizations));
            ApplyServicesCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_ServicesCategory, ServiceOptimizations), _ => CanApplyCategory(ServiceOptimizations));
            ApplyNetworkCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_NetworkCategory, NetworkOptimizations), _ => CanApplyCategory(NetworkOptimizations));
            ApplyInputCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_InputCategory, InputOptimizations), _ => CanApplyCategory(InputOptimizations));
            ApplyVisualCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_VisualCategory, VisualOptimizations), _ => CanApplyCategory(VisualOptimizations));
            ApplyStorageCommand = new RelayCommand(_ => _ = ApplyCategoryAsync(Strings.CsVmTools_SystemOptimizer_StorageCategory, StorageOptimizations), _ => CanApplyCategory(StorageOptimizations));
            RefreshPreflightCommand = new RelayCommand(_ => _ = RefreshPreflightAsync());
            ExportOptimizationReportCommand = new RelayCommand(_ => _ = ExportOptimizationReportAsync(), _ => !IsLoading);
            OpenExportedReportCommand = new RelayCommand(_ => OpenExportedReport(), _ => CanOpenExportedReport);
            CopyExportedReportPathCommand = new RelayCommand(_ => CopyExportedReportPath(), _ => CanCopyExportedReportPath);

            _verificationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromHours(1)
            };
            _verificationTimer.Tick += async (_, _) => await RunBackgroundVerificationAsync();
            _verificationTimer.Start();
            
            // Load initial state
            _ = RefreshStateAsync();
        }

        // ========== PROPERTIES ==========

        public bool IsLoading
        {
            get => _isLoading;
            set { _isLoading = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsNotLoading)); RaiseCategoryCommandStates(); }
        }

        public bool IsNotLoading => !_isLoading;

        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(); }
        }

        public bool HasUnsavedChanges
        {
            get => _hasUnsavedChanges;
            set { _hasUnsavedChanges = value; OnPropertyChanged(); }
        }

        public int OperationCurrentStep
        {
            get => _operationCurrentStep;
            private set { _operationCurrentStep = value; OnPropertyChanged(); OnPropertyChanged(nameof(OperationProgressValue)); OnPropertyChanged(nameof(OperationProgressText)); OnPropertyChanged(nameof(HasOperationProgress)); }
        }

        public int OperationTotalSteps
        {
            get => _operationTotalSteps;
            private set { _operationTotalSteps = value; OnPropertyChanged(); OnPropertyChanged(nameof(OperationProgressMaximum)); OnPropertyChanged(nameof(OperationProgressText)); OnPropertyChanged(nameof(HasOperationProgress)); }
        }

        public string OperationProgressLabel
        {
            get => _operationProgressLabel;
            private set { _operationProgressLabel = value; OnPropertyChanged(); }
        }

        public bool HasOperationProgress => OperationTotalSteps > 0;
        public double OperationProgressValue => OperationCurrentStep;
        public double OperationProgressMaximum => OperationTotalSteps > 0 ? OperationTotalSteps : 1;
        public string OperationProgressText => HasOperationProgress ? Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ProgressStep), OperationCurrentStep, OperationTotalSteps) : string.Empty;

        public int ActiveOptimizationCount => _currentState?.ActiveCount ?? 0;
        public int TotalOptimizationCount => _currentState?.TotalCount ?? 0;
        public DateTime? LastVerifiedAt
        {
            get => _lastVerifiedAt;
            private set
            {
                _lastVerifiedAt = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(LastVerifiedText));
            }
        }

        public string LastVerifiedText => LastVerifiedAt.HasValue
            ? Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_LastVerified), LastVerifiedAt.Value)
            : Strings.CsVmTools_SystemOptimizer_VerificationPending;

        public string VerificationSummary
        {
            get => _verificationSummary;
            private set { _verificationSummary = value; OnPropertyChanged(); }
        }

        public bool HasStateDrift
        {
            get => _hasStateDrift;
            private set { _hasStateDrift = value; OnPropertyChanged(); }
        }

        public string DriftSummaryText => _lastDriftSummary.HasDrift
            ? _lastDriftSummary.OneLinerSummary
            : Strings.CsVmTools_SystemOptimizer_NoDrift;

        public string DriftWarningRollup
        {
            get => _driftWarningRollup;
            private set { _driftWarningRollup = value; OnPropertyChanged(); }
        }

        public string LastExportedReportPath
        {
            get => _lastExportedReportPath;
            private set
            {
                _lastExportedReportPath = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasExportedReport));
                OnPropertyChanged(nameof(CanOpenExportedReport));
                OnPropertyChanged(nameof(CanCopyExportedReportPath));
            }
        }

        public bool HasExportedReport => !string.IsNullOrWhiteSpace(LastExportedReportPath);
        public bool CanOpenExportedReport => SystemOptimizerReportActionGuard.CanOpenReport(LastExportedReportPath);
        public bool CanCopyExportedReportPath => SystemOptimizerReportActionGuard.CanCopyPath(LastExportedReportPath);

        public string OptimizationSummary => 
            Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ActiveCount), ActiveOptimizationCount, TotalOptimizationCount);

        public string PreflightSummary
        {
            get => _preflightSummary;
            private set { _preflightSummary = value; OnPropertyChanged(); }
        }

        public string PreflightWarningRollup
        {
            get => _preflightWarningRollup;
            private set { _preflightWarningRollup = value; OnPropertyChanged(); }
        }

        public bool PreflightHasHighRisk
        {
            get => _preflightHasHighRisk;
            private set { _preflightHasHighRisk = value; OnPropertyChanged(); OnPropertyChanged(nameof(PreflightRiskBannerText)); }
        }

        public int PreflightHighRiskCount
        {
            get => _preflightHighRiskCount;
            private set { _preflightHighRiskCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(PreflightRiskBannerText)); }
        }

        public string PreflightRiskBannerText => PreflightHasHighRisk
            ? Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_HighRiskFound), PreflightHighRiskCount)
            : Strings.CsVmTools_SystemOptimizer_NoHighRisk;

        // Optimization Collections
        public ObservableCollection<OptimizationItem> PowerOptimizations { get; }
        public ObservableCollection<OptimizationItem> ServiceOptimizations { get; }
        public ObservableCollection<OptimizationItem> NetworkOptimizations { get; }
        public ObservableCollection<OptimizationItem> InputOptimizations { get; }
        public ObservableCollection<OptimizationItem> VisualOptimizations { get; }
        public ObservableCollection<OptimizationItem> StorageOptimizations { get; }

        // ========== COMMANDS ==========

        public ICommand RefreshCommand { get; }
        public ICommand ApplyGamingMaxCommand { get; }
        public ICommand ApplyBalancedCommand { get; }
        public ICommand RevertAllCommand { get; }
        public ICommand ApplyPowerCommand { get; }
        public ICommand ApplyServicesCommand { get; }
        public ICommand ApplyNetworkCommand { get; }
        public ICommand ApplyInputCommand { get; }
        public ICommand ApplyVisualCommand { get; }
        public ICommand ApplyStorageCommand { get; }
        public ICommand RefreshPreflightCommand { get; }
        public ICommand ExportOptimizationReportCommand { get; }
        public ICommand OpenExportedReportCommand { get; }
        public ICommand CopyExportedReportPathCommand { get; }

        // ========== METHODS ==========

        public async Task RefreshStateAsync(bool showOverlay = true)
        {
            try
            {
                if (showOverlay)
                {
                    IsLoading = true;
                }

                SetStatusAction(showOverlay ? Strings.CsVmTools_SystemOptimizer_ScanningState : Strings.CsVmTools_SystemOptimizer_RefreshingState);
                
                _currentState = await _optimizerService.VerifyStateAsync();
                _expectedStateForDrift = _currentState;
                LastVerifiedAt = _currentState.LastChecked;
                VerificationSummary = Strings.CsVmTools_SystemOptimizer_StateVerified;
                HasStateDrift = false;
                _lastDriftSummary = new OptimizationDriftSummary();
                DriftWarningRollup = Strings.CsVmTools_SystemOptimizer_NoDriftExplanations;
                OnPropertyChanged(nameof(DriftSummaryText));

                await RefreshPreflightAsync(showStatus: false);
                
                UpdateOptimizationCollections();
                
                OnPropertyChanged(nameof(ActiveOptimizationCount));
                OnPropertyChanged(nameof(TotalOptimizationCount));
                OnPropertyChanged(nameof(OptimizationSummary));
                
                SetStatusDone();
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to refresh optimization state: {ex.Message}");
                SetStatusFailed(ex.Message);
            }
            finally
            {
                if (showOverlay)
                {
                    IsLoading = false;
                }
            }
        }

        private void UpdateOptimizationCollections()
        {
            if (_currentState == null) return;
            
            DispatcherHelper.RunOnUiThread(() =>
            {
                // Power
                PowerOptimizations.Clear();
                PowerOptimizations.Add(new OptimizationItem
                {
                    Id = "power_ultimate_perf",
                    Name = Strings.CsVmTools_SystemOptimizer_UltimatePerformance,
                    Description = Strings.CsVmTools_SystemOptimizer_UltimatePerformanceDescription,
                    IsEnabled = _currentState.Power.UltimatePerformancePlan,
                    Risk = OptimizationRisk.Low,
                    Category = "Power",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                PowerOptimizations.Add(new OptimizationItem
                {
                    Id = "power_gpu_scheduling",
                    Name = Strings.CsVmTools_SystemOptimizer_HardwareScheduling,
                    Description = Strings.CsVmTools_SystemOptimizer_HardwareSchedulingDescription,
                    IsEnabled = _currentState.Power.HardwareGpuScheduling,
                    Risk = OptimizationRisk.Low,
                    Category = "Power",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                PowerOptimizations.Add(new OptimizationItem
                {
                    Id = "power_game_mode",
                    Name = Strings.CsVmTools_SystemOptimizer_GameMode,
                    Description = Strings.CsVmTools_SystemOptimizer_GameModeDescription,
                    IsEnabled = _currentState.Power.GameModeEnabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Power",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                PowerOptimizations.Add(new OptimizationItem
                {
                    Id = "power_foreground_priority",
                    Name = Strings.CsVmTools_SystemOptimizer_ForegroundPriority,
                    Description = Strings.CsVmTools_SystemOptimizer_ForegroundPriorityDescription,
                    IsEnabled = _currentState.Power.ForegroundPriority,
                    Risk = OptimizationRisk.Low,
                    Category = "Power",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                // Services
                ServiceOptimizations.Clear();
                ServiceOptimizations.Add(new OptimizationItem
                {
                    Id = "service_telemetry",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableTelemetry,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableTelemetryDescription,
                    IsEnabled = _currentState.Services.TelemetryDisabled,
                    Risk = OptimizationRisk.Medium,
                    Category = "Services",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                ServiceOptimizations.Add(new OptimizationItem
                {
                    Id = "service_sysmain",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableSysMain,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableSysMainDescription,
                    IsEnabled = _currentState.Services.SysMainDisabled,
                    Risk = OptimizationRisk.Medium,
                    Category = "Services",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                ServiceOptimizations.Add(new OptimizationItem
                {
                    Id = "service_search",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableSearch,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableSearchDescription,
                    IsEnabled = _currentState.Services.SearchIndexingDisabled,
                    Risk = OptimizationRisk.Medium,
                    Warning = Strings.CsVmTools_SystemOptimizer_SearchWarning,
                    Category = "Services",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                ServiceOptimizations.Add(new OptimizationItem
                {
                    Id = "service_diagtrack",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableConnectedExperiences,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableConnectedExperiencesDescription,
                    IsEnabled = _currentState.Services.DiagTrackDisabled,
                    Risk = OptimizationRisk.Medium,
                    Category = "Services",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                // Network
                NetworkOptimizations.Clear();
                NetworkOptimizations.Add(new OptimizationItem
                {
                    Id = "network_tcp_nodelay",
                    Name = Strings.CsVmTools_SystemOptimizer_TcpNoDelay,
                    Description = Strings.CsVmTools_SystemOptimizer_TcpNoDelayDescription,
                    IsEnabled = _currentState.Network.TcpNoDelay,
                    Risk = OptimizationRisk.Low,
                    Category = "Network",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                NetworkOptimizations.Add(new OptimizationItem
                {
                    Id = "network_tcp_ack",
                    Name = Strings.CsVmTools_SystemOptimizer_TcpAck,
                    Description = Strings.CsVmTools_SystemOptimizer_TcpAckDescription,
                    IsEnabled = _currentState.Network.TcpAckFrequency,
                    Risk = OptimizationRisk.Low,
                    Category = "Network",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                NetworkOptimizations.Add(new OptimizationItem
                {
                    Id = "network_delivery_opt",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableP2p,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableP2pDescription,
                    IsEnabled = _currentState.Network.DeliveryOptimizationDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Network",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                NetworkOptimizations.Add(new OptimizationItem
                {
                    Id = "network_nagle",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableNagle,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableNagleDescription,
                    IsEnabled = _currentState.Network.NagleDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Network",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                // Input
                InputOptimizations.Clear();
                InputOptimizations.Add(new OptimizationItem
                {
                    Id = "input_mouse_accel",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableMouseAcceleration,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableMouseAccelerationDescription,
                    IsEnabled = _currentState.Input.MouseAccelerationDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Input",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                InputOptimizations.Add(new OptimizationItem
                {
                    Id = "input_game_dvr",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableGameDvr,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableGameDvrDescription,
                    IsEnabled = _currentState.Input.GameDvrDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Input",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                InputOptimizations.Add(new OptimizationItem
                {
                    Id = "input_game_bar",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableXboxBar,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableXboxBarDescription,
                    IsEnabled = _currentState.Input.GameBarDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Input",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                InputOptimizations.Add(new OptimizationItem
                {
                    Id = "input_fullscreen_opt",
                    Name = Strings.CsVmTools_SystemOptimizer_FullscreenOptimizations,
                    Description = Strings.CsVmTools_SystemOptimizer_FullscreenOptimizationsDescription,
                    IsEnabled = _currentState.Input.FullscreenOptimizationsDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Input",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                // Visual
                VisualOptimizations.Clear();
                VisualOptimizations.Add(new OptimizationItem
                {
                    Id = "visual_transparency",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableTransparency,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableTransparencyDescription,
                    IsEnabled = _currentState.Visual.TransparencyDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Visual",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                VisualOptimizations.Add(new OptimizationItem
                {
                    Id = "visual_animations",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableAnimations,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableAnimationsDescription,
                    IsEnabled = _currentState.Visual.AnimationsDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Visual",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                // Storage
                StorageOptimizations.Clear();
                if (_currentState.Storage.IsSsd)
                {
                    StorageOptimizations.Add(new OptimizationItem
                    {
                        Id = "storage_trim",
                        Name = Strings.CsVmTools_SystemOptimizer_SsdTrim,
                        Description = Strings.CsVmTools_SystemOptimizer_SsdTrimDescription,
                        IsEnabled = _currentState.Storage.TrimEnabled,
                        Risk = OptimizationRisk.Low,
                        Category = "Storage",
                        OnToggleAsync = ToggleOptimizationAsync
                    });
                }
                StorageOptimizations.Add(new OptimizationItem
                {
                    Id = "storage_last_access",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableLastAccess,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableLastAccessDescription,
                    IsEnabled = _currentState.Storage.LastAccessDisabled,
                    Risk = OptimizationRisk.Low,
                    Category = "Storage",
                    OnToggleAsync = ToggleOptimizationAsync
                });
                StorageOptimizations.Add(new OptimizationItem
                {
                    Id = "storage_8dot3",
                    Name = Strings.CsVmTools_SystemOptimizer_DisableShortNames,
                    Description = Strings.CsVmTools_SystemOptimizer_DisableShortNamesDescription,
                    IsEnabled = _currentState.Storage.ShortNamesDisabled,
                    Risk = OptimizationRisk.Low,
                    Warning = Strings.CsVmTools_SystemOptimizer_ShortNamesWarning,
                    Category = "Storage",
                    OnToggleAsync = ToggleOptimizationAsync
                });

                ApplyRiskAssessmentMetadata(PowerOptimizations);
                ApplyRiskAssessmentMetadata(ServiceOptimizations);
                ApplyRiskAssessmentMetadata(NetworkOptimizations);
                ApplyRiskAssessmentMetadata(InputOptimizations);
                ApplyRiskAssessmentMetadata(VisualOptimizations);
                ApplyRiskAssessmentMetadata(StorageOptimizations);
                RaiseCategoryCommandStates();
            });
        }

        private async Task ToggleOptimizationAsync(OptimizationItem item, bool desiredState)
        {
            try
            {
                if (item.IsApplying)
                {
                    return;
                }

                item.IsApplying = true;
                SetStatusAction(desiredState ? Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyingItem), item.Name) : Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_RevertingItem), item.Name));
                
                OptimizationResult result;
                
                if (desiredState)
                {
                    result = await _optimizerService.ApplyOptimizationAsync(item.Id);
                }
                else
                {
                    result = await _optimizerService.RevertOptimizationAsync(item.Id);
                }
                
                if (result.Success)
                {
                    item.IsEnabled = desiredState;
                    SetStatusDone($"{item.Name} {(item.IsEnabled ? "enabled" : "disabled")}");
                    
                    if (result.RequiresReboot)
                    {
                        SetStatusDone($"{item.Name} {(item.IsEnabled ? "enabled" : "disabled")} (reboot required)");
                    }
                }
                else
                {
                    SetStatusFailed(result.ErrorMessage);
                }
                
                // Refresh authoritative state without blocking the whole page for a single-item toggle.
                await RefreshStateAsync(showOverlay: false);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to toggle optimization: {ex.Message}");
                SetStatusFailed(ex.Message);
            }
            finally
            {
                item.IsApplying = false;
            }
        }

        private async Task ApplyGamingMaxAsync()
        {
            var preflight = await _optimizerService.GeneratePreflightReportAsync(includeHighRisk: true);

            var msgResult = MessageBox.Show(
                Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_GamingMaximumPrompt), SystemOptimizerPreflightFormatter.BuildSummary(preflight), SystemOptimizerPreflightFormatter.BuildWarningRollup(preflight)),
                Strings.CsVmTools_SystemOptimizer_GamingMaximum,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            
            if (msgResult != MessageBoxResult.Yes) return;
            
            try
            {
                IsLoading = true;
                var results = await _optimizerService.ApplyGamingMaximumAsync();
                
                var successCount = results.Count(r => r.Success);
                var failCount = results.Count - successCount;
                var rebootNeeded = results.Any(r => r.RequiresReboot && r.Success);
                
                SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_AppliedCount), successCount, results.Count));
                
                if (failCount > 0)
                {
                    SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_AppliedWithFailures), successCount, results.Count, failCount));
                }
                
                if (rebootNeeded)
                {
                    var reboot = MessageBox.Show(
                        Strings.CsVmTools_SystemOptimizer_RebootPrompt,
                        Strings.CsVmTools_SystemOptimizer_RebootRequired,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question);
                    
                    if (reboot == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start("shutdown", "/r /t 0");
                    }
                }
                
                await RefreshStateAsync();
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to apply gaming max: {ex.Message}");
                SetStatusFailed(ex.Message);
                MessageBox.Show(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyFailed), ex.Message),
                    Strings.CsVmTools_SystemOptimizer_Error, MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task ApplyCategoryAsync(string categoryName, ObservableCollection<OptimizationItem> optimizations)
        {
            var pendingItems = optimizations.Where(item => !item.IsEnabled).ToList();
            if (!pendingItems.Any())
            {
                SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_CategoryAlreadyApplied), categoryName));
                return;
            }

            var confirmation = MessageBox.Show(
                Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyCategoryPrompt), pendingItems.Count, categoryName),
                Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyCategoryTitle), categoryName),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirmation != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                IsLoading = true;
                OperationTotalSteps = pendingItems.Count;

                var successCount = 0;
                var failCount = 0;

                for (var index = 0; index < pendingItems.Count; index++)
                {
                    var item = pendingItems[index];
                    OperationCurrentStep = index + 1;
                    OperationProgressLabel = Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyingItem), item.Name);
                    SetStatusAction(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ApplyingItem), item.Name));

                    var result = await _optimizerService.ApplyOptimizationAsync(item.Id);
                    if (result.Success)
                    {
                        successCount++;
                    }
                    else
                    {
                        failCount++;
                    }
                }

                if (failCount > 0)
                {
                    SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_CategoryWithFailures), successCount, pendingItems.Count, categoryName, failCount));
                }
                else
                {
                    SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_CategoryApplied), successCount, categoryName));
                }

                await RefreshStateAsync(showOverlay: false);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to apply {categoryName}: {ex.Message}");
                SetStatusFailed(ex.Message);
            }
            finally
            {
                ClearOperationProgress();
                IsLoading = false;
            }
        }

        private async Task ApplyBalancedAsync()
        {
            var preflight = await _optimizerService.GeneratePreflightReportAsync(includeHighRisk: false);

            var msgResult = MessageBox.Show(
                Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_BalancedPrompt), SystemOptimizerPreflightFormatter.BuildSummary(preflight), SystemOptimizerPreflightFormatter.BuildWarningRollup(preflight)),
                Strings.CsVmTools_SystemOptimizer_BalancedTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            
            if (msgResult != MessageBoxResult.Yes) return;
            
            try
            {
                IsLoading = true;
                var results = await _optimizerService.ApplyBalancedAsync();
                
                var successCount = results.Count(r => r.Success);
                SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_AppliedCount), successCount, results.Count));
                
                await RefreshStateAsync();
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to apply balanced: {ex.Message}");
                SetStatusFailed(ex.Message);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task RevertAllAsync()
        {
            var msgResult = MessageBox.Show(
                Strings.CsVmTools_SystemOptimizer_RevertAllPrompt,
                Strings.CsVmTools_SystemOptimizer_RevertAllTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            
            if (msgResult != MessageBoxResult.Yes) return;
            
            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(60));
            try
            {
                IsLoading = true;
                var results = await _optimizerService.RevertAllAsync(cts.Token);
                
                var successCount = results.Count(r => r.Success);
                SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_RevertedCount), successCount, results.Count));
                
                await RefreshStateAsync();
            }
            catch (OperationCanceledException)
            {
                _logger.Error("Revert operation timed out after 60 seconds");
                SetStatusFailed(Strings.CsVmTools_SystemOptimizer_RevertTimedOut);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to revert: {ex.Message}");
                SetStatusFailed(ex.Message);
            }
            finally
            {
                IsLoading = false;
            }
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void SetStatusAction(string action)
        {
            StatusMessage = Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ActionInProgress), action.Trim().TrimEnd('.'));
        }

        private void SetStatusDone(string? details = null)
        {
            StatusMessage = string.IsNullOrWhiteSpace(details) ? Strings.CsVmTools_SystemOptimizer_Done : Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_DoneWithDetails), details);
        }

        private void SetStatusFailed(string? reason)
        {
            StatusMessage = Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_Failed), reason);
        }

        private void HandleServiceStatus(string status)
        {
            StatusMessage = status;
            UpdateOperationProgressFromStatus(status);
        }

        private void UpdateOperationProgressFromStatus(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
            {
                return;
            }

            var match = Regex.Match(status, @"^\[(\d+)(?:-\d+)?\/(\d+)\]\s*(.+)$");
            if (match.Success &&
                int.TryParse(match.Groups[1].Value, out var currentStep) &&
                int.TryParse(match.Groups[2].Value, out var totalSteps))
            {
                OperationCurrentStep = currentStep;
                OperationTotalSteps = totalSteps;
                OperationProgressLabel = match.Groups[3].Value.Trim();
                return;
            }

            if (status.StartsWith("Revert complete", StringComparison.OrdinalIgnoreCase) ||
                status.StartsWith("Failed:", StringComparison.OrdinalIgnoreCase) ||
                status.StartsWith("Done", StringComparison.OrdinalIgnoreCase) ||
                status.StartsWith("Complete:", StringComparison.OrdinalIgnoreCase))
            {
                ClearOperationProgress();
            }
        }

        private void ClearOperationProgress()
        {
            OperationCurrentStep = 0;
            OperationTotalSteps = 0;
            OperationProgressLabel = string.Empty;
            RaiseCategoryCommandStates();
        }

        private async Task RunBackgroundVerificationAsync()
        {
            if (IsLoading || _currentState == null)
            {
                return;
            }

            try
            {
                var expectedState = _currentState;
                var verifiedState = await _optimizerService.VerifyStateAsync();
                LastVerifiedAt = verifiedState.LastChecked;

                var driftSummary = SystemOptimizerService.GetDriftExplanations(expectedState, verifiedState);
                if (!driftSummary.HasDrift)
                {
                    VerificationSummary = Strings.CsVmTools_SystemOptimizer_NoDriftVerified;
                    HasStateDrift = false;
                    _lastDriftSummary = driftSummary;
                    DriftWarningRollup = Strings.CsVmTools_SystemOptimizer_NoDriftExplanations;
                    OnPropertyChanged(nameof(DriftSummaryText));
                    return;
                }

                var autoCorrectionResults = await _optimizerService.CorrectMinorDriftAsync(expectedState, verifiedState);
                if (autoCorrectionResults.Any(result => result.Success))
                {
                    verifiedState = await _optimizerService.VerifyStateAsync();
                    LastVerifiedAt = verifiedState.LastChecked;
                    driftSummary = SystemOptimizerService.GetDriftExplanations(expectedState, verifiedState);
                }

                _currentState = verifiedState;
                _expectedStateForDrift = expectedState;
                UpdateOptimizationCollections();
                OnPropertyChanged(nameof(ActiveOptimizationCount));
                OnPropertyChanged(nameof(TotalOptimizationCount));
                OnPropertyChanged(nameof(OptimizationSummary));

                _lastDriftSummary = driftSummary;
                DriftWarningRollup = driftSummary.HasDrift
                    ? string.Join(" | ", driftSummary.DriftedItems.Take(3).Select(d => d.Explanation))
                    : Strings.CsVmTools_SystemOptimizer_NoDriftExplanations;
                OnPropertyChanged(nameof(DriftSummaryText));

                HasStateDrift = driftSummary.HasDrift;
                VerificationSummary = HasStateDrift
                    ? Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_DriftDetected), string.Join(", ", driftSummary.DriftedItems.Select(d => d.Name).Take(3)))
                    : Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_AutoCorrected), autoCorrectionResults.Count(result => result.Success));

                await RefreshPreflightAsync(showStatus: false);
            }
            catch (Exception ex)
            {
                _logger.Error($"Background optimizer verification failed: {ex.Message}");
                VerificationSummary = Strings.CsVmTools_SystemOptimizer_VerificationFailed;
            }
        }

        private async Task RefreshPreflightAsync(bool showStatus = true)
        {
            try
            {
                if (showStatus)
                {
                    SetStatusAction(Strings.CsVmTools_SystemOptimizer_RefreshingPreflight);
                }

                var report = await _optimizerService.GeneratePreflightReportAsync(includeHighRisk: true);
                PreflightSummary = SystemOptimizerPreflightFormatter.BuildSummary(report);
                PreflightWarningRollup = SystemOptimizerPreflightFormatter.BuildWarningRollup(report);
                PreflightHasHighRisk = report.HasHighRisk;
                PreflightHighRiskCount = report.HighRiskCount;

                if (showStatus)
                {
                    SetStatusDone(Strings.CsVmTools_SystemOptimizer_PreflightUpdated);
                }
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to refresh preflight: {ex.Message}");
                if (showStatus)
                {
                    SetStatusFailed(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_PreflightFailed), ex.Message));
                }
            }
        }

        private async Task ExportOptimizationReportAsync()
        {
            try
            {
                SetStatusAction(Strings.CsVmTools_SystemOptimizer_ExportingReport);
                var exportPath = await _optimizerService.ExportOptimizationReportAsync(_expectedStateForDrift);
                if (string.IsNullOrWhiteSpace(exportPath))
                {
                    SetStatusFailed(Strings.CsVmTools_SystemOptimizer_CannotExportReport);
                    return;
                }

                LastExportedReportPath = exportPath;
                SetStatusDone(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ReportExported), exportPath));
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to export optimization report: {ex.Message}");
                SetStatusFailed(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_ReportExportFailed), ex.Message));
            }
        }

        private void OpenExportedReport()
        {
            var path = SystemOptimizerReportActionGuard.NormalizePath(LastExportedReportPath);
            if (!SystemOptimizerReportActionGuard.CanOpenReport(path))
            {
                SetStatusFailed(Strings.CsVmTools_SystemOptimizer_ReportMissing);
                return;
            }

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                {
                    UseShellExecute = true
                });
                SetStatusDone(Strings.CsVmTools_SystemOptimizer_ReportOpened);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to open optimization report: {ex.Message}");
                SetStatusFailed(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_CannotOpenReport), ex.Message));
            }
        }

        private void CopyExportedReportPath()
        {
            var path = SystemOptimizerReportActionGuard.NormalizePath(LastExportedReportPath);
            if (!SystemOptimizerReportActionGuard.CanCopyPath(path))
            {
                SetStatusFailed(Strings.CsVmTools_SystemOptimizer_NoReportPath);
                return;
            }

            try
            {
                Clipboard.SetText(path);
                SetStatusDone(Strings.CsVmTools_SystemOptimizer_ReportPathCopied);
            }
            catch (Exception ex)
            {
                _logger.Error($"Failed to copy report path: {ex.Message}");
                SetStatusFailed(Strings.Format(nameof(Strings.CsVmTools_SystemOptimizer_CannotCopyReportPath), ex.Message));
            }
        }

        private bool CanApplyCategory(ObservableCollection<OptimizationItem> optimizations)
        {
            return !IsLoading && optimizations.Any(item => !item.IsEnabled);
        }

        private void RaiseCategoryCommandStates()
        {
            (ApplyPowerCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ApplyServicesCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ApplyNetworkCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ApplyInputCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ApplyVisualCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ApplyStorageCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (ExportOptimizationReportCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (OpenExportedReportCommand as RelayCommand)?.RaiseCanExecuteChanged();
            (CopyExportedReportPathCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }

        private static void ApplyRiskAssessmentMetadata(IEnumerable<OptimizationItem> items)
        {
            foreach (var item in items)
            {
                var details = GetRiskAssessment(item.Id);
                item.DetailedDescription = details.DetailedDescription;
                item.AffectedRegistryKeys = details.AffectedRegistryKeys;
                item.ServiceNamesAffected = details.ServiceNamesAffected;
                item.UndoInstructions = details.UndoInstructions;
            }
        }

        private static OptimizationRiskAssessment GetRiskAssessment(string optimizationId)
        {
            return optimizationId switch
            {
                "power_ultimate_perf" => new OptimizationRiskAssessment(
                    "Switches the active Windows power plan to the highest-performance profile available so CPU and GPU boost behavior stays aggressive during gameplay.",
                    Array.Empty<string>(),
                    new[] { "powercfg /setactive e9a42b02-d5df-448d-aa00-03f14749eb61", "Fallback: powercfg /setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" },
                    "Restore the Balanced plan with: powercfg /setactive 381b4222-f694-41f0-9685-ff5bb260df2e"),
                "power_gpu_scheduling" => new OptimizationRiskAssessment(
                    "Enables Hardware-Accelerated GPU Scheduling so Windows can submit GPU work with lower CPU overhead on supported systems.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\HwSchMode" },
                    Array.Empty<string>(),
                    "Set HwSchMode back to 0 or remove it, then reboot Windows."),
                "power_game_mode" => new OptimizationRiskAssessment(
                    "Turns on Windows Game Mode so the OS prioritizes the active game and reduces background interference.",
                    new[] { @"HKCU\Software\Microsoft\GameBar\AutoGameModeEnabled" },
                    Array.Empty<string>(),
                    "Set AutoGameModeEnabled to 0 or remove the value."),
                "power_foreground_priority" => new OptimizationRiskAssessment(
                    "Raises foreground scheduling priority so the active game receives more CPU time relative to background tasks.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\PriorityControl\Win32PrioritySeparation" },
                    Array.Empty<string>(),
                    "Restore the default Win32PrioritySeparation value or remove the override."),
                "service_telemetry" => new OptimizationRiskAssessment(
                    "Disables Windows telemetry policy values that control how much diagnostic data the OS is allowed to collect.",
                    new[]
                    {
                        @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection\AllowTelemetry",
                        @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection\AllowTelemetry"
                    },
                    Array.Empty<string>(),
                    "Remove the AllowTelemetry overrides to return to the Windows default policy."),
                "service_sysmain" => new OptimizationRiskAssessment(
                    "Stops and disables SysMain so Windows stops preloading applications in the background, which is often preferable on SSD systems.",
                    Array.Empty<string>(),
                    new[] { "SysMain service" },
                    "Set the SysMain service back to Automatic and start it from Services."),
                "service_search" => new OptimizationRiskAssessment(
                    "Stops and disables Windows Search indexing to reduce background disk and CPU usage.",
                    Array.Empty<string>(),
                    new[] { "WSearch service" },
                    "Set the Windows Search service back to Automatic and start it from Services."),
                "service_diagtrack" => new OptimizationRiskAssessment(
                    "Disables the Connected User Experiences and Telemetry service so background telemetry processing is reduced.",
                    Array.Empty<string>(),
                    new[] { "DiagTrack service" },
                    "Set the DiagTrack service back to Automatic and start it from Services."),
                "network_tcp_nodelay" => new OptimizationRiskAssessment(
                    "Forces TCP to send packets without delayed acknowledgments, reducing latency at the cost of more frequent network traffic.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\TcpNoDelay" },
                    Array.Empty<string>(),
                    "Remove TcpNoDelay or set it back to 0."),
                "network_tcp_ack" => new OptimizationRiskAssessment(
                    "Changes TCP acknowledgment behavior so packets are acknowledged immediately instead of being batched.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\TcpAckFrequency" },
                    Array.Empty<string>(),
                    "Remove TcpAckFrequency or restore the default behavior."),
                "network_delivery_opt" => new OptimizationRiskAssessment(
                    "Disables Delivery Optimization peer-to-peer update sharing so Windows Update no longer uploads update data to other machines.",
                    new[] { @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization\DODownloadMode" },
                    Array.Empty<string>(),
                    "Remove DODownloadMode to let Windows manage Delivery Optimization normally."),
                "network_nagle" => new OptimizationRiskAssessment(
                    "Adjusts TCP buffering behavior to minimize acknowledgment delay for latency-sensitive workloads.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\TCPDelAckTicks" },
                    Array.Empty<string>(),
                    "Remove TCPDelAckTicks to restore the default stack behavior."),
                "input_mouse_accel" => new OptimizationRiskAssessment(
                    "Disables Enhanced Pointer Precision so mouse movement stays raw and 1:1, which is generally preferred for games.",
                    new[]
                    {
                        @"HKCU\Control Panel\Mouse\MouseSpeed",
                        @"HKCU\Control Panel\Mouse\MouseThreshold1",
                        @"HKCU\Control Panel\Mouse\MouseThreshold2"
                    },
                    Array.Empty<string>(),
                    "Set MouseSpeed back to 1 and restore threshold values, or re-enable pointer precision in Windows mouse settings."),
                "input_game_dvr" => new OptimizationRiskAssessment(
                    "Disables background game recording so Game DVR stops reserving resources while games are running.",
                    new[]
                    {
                        @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR\AppCaptureEnabled",
                        @"HKCU\System\GameConfigStore\GameDVR_Enabled",
                        @"HKLM\SOFTWARE\Policies\Microsoft\Windows\GameDVR\AllowGameDVR"
                    },
                    Array.Empty<string>(),
                    "Remove the Game DVR policy values or set them back to enabled."),
                "input_game_bar" => new OptimizationRiskAssessment(
                    "Disables Xbox Game Bar overlays and startup prompts so they do not interrupt gameplay.",
                    new[]
                    {
                        @"HKCU\SOFTWARE\Microsoft\GameBar\UseNexusForGameBarEnabled",
                        @"HKCU\SOFTWARE\Microsoft\GameBar\ShowStartupPanel"
                    },
                    Array.Empty<string>(),
                    "Remove those Game Bar values or re-enable Xbox Game Bar in Windows Settings."),
                "input_fullscreen_opt" => new OptimizationRiskAssessment(
                    "Tunes fullscreen optimization behavior for games by adjusting Windows GameConfigStore flags.",
                    new[]
                    {
                        @"HKCU\System\GameConfigStore\GameDVR_FSEBehaviorMode",
                        @"HKCU\System\GameConfigStore\GameDVR_HonorUserFSEBehaviorMode",
                        @"HKCU\System\GameConfigStore\GameDVR_FSEBehavior"
                    },
                    Array.Empty<string>(),
                    "Remove the GameConfigStore fullscreen values to restore Windows defaults."),
                "visual_transparency" => new OptimizationRiskAssessment(
                    "Disables acrylic and transparency effects to reduce compositing overhead and visual distractions.",
                    new[] { @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize\EnableTransparency" },
                    Array.Empty<string>(),
                    "Set EnableTransparency back to 1 or re-enable Transparency Effects in Personalization settings."),
                "visual_animations" => new OptimizationRiskAssessment(
                    "Turns off common shell animations and menu delays so the desktop feels snappier and uses fewer visual effects.",
                    new[]
                    {
                        @"HKCU\Control Panel\Desktop\WindowMetrics\MinAnimate",
                        @"HKCU\Control Panel\Desktop\MenuShowDelay",
                        @"HKCU\Control Panel\Desktop\SmoothScroll"
                    },
                    Array.Empty<string>(),
                    "Restore MinAnimate, MenuShowDelay, and SmoothScroll to their default values if you want the stock Windows UI feel back."),
                "storage_trim" => new OptimizationRiskAssessment(
                    "Enables the NTFS TRIM path so SSDs can reclaim deleted blocks efficiently and maintain performance over time.",
                    Array.Empty<string>(),
                    new[] { "fsutil behavior set DisableDeleteNotify 0" },
                    "Run fsutil behavior set DisableDeleteNotify 1 to turn the override back off."),
                "storage_last_access" => new OptimizationRiskAssessment(
                    "Disables NTFS last-access timestamp updates to reduce metadata writes on storage devices.",
                    Array.Empty<string>(),
                    new[] { "fsutil behavior set disablelastaccess 1" },
                    "Run fsutil behavior set disablelastaccess 0 to restore timestamp updates."),
                "storage_8dot3" => new OptimizationRiskAssessment(
                    "Disables legacy 8.3 short filename generation, which can slightly reduce file-system bookkeeping on modern systems.",
                    new[] { @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem\NtfsDisable8dot3NameCreation" },
                    Array.Empty<string>(),
                    "Set NtfsDisable8dot3NameCreation back to 0 if older software depends on DOS-style short names."),
                _ => new OptimizationRiskAssessment(
                    "This optimization changes Windows settings that OmenCore can also revert later through the built-in restore flow.",
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    null)
            };
        }
    }

    /// <summary>
    /// Represents a single optimization toggle item in the UI.
    /// </summary>
    public class OptimizationItem : INotifyPropertyChanged
    {
        private bool _isEnabled;
        private bool _isApplying;
        private bool _isDetailsExpanded;

        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Category { get; set; } = "";
        public OptimizationRisk Risk { get; set; }
        public string? Warning { get; set; }
        public string? DetailedDescription { get; set; }
        public IReadOnlyList<string> AffectedRegistryKeys { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> ServiceNamesAffected { get; set; } = Array.Empty<string>();
        public string? UndoInstructions { get; set; }
        
        public Func<OptimizationItem, bool, Task>? OnToggleAsync { get; set; }

        public bool IsEnabled
        {
            get => _isEnabled;
            set { _isEnabled = value; OnPropertyChanged(); }
        }

        public bool IsApplying
        {
            get => _isApplying;
            set { _isApplying = value; OnPropertyChanged(); }
        }

        public bool IsDetailsExpanded
        {
            get => _isDetailsExpanded;
            set { _isDetailsExpanded = value; OnPropertyChanged(); }
        }

        public string RiskText => Risk switch
        {
            OptimizationRisk.Low => Strings.CsVmTools_SystemOptimizer_LowRisk,
            OptimizationRisk.Medium => Strings.CsVmTools_SystemOptimizer_MediumRisk,
            OptimizationRisk.High => Strings.CsVmTools_SystemOptimizer_HighRisk,
            _ => Strings.CsVmTools_SystemOptimizer_UnknownRisk
        };

        public string RiskColor => Risk switch
        {
            OptimizationRisk.Low => "#00C8C8",
            OptimizationRisk.Medium => "#FFB800",
            OptimizationRisk.High => "#FF005C",
            _ => "#808080"
        };

        public bool HasWarning => !string.IsNullOrEmpty(Warning);
        public bool HasDetailedDescription => !string.IsNullOrWhiteSpace(DetailedDescription);
        public bool HasRegistryPreview => AffectedRegistryKeys.Count > 0;
        public bool HasServicePreview => ServiceNamesAffected.Count > 0;
        public bool HasUndoInstructions => !string.IsNullOrWhiteSpace(UndoInstructions);
        public bool HasDetails => HasDetailedDescription || HasRegistryPreview || HasServicePreview || HasUndoInstructions;

        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public async Task Toggle(bool desiredState)
        {
            try
            {
                if (OnToggleAsync != null)
                {
                    await OnToggleAsync(this, desiredState);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Toggle failed: {ex.Message}");
            }
        }
    }

    public sealed record OptimizationRiskAssessment(
        string DetailedDescription,
        IReadOnlyList<string> AffectedRegistryKeys,
        IReadOnlyList<string> ServiceNamesAffected,
        string? UndoInstructions);
}
