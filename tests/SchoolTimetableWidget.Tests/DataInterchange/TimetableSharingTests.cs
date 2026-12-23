using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SchoolTimetableWidget.Core.Features.DataInterchange;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Semesters;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Tests.DataInterchange;

public class TimetableSharingTests
{
    [Theory]
    [InlineData(7, false)] [InlineData(9, false)] [InlineData(9, true)]
    public void VersionOneApplyPreservesAllHigherRowsIncludingHiddenRows(int visible, bool useSchedule)
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 8, new("eight", ""))
            .WithCellValue(SchoolDay.Friday, 10, new("", "ten"));
        var schedule = SchoolDays.VariablePeriodTests.Schedule(visible);
        var target = new SemesterSet(Guid.NewGuid(), "학기", week, schedule, []);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new
        {
            shareFileVersion = 1,
            timetable = Week().Cells.Take(35).Select(c => new
            {
                schoolDay = c.Day.ToString(), periodNumber = c.PeriodNumber,
                subjectText = c.Value.SubjectText, classText = c.Value.ClassText
            }),
            periodSchedule = Schedule().Periods.Select(p => new
            {
                periodNumber = p.PeriodNumber,
                start = p.Start.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture),
                end = p.End.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture)
            })
        });
        var package = TimetableShareFile.Import(bytes);
        Assert.Equal(7, package.PeriodCount);
        Assert.Equal(Week().Cells.Select(c => c.Value), package.Timetable!.Cells.Select(c => c.Value));
        Assert.Equal(Schedule().Periods.Select(p => (p.Start, p.End)), package.Schedule!.Periods.Select(p => (p.Start, p.End)));
        var next = package.ApplyTo(target, true, useSchedule);
        Assert.Equal(package.Timetable!.Cells.Take(35).Select(c => c.Value), next.Timetable.Cells.Take(35).Select(c => c.Value));
        Assert.Equal(week.Cells.Skip(35).Select(c => c.Value), next.Timetable.Cells.Skip(35).Select(c => c.Value));
        if (useSchedule)
        {
            Assert.Same(package.Schedule, next.Schedule);
            Assert.Equal(7, next.Schedule.PeriodCount);
        }
        else Assert.Same(schedule, next.Schedule);
    }

    [Fact]
    public void ShorterScheduleReplacesAllTimesEvenWhenItsEndWouldOverlapTheOldEighthPeriod()
    {
        var target = new SemesterSet(Guid.NewGuid(), "학기", Week(), SchoolDays.VariablePeriodTests.Schedule(10), []);
        var package = new TimetableDataPackage(null, Schedule());
        var changed = package.ApplyTo(target, false, true);
        Assert.Same(target.Timetable, changed.Timetable);
        Assert.Same(package.Schedule, changed.Schedule);
        var late = new PeriodSchedule(DefaultPeriodSchedule.Periods.Take(6).Append(new(7, new(16, 30), new(17, 20))));
        var combined = new TimetableDataPackage(Week("새 수업"), late).ApplyTo(target, true, true);
        Assert.Same(late, combined.Schedule);
        Assert.Equal(7, combined.Schedule.PeriodCount);
        Assert.Equal("새 수업", combined.Timetable[SchoolDay.Monday, 1].Value.SubjectText);
    }

    [Fact]
    public void VersionTwoExportIncludesAllTenVisibleRowsAndTimes()
    {
        var week = Week().WithCellValue(SchoolDay.Friday, 10, new("hidden", ""));
        var schedule = new PeriodSchedule(Enumerable.Range(1, 10).Select(p =>
            new PeriodDefinition(p, new TimeOnly(7 + p, 0), new TimeOnly(7 + p, 45))));
        var node = JsonNode.Parse(TimetableShareFile.Export(new(week, schedule)))!;
        Assert.Equal(2, (int)node["shareFileVersion"]!);
        Assert.Equal(50, node["timetable"]!.AsArray().Count);
        Assert.Equal("hidden", (string?)node["timetable"]![49]!["subjectText"]);
        Assert.Equal(10, node["periodSchedule"]!.AsArray().Count);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void VersionOneStillRejectsAnEighthCompleteRowOrSchedule(bool schedule)
    {
        var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), Schedule())))!;
        node["shareFileVersion"] = 1;
        var rows = node[schedule ? "periodSchedule" : "timetable"]!.AsArray();
        foreach (var row in rows.Take(schedule ? 1 : 5).ToArray())
        {
            var extra = row!.DeepClone();
            extra["periodNumber"] = 8;
            if (schedule)
            {
                extra["start"] = "17:00:00.0000000";
                extra["end"] = "17:45:00.0000000";
            }
            rows.Add(extra);
        }
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(node.ToJsonString())));
        node.AsObject().Remove(schedule ? "timetable" : "periodSchedule");
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(node.ToJsonString())));
    }

    internal static WeeklyTimetable Week(string subject = " 물리\r\n😀 e\u0301 ", string classText = "3-2") =>
        new(WeeklyTimetable.Empty().Cells.Take(35).Select(c => new TimetableCell(c.Day, c.PeriodNumber, new(subject, classText))));
    internal static PeriodSchedule Schedule() => new(DefaultPeriodSchedule.Periods.Select(p =>
        new PeriodDefinition(p.PeriodNumber, p.Start.Add(TimeSpan.FromTicks(123)), p.End.Add(TimeSpan.FromTicks(456)))));

    [Theory]
    [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public void SelectedComponentsRoundTripExactlyIncludingWhitespaceUnicodeAndSubsecondTicks(bool timetable, bool schedule)
    {
        var original = new TimetableDataPackage(timetable ? Week() : null, schedule ? Schedule() : null);
        var bytes = TimetableShareFile.Export(original);
        var copy = TimetableShareFile.Import(bytes);
        Assert.Equal(timetable, copy.Timetable is not null);
        Assert.Equal(schedule, copy.Schedule is not null);
        if (timetable) Assert.Equal(original.Timetable!.Cells.Select(c => c.Value), copy.Timetable!.Cells.Select(c => c.Value));
        if (schedule) Assert.Equal(original.Schedule!.Periods.Select(p => (p.Start, p.End)), copy.Schedule!.Periods.Select(p => (p.Start, p.End)));
        Assert.Equal(bytes, TimetableShareFile.Export(copy));
        Assert.False(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.Equal(2, (int)JsonNode.Parse(bytes)!["shareFileVersion"]!);
    }

    [Theory]
    [InlineData(7)] [InlineData(8)] [InlineData(9)] [InlineData(10)]
    public void VersionTwoRoundTripPreservesOnlyVisibleRowsEvenWithHiddenInvalidUnicode(int visible)
    {
        var week = Week().WithCellValue(SchoolDay.Friday, visible, new("마지막", "  반\n"));
        if (visible < 10) week = week.WithCellValue(SchoolDay.Friday, 10, new(new string((char)0xd800, 1), ""));
        var schedule = SchoolDays.VariablePeriodTests.Schedule(visible);
        var bytes = TimetableShareFile.Export(new(week, schedule));
        var copy = TimetableShareFile.Import(bytes);
        Assert.Equal(visible * 5, JsonNode.Parse(bytes)!["timetable"]!.AsArray().Count);
        Assert.Equal(schedule.Periods.Select(p => (p.Start, p.End)), copy.Schedule!.Periods.Select(p => (p.Start, p.End)));
        Assert.Equal(week.Cells.Take(visible * 5).Select(c => c.Value), copy.Timetable!.Cells.Take(visible * 5).Select(c => c.Value));
        Assert.All(copy.Timetable.Cells.Skip(visible * 5), cell => Assert.True(cell.Value.IsBlank));
        Assert.Equal(bytes, TimetableShareFile.Export(copy));
    }

    [Theory]
    [InlineData(8, 10, false)] [InlineData(10, 8, false)] [InlineData(10, 8, true)] [InlineData(8, 10, true)]
    public void TimetableUsesTheResultingScheduleAndPreservesAllLaterCells(int source, int targetCount, bool times)
    {
        var target = new SemesterSet(Guid.NewGuid(), "학기", new(WeeklyTimetable.Empty().Cells.Select(c =>
            new TimetableCell(c.Day, c.PeriodNumber, new("기존", "")))), SchoolDays.VariablePeriodTests.Schedule(targetCount), []);
        var week = Week().WithCellValue(SchoolDay.Friday, source, new("새 수업", ""));
        var package = TimetableShareFile.Import(TimetableShareFile.Export(new(week, SchoolDays.VariablePeriodTests.Schedule(source))));
        var next = package.ApplyTo(target, true, times);
        Assert.Same(times ? package.Schedule : target.Schedule, next.Schedule);
        var applied = Math.Min(source, next.Schedule.PeriodCount);
        Assert.Equal(week.Cells.Take(applied * 5).Select(c => c.Value), next.Timetable.Cells.Take(applied * 5).Select(c => c.Value));
        Assert.All(next.Timetable.Cells.Skip(applied * 5), c => Assert.Equal("기존", c.Value.SubjectText));
    }

    [Theory]
    [InlineData(7)] [InlineData(8)] [InlineData(10)]
    public void TimetableOnlyExportUsesTheSemesterCountRegardlessOfTheLastFilledRow(int count)
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, 10, new("금요일", ""));
        var bytes = TimetableShareFile.Export(new(week, null, count));
        var node = JsonNode.Parse(bytes)!;
        Assert.Equal(2, (int)node["shareFileVersion"]!);
        Assert.Equal(count * 5, node["timetable"]!.AsArray().Count);
        Assert.Null(node["periodSchedule"]);
        var copy = TimetableShareFile.Import(bytes);
        Assert.Equal(count, copy.PeriodCount);
        Assert.Equal(count == 10 ? "금요일" : "", copy.Timetable![SchoolDay.Friday, 10].Value.SubjectText);
    }

    [Fact]
    public void InvalidPackageSizesCannotBeExported()
    {
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(Week(), null, 6));
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(Week(), null, 11));
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(Week(), Schedule(), 8));
    }

    [Theory]
    [InlineData(8)] [InlineData(10)]
    public void TimetableOnlyRoundTripsBlankLastRowWithoutReplacingLaterLessons(int count)
    {
        var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), SchoolDays.VariablePeriodTests.Schedule(count))))!;
        node.AsObject().Remove("periodSchedule");
        var bytes = Encoding.UTF8.GetBytes(node.ToJsonString());
        var package = TimetableShareFile.Import(bytes);
        Assert.Null(package.Schedule);
        var exported = JsonNode.Parse(TimetableShareFile.Export(package))!;
        Assert.Equal(count * 5, exported["timetable"]!.AsArray().Count);
        Assert.Null(exported["periodSchedule"]);
        var week = Week().WithCellValue(SchoolDay.Monday, 8, new("지울 수업", ""))
            .WithCellValue(SchoolDay.Friday, 10, new("기존", ""));
        var target = new SemesterSet(Guid.NewGuid(), "학기", week, SchoolDays.VariablePeriodTests.Schedule(10), []);
        var next = package.ApplyTo(target, true, false);
        Assert.Same(target.Schedule, next.Schedule);
        Assert.True(next.Timetable[SchoolDay.Monday, 8].Value.IsBlank);
        Assert.Equal(count == 10 ? "" : "기존", next.Timetable[SchoolDay.Friday, 10].Value.SubjectText);
    }

    [Theory]
    [InlineData(true, 6)] [InlineData(false, 6)] [InlineData(true, 11)] [InlineData(false, 11)]
    public void VersionTwoRejectsOutOfRangeSingleComponent(bool times, int count)
    {
        var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), SchoolDays.VariablePeriodTests.Schedule(10))))!;
        node.AsObject().Remove(times ? "timetable" : "periodSchedule");
        var rows = node[times ? "periodSchedule" : "timetable"]!.AsArray();
        var width = times ? 1 : 5;
        while (rows.Count > count * width) rows.RemoveAt(rows.Count - 1);
        if (count == 11)
        {
            foreach (var first in rows.Take(width).ToArray())
            {
                var row = first!.DeepClone();
                row["periodNumber"] = 11;
                if (times)
                {
                    row["start"] = "20:00:00.0000000";
                    row["end"] = "20:45:00.0000000";
                }
                rows.Add(row);
            }
        }
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(node.ToJsonString())));
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void VersionTwoRejectsDifferentCountsEvenWhenEachComponentIsComplete(bool shorterWeek)
    {
        var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), SchoolDays.VariablePeriodTests.Schedule(9))))!;
        var rows = node[shorterWeek ? "timetable" : "periodSchedule"]!.AsArray();
        for (var i = 0; i < (shorterWeek ? 5 : 1); i++) rows.RemoveAt(rows.Count - 1);
        var error = Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(node.ToJsonString())));
        Assert.Contains("교시 수가 다릅니다", error.Message);
    }

    [Fact]
    public void UnsupportedVersionIsRejectedEvenWhenTheDataIsValid()
    {
        var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), Schedule())))!;
        node["shareFileVersion"] = 3;
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(node.ToJsonString())));
    }

    [Theory]
    [InlineData(true, false)] [InlineData(false, true)] [InlineData(true, true)]
    public void SelectionReplacesOnlyBaseComponentsAndRetainsIdentityAndDateOverrides(bool timetable, bool schedule)
    {
        var oldWeek = Week("原본", "1-1");
        var oldSchedule = new PeriodSchedule(DefaultPeriodSchedule.Periods);
        var date = new DateOnly(2026, 9, 7);
        var dateOverride = new DateSpecificOverride(date, DayTimetable.FromBase(oldWeek, SchoolDay.Monday), oldSchedule);
        var target = new SemesterSet(Guid.NewGuid(), "2026 2학기", oldWeek, oldSchedule, [dateOverride]);
        var package = new TimetableDataPackage(Week(), Schedule());
        var next = package.ApplyTo(target, timetable, schedule);
        Assert.Equal(target.SemesterId, next.SemesterId);
        Assert.Equal(target.DisplayName, next.DisplayName);
        Assert.Same(dateOverride, Assert.Single(next.Overrides));
        Assert.Same(timetable ? package.Timetable : oldWeek, next.Timetable);
        Assert.Same(schedule ? package.Schedule : oldSchedule, next.Schedule);
        Assert.Same(oldWeek, target.Timetable);
        Assert.Same(oldSchedule, target.Schedule);
    }

    [Fact]
    public void MissingOrEmptySelectionIsRejected()
    {
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(null, null));
        var target = new SemesterSet(Guid.NewGuid(), "학기", Week(), Schedule(), []);
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(Week(), null).ApplyTo(target, false, false));
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(Week(), null).ApplyTo(target, false, true));
        Assert.Throws<ArgumentException>(() => new TimetableDataPackage(null, Schedule()).ApplyTo(target, true, false));
    }

    [Theory]
    [InlineData("ko-KR")] [InlineData("ar-SA")] [InlineData("en-US")]
    public void SerializedTimesAndNumbersAreInvariant(string culture)
    {
        var prior = CultureInfo.CurrentCulture;
        var package = new TimetableDataPackage(Week(), Schedule());
        var baseline = TimetableShareFile.Export(package);
        try
        {
            CultureInfo.CurrentCulture = new(culture);
            Assert.Equal(baseline, TimetableShareFile.Export(package));
            Assert.Equal(baseline, TimetableShareFile.Export(TimetableShareFile.Import(baseline)));
        }
        finally { CultureInfo.CurrentCulture = prior; }
    }

    [Theory]
    [InlineData("null")] [InlineData("[]")] [InlineData("{}")]
    [InlineData("{\"shareFileVersion\":1}")]
    [InlineData("{\"shareFileVersion\":2,\"timetable\":[]}")]
    [InlineData("{\"shareFileVersion\":\"1\",\"timetable\":[]}")]
    [InlineData("{\"shareFileVersion\":1,\"shareFileVersion\":1,\"timetable\":[]}")]
    [InlineData("{\"shareFileVersion\":1,\"timetable\":null}")]
    [InlineData("{\"shareFileVersion\":1,\"timetable\":[]}")]
    [InlineData("{\"shareFileVersion\":1,\"periodSchedule\":[]}")]
    [InlineData("{\"shareFileVersion\":1,\"timetable\":{},\"extra\":true}")]
    [InlineData("{\"월\":{\"1\":\"국어\"}}")]
    [InlineData("{\"schemaVersion\":5,\"profile\":{}}")]
    public void InvalidEnvelopeIsNotMistakenForOtherFormats(string json) =>
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(json)));

    public static IEnumerable<object[]> InvalidComponents()
    {
        (string Name, Action<JsonNode> Mutate)[] cases =
        [
            ("missing cell", p => p["timetable"]!.AsArray().RemoveAt(0)),
            ("duplicate cell", p => p["timetable"]![1] = p["timetable"]![0]!.DeepClone()),
            ("numeric weekday", p => p["timetable"]![0]!["schoolDay"] = "0"),
            ("unknown weekday", p => p["timetable"]![0]!["schoolDay"] = "Saturday"),
            ("wrong weekday type", p => p["timetable"]![0]!["schoolDay"] = 0),
            ("wrong period", p => p["timetable"]![0]!["periodNumber"] = 8),
            ("null text", p => p["timetable"]![0]!["subjectText"] = null),
            ("missing class", p => p["timetable"]![0]!.AsObject().Remove("classText")),
            ("extra cell field", p => p["timetable"]![0]!["span"] = 2),
            ("null cell", p => p["timetable"]![0] = null),
            ("schedule reversed", p => p["periodSchedule"]![0]!["start"] = "10:00:00.0000000"),
            ("schedule overlaps", p => p["periodSchedule"]![0]!["end"] = "10:30:00.0000000"),
            ("schedule partial", p => p["periodSchedule"]!.AsArray().RemoveAt(0)),
            ("schedule unordered", p => p["periodSchedule"]![0]!["periodNumber"] = 2),
            ("schedule time format", p => p["periodSchedule"]![0]!["start"] = "9:00"),
            ("schedule missing end", p => p["periodSchedule"]![0]!.AsObject().Remove("end")),
            ("null schedule", p => p["periodSchedule"] = null),
            ("schedule extra field", p => p["periodSchedule"]![0]!["label"] = "새 이름")
        ];
        foreach (var (name, mutate) in cases)
        {
            var node = JsonNode.Parse(TimetableShareFile.Export(new(Week(), Schedule())))!;
            mutate(node);
            foreach (var version in new[] { 1, 2 })
            {
                node["shareFileVersion"] = version;
                yield return [$"v{version} {name}", Encoding.UTF8.GetBytes(node.ToJsonString())];
            }
        }
    }

    [Theory]
    [MemberData(nameof(InvalidComponents))]
    public void EitherInvalidComponentRejectsTheCompleteFile(string name, byte[] bytes)
    {
        Assert.NotEmpty(name);
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(bytes));
    }

    [Theory]
    [InlineData("\"subjectText\":\"x\",\"subjectText\":\"x\"")]
    [InlineData("\"periodNumber\":1,\"periodNumber\":1")]
    public void DuplicateCellFieldsAreRejectedEvenWhenIdentical(string duplicate)
    {
        var json = Encoding.UTF8.GetString(TimetableShareFile.Export(new(Week("x"), null)));
        var original = duplicate.StartsWith("\"subjectText") ? "\"subjectText\":\"x\"" : "\"periodNumber\":1";
        var invalid = json.Replace(original, duplicate);
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(invalid)));
        var versionOne = invalid.Replace("\"shareFileVersion\":2", "\"shareFileVersion\":1");
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(Encoding.UTF8.GetBytes(versionOne)));
    }

    [Fact]
    public void InvalidUtf8AndOversizedInputAreRejectedAndBomIsAccepted()
    {
        var bytes = TimetableShareFile.Export(new(Week(), null));
        var withBom = Encoding.UTF8.Preamble.ToArray().Concat(bytes).ToArray();
        Assert.Equal(bytes, TimetableShareFile.Export(TimetableShareFile.Import(withBom)));
        Assert.Throws<FormatException>(() => TimetableShareFile.Import([0x7B, 0x22, 0xFF, 0x22, 0x7D]));
        Assert.Throws<FormatException>(() => TimetableShareFile.Import(new byte[4 * 1024 * 1024 + 1]));
    }

    [Fact]
    public void ExportCannotCreateAFileThatImportRejectsForSize() =>
        Assert.Throws<FormatException>(() => TimetableShareFile.Export(new(Week(new string('x', 130_000)), null)));

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ExportRejectsInvalidUnicodeInsteadOfSilentlyChangingOriginalText(bool subjectField)
    {
        // Construct at runtime: attribute metadata/test discovery can normalize invalid UTF-16.
        var invalid = new string((char)(subjectField ? 0xd800 : 0xdfff), 1);
        Assert.Throws<FormatException>(() => TimetableShareFile.Export(new(
            Week(subjectField ? invalid : "subject", subjectField ? "class" : invalid), null)));
    }
}
