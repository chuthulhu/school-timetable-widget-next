using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;

namespace SchoolTimetableWidget.Desktop.Features.Vacations;

/// <summary>One semester, one editable list and one durable replacement.</summary>
public sealed class VacationEditSession : ObservableObject
{
    private readonly RuntimeVacations _target;
    private readonly IReadOnlyList<VacationPeriod> _baseline;
    private readonly Guid? _semesterId;
    private readonly WeeklyTimetable _baseWeek;
    private readonly Func<DateOnly> _getToday;
    private VacationDraft? _selected;
    private string _error = "";
    private bool _applying;

    public VacationEditSession(RuntimeVacations target, WeeklyTimetable baseWeek, Func<DateOnly> getToday)
    {
        _target = target;
        _baseline = target.Items;
        _semesterId = target.GetSemesterId?.Invoke();
        _baseWeek = baseWeek;
        _getToday = getToday;
        Periods = new(_baseline.Select(period => new VacationDraft(period)));
        _selected = Periods.FirstOrDefault();
    }

    public ObservableCollection<VacationDraft> Periods { get; }
    public VacationDraft? Selected { get => _selected; set => SetProperty(ref _selected, value); }
    public string ErrorText { get => _error; private set => SetProperty(ref _error, value); }
    public bool IsClosed { get; private set; }
    public bool IsApplied { get; private set; }

    public void Add()
    {
        var today = _getToday();
        var draft = new VacationDraft(new(Guid.NewGuid(), "방학", today, today, null, null));
        Periods.Add(draft);
        Selected = draft;
    }

    public void DeleteSelected()
    {
        if (Selected is null) return;
        var index = Periods.IndexOf(Selected);
        Periods.RemoveAt(index);
        Selected = Periods.Count == 0 ? null : Periods[Math.Min(index, Periods.Count - 1)];
    }

    public void CopyBase() => Selected?.CopyFrom(_baseWeek);

    public bool TryApply()
    {
        if (IsClosed || _applying) return false;
        _applying = true;
        try
        {
            const string stale = "학기 또는 방학 기간이 변경되었습니다. 취소 후 다시 열어 주세요.";
            if (_semesterId != _target.GetSemesterId?.Invoke()) return Reject(stale);
            var candidate = new List<VacationPeriod>();
            foreach (var draft in Periods.OrderBy(d => d.Start))
            {
                var name = draft.Name.Trim();
                if (name.Length is < 1 or > 80)
                    return Reject("방학 이름은 1~80자로 입력해 주세요.", draft);
                if (draft.Start is not { } start || draft.End is not { } end)
                    return Reject($"'{name}': 시작일과 종료일을 선택해 주세요.", draft);
                if (end < start)
                    return Reject($"'{name}': 종료일이 시작일보다 빠릅니다.", draft);
                if (candidate.LastOrDefault() is { } previous && DateOnly.FromDateTime(start) <= previous.End)
                    return Reject($"'{previous.Name}'와(과) '{name}'의 기간이 겹칩니다.", draft);
                candidate.Add(new(draft.VacationId, name, DateOnly.FromDateTime(start), DateOnly.FromDateTime(end),
                    draft.UseSupplementary ? draft.CreateWeek() : null,
                    draft.UseSupplementary ? draft.ActivePeriodCount : null));
            }
            if (!_target.TryReplaceAll(_baseline, candidate)) return Reject(_target.CommitError ?? stale);
            IsApplied = IsClosed = true;
            ErrorText = "";
            return true;
        }
        finally { _applying = false; }
    }

    public void Cancel() { if (!_applying) IsClosed = true; }

    private bool Reject(string error, VacationDraft? draft = null)
    {
        if (draft is not null) Selected = draft;
        ErrorText = error;
        return false;
    }
}

public sealed class VacationDraft : ObservableObject
{
    private readonly Dictionary<SchoolDay, DateTimetableDraftRow[]> _days = new();
    private string _name;
    private bool _useSupplementary;
    private SchoolDay _weekday;

    internal VacationDraft(VacationPeriod period)
    {
        VacationId = period.VacationId;
        _name = period.Name;
        Start = period.Start.ToDateTime(TimeOnly.MinValue);
        End = period.End.ToDateTime(TimeOnly.MinValue);
        _useSupplementary = !period.IsEmpty;
        ActivePeriodCount = period.ActivePeriodCount ?? WeeklyTimetable.PeriodCount;
        CopyFrom(period.Supplementary ?? WeeklyTimetable.Empty());
    }

    public Guid VacationId { get; }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    public bool IsEmpty { get => !UseSupplementary; set => UseSupplementary = !value; }
    public bool UseSupplementary
    {
        get => _useSupplementary;
        set { if (SetProperty(ref _useSupplementary, value)) OnPropertyChanged(nameof(IsEmpty)); }
    }
    public static IReadOnlyList<int> PeriodCounts { get; } = Enumerable.Range(1, WeeklyTimetable.PeriodCount).ToArray();
    public int ActivePeriodCount { get; set; }
    public SchoolDay Weekday
    {
        get => _weekday;
        set { if (SetProperty(ref _weekday, value)) OnPropertyChanged(nameof(Rows)); }
    }
    public IReadOnlyList<DateTimetableDraftRow> Rows => _days[Weekday];

    internal void CopyFrom(WeeklyTimetable week)
    {
        foreach (var day in Enum.GetValues<SchoolDay>())
            _days[day] = Enumerable.Range(1, WeeklyTimetable.PeriodCount)
                .Select(p => new DateTimetableDraftRow(p, week[day, p].Value)).ToArray();
        OnPropertyChanged(nameof(Rows));
    }

    internal WeeklyTimetable CreateWeek() => new(
        from day in _days
        from row in day.Value
        select new TimetableCell(day.Key, row.PeriodNumber, new(row.SubjectText, row.ClassText)));
}
