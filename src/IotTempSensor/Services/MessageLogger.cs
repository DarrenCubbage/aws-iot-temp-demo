using System.IO;
using IotTempSensor.Models;

namespace IotTempSensor.Services;

/// <summary>
/// Appends one JSON object per line (JSON Lines) for every message actually
/// sent, in both simulate and live mode. Thread-safe; writes are cheap at a
/// 1-per-second cadence.
/// </summary>
public sealed class MessageLogger : IDisposable
{
    private readonly string _topic;
    private readonly bool _simulate;
    private readonly object _gate = new();

    public string Path { get; }

    public MessageLogger(LogConfig cfg, string topic, bool simulate)
    {
        _topic = topic;
        _simulate = simulate;

        var raw = Environment.ExpandEnvironmentVariables(cfg.Path ?? string.Empty);
        Path = string.IsNullOrWhiteSpace(raw)
            // Empty => next to the executable (works for Debug/Release/published exe).
            ? System.IO.Path.Combine(AppContext.BaseDirectory, "sent-log.jsonl")
            // Absolute => use as-is; relative => resolve against the exe folder.
            : System.IO.Path.IsPathRooted(raw)
                ? raw
                : System.IO.Path.Combine(AppContext.BaseDirectory, raw);

        var dir = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    public void Log(int temperature)
    {
        var line =
            $"{{\"ts\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ}\"," +
            $"\"topic\":\"{Escape(_topic)}\"," +
            $"\"temperature\":{temperature}," +
            $"\"mode\":\"{(_simulate ? "simulate" : "live")}\"}}";

        lock (_gate)
        {
            File.AppendAllText(Path, line + Environment.NewLine);
        }
    }

    private static string Escape(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    public void Dispose()
    {
        // nothing to release (AppendAllText opens/closes per write)
    }
}
