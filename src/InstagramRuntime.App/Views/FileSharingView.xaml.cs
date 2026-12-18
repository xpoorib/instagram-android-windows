using System;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>File sharing page with import dialog and drag-and-drop support.</summary>
public partial class FileSharingView : UserControl
{
    private readonly FileSharingViewModel _viewModel;

    public FileSharingView(FileSharingViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;

        AllowDrop = true;
        DragOver += FileSharingView_DragOver;
        Drop += FileSharingView_Drop;
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select files to push to the device",
            Multiselect = true,
            Filter = "All files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            await _viewModel.ImportFilesAsync(dialog.FileNames);
        }
    }

    private void FileSharingView_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private async void FileSharingView_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            await _viewModel.ImportFilesAsync(paths);
        }
    }
}
