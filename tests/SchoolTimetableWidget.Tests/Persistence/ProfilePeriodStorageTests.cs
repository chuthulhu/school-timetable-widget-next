using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.DisplaySettings;

namespace SchoolTimetableWidget.Tests.Persistence;

public class ProfilePeriodStorageTests
{
    internal static PeriodSchedule Schedule(int count) => new(Enumerable.Range(1, count).Select(p =>
        new PeriodDefinition(p, new TimeOnly(7 + p, 0), new TimeOnly(7 + p, 45))));

    [Theory]
    [InlineData(7, 7)] [InlineData(8, 8)] [InlineData(10, 10)] [InlineData(7, 10)] [InlineData(10, 7)]
    public void RoundTripUsesSemesterCountOrLastFilledRowForEveryTimetable(int visible, int last)
    {
        var profile = ProfileSnapshot.Defaults();
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, last, new(" hidden\n ", "class"));
        var date = new DateOnly(2027, 1, 4);
        var vacation = new VacationPeriod(Guid.NewGuid(), "Vacation", date, date.AddDays(4), week,
            [new(date, last, new("Lesson", ""))], Schedule(8));
        profile = profile.ReplaceSemester(profile.ActiveSemester.WithSchedule(Schedule(visible)).WithTimetable(week)
            .WithOverrides([new(date, DayTimetable.FromBase(week, SchoolDay.Friday), Schedule(10))])
            .WithVacations([vacation]));
        var bytes = ProfileJson.Serialize(profile);
        var semester = JsonNode.Parse(bytes)!["profile"]!["semesterSets"]![0]!;
        Assert.Equal(visible, semester["periodSchedule"]!.AsArray().Count);
        var storedRows = Math.Max(visible, last);
        Assert.Equal(storedRows * 5, semester["timetable"]!.AsArray().Count);
        Assert.Equal(storedRows, semester["dateOverrides"]![0]!["timetable"]!.AsArray().Count);
        Assert.Equal(storedRows * 5, semester["vacations"]![0]!["timetable"]!.AsArray().Count);
        Assert.Equal(8, semester["vacations"]![0]!["periodSchedule"]!.AsArray().Count);
        var restored = ProfileJson.Deserialize(bytes);
        Assert.Equal(bytes, ProfileJson.Serialize(restored));
        Assert.Equal(50, restored.Timetable.Cells.Count);
        Assert.Equal(10, restored.Overrides[0].Timetable!.Values.Count);
        Assert.Equal(new TimetableCellValue(" hidden\n ", "class"), restored.Timetable[SchoolDay.Friday, last].Value);
        Assert.Equal(bytes, ProfileJson.Serialize(ProfileBackupFile.Import(ProfileBackupFile.Export(profile))));
    }

    [Fact]
    public void EachTableUsesItsOwnLastFilledPeriodAndIgnoresLocalScheduleLength()
    {
        var date = new DateOnly(2027, 1, 4);
        var profile = ProfileSnapshot.Defaults();
        var day = DayTimetable.FromBase(profile.Timetable, SchoolDay.Monday).WithCell(9, new("", " "));
        var week = profile.Timetable.WithCellValue(SchoolDay.Friday, 10, new("Art", ""));
        profile = profile.ReplaceSemester(profile.ActiveSemester.WithSchedule(Schedule(8))
            .WithOverrides([new(date, day, Schedule(10))])
            .WithVacations([new(Guid.NewGuid(), "Break", date, date, week, null, Schedule(7)),
                new(Guid.NewGuid(), "Empty", date.AddDays(1), date.AddDays(1), null, null, Schedule(9))]));

        var bytes = ProfileJson.Serialize(profile);
        var semester = JsonNode.Parse(bytes)!["profile"]!["semesterSets"]![0]!;
        Assert.Equal(40, semester["timetable"]!.AsArray().Count);
        Assert.Equal(9, semester["dateOverrides"]![0]!["timetable"]!.AsArray().Count);
        Assert.Equal(50, semester["vacations"]![0]!["timetable"]!.AsArray().Count);
        Assert.Null(semester["vacations"]![1]!["timetable"]);
        Assert.Equal(9, semester["vacations"]![1]!["periodSchedule"]!.AsArray().Count);
        Assert.Equal(bytes, ProfileJson.Serialize(ProfileJson.Deserialize(bytes)));
    }

    [Theory]
    [InlineData("weekShort")] [InlineData("weekLong")] [InlineData("dayShort")]
    [InlineData("scheduleShort")] [InlineData("scheduleLong")] [InlineData("vacationScheduleMissing")]
    [InlineData("vacationScheduleShort")] [InlineData("vacationScheduleLong")]
    public void InvalidVersionSixCountsOrMissingVacationScheduleReject(string defect)
    {
        var date = new DateOnly(2027, 1, 4);
        var profile = ProfileSnapshot.Defaults();
        profile = profile.ReplaceSemester(profile.ActiveSemester.WithOverrides(
            [new(date, DayTimetable.FromBase(profile.Timetable, SchoolDay.Monday), null)])
            .WithVacations([new(Guid.NewGuid(), "Vacation", date, date, null, null)]));
        var document = JsonNode.Parse(ProfileJson.Serialize(profile))!;
        var semester = document["profile"]!["semesterSets"]![0]!;
        switch (defect)
        {
            case "weekShort": semester["timetable"]!.AsArray().RemoveAt(0); break;
            case "weekLong":
                var extra = semester["timetable"]![0]!.DeepClone();
                extra["periodNumber"] = 8;
                semester["timetable"]!.AsArray().Add(extra);
                break;
            case "dayShort": semester["dateOverrides"]![0]!["timetable"]!.AsArray().RemoveAt(6); break;
            case "scheduleShort": semester["periodSchedule"]!.AsArray().RemoveAt(6); break;
            case "scheduleLong":
            case "vacationScheduleLong":
                var longSchedule = semester["periodSchedule"]!.DeepClone().AsArray();
                for (var p = 8; p <= 11; p++)
                    longSchedule.Add(new JsonObject { ["periodNumber"] = p, ["start"] = $"{9 + p:00}:00:00.0000000", ["end"] = $"{9 + p:00}:45:00.0000000" });
                if (defect == "scheduleLong") semester["periodSchedule"] = longSchedule;
                else semester["vacations"]![0]!["periodSchedule"] = longSchedule;
                break;
            case "vacationScheduleShort":
                var shortSchedule = semester["periodSchedule"]!.DeepClone().AsArray();
                shortSchedule.RemoveAt(6);
                semester["vacations"]![0]!["periodSchedule"] = shortSchedule;
                break;
            case "vacationScheduleMissing": semester["vacations"]![0]!.AsObject().Remove("periodSchedule"); break;
        }
        var bytes = Encoding.UTF8.GetBytes(document.ToJsonString());
        if (defect == "vacationScheduleMissing")
            Assert.Throws<JsonException>(() => ProfileJson.Deserialize(bytes));
        else
            Assert.ThrowsAny<ArgumentException>(() => ProfileJson.Deserialize(bytes));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void OlderVersionsStillRejectAnEighthCompleteRow(int version)
    {
        var document = JsonNode.Parse(UserPresetPersistenceTests.Fixture(version))!;
        var profile = document["profile"]!;
        var owner = version == 5 ? profile["semesterSets"]![0]! : profile;
        var cells = owner["timetable"]!.AsArray();
        foreach (var cell in cells.Take(5).ToArray())
        {
            var extra = cell!.DeepClone();
            extra["periodNumber"] = 8;
            cells.Add(extra);
        }
        Assert.Throws<JsonException>(() => ProfileJson.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString())));
    }

    [Theory]
    [InlineData(1, false)] [InlineData(2, false)] [InlineData(3, false)] [InlineData(4, false)] [InlineData(5, false)]
    [InlineData(1, true)] [InlineData(2, true)] [InlineData(3, true)] [InlineData(4, true)] [InlineData(5, true)]
    public void OlderVersionsRejectAnEighthScheduleOrDirectDayRow(int version, bool directDay)
    {
        var document = JsonNode.Parse(UserPresetPersistenceTests.Fixture(version))!;
        var profile = document["profile"]!;
        var owner = version == 5 ? profile["semesterSets"]![0]! : profile;
        var rows = directDay ? owner["dateOverrides"]![0]!["timetable"]!.AsArray() : owner["periodSchedule"]!.AsArray();
        var extra = rows[^1]!.DeepClone();
        extra["periodNumber"] = 8;
        if (!directDay)
        {
            extra["start"] = "17:00:00.0000000";
            extra["end"] = "17:45:00.0000000";
        }
        rows.Add(extra);
        Assert.Throws<JsonException>(() => ProfileJson.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString())));
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void OlderVersionsRejectAnEighthDateSchedulePeriod(int version)
    {
        var document = JsonNode.Parse(UserPresetPersistenceTests.Fixture(version))!;
        var profile = document["profile"]!;
        var owner = version == 5 ? profile["semesterSets"]![0]! : profile;
        var schedule = owner["periodSchedule"]!.DeepClone().AsArray();
        schedule.Add(new JsonObject { ["periodNumber"] = 8, ["start"] = "17:00:00.0000000", ["end"] = "17:45:00.0000000" });
        owner["dateOverrides"]![0]!["periodSchedule"] = schedule;
        Assert.Throws<JsonException>(() => ProfileJson.Deserialize(Encoding.UTF8.GetBytes(document.ToJsonString())));
    }
}
