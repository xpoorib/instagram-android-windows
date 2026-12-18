using System.Windows.Controls;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App.Views;

/// <summary>Home dashboard page.</summary>
public partial class HomeView : UserControl
{
    public HomeView(HomeViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
    }
}
