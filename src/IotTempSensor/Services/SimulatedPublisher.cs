using IotTempSensor.Models;

namespace IotTempSensor.Services;

/// <summary>
/// Stand-in for <see cref="IotPublisher"/> that connects to nothing and sends
/// nothing to AWS. Each "publish" is reported via <see cref="StatusChanged"/>
/// so the full Start -> publish -> Stop flow can be demonstrated without a
/// certificate or AWS endpoint.
/// </summary>
public sealed class SimulatedPublisher : IPublisher
{
    private readonly IotConfig _cfg;
    private int _count;

    public event Action<string>? StatusChanged;

    public bool IsConnected { get; private set; }

    public SimulatedPublisher(IotConfig cfg) => _cfg = cfg;

    public Task StartAsync(CancellationToken ct)
    {
        IsConnected = true;
        _count = 0;
        StatusChanged?.Invoke("Simulating (nothing sent to AWS)");
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        IsConnected = false;
        StatusChanged?.Invoke("Stopped");
        return Task.CompletedTask;
    }

    public Task<bool> PublishAsync(int temperature, CancellationToken ct)
    {
        _count++;
        StatusChanged?.Invoke(
            $"[SIM #{_count}] {_cfg.Topic} <- {{\"temperature\":{temperature}}}  ({DateTime.Now:HH:mm:ss})");
        return Task.FromResult(true);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
