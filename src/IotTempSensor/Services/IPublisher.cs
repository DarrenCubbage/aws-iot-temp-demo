namespace IotTempSensor.Services;

/// <summary>
/// Common surface for the real MQTT publisher and the simulated one, so the
/// view model can switch between them based on configuration.
/// </summary>
public interface IPublisher : IAsyncDisposable
{
    event Action<string>? StatusChanged;

    bool IsConnected { get; }

    Task StartAsync(CancellationToken ct);

    Task StopAsync();

    /// <summary>Returns true if the message was actually sent (so it can be logged).</summary>
    Task<bool> PublishAsync(int temperature, CancellationToken ct);
}
