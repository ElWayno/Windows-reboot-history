namespace WindowsRebootHistory;

internal sealed class HistoryEvent
{
    public DateTime Timestamp { get; init; }

    public string EventType { get; init; } = string.Empty;

    public string ProviderName { get; init; } = string.Empty;

    public int EventId { get; init; }

    public string User { get; init; } = string.Empty;

    public string Details { get; init; } = string.Empty;
}