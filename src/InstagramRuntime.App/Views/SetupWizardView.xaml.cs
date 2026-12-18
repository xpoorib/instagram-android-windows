using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>First-run setup wizard page.</summary>
public partial class SetupWizardView : UserControl
{
    private readonly SetupWizardViewModel _viewModel;

    public SetupWizardView(SetupWizardViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
    }

    private async void InstallApkButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select an Instagram APK file",
            Filter = "Android packages (*.apk)|*.apk"
        };
        if (dialog.ShowDialog() == true)
        {
            await _viewModel.InstallFromApkAsync(dialog.FileName);
        }
    }
}
