using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;
using InstagramRuntime.Core.Models;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Diagnostics: health checks, bundle creation, log folder access.</summary>
public sealed class DiagnosticsViewModel : ViewModelBase
{
    private readonly IDiagnosticsService _diagnostics;
    private readonly IAppLogger _logger;

    private string _statusMessage = string.Empty;
    private bool _isBusy;

    public DiagnosticsViewModel(IDiagnosticsService diagnostics, IAppLogger logger)
    {
        _diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        RunChecksCommand = new AsyncRelayCommand(RunChecksAsync, _ => !IsBusy, ex => StatusMessage = ex.Message);
        OpenLogsFolderCommand = new RelayCommand(_ => OpenLogsFolder(), _ => !IsBusy);
    }

    public ObservableCollection<HealthCheckResult> Results { get; } = new();

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            SetProperty(ref _isBusy, value);
            RunChecksCommand.RaiseCanExecuteChanged();
            OpenLogsFolderCommand.RaiseCanExecuteChanged();
        }
    }

    public AsyncRelayCommand RunChecksCommand { get; }
    public RelayCommand OpenLogsFolderCommand { get; }

    /// <summary>Creates a diagnostic bundle at the user-chosen path.</summary>
    public async Task CreateBundleAsync(string destinationPath)
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            StatusMessage = "Creating diagnostic bundle...";
            string created = await _diagnostics.CreateBundleAsync(destinationPath);
            StatusMessage = $"Diagnostic bundle created: {created}";
        }
        catch (Exception ex)
        {
            StatusMessage = "Bundle creation failed: " + ex.Message;
            _logger.Error(nameof(DiagnosticsViewModel), "Diagnostic bundle creation failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RunChecksAsync(object? parameter)
    {
        StatusMessage = string.Empty;
        IsBusy = true;
        try
        {
            StatusMessage = "Running health checks...";
            Results.Clear();
            foreach (HealthCheckResult result in await _diagnostics.RunHealthChecksAsync())
            {
                Results.Add(result);
            }

            StatusMessage = "Health checks completed.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Health checks failed: " + ex.Message;
            _logger.Error(nameof(DiagnosticsViewModel), "Health checks failed.", ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenLogsFolder()
    {
        string logsDir = RuntimePaths.LogsDirectory;
        Directory.CreateDirectory(logsDir);
        Process.Start(new ProcessStartInfo(logsDir) { UseShellExecute = true });
    }
}
