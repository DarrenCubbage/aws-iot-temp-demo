namespace IotTempSensor.Models;

public sealed class AppConfig
{
    /// <summary>When true, log payloads instead of connecting/publishing to AWS.</summary>
    public bool Simulate { get; set; }

    public IotConfig Iot { get; set; } = new();
    public CertConfig Cert { get; set; } = new();
    public PublishConfig Publish { get; set; } = new();
    public TemperatureConfig Temperature { get; set; } = new();
    public LogConfig Log { get; set; } = new();
}

public sealed class LogConfig
{
    /// <summary>When true, append each sent message as a line to <see cref="Path"/>.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Target file. Supports %ENV% vars. Empty = "sent-log.jsonl" next to the
    /// executable. Relative paths resolve against the exe folder; absolute paths
    /// are used as-is.
    /// </summary>
    public string Path { get; set; } = "";
}

public sealed class IotConfig
{
    public string Endpoint { get; set; } = "";
    public int Port { get; set; } = 8883;
    public string ClientId { get; set; } = "";
    public string Topic { get; set; } = "";
    public int Qos { get; set; } = 1;
}

public sealed class CertConfig
{
    public string StoreLocation { get; set; } = "CurrentUser";
    public string StoreName { get; set; } = "My";
    public string SubjectName { get; set; } = "";
}

public sealed class PublishConfig
{
    public int IntervalMs { get; set; } = 1000;
    public bool SendOnlyWhenConnected { get; set; } = true;
}

public sealed class TemperatureConfig
{
    public int Min { get; set; } = 0;
    public int Max { get; set; } = 100;
    public int Default { get; set; } = 20;
}
