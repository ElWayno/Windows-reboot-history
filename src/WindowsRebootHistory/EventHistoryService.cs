using System.Diagnostics.Eventing.Reader;
using System.Security.Principal;

namespace WindowsRebootHistory;

internal sealed class EventHistoryService
{
    private static readonly TimeSpan ClusterWindow = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan RestartShutdownWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RestartBootWindow = TimeSpan.FromMinutes(30);

    public IReadOnlyList<HistoryEventGroup> GetHistoryGroups()
    {
        var events = new List<HistoryEvent>();
        var query = new EventLogQuery(
            "System",
            PathType.LogName,
            "*[System[(EventID=12 or EventID=13 or EventID=41 or EventID=1074 or EventID=6005 or EventID=6006 or EventID=6008)]]")
        {
            ReverseDirection = true
        };

        using var reader = new EventLogReader(query);

        for (EventRecord? record = reader.ReadEvent(); record is not null; record = reader.ReadEvent())
        {
            using (record)
            {
                var historyEvent = MapRecord(record);
                if (historyEvent is not null)
                {
                    events.Add(historyEvent);
                }
            }
        }

        return GroupEvents(events)
            .OrderByDescending(item => item.Timestamp)
            .ToList();
    }

    private static IEnumerable<HistoryEventGroup> GroupEvents(IEnumerable<HistoryEvent> events)
    {
        var ordered = events
            .OrderBy(item => item.Timestamp)
            .ThenBy(item => item.EventType)
            .ThenBy(item => item.EventId)
            .ToList();

        var groups = new List<HistoryEventGroup>();
        var usedIndexes = new HashSet<int>();

        for (var index = 0; index < ordered.Count; index++)
        {
            if (usedIndexes.Contains(index) || ordered[index].EventType != "Restart")
            {
                continue;
            }

            var restartIndexes = new List<int> { index };
            usedIndexes.Add(index);

            CollectRestartRelatedEvents(ordered, index, usedIndexes, restartIndexes);
            groups.Add(CreateGroup(ordered, restartIndexes, "Restart"));
        }

        for (var index = 0; index < ordered.Count; index++)
        {
            if (usedIndexes.Contains(index))
            {
                continue;
            }

            var groupIndexes = new List<int> { index };
            usedIndexes.Add(index);
            CollectSameTypeCluster(ordered, index, usedIndexes, groupIndexes);
            groups.Add(CreateGroup(ordered, groupIndexes, ordered[index].EventType));
        }

        return groups;
    }

    private static void CollectRestartRelatedEvents(
        IReadOnlyList<HistoryEvent> events,
        int restartIndex,
        ISet<int> usedIndexes,
        ICollection<int> groupIndexes)
    {
        var restartEvent = events[restartIndex];

        for (var index = restartIndex + 1; index < events.Count; index++)
        {
            if (usedIndexes.Contains(index))
            {
                continue;
            }

            var candidate = events[index];
            var delta = candidate.Timestamp - restartEvent.Timestamp;

            if (delta > RestartBootWindow)
            {
                break;
            }

            var relatedShutdown = candidate.EventType == "Shutdown" && delta <= RestartShutdownWindow;
            var relatedBoot = candidate.EventType == "Boot";

            if (!relatedShutdown && !relatedBoot)
            {
                continue;
            }

            usedIndexes.Add(index);
            groupIndexes.Add(index);
        }
    }

    private static void CollectSameTypeCluster(
        IReadOnlyList<HistoryEvent> events,
        int anchorIndex,
        ISet<int> usedIndexes,
        ICollection<int> groupIndexes)
    {
        var anchor = events[anchorIndex];

        for (var index = anchorIndex + 1; index < events.Count; index++)
        {
            if (usedIndexes.Contains(index))
            {
                continue;
            }

            var candidate = events[index];
            if (candidate.Timestamp - anchor.Timestamp > ClusterWindow)
            {
                break;
            }

            if (candidate.EventType != anchor.EventType)
            {
                continue;
            }

            usedIndexes.Add(index);
            groupIndexes.Add(index);
        }
    }

    private static HistoryEventGroup CreateGroup(
        IReadOnlyList<HistoryEvent> events,
        IEnumerable<int> indexes,
        string eventType)
    {
        var groupedEvents = indexes
            .Select(index => events[index])
            .OrderBy(item => item.Timestamp)
            .ThenBy(item => item.EventId)
            .ToList();

        return new HistoryEventGroup
        {
            Timestamp = groupedEvents[0].Timestamp,
            EventType = eventType,
            Events = groupedEvents
        };
    }

    private static HistoryEvent? MapRecord(EventRecord record)
    {
        if (record.TimeCreated is null)
        {
            return null;
        }

        var eventType = GetEventType(record);
        if (eventType is null)
        {
            return null;
        }

        return new HistoryEvent
        {
            Timestamp = record.TimeCreated.Value.ToLocalTime(),
            EventType = eventType,
            ProviderName = record.ProviderName ?? string.Empty,
            EventId = record.Id,
            User = ResolveUser(record.UserId),
            Details = BuildDetails(record)
        };
    }

    private static string? GetEventType(EventRecord record)
    {
        return record.Id switch
        {
            12 => "Boot",
            13 => "Shutdown",
            41 => "Unexpected shutdown",
            6005 => "Boot",
            6006 => "Shutdown",
            6008 => "Unexpected shutdown",
            1074 => IsRestartEvent(record) ? "Restart" : null,
            _ => null
        };
    }

    private static bool IsRestartEvent(EventRecord record)
    {
        var description = SafeFormatDescription(record).ToLowerInvariant();
        return description.Contains("restart") || description.Contains("reboot");
    }

    private static string ResolveUser(SecurityIdentifier? userId)
    {
        if (userId is null)
        {
            return string.Empty;
        }

        try
        {
            return userId.Translate(typeof(NTAccount)).Value;
        }
        catch
        {
            return userId.Value;
        }
    }

    private static string BuildDetails(EventRecord record)
    {
        var description = SafeFormatDescription(record);
        if (!string.IsNullOrWhiteSpace(description))
        {
            return CollapseWhitespace(description);
        }

        return $"{record.ProviderName} event {record.Id}";
    }

    private static string SafeFormatDescription(EventRecord record)
    {
        try
        {
            return record.FormatDescription() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string CollapseWhitespace(string value)
    {
        var parts = value
            .Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return string.Join(" ", parts);
    }
}