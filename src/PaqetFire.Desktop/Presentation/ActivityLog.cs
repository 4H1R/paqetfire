using PaqetFire.Desktop.ViewModels;

namespace PaqetFire.Desktop.Presentation;

/// <summary>Which lines of the activity log are shown; the list on the page is in this order.</summary>
public enum ActivityLogFilter
{
    All,
    Problems,
    Engines,
    App,
}

public static class ActivityLog
{
    /// <summary>True when a line passes the filter and contains every word of the search.</summary>
    public static bool Matches(ActivityLogEntry entry, ActivityLogFilter filter, string? search)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var shown = filter switch
        {
            ActivityLogFilter.Problems => entry.Level is "ERROR" or "WARN",
            ActivityLogFilter.Engines => entry.IsEngineLine,
            ActivityLogFilter.App => !entry.IsEngineLine,
            _ => true,
        };
        return shown && (search ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => entry.Message.Contains(word, StringComparison.OrdinalIgnoreCase) ||
                         entry.Level.Contains(word, StringComparison.OrdinalIgnoreCase));
    }
}
