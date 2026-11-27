using System.ComponentModel;
using System.Windows;
using IotTempSensor.ViewModels;

namespace IotTempSensor;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        if (_vm.StartupError is not null)
        {
            MessageBox.Show(_vm.StartupError, "Configuration error",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        Closing += OnClosing;
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        await _vm.ShutdownAsync();
    }
}
