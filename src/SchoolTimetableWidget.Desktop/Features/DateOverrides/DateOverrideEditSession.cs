using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.PeriodScheduleEditing;

namespace SchoolTimetableWidget.Desktop.Features.DateOverrides;

public sealed record WeekdayChoice(SchoolDay Day, string Label)
{
    public static IReadOnlyList<WeekdayChoice> All { get; } = Enum.GetValues<SchoolDay>()
        .Select(day => new WeekdayChoice(day, CultureInfo.GetCultureInfo("ko-KR").DateTimeFormat
            .GetAbbreviatedDayName(DayOfWeek.Monday + (int)day))).ToArray();
}

/// <summary>One fixed date, two independent Drafts, one complete validated commit.</summary>
public sealed class DateOverrideEditSession : ObservableObject
{
    private enum TimetableMode { Default, Linked, Direct }
    private readonly Func<DateSpecificOverride?, bool> _tryCommit;
    private TimetableMode _mode;
    private bool _useSchedule;
    private bool _applying;
    private string _error = "";
    private readonly Func<string?>? _getCommitError;
    private readonly DateTimetableDraftRow[] _allTimetableRows;

    public DateOverrideEditSession(DateOnly date, WeeklyTimetable baseWeek, PeriodSchedule baseSchedule,
        DateSpecificOverride? baseline, Func<DateSpecificOverride?, bool> tryCommit, Func<string?>? getCommitError = null,
        VacationPeriod? vacation = null)
    {
        _getCommitError = getCommitError;
        if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            throw new ArgumentException("Weekend overrides are not supported.", nameof(date));
        ArgumentNullException.ThrowIfNull(tryCommit);
        Date = date;
        _tryCommit = tryCommit;
        _mode = baseline?.TimetableSourceDay is not null ? TimetableMode.Linked :
            baseline?.Timetable is not null ? TimetableMode.Direct : TimetableMode.Default;
        _useSchedule = baseline?.Schedule is not null;
        var weekday = (SchoolDay)((int)date.DayOfWeek - 1);
        SourceDay = baseline?.TimetableSourceDay ?? weekday;
        var day = DayTimetable.FromBase(EffectiveDayResolver.ProjectTimetable(date, baseWeek, baseline, vacation), weekday);
        _allTimetableRows = day.Values.Select((v, i) => new DateTimetableDraftRow(i + 1, v)).ToArray();
        TimetableRows = Array.AsReadOnly(_allTimetableRows.Take(baseSchedule.PeriodCount).ToArray());
        ScheduleDraft = new(baseline?.Schedule ?? vacation?.Schedule ?? baseSchedule,
            _ => throw new InvalidOperationException("Validate only."), visiblePeriodCount: baseSchedule.PeriodCount);
    }
    public DateOnly Date { get; }
    public string TargetLabel => Date.ToString("yyyy년 MM월 dd일", CultureInfo.InvariantCulture) + " 시간표 / 일과";
    public ReadOnlyCollection<DateTimetableDraftRow> TimetableRows { get; }
    public PeriodScheduleEditSession ScheduleDraft { get; }
    public SchoolDay SourceDay { get; set; }
    public bool UseDefault { get => _mode == TimetableMode.Default; set { if (value) SelectMode(TimetableMode.Default); } }
    public bool UseLinked { get => _mode == TimetableMode.Linked; set { if (value) SelectMode(TimetableMode.Linked); } }
    public bool UseTimetable
    {
        get => _mode == TimetableMode.Direct;
        set => SelectMode(value ? TimetableMode.Direct : TimetableMode.Default);
    }
    public bool UseSchedule { get => _useSchedule; set { if (!IsClosed && !_applying) SetProperty(ref _useSchedule, value); } }
    public string ErrorText { get => _error; private set => SetProperty(ref _error, value); }
    public bool IsClosed { get; private set; }
    public bool IsApplied { get; private set; }

    private void SelectMode(TimetableMode mode)
    {
        if (IsClosed || _applying || _mode == mode) return;
        _mode = mode;
        OnPropertyChanged(nameof(UseDefault));
        OnPropertyChanged(nameof(UseLinked));
        OnPropertyChanged(nameof(UseTimetable));
    }

    public bool TryApply()
    {
        if (IsClosed || _applying) return false;
        _applying = true;
        try
        {
            DayTimetable? timetable = null;
            PeriodSchedule? schedule = null;
            if (UseTimetable)
            {
                if (_allTimetableRows.Any(r => r.SubjectText is null || r.ClassText is null))
                    return Reject("교과와 반은 빈 문자열을 포함한 텍스트여야 합니다.");
                timetable = new(_allTimetableRows.Select(r => new TimetableCellValue(r.SubjectText, r.ClassText)));
            }
            if (UseSchedule && !ScheduleDraft.TryCreateCandidate(out schedule))
                return Reject(ScheduleDraft.ErrorText);
            var candidate = UseDefault && schedule is null ? null :
                new DateSpecificOverride(Date, timetable, schedule, UseLinked ? SourceDay : null);
            if (!_tryCommit(candidate)) return Reject(_getCommitError?.Invoke() ?? "이 날짜의 예외 설정이 변경되었습니다. 취소 후 다시 열어 주세요.");
            IsApplied = true;
            IsClosed = true;
            ErrorText = "";
            return true;
        }
        finally { _applying = false; }
    }
    public void Cancel() { if (!_applying) IsClosed = true; }
    private bool Reject(string error) { ErrorText = error; return false; }
}
