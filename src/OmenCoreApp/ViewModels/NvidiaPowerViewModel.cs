using OmenCore.Localization;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using OmenCore.Services;
using OmenCore.Utils;

namespace OmenCore.ViewModels
{
    /// <summary>
    /// Tuning panel for the opt-in NVIDIA laptop GPU power unlock. Nothing is read or written until the user
    /// turns it on, and every write is confirmed first.
    /// </summary>
    public class NvidiaPowerViewModel : INotifyPropertyChanged
    {
        private readonly ConfigurationService _config;
        private readonly NvidiaPowerService _service;
        private readonly LoggingService _logging;
        private NvidiaPowerService.Status? _status;
        private bool _busy;
        private string _statusText = "";
        private string _resultText = "";
        private int _selectedTarget;

        public NvidiaPowerViewModel(ConfigurationService config, NvidiaPowerService service, LoggingService logging)
        {
            _config = config;
            _service = service;
            _logging = logging;
            RefreshCommand = new AsyncRelayCommand(_ => RefreshAsync(), _ => Enabled && !_busy);
            ApplyMaxCommand = new AsyncRelayCommand(_ => RunAsync("MAX", w => _service.ApplyMax(w), true),
                _ => Enabled && !_busy && SelectedTarget > 0 && _status?.MaxReady == true);
            ApplyCurrentCommand = new AsyncRelayCommand(_ => RunAsync("CURRENT", w => _service.ApplyCurrent(w), false),
                _ => Enabled && !_busy && SelectedTarget > 0 && _status?.CurrentReady == true);
            RemoveMaxCommand = new AsyncRelayCommand(_ => RunAsync("remove MAX override", _ => _service.RemoveMax(), true),
                _ => Enabled && !_busy && _status?.MaxReady == true);
            ResolveVbiosCommand = new AsyncRelayCommand(_ => ResolveAsync(null), _ => Enabled && !_busy);
            ValidateDriverCommand = new AsyncRelayCommand(_ => ValidateDriverAsync(), _ => Enabled && !_busy && NeedsDriverValidation);
            ResolveVbiosFromFileCommand = new AsyncRelayCommand(_ =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Title = Strings.CsVmCore_NvidiaVbiosSelect, Filter = Strings.CsVmCore_NvidiaVbiosFilter };
                return dlg.ShowDialog() == true ? ResolveAsync(dlg.FileName) : Task.CompletedTask;
            }, _ => Enabled && !_busy);
            if (Enabled) _ = RefreshAsync();
        }

        public ICommand ResolveVbiosCommand { get; }
        public ICommand ValidateDriverCommand { get; }

        /// <summary>True when the installed NVIDIA driver is not the reviewed one and has not been validated yet.</summary>
        public bool NeedsDriverValidation => _status?.NeedsDriverValidation == true;

        private async Task ValidateDriverAsync()
        {
            var prompt = Strings.CsVmCore_NvidiaValidatePrompt;
            if (MessageBox.Show(prompt, Strings.CsVmCore_NvidiaPowerTitle, MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

            _busy = true; RaiseCommands();
            try
            {
                var r = await Task.Run(() => _service.ValidateDriver());
                ResultText = (r.Success ? Strings.CsVmCore_NvidiaDonePrefix : Strings.CsVmCore_NvidiaNotValidatedPrefix) + r.Message;
                _logging.Info("NVIDIA power panel: " + ResultText);
            }
            finally
            {
                _busy = false;
                await RefreshAsync();
            }
        }
        public ICommand ResolveVbiosFromFileCommand { get; }

        private async Task ResolveAsync(string? romPath)
        {
            _busy = true; RaiseCommands();
            try
            {
                var r = await Task.Run(() => romPath == null ? _service.ResolveVbiosAuto() : _service.ResolveVbiosFromRom(romPath));
                ResultText = (r.Success ? Strings.CsVmCore_NvidiaDonePrefix : Strings.CsVmCore_NvidiaNotResolvedPrefix) + r.Message;
            }
            finally
            {
                _busy = false;
                await RefreshAsync();
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        public ObservableCollection<int> Targets { get; } = new();
        public ICommand RefreshCommand { get; }
        public ICommand ApplyMaxCommand { get; }
        public ICommand ApplyCurrentCommand { get; }
        public ICommand RemoveMaxCommand { get; }

        public bool Enabled
        {
            get => _config.Config.Features?.NvidiaPowerUnlockEnabled == true;
            set
            {
                if (Enabled == value) return;
                _config.Config.Features ??= new OmenCore.Models.FeaturePreferences();
                _config.Config.Features.NvidiaPowerUnlockEnabled = value;
                _config.Save(_config.Config);
                OnPropertyChanged();
                if (value) _ = RefreshAsync(); else StatusText = "";
                RaiseCommands();
            }
        }

        public string StatusText { get => _statusText; private set { _statusText = value; OnPropertyChanged(); } }
        public string ResultText { get => _resultText; private set { _resultText = value; OnPropertyChanged(); } }

        public int SelectedTarget
        {
            get => _selectedTarget;
            set { _selectedTarget = value; OnPropertyChanged(); RaiseCommands(); }
        }

        private Task RefreshAsync() => Task.Run(() =>
        {
            NvidiaPowerService.Status s;
            try { s = _service.Assess(); }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or DllNotFoundException)
            {
                Post(() => StatusText = Strings.CsVmCore_NvidiaDriverReadError + ex.Message);
                return;
            }
            Post(() =>
            {
                _status = s;
                Targets.Clear();
                foreach (var t in s.Targets) Targets.Add(t);
                if (!Targets.Contains(SelectedTarget)) SelectedTarget = Targets.FirstOrDefault();
                var live = s.LiveCurrentW.HasValue && s.LiveMaxW.HasValue
                    ? Strings.Format(nameof(Strings.CsVmCore_NvidiaLiveLimits), s.LiveCurrentW, s.LiveMaxW) : "";
                StatusText = $"{(string.IsNullOrEmpty(s.Gpu) ? "NVIDIA GPU" : s.Gpu)}: {live}" +
                             Strings.Format(nameof(Strings.CsVmCore_NvidiaWriteReadiness), (s.MaxReady ? Strings.CsVmCore_NvidiaReady : Strings.CsVmCore_NvidiaNotReady), (s.CurrentReady ? Strings.CsVmCore_NvidiaReady : Strings.CsVmCore_NvidiaNotReady), s.Reason) +
                             StockMismatchNote(s.LiveMaxW, s.ExpectedStockW);
                OnPropertyChanged(nameof(NeedsDriverValidation));
                RaiseCommands();
            });
        });

        private async Task RunAsync(string what, Func<int, NvidiaPowerService.Outcome> op, bool mayNeedReboot)
        {
            var watts = SelectedTarget;
            var prompt = what.StartsWith("remove", StringComparison.Ordinal)
                ? Strings.CsVmCore_NvidiaRemoveMaxPrompt
                : Strings.Format(nameof(Strings.CsVmCore_NvidiaApplyPowerPrompt), what, watts) +
                  (mayNeedReboot ? Strings.CsVmCore_NvidiaMaxRestart : Strings.CsVmCore_NvidiaCurrentRestart) +
                  Strings.CsVmCore_NvidiaUnderstandRisk;
            if (MessageBox.Show(prompt, Strings.CsVmCore_NvidiaPowerTitle, MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

            _busy = true; RaiseCommands();
            try
            {
                var r = await Task.Run(() => op(watts));
                ResultText = (r.Success ? Strings.CsVmCore_NvidiaDonePrefix : Strings.CsVmCore_NvidiaNotAppliedPrefix) + r.Message + (r.RebootRequired ? Strings.CsVmCore_NvidiaFinishRestart : "");
                _logging.Info("NVIDIA power panel: " + ResultText);
            }
            finally
            {
                _busy = false;
                await RefreshAsync();
            }
        }

        /// <summary>
        /// When the live MAX read from the driver differs from the stock MAX we expect for this GPU (the 115 W against 140 W case),
        /// say so and say what it can mean. Read only; it never changes what is written. Empty when they agree or either is unknown.
        /// </summary>
        internal static string StockMismatchNote(double? liveMaxW, int? expectedStockW)
        {
            if (!liveMaxW.HasValue || !expectedStockW.HasValue || Math.Abs(liveMaxW.Value - expectedStockW.Value) <= 1.0)
                return string.Empty;

            return (Strings.IsVmCoreChineseUi ? Strings.Format(nameof(Strings.CsVmCore_NvidiaStockNote), liveMaxW.Value, expectedStockW.Value) : $" Stock max read: {liveMaxW.Value:0.#} W, expected: {expectedStockW.Value} W. A difference is normal when a MAX override " +
                   "is installed or the laptop maker set a lower limit; it is not an error by itself.");
        }

        private void RaiseCommands()
        {
            foreach (var c in new[] { RefreshCommand, ApplyMaxCommand, ApplyCurrentCommand, RemoveMaxCommand, ResolveVbiosCommand, ResolveVbiosFromFileCommand, ValidateDriverCommand })
                (c as AsyncRelayCommand)?.RaiseCanExecuteChanged();
        }

        private static void Post(Action a)
        {
            var d = Application.Current?.Dispatcher;
            if (d == null || d.CheckAccess()) a(); else d.BeginInvoke(a);
        }

        private void OnPropertyChanged([CallerMemberName] string? name = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
