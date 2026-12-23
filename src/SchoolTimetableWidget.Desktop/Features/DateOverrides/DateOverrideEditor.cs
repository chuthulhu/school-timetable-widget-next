using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Timetable;

namespace SchoolTimetableWidget.Desktop.Features.DateOverrides;

/// <summary>Date ownership adapter. Editors never consult a live clock or retarget on midnight.</summary>
public sealed class DateOverrideEditor(RuntimeDateOverrides target, Func<WeeklyTimetable> getBaseTimetable,
    Func<PeriodSchedule> getBaseSchedule, Action<DateOnly> refreshAfterApply, Func<DateOnly, VacationPeriod?>? getVacation = null)
{
    public DateOverrideEditSession CreateSession(DateOnly date)
    {
        var semesterId = target.GetSemesterId?.Invoke();
        var baseline = target.Get(date);
        var vacation = getVacation?.Invoke(date);
        string? error = null;
        return new(date, getBaseTimetable(), getBaseSchedule(), baseline, candidate =>
        {
            error = null;
            if (semesterId != target.GetSemesterId?.Invoke() || vacation != getVacation?.Invoke(date)) return false;
            if (!target.TryReplace(date, baseline, candidate)) { error = target.CommitError; return false; }
            refreshAfterApply(date);
            return true;
        }, () => error, vacation);
    }

    public CellEditSession CreateCellSession(DateSpecificOverride displayed, int period, string slotLabel)
    {
        var semesterId = target.GetSemesterId?.Invoke();
        var baseline = displayed.Timetable ?? throw new ArgumentException("No timetable component.", nameof(displayed));
        var date = displayed.Date;
        var label = FormattableString.Invariant($"편집 대상: {date:yyyy년 MM월 dd일} 시간표\n{slotLabel}");
        string? error = null;
        return new(label, baseline[period], value =>
        {
            error = null;
            if (semesterId != target.GetSemesterId?.Invoke()) return false;
            var current = target.Get(date);
            if (current is null || !ReferenceEquals(current.Timetable, baseline)) return false;
            var next = new DateSpecificOverride(date, baseline.WithCell(period, value), current.Schedule);
            if (!target.TryReplace(date, current, next)) { error = target.CommitError; return false; }
            refreshAfterApply(date);
            return true;
        }, () => error);
    }

    internal CellEditSession CreateLinkedCellSession(TimetableDateColumn column, int period, string slotLabel,
        string sourceWeekday, Func<bool> isCurrentSource)
    {
        var semesterId = target.GetSemesterId?.Invoke();
        var date = column.Date;
        var baseWeek = column.Vacation?.Supplementary is null ? getBaseTimetable() : null;
        var source = column.Vacation?.Supplementary ?? baseWeek!;
        var baseline = DayTimetable.FromBase(source, column.DateOverride!.TimetableSourceDay!.Value);
        var label = FormattableString.Invariant($"편집 대상: {date:yyyy년 MM월 dd일} ({sourceWeekday}요일 시간표 연결 중)\n{slotLabel}\n적용하면 이 날짜만 따로 바뀝니다.");
        string? error = null;
        return new(label, baseline[period], value =>
        {
            error = null;
            if (semesterId != target.GetSemesterId?.Invoke() || !isCurrentSource() ||
                baseWeek is not null && !ReferenceEquals(getBaseTimetable(), baseWeek)) return false;
            var next = new DateSpecificOverride(date, baseline.WithCell(period, value), column.DateOverride!.Schedule);
            if (!target.TryReplace(date, column.DateOverride, next)) { error = target.CommitError; return false; }
            refreshAfterApply(date);
            return true;
        }, () => error);
    }
}
