using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using SchoolTimetableWidget.Core.Features.Periods;

namespace SchoolTimetableWidget.Desktop.Features.PeriodScheduleEditing;

/// <summary>Draft and validation only. The owner callback accepts a complete immutable candidate.</summary>
public sealed class PeriodScheduleEditSession : ObservableObject
{
    private readonly Func<PeriodSchedule, bool> _tryCommit;
    private string _errorText = string.Empty;
    private readonly Func<string?>? _getCommitError;
    private readonly Func<int, bool>? _hasHiddenContent;
    private readonly PeriodSchedule _baseline;
    private readonly bool _fixedVisibleCount;
    private readonly (string Start, string End)[] _initialTexts;
    private readonly ObservableCollection<PeriodDraftRow> _rows;

    public PeriodScheduleEditSession(PeriodSchedule baseline, Func<PeriodSchedule, bool> tryCommit, Func<string?>? getCommitError = null,
        Func<int, bool>? hasHiddenContent = null, int? visiblePeriodCount = null)
    {
        _getCommitError = getCommitError;
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(tryCommit);
        _tryCommit = tryCommit;
        _baseline = baseline;
        _hasHiddenContent = hasHiddenContent;
        _fixedVisibleCount = visiblePeriodCount.HasValue;
        _rows = new(Enumerable.Range(1, visiblePeriodCount ?? baseline.PeriodCount)
            .Select(p => p <= baseline.PeriodCount ? new PeriodDraftRow(baseline.Periods[p - 1]) : new PeriodDraftRow(p)));
        Rows = new(_rows);
        _initialTexts = Rows.Select(row => (row.StartText, row.EndText)).ToArray();
    }

    public ReadOnlyObservableCollection<PeriodDraftRow> Rows { get; }
    public bool HasOptionalTimes => _fixedVisibleCount && Rows.Count > PeriodSchedule.MinPeriods;
    public bool CanAddPeriod => !IsClosed && !_fixedVisibleCount && Rows.Count < PeriodSchedule.MaxPeriods;
    public bool CanRemoveLastPeriod => !IsClosed && !_fixedVisibleCount && Rows.Count > PeriodSchedule.MinPeriods;
    public string HiddenContentNotice => _hasHiddenContent?.Invoke(Rows.Count) == true
        ? $"{Rows.Count + 1}교시 이후에 적어 둔 수업이 숨겨집니다. 교시를 다시 늘리면 돌아옵니다." : string.Empty;
    public string ErrorText { get => _errorText; private set => SetProperty(ref _errorText, value); }
    public bool IsClosed { get; private set; }
    public bool IsApplied { get; private set; }

    public void AddPeriod()
    {
        if (!CanAddPeriod) return;
        var row = new PeriodDraftRow(Rows.Count + 1);
        if (TryTime(Rows[^1].EndText, out var previousEnd) && previousEnd.ToTimeSpan() + TimeSpan.FromMinutes(60) < TimeSpan.FromDays(1))
        {
            row.StartText = previousEnd.AddMinutes(10).ToString("HH:mm", CultureInfo.InvariantCulture);
            row.EndText = previousEnd.AddMinutes(60).ToString("HH:mm", CultureInfo.InvariantCulture);
        }
        _rows.Add(row);
        NotifyCountChanged();
    }

    public void RemoveLastPeriod()
    {
        if (!CanRemoveLastPeriod) return;
        _rows.RemoveAt(Rows.Count - 1);
        NotifyCountChanged();
    }

    private void NotifyCountChanged()
    {
        OnPropertyChanged(nameof(CanAddPeriod));
        OnPropertyChanged(nameof(CanRemoveLastPeriod));
        OnPropertyChanged(nameof(HiddenContentNotice));
    }

    public bool TryApply()
    {
        if (IsClosed) return false;
        if (!TryCreateCandidate(out var candidate)) return false;
        if (!_tryCommit(candidate!))
            return Reject(_getCommitError?.Invoke() ?? "일과 시간이 다른 편집에서 변경되었습니다. 취소 후 다시 열어 주세요.");
        IsApplied = true;
        IsClosed = true;
        ErrorText = string.Empty;
        return true;
    }

    public bool TryCreateCandidate(out PeriodSchedule? candidate)
    {
        candidate = null;
        if (_fixedVisibleCount && Rows.Select(row => (row.StartText, row.EndText)).SequenceEqual(_initialTexts))
        {
            candidate = _baseline;
            ErrorText = string.Empty;
            return true;
        }
        var count = Rows.Count;
        if (_fixedVisibleCount)
            while (count > PeriodSchedule.MinPeriods && Rows[count - 1].StartText == "" && Rows[count - 1].EndText == "") count--;
        var starts = new TimeOnly[count];
        var ends = new TimeOnly[count];
        // Do not construct even a candidate interval until every field parses.
        for (var i = 0; i < count; i++)
        {
            if (!TryTime(Rows[i].StartText, out starts[i]))
                return Reject($"{i + 1}교시 시작 시간이 올바르지 않습니다. 24시간제 HH:mm으로 입력하세요.");
            if (!TryTime(Rows[i].EndText, out ends[i]))
                return Reject($"{i + 1}교시 종료 시간이 올바르지 않습니다. 24시간제 HH:mm으로 입력하세요.");
        }
        for (var i = 0; i < count; i++)
        {
            if (starts[i] >= ends[i])
                return Reject($"{i + 1}교시 종료 시간은 시작 시간보다 늦어야 합니다.");
            if (i > 0 && ends[i - 1] > starts[i])
                return Reject($"{i}교시와 {i + 1}교시의 시간 순서가 올바르지 않거나 시간이 겹칩니다. {i + 1}교시는 {i}교시 종료 시각과 같거나 늦게 시작해야 합니다.");
        }
        candidate = new PeriodSchedule(Enumerable.Range(0, count)
            .Select(i => new PeriodDefinition(i + 1, starts[i], ends[i])));
        ErrorText = string.Empty;
        return true;
    }

    public void Cancel() => IsClosed = true;

    private bool Reject(string message) { ErrorText = message; return false; }

    private static bool TryTime(string? text, out TimeOnly value) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
}
