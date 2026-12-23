using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

public sealed class DateSpecificOverride
{
    public DateSpecificOverride(DateOnly date, DayTimetable? timetable, PeriodSchedule? schedule,
        SchoolDay? timetableSourceDay = null)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            throw new ArgumentException("Weekend overrides are not supported.", nameof(date));
        if (timetableSourceDay is < SchoolDay.Monday or > SchoolDay.Friday)
            throw new ArgumentOutOfRangeException(nameof(timetableSourceDay));
        if (timetable is not null && timetableSourceDay is not null)
            throw new ArgumentException("A date timetable cannot also link to a weekday.");
        if (timetable is null && timetableSourceDay is null && schedule is null)
            throw new ArgumentException("An override must contain at least one component.");
        Date = date;
        Timetable = timetable;
        Schedule = schedule;
        TimetableSourceDay = timetableSourceDay;
    }
    public DateOnly Date { get; }
    public SchoolDay Day => (SchoolDay)((int)Date.DayOfWeek - 1);
    public DayTimetable? Timetable { get; }
    public PeriodSchedule? Schedule { get; }
    public SchoolDay? TimetableSourceDay { get; }
    public bool HasTimetable => Timetable is not null || TimetableSourceDay is not null;
}
