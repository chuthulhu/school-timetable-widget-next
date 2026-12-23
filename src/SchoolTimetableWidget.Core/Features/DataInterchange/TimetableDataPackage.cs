using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Semesters;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.DataInterchange;

/// <summary>Portable Base components only, independent of the receiving semester.</summary>
public sealed class TimetableDataPackage
{
    // A padded week cannot tell us how many rows were visible. Timetable-only
    // callers supply the semester count; the original two-argument form defaults to seven.
    public TimetableDataPackage(WeeklyTimetable? timetable, PeriodSchedule? schedule, int? periodCount = null)
    {
        if (timetable is null && schedule is null) throw new ArgumentException("시간표 또는 일과 시각이 필요합니다.");
        if (periodCount is < PeriodSchedule.MinPeriods or > PeriodSchedule.MaxPeriods)
            throw new ArgumentException($"공유할 교시 수는 {PeriodSchedule.MinPeriods}~{PeriodSchedule.MaxPeriods}교시여야 합니다.");
        if (periodCount.HasValue && schedule is not null && periodCount != schedule.PeriodCount)
            throw new ArgumentException("공유 시간표와 일과의 교시 수가 다릅니다.");
        PeriodCount = periodCount ?? schedule?.PeriodCount ?? PeriodSchedule.MinPeriods;
        Timetable = timetable;
        Schedule = schedule;
    }
    public WeeklyTimetable? Timetable { get; }
    public PeriodSchedule? Schedule { get; }
    public int PeriodCount { get; }

    public SemesterSet ApplyTo(SemesterSet target, bool useTimetable, bool useSchedule)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!useTimetable && !useSchedule) throw new ArgumentException("가져올 항목을 선택해 주세요.");
        if (useTimetable && Timetable is null || useSchedule && Schedule is null)
            throw new ArgumentException("선택한 항목이 가져올 데이터에 없습니다.");
        var schedule = useSchedule ? Schedule! : target.Schedule;
        var timetable = useTimetable
            ? target.Timetable.WithFirstPeriodsFrom(Timetable!, Math.Min(PeriodCount, schedule.PeriodCount)) : target.Timetable;
        return new(target.SemesterId, target.DisplayName, timetable, schedule, target.Overrides, target.Vacations);
    }
}
