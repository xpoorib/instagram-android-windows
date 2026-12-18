using System.Windows;
using InstagramRuntime.App.ViewModels;

namespace InstagramRuntime.App;

/// <summary>Main window shell: navigation rail, page host and status bar.</summary>
public partial class MainWindow : Window
{
    private bool _isFullscreen;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
    }

    private void FullscreenButton_Click(object sender, RoutedEventArgs e)
    {
        _isFullscreen = !_isFullscreen;
        if (_isFullscreen)
        {
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowState = WindowState.Normal;
        }
    }
}
