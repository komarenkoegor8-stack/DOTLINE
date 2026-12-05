using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Dotline.App.ViewModels;

namespace Dotline.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += MainWindowOnDataContextChanged;
    }

    private void MainWindowOnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is DashboardViewModel oldViewModel)
        {
            oldViewModel.SectionNavigationRequested -= DashboardOnSectionNavigationRequested;
        }

        if (e.NewValue is DashboardViewModel viewModel)
        {
            viewModel.SectionNavigationRequested += DashboardOnSectionNavigationRequested;
        }
    }

    private void DashboardOnSectionNavigationRequested(object? sender, string section)
    {
        if (section == "Overview")
        {
            DashboardScroller.ScrollToTop();
            return;
        }

        var target = section switch
        {
            "Processor" => (FrameworkElement)CpuCard,
            "Graphics" => GpuCard,
            "Memory" => MemoryCard,
            "Storage" => StorageCard,
            "Network" => NetworkCard,
            _ => null
        };

        if (target is null || target.Visibility != Visibility.Visible)
        {
            DashboardScroller.ScrollToTop();
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            var position = target.TransformToAncestor(DashboardScroller).Transform(new Point(0, 0));
            DashboardScroller.ScrollToVerticalOffset(Math.Max(0, DashboardScroller.VerticalOffset + position.Y - 16));
        });
    }

    private void WidgetButtonOnClick(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).ToggleWidget();

    private void SettingsButtonOnClick(object sender, RoutedEventArgs e) =>
        ((App)Application.Current).OpenSettings();
}
