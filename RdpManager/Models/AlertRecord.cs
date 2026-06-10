namespace RdpManager.Models;

public sealed class AlertRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ServerId { get; set; } = string.Empty;
    public string ServerName { get; set; } = string.Empty;
    public AlertLevel Level { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public DateTimeOffset? SilencedUntil { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string ResolutionNote { get; set; } = string.Empty;

    public string CreatedText => CreatedAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss");
    public string LevelText => Level.ToString();
    public bool IsOpen => ResolvedAt is null;
    public bool IsSilenced => SilencedUntil is not null && SilencedUntil > DateTimeOffset.Now;
    public string AcknowledgedText => AcknowledgedAt?.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";
    public string SilencedText => SilencedUntil?.LocalDateTime.ToString("yyyy-MM-dd HH:mm:ss") ?? "-";
}
