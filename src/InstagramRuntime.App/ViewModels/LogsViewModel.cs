using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using InstagramRuntime.Android;
using InstagramRuntime.Core.Abstractions;

namespace InstagramRuntime.App.ViewModels;

/// <summary>Log viewer: lists log files and shows the tail of the selected one.</summary>
public sealed class LogsViewModel : ViewModelBase
{
    private readonly IClipboardService _clipboard;
    private readonly IAppLogger _logger;

    private string? _selectedLogFile;
    private string _logContent = string.Empty;
    private string _statusMessage = string.Empty;

    public LogsViewModel(IClipboardService clipboard, IAppLogger logger)
    {
        _clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        RefreshCommand = new RelayCommand(_ => Refresh(), _ => true);
        CopyCommand = new RelayCommand(_ => Copy(), _ => !string.IsNullOrEmpty(LogContent));
        OpenFolderCommand = new RelayCommand(_ => OpenFolder(), _ => true);
    }

    public ObservableCollection<string> LogFiles { get; } = new();

    public string? SelectedLogFile
    {
        get => _selectedLogFile;
        set
        {
            SetProperty(ref _selectedLogFile, value);
            LoadContent();
        }
    }

    public string LogContent
    {
        get => _logContent;
        private set
        {
            SetProperty(ref _logContent, value);
            CopyCommand.RaiseCanExecuteChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public RelayCommand RefreshCommand { get; }
    public RelayCommand CopyCommand { get; }
    public RelayCommand OpenFolderCommand { get; }

    private void Refresh()
    {
        LogFiles.Clear();
        string logsDir = RuntimePaths.LogsDirectory;
        if (!Directory.Exists(logsDir))
        {
            StatusMessage = "No logs yet.";
            return;
        }

        foreach (string file in Directory.EnumerateFiles(logsDir)
                     .OrderByDescending(File.GetLastWriteTime))
        {
            LogFiles.Add(file);
        }

        StatusMessage = $"{LogFiles.Count} log file(s).";
        if (SelectedLogFile is null && LogFiles.Count > 0)
        {
            SelectedLogFile = LogFiles[0];
        }
    }

    private void LoadContent()
    {
        if (string.IsNullOrWhiteSpace(SelectedLogFile) || !File.Exists(SelectedLogFile))
        {
            LogContent = string.Empty;
            return;
        }

        try
        {
            string[] lines = File.ReadAllLines(SelectedLogFile);
            int take = Math.Min(lines.Length, 500);
            LogContent = string.Join(Environment.NewLine, lines.Skip(lines.Length - take));
        }
        catch (Exception ex)
        {
            LogContent = "Could not read the log file: " + ex.Message;
            _logger.Warning(nameof(LogsViewModel), "Failed to read log file.", ex);
        }
    }

    private void Copy()
    {
        try
        {
            _clipboard.SetText(LogContent);
            StatusMessage = "Log content copied to the clipboard.";
        }
        catch (Exception ex)
        {
            StatusMessage = "Copy failed: " + ex.Message;
        }
    }

    private void OpenFolder()
    {
        string logsDir = RuntimePaths.LogsDirectory;
        Directory.CreateDirectory(logsDir);
        Process.Start(new ProcessStartInfo(logsDir) { UseShellExecute = true });
    }
}
