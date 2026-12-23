using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

public sealed class VacationPeriod
{
    public VacationPeriod(Guid vacationId, string name, DateOnly start, DateOnly end,
        WeeklyTimetable? supplementary, IEnumerable<VacationLesson>? lessons = null, PeriodSchedule? schedule = null)
    {
        if (vacationId == Guid.Empty) throw new ArgumentException("Invalid vacation ID.", nameof(vacationId));
        ArgumentNullException.ThrowIfNull(name);
        name = name.Trim();
        if (name.Length is < 1 or > 80)
            throw new ArgumentException("방학 이름은 1~80자로 입력해 주세요.", nameof(name));
        if (end < start) throw new ArgumentException($"'{name}': 종료일이 시작일보다 빠릅니다.");
        var rows = lessons?.ToArray() ?? [];
        if (supplementary is null && rows.Length != 0)
            throw new ArgumentException("Lessons require a supplementary week.", nameof(lessons));
        if (rows.Any(row => row is null || row.Date < start || row.Date > end))
            throw new ArgumentException("Lessons must be non-null and within the vacation.", nameof(lessons));
        if (rows.DistinctBy(row => (row.Date, row.PeriodNumber)).Count() != rows.Length)
            throw new ArgumentException("Lesson dates and periods must be unique.", nameof(lessons));
        VacationId = vacationId;
        Name = name;
        Start = start;
        End = end;
        Supplementary = supplementary;
        Schedule = schedule;
        Lessons = Array.AsReadOnly(rows.OrderBy(row => row.Date).ThenBy(row => row.PeriodNumber).ToArray());
    }

    public Guid VacationId { get; }
    public string Name { get; }
    public DateOnly Start { get; }
    public DateOnly End { get; }
    public WeeklyTimetable? Supplementary { get; }
    public PeriodSchedule? Schedule { get; }
    public IReadOnlyList<VacationLesson> Lessons { get; }
    public bool IsEmpty => Supplementary is null;
    public bool Contains(DateOnly date) => Start <= date && date <= End;
    public VacationPeriod WithSupplementary(WeeklyTimetable value) =>
        new(VacationId, Name, Start, End, value, Lessons, Schedule);
    public VacationPeriod WithLessons(IEnumerable<VacationLesson> lessons) =>
        new(VacationId, Name, Start, End, Supplementary, lessons, Schedule);
    public VacationPeriod WithSchedule(PeriodSchedule? schedule) =>
        new(VacationId, Name, Start, End, Supplementary, Lessons, schedule);
}
