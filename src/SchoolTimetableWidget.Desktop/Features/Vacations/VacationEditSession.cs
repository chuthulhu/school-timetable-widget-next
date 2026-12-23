using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;
using SchoolTimetableWidget.Desktop.Features.PeriodScheduleEditing;

namespace SchoolTimetableWidget.Desktop.Features.Vacations;

/// <summary>One semester, one editable list and one durable replacement.</summary>
public sealed class VacationEditSession : ObservableObject
{
    private readonly RuntimeVacations _target;
    private readonly IReadOnlyList<VacationPeriod> _baseline;
    private readonly Guid? _semesterId;
    private readonly WeeklyTimetable _baseWeek;
    private readonly PeriodSchedule _baseSchedule;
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
        _baseSchedule = target.BaseSchedule;
        Periods = new(_baseline.Select(period => new VacationDraft(period, _baseSchedule)));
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
        var draft = new VacationDraft(new(Guid.NewGuid(), "방학", today, today, null), _baseSchedule);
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
            if (_semesterId != _target.GetSemesterId?.Invoke() || _baseSchedule != _target.BaseSchedule)
                return Reject(stale);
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
                var first = DateOnly.FromDateTime(start);
                var last = DateOnly.FromDateTime(end);
                if (candidate.LastOrDefault() is { } previous && first <= previous.End)
                    return Reject($"'{previous.Name}'와(과) '{name}'의 기간이 겹칩니다.", draft);
                PeriodSchedule? schedule = null;
                if (draft.UseSchedule && !draft.ScheduleDraft.TryCreateCandidate(out schedule))
                    return Reject($"'{name}': {draft.ScheduleDraft.ErrorText}", draft);
                if (draft.IsEmpty)
                {
                    candidate.Add(new(draft.VacationId, name, first, last, null, schedule: schedule));
                    continue;
                }
                var lessons = new List<VacationLesson>();
                var slots = new HashSet<(DateOnly, int)>();
                foreach (var row in draft.Lessons)
                {
                    var period = row.PeriodNumber;
                    if (row.Date is not { } selected)
                        return Reject($"'{name}' {period}교시 수업의 날짜를 선택해 주세요.", draft);
                    var date = DateOnly.FromDateTime(selected);
                    var label = FormattableString.Invariant($"'{name}' {date:yyyy-MM-dd} {period}교시");
                    if (date < first || date > last)
                        return Reject($"{label} 수업이 방학 기간을 벗어났습니다.", draft);
                    if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                        return Reject($"{label} 수업은 평일로 옮겨 주세요.", draft);
                    if (period is < 1 or > WeeklyTimetable.MaxPeriodCount ||
                        period > _baseSchedule.PeriodCount && !draft.IsStoredHiddenLesson(row))
                        return Reject($"{label} 수업의 교시를 다시 선택해 주세요.", draft);
                    if (!slots.Add((date, period)))
                        return Reject($"{label}에 이미 수업이 있습니다.", draft);
                    var value = new TimetableCellValue(row.SubjectText, row.ClassText);
                    if (value.IsBlank)
                        return Reject($"{label} 수업의 교과나 반을 입력해 주세요.", draft);
                    lessons.Add(new(date, period, value));
                }
                candidate.Add(new(draft.VacationId, name, first, last, draft.CreateWeek(), lessons, schedule));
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
    private bool _useSchedule;
    private bool _useSupplementary;
    private SchoolDay _weekday;
    private readonly int _visiblePeriodCount;
    private readonly Dictionary<VacationLessonDraft, int> _hiddenLessons;

    internal VacationDraft(VacationPeriod period, PeriodSchedule baseSchedule)
    {
        _visiblePeriodCount = baseSchedule.PeriodCount;
        _useSchedule = period.Schedule is not null;
        ScheduleDraft = new(period.Schedule ?? baseSchedule,
            _ => throw new InvalidOperationException("Validate only."), visiblePeriodCount: _visiblePeriodCount);
        PeriodNumbers = Enumerable.Range(1, _visiblePeriodCount).ToArray();
        VacationId = period.VacationId;
        _name = period.Name;
        Start = period.Start.ToDateTime(TimeOnly.MinValue);
        End = period.End.ToDateTime(TimeOnly.MinValue);
        _useSupplementary = !period.IsEmpty;
        Lessons = new(period.Lessons.Select(row => new VacationLessonDraft
        {
            Date = row.Date.ToDateTime(TimeOnly.MinValue),
            PeriodNumber = row.PeriodNumber,
            SubjectText = row.Value.SubjectText,
            ClassText = row.Value.ClassText
        }));
        _hiddenLessons = Lessons.Where(row => row.PeriodNumber > _visiblePeriodCount).ToDictionary(row => row, row => row.PeriodNumber);
        VisibleLessons = new ListCollectionView(Lessons) { Filter = row => ((VacationLessonDraft)row).PeriodNumber <= _visiblePeriodCount };
        var week = period.Supplementary ?? WeeklyTimetable.Empty();
        foreach (var day in Enum.GetValues<SchoolDay>())
            _days[day] = Enumerable.Range(1, WeeklyTimetable.MaxPeriodCount)
                .Select(p => new DateTimetableDraftRow(p, week[day, p].Value)).ToArray();
    }

    public Guid VacationId { get; }
    public bool UseSchedule { get => _useSchedule; set => SetProperty(ref _useSchedule, value); }
    public PeriodScheduleEditSession ScheduleDraft { get; }
    public IReadOnlyList<int> PeriodNumbers { get; }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    public bool IsEmpty { get => !UseSupplementary; set => UseSupplementary = !value; }
    public bool UseSupplementary
    {
        get => _useSupplementary;
        set { if (SetProperty(ref _useSupplementary, value)) OnPropertyChanged(nameof(IsEmpty)); }
    }
    public ObservableCollection<VacationLessonDraft> Lessons { get; }
    public ICollectionView VisibleLessons { get; }
    internal bool IsStoredHiddenLesson(VacationLessonDraft row) =>
        _hiddenLessons.TryGetValue(row, out var period) && row.PeriodNumber == period;

    public void AddLesson()
    {
        var last = Lessons.LastOrDefault(row => row.PeriodNumber <= _visiblePeriodCount);
        Lessons.Add(new()
        {
            Date = last is null ? Start : last.Date,
            PeriodNumber = last is null ? 1 : Math.Min(last.PeriodNumber + 1, _visiblePeriodCount)
        });
    }

    public SchoolDay Weekday
    {
        get => _weekday;
        set { if (SetProperty(ref _weekday, value)) OnPropertyChanged(nameof(Rows)); }
    }
    public IReadOnlyList<DateTimetableDraftRow> Rows => _days[Weekday].Take(_visiblePeriodCount).ToArray();

    internal void CopyFrom(WeeklyTimetable week)
    {
        foreach (var day in Enum.GetValues<SchoolDay>())
            for (var p = 1; p <= _visiblePeriodCount; p++)
                _days[day][p - 1] = new DateTimetableDraftRow(p, week[day, p].Value);
        OnPropertyChanged(nameof(Rows));
    }

    internal WeeklyTimetable CreateWeek() => new(
        from day in _days
        from row in day.Value
        select new TimetableCell(day.Key, row.PeriodNumber, new(row.SubjectText, row.ClassText)));
}

public sealed class VacationLessonDraft
{
    public DateTime? Date { get; set; }
    public int PeriodNumber { get; set; }
    public string SubjectText { get; set; } = "";
    public string ClassText { get; set; } = "";
}
