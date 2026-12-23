using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.SchoolDays;

public sealed class VacationPeriod
{
    public VacationPeriod(Guid vacationId, string name, DateOnly start, DateOnly end,
        WeeklyTimetable? supplementary, int? activePeriodCount)
    {
        if (vacationId == Guid.Empty) throw new ArgumentException("Invalid vacation ID.", nameof(vacationId));
        ArgumentNullException.ThrowIfNull(name);
        name = name.Trim();
        if (name.Length is < 1 or > 80)
            throw new ArgumentException("방학 이름은 1~80자로 입력해 주세요.", nameof(name));
        if (end < start) throw new ArgumentException($"'{name}': 종료일이 시작일보다 빠릅니다.");
        if ((supplementary is null) != (activePeriodCount is null))
            throw new ArgumentException("A supplementary timetable and period count must be set together.");
        if (activePeriodCount is < 1 or > WeeklyTimetable.PeriodCount)
            throw new ArgumentOutOfRangeException(nameof(activePeriodCount));
        VacationId = vacationId;
        Name = name;
        Start = start;
        End = end;
        Supplementary = supplementary;
        ActivePeriodCount = activePeriodCount;
    }

    public Guid VacationId { get; }
    public string Name { get; }
    public DateOnly Start { get; }
    public DateOnly End { get; }
    public WeeklyTimetable? Supplementary { get; }
    public int? ActivePeriodCount { get; }
    public bool IsEmpty => Supplementary is null;
    public bool Contains(DateOnly date) => Start <= date && date <= End;
    public VacationPeriod WithSupplementary(WeeklyTimetable value) =>
        new(VacationId, Name, Start, End, value, ActivePeriodCount);
}
