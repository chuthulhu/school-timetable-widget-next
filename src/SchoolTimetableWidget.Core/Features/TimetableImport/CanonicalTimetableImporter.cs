using System.Collections.ObjectModel;
using System.Globalization;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.TimetableImport;

public static class CanonicalTimetableImporter
{
    public static ReadOnlyCollection<string> Headers { get; } = Array.AsReadOnly(new[]
    {
        "교시", "월-교과", "월-반", "화-교과", "화-반", "수-교과", "수-반", "목-교과", "목-반", "금-교과", "금-반"
    });

    public static TimetableImportCandidate Import(ClipboardTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var periodCount = table.RowCount - 1;
        if (periodCount is < PeriodSchedule.MinPeriods or > PeriodSchedule.MaxPeriods || table.ColumnCount != Headers.Count)
            throw new FormatException($"표준 양식은 머리글 포함 {PeriodSchedule.MinPeriods + 1}~{PeriodSchedule.MaxPeriods + 1}행 × {Headers.Count}열이어야 합니다.");
        if (!table.Rows[0].SequenceEqual(Headers))
            throw new FormatException("표준 양식 머리글이 일치하지 않습니다. ‘표준 양식 복사’로 양식을 받아 주세요.");
        for (var period = 1; period <= periodCount; period++)
            if (table[period, 0] != period.ToString(CultureInfo.InvariantCulture))
                throw new FormatException($"첫 열의 교시는 순서대로 1부터 {periodCount}까지 정확히 한 번씩 있어야 합니다.");
        var week = new WeeklyTimetable(
            from period in Enumerable.Range(1, periodCount)
            from day in Enum.GetValues<SchoolDay>()
            select new TimetableCell(day, period,
                new(table[period, 1 + (int)day * 2], table[period, 2 + (int)day * 2])));
        return new("표준 양식", $"{table.RowCount}행 × {Headers.Count}열 · 월~금 / 1~{periodCount}교시", week, periodCount);
    }

    public static string CreateTemplate(int periodCount = PeriodSchedule.MinPeriods)
    {
        if (periodCount is < PeriodSchedule.MinPeriods or > PeriodSchedule.MaxPeriods)
            throw new ArgumentOutOfRangeException(nameof(periodCount), "표준 양식의 교시 수가 올바르지 않습니다.");
        return new ClipboardTable(new[] { Headers.ToArray() }.Concat(Enumerable.Range(1, periodCount).Select(period =>
            new[] { period.ToString(CultureInfo.InvariantCulture) }.Concat(Enumerable.Repeat("", Headers.Count - 1))))).ToTsv();
    }
}
