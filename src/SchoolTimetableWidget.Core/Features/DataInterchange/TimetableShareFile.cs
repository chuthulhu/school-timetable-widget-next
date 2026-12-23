using System.Globalization;
using System.Text;
using System.Text.Json;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Core.Features.DataInterchange;

/// <summary>Reads strict .stwshare v1 and v2, writes v2. No I/O or profile state.</summary>
public static class TimetableShareFile
{
    public const int MaximumBytes = DataJson.MaximumBytes;
    private const int VersionOnePeriods = 7;
    private const int VersionOneCells = VersionOnePeriods * WeeklyTimetable.DayCount;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public static byte[] Export(TimetableDataPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var visibleCells = package.Timetable?.Cells.Take(package.PeriodCount * WeeklyTimetable.DayCount);
        // Utf8JsonWriter replaces lone surrogates. Reject them before writing, preserving text semantics.
        try
        {
            long textBytes = 0;
            foreach (var cell in visibleCells ?? [])
            {
                textBytes += StrictUtf8.GetByteCount(cell.Value.SubjectText);
                textBytes += StrictUtf8.GetByteCount(cell.Value.ClassText);
                if (textBytes > MaximumBytes) throw new FormatException("공유 데이터는 UTF-8 기준 4 MiB 이하여야 합니다.");
            }
        }
        catch (EncoderFallbackException error) { throw new FormatException("공유할 문자열의 Unicode가 올바르지 않습니다.", error); }
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
        {
            writer.WriteStartObject();
            writer.WriteNumber("shareFileVersion", 2);
            if (visibleCells is not null)
            {
                writer.WriteStartArray("timetable");
                foreach (var cell in visibleCells)
                {
                    writer.WriteStartObject();
                    writer.WriteString("schoolDay", cell.Day.ToString());
                    writer.WriteNumber("periodNumber", cell.PeriodNumber);
                    writer.WriteString("subjectText", cell.Value.SubjectText);
                    writer.WriteString("classText", cell.Value.ClassText);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }
            if (package.Schedule is { } schedule)
            {
                writer.WriteStartArray("periodSchedule");
                foreach (var period in schedule.Periods)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("periodNumber", period.PeriodNumber);
                    writer.WriteString("start", period.Start.ToString(DataJson.TimeFormat, CultureInfo.InvariantCulture));
                    writer.WriteString("end", period.End.ToString(DataJson.TimeFormat, CultureInfo.InvariantCulture));
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
            }
            writer.WriteEndObject();
        }
        if (output.Length > MaximumBytes) throw new FormatException("공유 데이터는 UTF-8 기준 4 MiB 이하여야 합니다.");
        return output.ToArray();
    }

    public static TimetableDataPackage Import(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length > MaximumBytes) throw new FormatException("공유 파일은 4 MiB 이하여야 합니다.");
        try
        {
            var content = bytes.AsSpan();
            if (content.StartsWith(Encoding.UTF8.Preamble)) content = content[Encoding.UTF8.Preamble.Length..];
            using var document = DataJson.Parse(StrictUtf8.GetString(content));
            var fields = DataJson.Object(document.RootElement, "share", "shareFileVersion", "timetable", "periodSchedule");
            var version = DataJson.Number(DataJson.Required(fields, "shareFileVersion", "share"), "share.shareFileVersion");
            if (version is not (1 or 2))
                throw new FormatException("지원하지 않는 공유 파일 버전입니다.");
            var timetable = fields.TryGetValue("timetable", out var week) ? ReadTimetable(week, version) : null;
            var schedule = fields.TryGetValue("periodSchedule", out var periods) ? ReadSchedule(periods, version) : null;
            if (timetable is null) return new(null, schedule);
            var count = week.GetArrayLength() / WeeklyTimetable.DayCount;
            if (schedule is null) return new(timetable, null, count);
            if (count != schedule.PeriodCount)
                throw new FormatException("공유 시간표와 일과의 교시 수가 다릅니다.");
            return new(timetable, schedule);
        }
        catch (DecoderFallbackException error) { throw new FormatException("공유 파일은 올바른 UTF-8이어야 합니다.", error); }
        catch (ArgumentException error) { throw new FormatException("공유 데이터의 시간표 또는 일과 시각이 올바르지 않습니다.", error); }
    }

    private static WeeklyTimetable ReadTimetable(JsonElement value, int version)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > WeeklyTimetable.CellCount)
            throw new FormatException($"공유 시간표에는 월~금 {PeriodSchedule.MinPeriods}~{PeriodSchedule.MaxPeriods}교시의 모든 칸이 필요합니다.");
        if (version == 1 && value.GetArrayLength() != VersionOneCells)
            throw new FormatException("버전 1 공유 시간표에는 월~금 1~7교시의 모든 칸이 필요합니다.");
        var cells = new List<TimetableCell>();
        foreach (var entry in value.EnumerateArray())
        {
            var path = $"share.timetable[{cells.Count}]";
            var fields = DataJson.Object(entry, path, "schoolDay", "periodNumber", "subjectText", "classText");
            var dayText = DataJson.Text(DataJson.Required(fields, "schoolDay", path), path + ".schoolDay");
            if (!Enum.GetNames<SchoolDay>().Contains(dayText, StringComparer.Ordinal))
                throw new FormatException($"{path}.schoolDay: 지원하지 않는 요일입니다.");
            var day = Enum.Parse<SchoolDay>(dayText);
            var period = DataJson.Number(DataJson.Required(fields, "periodNumber", path), path + ".periodNumber");
            var subject = DataJson.Text(DataJson.Required(fields, "subjectText", path), path + ".subjectText");
            var classText = DataJson.Text(DataJson.Required(fields, "classText", path), path + ".classText");
            cells.Add(new(day, period, new(subject, classText)));
        }
        return new(cells);
    }

    private static PeriodSchedule ReadSchedule(JsonElement value, int version)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > PeriodSchedule.MaxPeriods)
            throw new FormatException($"공유 일과에는 {PeriodSchedule.MinPeriods}~{PeriodSchedule.MaxPeriods}교시의 시각이 필요합니다.");
        if (version == 1 && value.GetArrayLength() != VersionOnePeriods)
            throw new FormatException("버전 1 공유 일과에는 1~7교시의 시각이 필요합니다.");
        var periods = new List<PeriodDefinition>();
        foreach (var entry in value.EnumerateArray())
        {
            var path = $"share.periodSchedule[{periods.Count}]";
            var fields = DataJson.Object(entry, path, "periodNumber", "start", "end");
            periods.Add(new(
                DataJson.Number(DataJson.Required(fields, "periodNumber", path), path + ".periodNumber"),
                DataJson.NativeTime(DataJson.Required(fields, "start", path), path + ".start"),
                DataJson.NativeTime(DataJson.Required(fields, "end", path), path + ".end")));
        }
        return new(periods);
    }
}
