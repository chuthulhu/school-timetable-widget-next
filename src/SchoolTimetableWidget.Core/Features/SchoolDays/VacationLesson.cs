using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

public sealed class VacationLesson
{
    public VacationLesson(DateOnly date, int periodNumber, TimetableCellValue value)
    {
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            throw new ArgumentException("A lesson must fall on a weekday.", nameof(date));
        if (periodNumber is < 1 or > WeeklyTimetable.MaxPeriodCount)
            throw new ArgumentOutOfRangeException(nameof(periodNumber));
        ArgumentNullException.ThrowIfNull(value);
        if (value.IsBlank) throw new ArgumentException("A lesson needs a subject or class.", nameof(value));
        Date = date;
        PeriodNumber = periodNumber;
        Value = value;
    }

    public DateOnly Date { get; }
    public int PeriodNumber { get; }
    public TimetableCellValue Value { get; }
}
