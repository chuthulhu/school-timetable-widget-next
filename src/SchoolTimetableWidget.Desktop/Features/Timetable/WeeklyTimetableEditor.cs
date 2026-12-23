using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;
using SchoolTimetableWidget.Desktop.Features.Vacations;

namespace SchoolTimetableWidget.Desktop.Features.Timetable;

/// <summary>Adapts a weekly slot to a cell-edit session; owns no timer or persistence.</summary>
public sealed class WeeklyTimetableEditor
{
    private readonly WeeklyTimetableViewModel _owner;

    internal WeeklyTimetableEditor(WeeklyTimetableViewModel owner) => _owner = owner;

    public DateOverrideEditor? DateEditor { get; set; }
    public RuntimeVacations? Vacations { get; set; }

    public CellEditSession? ActiveSession { get; private set; }

    public string? GetEditBlock(TimetableCellViewModel cell) => EditBlock(ColumnFor(_owner.GetSlot(cell).Day));

    private TimetableDateColumn? ColumnFor(SchoolDay day) => _owner.Columns.FirstOrDefault(c => c.Day == day);

    private static string? EditBlock(TimetableDateColumn? column) =>
        column is { Vacation.IsEmpty: true, IsDateOverride: false }
            ? "방학 중인 날짜입니다. 이 날짜만 수업을 넣으려면 일과 > 날짜별 예외 설정을 사용해 주세요."
            : null;

    public CellEditSession BeginEdit(TimetableCellViewModel cell)
    {
        if (ActiveSession is not null) throw new InvalidOperationException("A cell edit is already open.");
        var semesterId = _owner.GetSemesterId?.Invoke();
        var slot = _owner.GetSlot(cell);
        var column = ColumnFor(slot.Day);
        if (EditBlock(column) is { } block) throw new InvalidOperationException(block);
        CellEditSession session;
        var label = $"{_owner.WeekdayHeaders[(int)slot.Day]}요일 {slot.PeriodNumber}교시";
        if (column?.DateOverride is { HasTimetable: true } dateOverride)
        {
            if (DateEditor is null) throw new InvalidOperationException("Date editing is not configured.");
            session = dateOverride.TimetableSourceDay is { } source
                ? DateEditor.CreateLinkedCellSession(column, slot.PeriodNumber, label, _owner.WeekdayHeaders[(int)source],
                    () => _owner.IsCurrentSource(column))
                : DateEditor.CreateCellSession(dateOverride, slot.PeriodNumber, label);
        }
        else if (column?.Vacation is { Supplementary: { } week } vacation)
        {
            var vacations = Vacations ?? throw new InvalidOperationException("Vacation editing is not configured.");
            var lesson = vacation.Lessons.FirstOrDefault(row =>
                row.Date == column.Date && row.PeriodNumber == slot.PeriodNumber);
            var scope = lesson is null ? "매주 반복" : FormattableString.Invariant($"{lesson.Date:yyyy년 MM월 dd일}만");
            string? error = null;
            session = new($"편집 대상: {vacation.Name} 보충 시간표 ({scope})\n{label}", cell.Value, value =>
            {
                error = null;
                if (semesterId != _owner.GetSemesterId?.Invoke() || !_owner.IsCurrentSource(column)) return false;
                var items = vacations.Items;
                VacationPeriod changed;
                if (lesson is null)
                    changed = vacation.WithSupplementary(week.WithCellValue(slot.Day, slot.PeriodNumber, value));
                else if (value.IsBlank)
                    changed = vacation.WithLessons(vacation.Lessons.Where(row => row != lesson));
                else
                    changed = vacation.WithLessons(vacation.Lessons.Select(row => row == lesson
                        ? new VacationLesson(lesson.Date, lesson.PeriodNumber, value) : row));
                if (vacations.TryReplaceAll(items, items.Select(v => v == vacation ? changed : v).ToArray())) return true;
                error = vacations.CommitError;
                return false;
            }, () => error);
        }
        else
        {
            var baseline = _owner.CommittedTimetable[slot.Day, slot.PeriodNumber];
            session = new CellEditSession($"편집 대상: 기본 시간표\n{label}", baseline.Value,
                value => semesterId == _owner.GetSemesterId?.Invoke() && _owner.TryCommitCell(baseline, value), () => _owner.CommitError);
        }
        ActiveSession = session;
        session.Completed += OnCompleted;
        return session;
    }

    private void OnCompleted(object? sender, EventArgs e)
    {
        if (ReferenceEquals(ActiveSession, sender)) ActiveSession = null;
    }
}
