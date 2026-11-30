using System.Text.Json.Serialization;
using Vaziyet.Core.Models;

namespace Vaziyet.Core.Protocol;

/// <summary>
/// WebSocket üzerinden ajan → istemci mesaj zarfı.
/// type = "hello"    : bağlantı açılınca, System dolu.
/// type = "snapshot" : her ölçümde, Snapshot dolu.
/// </summary>
public sealed record AgentMessage(
    string Type,
    int? Version = null,
    SystemInfo? System = null,
    MetricsSnapshot? Snapshot = null)
{
    public const string HelloType = "hello";
    public const string SnapshotType = "snapshot";

    public static AgentMessage Hello(SystemInfo info) => new(HelloType, ProtocolInfo.Version, info);
    public static AgentMessage Of(MetricsSnapshot s) => new(SnapshotType, Snapshot: s);
}

public static class ProtocolInfo
{
    public const int Version = 1;
    public const int DefaultPort = 5100;
    public const string WebSocketPath = "/ws/v1/metrics";
    public const string SnapshotPath = "/api/v1/snapshot";
    public const string SystemPath = "/api/v1/system";
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AgentMessage))]
[JsonSerializable(typeof(MetricsSnapshot))]
[JsonSerializable(typeof(SystemInfo))]
public partial class VaziyetJsonContext : JsonSerializerContext;
