using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using IotTempSensor.Models;
using IotTempSensor.Services;

namespace IotTempSensor.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private readonly AppConfig? _config;
    private IPublisher? _publisher;
    private MessageLogger? _logger;
    private CancellationTokenSource? _loopCts;

    /// <summary>Non-null when startup configuration failed to load/validate.</summary>
    public string? StartupError { get; }

    public int TempMin { get; } = 0;
    public int TempMax { get; } = 100;

    public RelayCommand ToggleCommand { get; }

    public MainViewModel()
    {
        ToggleCommand = new RelayCommand(ToggleAsync, () => StartupError is null);

        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            _config = ConfigLoader.Load(path);

            TempMin = _config.Temperature.Min;
            TempMax = _config.Temperature.Max;
            Temperature = Math.Clamp(_config.Temperature.Default, TempMin, TempMax);
        }
        catch (Exception ex)
        {
            StartupError = ex.Message;
            StatusText = "Configuration error";
        }
    }

    private int _temperature;
    public int Temperature
    {
        get => _temperature;
        set
        {
            if (_temperature != value)
            {
                _temperature = value;
                OnChanged();
            }
        }
    }

    private string _statusText = "Stopped";
    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnChanged();
            }
        }
    }

    private bool _isRunning;
    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (_isRunning != value)
            {
                _isRunning = value;
                OnChanged();
                OnChanged(nameof(StartStopLabel));
            }
        }
    }

    public string StartStopLabel => IsRunning ? "Stop" : "Start";

    private async Task ToggleAsync()
    {
        if (IsRunning)
            await StopAsync();
        else
            await StartAsync();
    }

    private async Task StartAsync()
    {
        if (_config is null)
            return;

        try
        {
            if (_config.Simulate)
            {
                _publisher = new SimulatedPublisher(_config.Iot);
            }
            else
            {
                var cert = CertificateResolver.Resolve(_config.Cert);
                _publisher = new IotPublisher(_config.Iot, cert);
            }

            _logger = _config.Log.Enabled
                ? new MessageLogger(_config.Log, _config.Iot.Topic, _config.Simulate)
                : null;

            _publisher.StatusChanged += OnPublisherStatus;

            SetStatus(_config.Simulate ? "Starting (simulate)" : "Connecting");
            await _publisher.StartAsync(CancellationToken.None);

            IsRunning = true;

            _loopCts = new CancellationTokenSource();
            _ = Task.Run(() => PublishLoopAsync(_loopCts.Token));
        }
        catch (Exception ex)
        {
            SetStatus($"Error: {ex.Message}");
            MessageBox.Show(ex.Message, "Failed to start",
                MessageBoxButton.OK, MessageBoxImage.Error);
            await CleanupPublisherAsync();
            IsRunning = false;
        }
    }

    private async Task StopAsync()
    {
        _loopCts?.Cancel();
        await CleanupPublisherAsync();
        IsRunning = false;
        SetStatus("Stopped");
    }

    public async Task ShutdownAsync()
    {
        _loopCts?.Cancel();
        await CleanupPublisherAsync();
    }

    private async Task CleanupPublisherAsync()
    {
        if (_publisher is not null)
        {
            _publisher.StatusChanged -= OnPublisherStatus;
            try { await _publisher.StopAsync(); } catch { /* ignore */ }
            await _publisher.DisposeAsync();
            _publisher = null;
        }

        _logger?.Dispose();
        _logger = null;
    }

    private async Task PublishLoopAsync(CancellationToken ct)
    {
        if (_config is null)
            return;

        var interval = TimeSpan.FromMilliseconds(_config.Publish.IntervalMs);
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (_config.Publish.SendOnlyWhenConnected &&
                    (_publisher is null || !_publisher.IsConnected))
                {
                    continue;
                }

                try
                {
                    if (_publisher is not null && await _publisher.PublishAsync(Temperature, ct))
                        _logger?.Log(Temperature);
                }
                catch (Exception ex)
                {
                    SetStatus($"Publish error: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normal on Stop/shutdown
        }
    }

    private void OnPublisherStatus(string status) => SetStatus(status);

    private void SetStatus(string status)
    {
        var app = System.Windows.Application.Current;
        if (app?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
            dispatcher.Invoke(() => StatusText = status);
        else
            StatusText = status;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
