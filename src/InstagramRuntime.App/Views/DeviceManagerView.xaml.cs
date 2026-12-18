using System.Windows.Controls;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>Android Device Manager page.</summary>
public partial class DeviceManagerView : UserControl
{
    public DeviceManagerView(DeviceManagerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
    }
}
