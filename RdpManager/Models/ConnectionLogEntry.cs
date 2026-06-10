namespace RdpManager.Models;

public sealed class ConnectionLogEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string ServerId { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public string HostPort { get; set; } = string.Empty;
    public string ProxyMode { get; set; } = string.Empty;
    public string DpiMode { get; set; } = string.Empty;
    public string RouteSummary { get; set; } = string.Empty;
    public string Result { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public string TimestampText => Timestamp.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
}
