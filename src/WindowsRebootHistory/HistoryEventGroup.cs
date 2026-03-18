namespace WindowsRebootHistory;

internal sealed class HistoryEventGroup
{
    public DateTime Timestamp { get; init; }

    public string EventType { get; init; } = string.Empty;

    public IReadOnlyList<HistoryEvent> Events { get; init; } = [];
}