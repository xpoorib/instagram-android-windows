using System.Windows.Controls;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>Storage page.</summary>
public partial class StorageView : UserControl
{
    public StorageView(StorageViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
    }
}
