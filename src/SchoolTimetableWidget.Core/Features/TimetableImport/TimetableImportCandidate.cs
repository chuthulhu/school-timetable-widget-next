using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.TimetableImport;

public enum TimetableImportMode { School, Canonical }

/// <summary>A fully validated week plus display-only provenance; no teacher identity or UI state.</summary>
public sealed class TimetableImportCandidate
{
    internal TimetableImportCandidate(string label, string evidence, WeeklyTimetable timetable, int periodCount)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(timetable);
        Label = label;
        Evidence = evidence;
        Timetable = timetable;
        PeriodCount = periodCount;
    }

    public string Label { get; }
    public string Evidence { get; }
    public WeeklyTimetable Timetable { get; }
    // Source rows include blank periods but exclude the in-memory padding.
    public int PeriodCount { get; }
}
