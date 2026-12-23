using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

public sealed record EffectiveDayConfiguration
{
    internal EffectiveDayConfiguration(DateOnly date, WeeklyTimetable timetable,
        PeriodSchedule baseSchedule, DateSpecificOverride? dateOverride, VacationPeriod? vacation)
    {
        Date = date;
        Timetable = timetable;
        VisiblePeriodCount = baseSchedule.PeriodCount;
        Schedule = dateOverride?.Schedule ?? vacation?.Schedule ?? baseSchedule;
        DateOverride = dateOverride;
        Vacation = vacation;
        if (vacation is null && Schedule.PeriodCount == PeriodSchedule.MinPeriods)
        {
            ActivePeriods = Schedule.Periods;
            return;
        }
        var weekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        var day = (SchoolDay)((int)date.DayOfWeek - 1);
        ActivePeriods = Array.AsReadOnly(Schedule.Periods.Take(VisiblePeriodCount)
            .Where(p => weekend || (vacation is null && p.PeriodNumber <= PeriodSchedule.MinPeriods)
                || !timetable[day, p.PeriodNumber].Value.IsBlank).ToArray());
    }
    public Guid? SemesterId { get; init; }
    public DateOnly Date { get; }
    public WeeklyTimetable Timetable { get; }
    public PeriodSchedule Schedule { get; }
    public int VisiblePeriodCount { get; }
    public DateSpecificOverride? DateOverride { get; }
    public VacationPeriod? Vacation { get; }
    public bool IsVacationDay => ActivePeriods.Count == 0;
    public IReadOnlyList<PeriodDefinition> ActivePeriods { get; }
}

public static class EffectiveDayResolver
{
    public static EffectiveDayConfiguration Resolve(DateOnly date, WeeklyTimetable baseTimetable,
        PeriodSchedule baseSchedule, DateSpecificOverride? dateOverride, VacationPeriod? vacation = null)
    {
        ArgumentNullException.ThrowIfNull(baseSchedule);
        return new(date, ProjectTimetable(date, baseTimetable, dateOverride, vacation),
            baseSchedule, dateOverride, vacation);
    }

    public static WeeklyTimetable ProjectTimetable(WeeklyTimetable baseTimetable, DateSpecificOverride? dateOverride,
        VacationPeriod? vacation = null)
    {
        if (dateOverride is not null) return ProjectTimetable(dateOverride.Date, baseTimetable, dateOverride, vacation);
        ArgumentNullException.ThrowIfNull(baseTimetable);
        if (vacation is not null)
            throw new ArgumentException("Specify the target date when projecting a vacation without an override.");
        return baseTimetable;
    }

    /// <summary>Use the unmodified base week so a link never follows another date's override.</summary>
    public static WeeklyTimetable ProjectTimetable(DateOnly date, WeeklyTimetable baseTimetable,
        DateSpecificOverride? dateOverride, VacationPeriod? vacation = null)
    {
        ArgumentNullException.ThrowIfNull(baseTimetable);
        if (dateOverride is not null && dateOverride.Date != date)
            throw new ArgumentException("Override date does not match the requested date.", nameof(dateOverride));
        if (vacation is not null && !vacation.Contains(date))
            throw new ArgumentException("Vacation does not contain the requested date.", nameof(vacation));
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return baseTimetable;

        var target = (SchoolDay)((int)date.DayOfWeek - 1);
        DayTimetable day;
        if (dateOverride?.Timetable is { } direct) day = direct;
        else if (dateOverride?.TimetableSourceDay is { } linked)
            day = DayTimetable.FromBase(vacation?.Supplementary ?? baseTimetable, linked);
        else if (vacation?.Supplementary is { } supplementary)
        {
            day = DayTimetable.FromBase(supplementary, target);
            foreach (var lesson in vacation.Lessons)
                if (lesson.Date == date) day = day.WithCell(lesson.PeriodNumber, lesson.Value);
        }
        else if (vacation is not null)
            day = new(Enumerable.Repeat(new TimetableCellValue("", ""), WeeklyTimetable.MaxPeriodCount));
        else return baseTimetable;

        return new(baseTimetable.Cells.Select(cell => cell.Day == target
            ? new TimetableCell(target, cell.PeriodNumber, day[cell.PeriodNumber]) : cell));
    }
}
