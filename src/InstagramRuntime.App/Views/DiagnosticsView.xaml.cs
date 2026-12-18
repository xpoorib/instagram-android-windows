using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>Diagnostics page.</summary>
public partial class DiagnosticsView : UserControl
{
    private readonly DiagnosticsViewModel _viewModel;

    public DiagnosticsView(DiagnosticsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
    }

    private async void CreateBundleButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save diagnostic bundle",
            Filter = "Zip archives (*.zip)|*.zip",
            FileName = "instagram-runtime-diagnostics.zip"
        };
        if (dialog.ShowDialog() == true)
        {
            await _viewModel.CreateBundleAsync(dialog.FileName);
        }
    }
}
