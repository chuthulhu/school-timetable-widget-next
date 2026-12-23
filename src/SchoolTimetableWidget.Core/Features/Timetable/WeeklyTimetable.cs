using System.Collections.ObjectModel;
using SchoolTimetableWidget.Core.Features.Periods;

namespace SchoolTimetableWidget.Core.Features.Timetable;

/// <summary>A complete week, ordered by period and then Monday through Friday.</summary>
public sealed class WeeklyTimetable
{
    public const int DayCount = 5;
    public const int MaxPeriodCount = PeriodSchedule.MaxPeriods;
    public const int CellCount = DayCount * MaxPeriodCount;

    public WeeklyTimetable(IEnumerable<TimetableCell> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        var slots = new TimetableCell[CellCount];
        var count = 0;
        var lastRow = 0;
        foreach (var cell in cells)
        {
            ArgumentNullException.ThrowIfNull(cell);
            var index = IndexOf(cell.Day, cell.PeriodNumber);
            if (slots[index] is not null)
                throw new ArgumentException("Each timetable slot must occur exactly once.", nameof(cells));
            slots[index] = cell;
            lastRow = Math.Max(lastRow, cell.PeriodNumber);
            if (!cell.Value.IsBlank) LastFilledPeriod = Math.Max(LastFilledPeriod, cell.PeriodNumber);
            count++;
        }
        // Unique slots must fill the entire rectangle through the highest supplied row.
        if (lastRow < PeriodSchedule.MinPeriods || count != lastRow * DayCount)
            throw new ArgumentException("A week must contain complete consecutive rows.", nameof(cells));
        for (var i = count; i < CellCount; i++)
            slots[i] = new((SchoolDay)(i % DayCount), i / DayCount + 1, new("", ""));
        Cells = Array.AsReadOnly(slots);
    }

    public ReadOnlyCollection<TimetableCell> Cells { get; }
    public int LastFilledPeriod { get; }

    public TimetableCell this[SchoolDay day, int periodNumber]
    {
        get
        {
            TimetableCell.ValidateSlot(day, periodNumber);
            return Cells[IndexOf(day, periodNumber)];
        }
    }

    public static WeeklyTimetable Empty() => new(
        from period in Enumerable.Range(1, MaxPeriodCount)
        from day in Enum.GetValues<SchoolDay>()
        select new TimetableCell(day, period, new TimetableCellValue("", "")));

    /// <summary>Apply complete leading rows while keeping all later rows of this week.</summary>
    public WeeklyTimetable WithFirstPeriodsFrom(WeeklyTimetable source, int count)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (count is < PeriodSchedule.MinPeriods or > MaxPeriodCount)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (LastFilledPeriod <= count && source.LastFilledPeriod <= count) return source;
        var slots = count * DayCount;
        return new(source.Cells.Take(slots).Concat(Cells.Skip(slots)));
    }

    /// <summary>Returns a complete new snapshot, preserving every other slot and the exact text.</summary>
    public WeeklyTimetable WithCellValue(SchoolDay day, int periodNumber, TimetableCellValue value)
    {
        var replacement = new TimetableCell(day, periodNumber, value);
        var index = IndexOf(day, periodNumber);
        if (Cells[index].Value == value) return this;
        var cells = Cells.ToArray();
        cells[index] = replacement;
        return new WeeklyTimetable(cells);
    }

    private static int IndexOf(SchoolDay day, int periodNumber) =>
        (periodNumber - 1) * DayCount + (int)day;
}
