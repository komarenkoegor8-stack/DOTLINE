using System.Windows;

namespace Dotline.App;

public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void SaveButtonOnClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
