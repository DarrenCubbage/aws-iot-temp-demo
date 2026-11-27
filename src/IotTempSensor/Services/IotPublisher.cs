using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using IotTempSensor.Models;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

namespace IotTempSensor.Services;

/// <summary>
/// Owns the MQTT connection to AWS IoT Core: connect, auto-reconnect, and
/// publish the temperature as minimal JSON. Uses mTLS with the supplied
/// client certificate over TLS (port 8883, MQTT 3.1.1).
/// </summary>
public sealed class IotPublisher : IPublisher
{
    private readonly IotConfig _cfg;
    private readonly X509Certificate2 _cert;
    private readonly IMqttClient _client;
    private volatile bool _started;

    public event Action<string>? StatusChanged;

    public bool IsConnected => _client.IsConnected;

    public IotPublisher(IotConfig cfg, X509Certificate2 cert)
    {
        _cfg = cfg;
        _cert = cert;
        _client = new MqttFactory().CreateMqttClient();
        _client.DisconnectedAsync += OnDisconnectedAsync;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        _started = true;
        await ConnectAsync(ct);
    }

    public async Task StopAsync()
    {
        _started = false;
        if (_client.IsConnected)
            await _client.DisconnectAsync();
        StatusChanged?.Invoke("Stopped");
    }

    public async Task<bool> PublishAsync(int temperature, CancellationToken ct)
    {
        if (!_client.IsConnected)
            return false;

        var payload = $"{{\"temperature\":{temperature}}}";
        var message = new MqttApplicationMessageBuilder()
            .WithTopic(_cfg.Topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MapQos(_cfg.Qos))
            .Build();

        await _client.PublishAsync(message, ct);
        return true;
    }

    private MqttClientOptions BuildOptions()
    {
        return new MqttClientOptionsBuilder()
            .WithClientId(_cfg.ClientId)
            .WithTcpServer(_cfg.Endpoint, _cfg.Port)
            .WithProtocolVersion(MqttProtocolVersion.V311)
            .WithCleanSession(true)
            .WithTlsOptions(o =>
            {
                o.UseTls(true);
                o.WithSslProtocols(SslProtocols.Tls12 | SslProtocols.Tls13);
                o.WithClientCertificates(new List<X509Certificate2> { _cert });
            })
            .Build();
    }

    private async Task ConnectAsync(CancellationToken ct)
    {
        StatusChanged?.Invoke("Connecting");
        await _client.ConnectAsync(BuildOptions(), ct);
        StatusChanged?.Invoke("Connected");
    }

    private async Task OnDisconnectedAsync(MqttClientDisconnectedEventArgs e)
    {
        if (!_started)
            return;

        while (_started && !_client.IsConnected)
        {
            StatusChanged?.Invoke("Reconnecting");
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
                if (!_started)
                    return;
                await ConnectAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke($"Reconnect failed: {ex.Message}");
            }
        }
    }

    private static MqttQualityOfServiceLevel MapQos(int qos) => qos switch
    {
        0 => MqttQualityOfServiceLevel.AtMostOnce,
        2 => MqttQualityOfServiceLevel.ExactlyOnce,
        _ => MqttQualityOfServiceLevel.AtLeastOnce,
    };

    public async ValueTask DisposeAsync()
    {
        _started = false;
        _client.DisconnectedAsync -= OnDisconnectedAsync;
        try
        {
            if (_client.IsConnected)
                await _client.DisconnectAsync();
        }
        catch
        {
            // best-effort on shutdown
        }
        _client.Dispose();
    }
}
