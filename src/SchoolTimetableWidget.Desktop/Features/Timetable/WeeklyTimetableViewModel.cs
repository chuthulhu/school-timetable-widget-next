using System.Collections.ObjectModel;
using System.Globalization;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Desktop.Features.Timetable;

/// <summary>Owns the accepted week and stable cells; a durable callback may gate each commit.</summary>
public sealed partial class WeeklyTimetableViewModel : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private readonly Dictionary<(SchoolDay Day, int PeriodNumber), TimetableCellViewModel> _cellsBySlot;
    private readonly TimetableCellViewModel[] _allCells;
    private TimetableCellViewModel? _currentCell;
    private bool _publishing;
    private readonly Func<WeeklyTimetable, string?>? _persist;
    public Func<string>? GetSemesterName { get; set; }
    internal Action? RefreshActivePeriods { get; set; }
    public Func<Guid>? GetSemesterId { get; set; }
    public string? CommitError { get; private set; }

    public WeeklyTimetableViewModel(WeeklyTimetable timetable, Func<WeeklyTimetable, string?>? persist = null,
        int visiblePeriodCount = PeriodSchedule.MinPeriods)
    {
        _persist = persist;
        ArgumentNullException.ThrowIfNull(timetable);
        CommittedTimetable = timetable;
        if (visiblePeriodCount is < PeriodSchedule.MinPeriods or > PeriodSchedule.MaxPeriods)
            throw new ArgumentOutOfRangeException(nameof(visiblePeriodCount));
        _allCells = timetable.Cells.Select(cell => new TimetableCellViewModel(
            cell.Value, $"{WeekdayHeaders[(int)cell.Day]}요일 {cell.PeriodNumber}교시")).ToArray();
        (PeriodHeaders, Cells) = VisibleRows(visiblePeriodCount);
        _cellsBySlot = timetable.Cells.Select((cell, index) => (cell, index))
            .ToDictionary(entry => (entry.cell.Day, entry.cell.PeriodNumber), entry => _allCells[entry.index]);
        Editor = new WeeklyTimetableEditor(this);
        PreviousWeekCommand = new(() => Navigate(-7), () => CanNavigate(-7));
        NextWeekCommand = new(() => Navigate(7), () => CanNavigate(7));
    }

    public ReadOnlyCollection<string> WeekdayHeaders { get; } =
        Array.AsReadOnly(new[] { "월", "화", "수", "목", "금" });

    public ReadOnlyCollection<string> PeriodHeaders { get; private set; }
    public int VisiblePeriodCount => PeriodHeaders.Count;
    public ReadOnlyCollection<TimetableCellViewModel> Cells { get; private set; }
    public WeeklyTimetable CommittedTimetable { get; private set; }
    public WeeklyTimetableEditor Editor { get; }
    public event EventHandler? ContentChanged;


    private (ReadOnlyCollection<string>, ReadOnlyCollection<TimetableCellViewModel>) VisibleRows(int count) =>
        (Array.AsReadOnly(Enumerable.Range(1, count).Select(p => p.ToString(CultureInfo.InvariantCulture)).ToArray()),
            Array.AsReadOnly(_allCells[..(count * WeeklyTimetable.DayCount)]));

    internal void RestoreValue(WeeklyTimetable value) => CommittedTimetable = value;
    internal void NotifyRestored(int periodCount)
    {
        var resized = VisiblePeriodCount != periodCount;
        if (resized)
        {
            _actualSlot = null;
            SetCurrentCell(null);
            (PeriodHeaders, Cells) = VisibleRows(periodCount);
        }
        if (ViewedWeekStart is { } start) PublishWeek(start, resized);
        else Publish(CommittedTimetable, () => { }, resized);
    }

    internal (SchoolDay Day, int PeriodNumber) GetSlot(TimetableCellViewModel cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        foreach (var pair in _cellsBySlot)
            if (pair.Key.PeriodNumber <= VisiblePeriodCount && ReferenceEquals(pair.Value, cell)) return pair.Key;
        throw new ArgumentException("The cell does not belong to this timetable.", nameof(cell));
    }

    internal bool TryCommitCell(TimetableCell baseline, TimetableCellValue value)
    {
        CommitError = null;
        if (_publishing || !ReferenceEquals(CommittedTimetable[baseline.Day, baseline.PeriodNumber], baseline)) return false;
        return TryPublishBase(CommittedTimetable.WithCellValue(baseline.Day, baseline.PeriodNumber, value));
    }

    /// <summary>UI-dispatcher transaction: prepare every projection before a single accepted-week swap.</summary>
    public bool TryReplaceTimetable(WeeklyTimetable baseline, WeeklyTimetable replacement)
    {
        CommitError = null;
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(replacement);
        if (_publishing || Editor.ActiveSession is not null || !ReferenceEquals(CommittedTimetable, baseline)) return false;
        return TryPublishBase(replacement);
    }

    private bool TryPublishBase(WeeklyTimetable replacement)
    {
        if ((CommitError = _persist?.Invoke(replacement)) is not null) return false;
        var previous = CommittedTimetable;
        Publish(ProjectViewedWeek(replacement), () => CommittedTimetable = replacement);
        if (_actualDate is { DayOfWeek: not (DayOfWeek.Saturday or DayOfWeek.Sunday) } today)
        {
            var entry = _getOverride(today);
            var vacation = _getVacation(today);
            var source = entry?.TimetableSourceDay ?? (SchoolDay)((int)today.DayOfWeek - 1);
            var linkedVacation = vacation is { IsEmpty: true } && entry?.TimetableSourceDay is not null;
            var extraPeriodChanged = vacation is null && entry?.Timetable is null &&
                Enumerable.Range(PeriodSchedule.MinPeriods + 1, VisiblePeriodCount - PeriodSchedule.MinPeriods)
                    .Any(p => replacement[source, p].Value.IsBlank != previous[source, p].Value.IsBlank);
            if (linkedVacation || extraPeriodChanged)
                RefreshActivePeriods?.Invoke();
        }
        return true;
    }

    private void Publish(WeeklyTimetable presentation, Action accept, bool resized = false)
    {
        var values = presentation.Cells.Take(Cells.Count).Select(cell => cell.Value).ToArray();
        var displays = values.Select(TimetableCellFormatter.Format).ToArray();
        var changed = Cells.Select((cell, i) => cell.Value != values[i]).ToArray();
        var displayChanged = Cells.Select((cell, i) => cell.DisplayText != displays[i]).ToArray();
        _publishing = true;
        try
        {
            accept();
            for (var i = 0; i < Cells.Count; i++) Cells[i].SetValueWithoutNotification(values[i], displays[i]);
            // All visible projections are coherent at the first notification.
            if (resized)
            {
                OnPropertyChanged(nameof(VisiblePeriodCount));
                OnPropertyChanged(nameof(PeriodHeaders));
                OnPropertyChanged(nameof(Cells));
            }
            for (var i = 0; i < Cells.Count; i++)
                if (changed[i]) Cells[i].NotifyValueChanged(displayChanged[i]);
        }
        finally { _publishing = false; }
        if (resized || displayChanged.Any(c => c)) ContentChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Null clears the current slot. Invalid identities fail before changing state.</summary>
    public void SetCurrentCell((SchoolDay Day, int PeriodNumber)? slot)
    {
        TimetableCellViewModel? next = null;
        if (slot is { } key && (key.PeriodNumber > VisiblePeriodCount || !_cellsBySlot.TryGetValue(key, out next)))
            throw new ArgumentOutOfRangeException(nameof(slot), "The slot must be a visible weekday period.");
        if (ReferenceEquals(_currentCell, next)) return;
        var previous = _currentCell;
        _currentCell = next;
        previous?.SetIsCurrent(false);
        // A notification observer may select a different slot while the old one clears.
        if (ReferenceEquals(_currentCell, next)) next?.SetIsCurrent(true);
    }
}
