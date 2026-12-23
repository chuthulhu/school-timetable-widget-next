using System.Collections.ObjectModel;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

/// <summary>A complete immutable day, including any rows hidden by the semester schedule.</summary>
public sealed class DayTimetable
{
    public DayTimetable(IEnumerable<TimetableCellValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        if (copy.Length is < PeriodSchedule.MinPeriods or > WeeklyTimetable.MaxPeriodCount || copy.Any(value => value is null))
            throw new ArgumentException("A full day of non-null cell values is required.", nameof(values));
        LastFilledPeriod = Array.FindLastIndex(copy, value => !value.IsBlank) + 1;
        if (copy.Length < WeeklyTimetable.MaxPeriodCount)
        {
            var count = copy.Length;
            Array.Resize(ref copy, WeeklyTimetable.MaxPeriodCount);
            Array.Fill(copy, new TimetableCellValue("", ""), count, copy.Length - count);
        }
        Values = Array.AsReadOnly(copy);
    }

    public ReadOnlyCollection<TimetableCellValue> Values { get; }
    public int LastFilledPeriod { get; }
    public TimetableCellValue this[int period] => period is >= 1 and <= WeeklyTimetable.MaxPeriodCount
        ? Values[period - 1] : throw new ArgumentOutOfRangeException(nameof(period));
    public DayTimetable WithCell(int period, TimetableCellValue value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (this[period] == value) return this;
        var copy = Values.ToArray();
        copy[period - 1] = value;
        return new(copy);
    }
    public static DayTimetable FromBase(WeeklyTimetable week, SchoolDay day) =>
        new(Enumerable.Range(1, WeeklyTimetable.MaxPeriodCount).Select(period => week[day, period].Value));
}
