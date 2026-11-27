using System.IO;
using System.Text.Json;
using IotTempSensor.Models;

namespace IotTempSensor.Services;

public static class ConfigLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static AppConfig Load(string path)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Configuration file not found: {path}");

        AppConfig? cfg;
        try
        {
            cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"Invalid JSON in {Path.GetFileName(path)}: {ex.Message}", ex);
        }

        if (cfg is null)
            throw new InvalidOperationException("Configuration file is empty.");

        Validate(cfg);
        return cfg;
    }

    private static void Validate(AppConfig c)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(c.Iot.Endpoint)) errors.Add("iot.endpoint is required.");
        if (c.Iot.Port <= 0) errors.Add("iot.port must be a positive number.");
        if (string.IsNullOrWhiteSpace(c.Iot.ClientId)) errors.Add("iot.clientId is required.");
        if (string.IsNullOrWhiteSpace(c.Iot.Topic)) errors.Add("iot.topic is required.");
        if (c.Iot.Qos is < 0 or > 2) errors.Add("iot.qos must be 0, 1, or 2.");
        if (string.IsNullOrWhiteSpace(c.Cert.SubjectName)) errors.Add("cert.subjectName is required.");
        if (c.Publish.IntervalMs <= 0) errors.Add("publish.intervalMs must be a positive number.");
        if (c.Temperature.Min >= c.Temperature.Max) errors.Add("temperature.min must be less than temperature.max.");

        if (errors.Count > 0)
            throw new InvalidOperationException(
                "Configuration errors:" + Environment.NewLine + " - " +
                string.Join(Environment.NewLine + " - ", errors));
    }
}
