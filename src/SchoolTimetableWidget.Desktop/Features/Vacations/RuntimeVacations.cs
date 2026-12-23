using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;

namespace SchoolTimetableWidget.Desktop.Features.Vacations;

/// <summary>The active semester's immutable list is also the baseline for a whole-list edit.</summary>
public sealed class RuntimeVacations
{
    private static readonly PeriodSchedule DefaultSchedule = new(DefaultPeriodSchedule.Periods);
    private readonly Func<IReadOnlyCollection<VacationPeriod>, string?>? _persist;
    private readonly Action? _refresh;
    private readonly Func<PeriodSchedule>? _getBaseSchedule;

    public RuntimeVacations(IEnumerable<VacationPeriod>? initial = null,
        Func<IReadOnlyCollection<VacationPeriod>, string?>? persist = null, Action? refresh = null,
        Func<PeriodSchedule>? getBaseSchedule = null)
    {
        Items = (initial ?? []).ToList().AsReadOnly();
        _persist = persist;
        _refresh = refresh;
        _getBaseSchedule = getBaseSchedule;
    }

    internal PeriodSchedule BaseSchedule => _getBaseSchedule?.Invoke() ?? DefaultSchedule;
    public IReadOnlyList<VacationPeriod> Items { get; private set; }
    public Func<Guid>? GetSemesterId { get; set; }
    public string? CommitError { get; private set; }
    public VacationPeriod? Get(DateOnly date) => Items.FirstOrDefault(v => v.Contains(date));

    internal void RestoreValues(IEnumerable<VacationPeriod> values) => Items = values.ToList().AsReadOnly();

    public bool TryReplaceAll(IReadOnlyList<VacationPeriod> expected, IReadOnlyList<VacationPeriod> candidate)
    {
        CommitError = null;
        if (!ReferenceEquals(Items, expected)) return false;
        var next = candidate.OrderBy(v => v.Start).ToList().AsReadOnly();
        if ((CommitError = _persist?.Invoke(next)) is not null) return false;
        Items = next;
        _refresh?.Invoke();
        return true;
    }
}
