using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Core.Features.TimetableImport;
using SchoolTimetableWidget.Desktop.Features.Timetable;

namespace SchoolTimetableWidget.Desktop.Features.TimetableImport;

/// <summary>Owns one import draft. Reads and previews cannot mutate the captured target.</summary>
public sealed class TimetableImportSession : ObservableObject
{
    private Func<WeeklyTimetable, bool>? _tryCommit;
    private IReadOnlyList<TimetableImportCandidate> _candidates = Array.Empty<TimetableImportCandidate>();
    private TimetableImportCandidate? _selectedCandidate;
    private WeeklyTimetableViewModel? _preview;
    private string _errorText = "";
    private bool _mappingConfirmed;
    private bool _applying;
    private readonly Func<string?>? _getCommitError;
    private readonly WeeklyTimetable _baseline;
    private readonly int _visiblePeriodCount;

    public TimetableImportSession(TimetableImportMode mode, Func<WeeklyTimetable, bool> tryCommit, Func<string?>? getCommitError = null,
        WeeklyTimetable? baseline = null, int visiblePeriodCount = PeriodSchedule.MinPeriods)
    {
        _getCommitError = getCommitError;
        _baseline = baseline ?? WeeklyTimetable.Empty();
        _visiblePeriodCount = visiblePeriodCount;
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        ArgumentNullException.ThrowIfNull(tryCommit);
        Mode = mode;
        _tryCommit = tryCommit;
        ApplyCommand = new RelayCommand(() => TryApply(), () => CanApply);
        CancelCommand = new RelayCommand(Cancel);
    }

    public string TargetSemesterName { get; init; } = "기본 학기";
    public string TargetLabel => "대상 학기: " + TargetSemesterName;
    public TimetableImportMode Mode { get; }
    public string ModeLabel => Mode == TimetableImportMode.School ? "학교 시간표 가져오기" : "표준 양식 가져오기";
    public bool IsSchool => Mode == TimetableImportMode.School;
    public IReadOnlyList<TimetableImportCandidate> Candidates => _candidates;
    public TimetableImportCandidate? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (IsClosed || _applying || ReferenceEquals(value, _selectedCandidate)) return;
            if (value is not null && !_candidates.Contains(value)) throw new ArgumentException("목록에 없는 시간표입니다.");
            _selectedCandidate = value;
            _preview = value is null ? null : new WeeklyTimetableViewModel(
                _baseline.WithFirstPeriodsFrom(value.Timetable, AppliedPeriodCount), visiblePeriodCount: _visiblePeriodCount);
            _mappingConfirmed = false;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(Evidence));
            OnPropertyChanged(nameof(MappingConfirmed));
            RefreshApply();
        }
    }
    public WeeklyTimetableViewModel? Preview => _preview;
    // All candidates come from the same header, even before a teacher is chosen.
    private int AppliedPeriodCount => Candidates.Count == 0 ? 0 : Math.Min(Candidates[0].PeriodCount, _visiblePeriodCount);
    public string ApplyLabel => AppliedPeriodCount == 0 ? "적용" : $"1~{AppliedPeriodCount}교시 적용";
    public string ApplyNotice => AppliedPeriodCount == 0 ? "편집 대상은 기본 시간표입니다." :
        $"기본 시간표의 1~{AppliedPeriodCount}교시를 바꿉니다. 날짜별 예외와 방학 시간표는 유지됩니다. 적용에 성공한 변경은 저장되어 앱을 다시 실행해도 유지됩니다.";
    public string Evidence
    {
        get
        {
            if (SelectedCandidate is not { } source) return "가져올 후보를 선택하면 적용 결과가 표시됩니다.";
            if (source.PeriodCount < _visiblePeriodCount)
                return source.Evidence + $"\n원본은 1~{source.PeriodCount}교시입니다. {source.PeriodCount + 1}교시부터는 현재 시간표를 유지합니다.";
            if (source.Timetable.LastFilledPeriod > _visiblePeriodCount)
                return source.Evidence + $"\n현재 학기는 {_visiblePeriodCount}교시여서 {_visiblePeriodCount + 1}교시부터는 적용되지 않습니다. 먼저 일과 시간 편집에서 교시를 추가해 주세요.";
            return source.Evidence;
        }
    }
    public bool MappingConfirmed
    {
        get => _mappingConfirmed;
        set { if (!IsClosed && !_applying && SetProperty(ref _mappingConfirmed, value)) RefreshApply(); }
    }
    public string ErrorText => _errorText;
    public bool IsClosed { get; private set; }
    public bool IsApplied { get; private set; }
    public bool CanApply => !IsClosed && !_applying && SelectedCandidate is not null && (!IsSchool || MappingConfirmed);
    public RelayCommand ApplyCommand { get; }
    public RelayCommand CancelCommand { get; }
    public event EventHandler? Completed;

    public void LoadText(string text)
    {
        if (IsClosed || _applying) return;
        ClearCandidates();
        SetProperty(ref _errorText, "", nameof(ErrorText));
        try
        {
            var table = ClipboardTable.Parse(text);
            _candidates = Mode == TimetableImportMode.School
                ? SchoolTimetableImporter.Import(table)
                : Array.AsReadOnly(new[] { CanonicalTimetableImporter.Import(table) });
            NotifyCandidatesChanged();
            if (!IsSchool) SelectedCandidate = _candidates[0];
        }
        catch (FormatException exception) { ReportReadError(exception.Message); }
    }

    public void ReportReadError(string error)
    {
        if (IsClosed || _applying) return;
        ClearCandidates();
        SetProperty(ref _errorText, error, nameof(ErrorText));
    }

    public bool TryApply()
    {
        if (!CanApply) return false;
        _applying = true;
        RefreshApply();
        try
        {
            if (!_tryCommit!(Preview!.CommittedTimetable))
            {
                SetProperty(ref _errorText, _getCommitError?.Invoke() ?? "현재 시간표가 변경되었거나 셀 편집 중입니다. 취소 후 다시 가져와 주세요.", nameof(ErrorText));
                return false;
            }
            IsApplied = true;
            Complete();
            return true;
        }
        finally { _applying = false; RefreshApply(); }
    }

    public void Cancel() { if (!IsClosed && !_applying) Complete(); }
    private void Complete()
    {
        IsClosed = true;
        _tryCommit = null;
        RefreshApply();
        Completed?.Invoke(this, EventArgs.Empty);
        Completed = null;
    }
    private void ClearCandidates()
    {
        SelectedCandidate = null;
        _candidates = Array.Empty<TimetableImportCandidate>();
        NotifyCandidatesChanged();
        MappingConfirmed = false;
        RefreshApply();
    }
    private void NotifyCandidatesChanged()
    {
        OnPropertyChanged(nameof(Candidates));
        OnPropertyChanged(nameof(ApplyLabel));
        OnPropertyChanged(nameof(ApplyNotice));
    }
    private void RefreshApply()
    {
        OnPropertyChanged(nameof(CanApply));
        ApplyCommand.NotifyCanExecuteChanged();
    }
}
