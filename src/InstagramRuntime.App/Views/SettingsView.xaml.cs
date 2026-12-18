using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>Runtime settings page.</summary>
public partial class SettingsView : UserControl
{
    private readonly SettingsViewModel _viewModel;

    public SettingsView(SettingsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
    }

    private void BrowseFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "Select the shared folder" };
        if (dialog.ShowDialog() == true)
        {
            _viewModel.SharedFolderPath = dialog.FolderName;
        }
    }
}
