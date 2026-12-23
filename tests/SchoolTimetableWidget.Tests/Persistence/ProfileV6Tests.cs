using System.Text;
using System.Text.Json.Nodes;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.DisplaySettings;
using SchoolTimetableWidget.Tests.Semesters;

namespace SchoolTimetableWidget.Tests.Persistence;

public class ProfileV6Tests
{
    private static ProfileSnapshot Sample()
    {
        var profile = SemesterTests.Two();
        var semester = profile.ActiveSemester;
        var linked = new DateSpecificOverride(new(2027, 1, 6), null, semester.Schedule, SchoolDay.Friday);
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, 4, new(" 보충\n물리 ", " 2반 "));
        return profile.ReplaceSemester(semester.WithOverrides([.. semester.Overrides, linked]).WithVacations(
        [
            new(Guid.NewGuid(), "겨울방학", new(2026, 12, 31), new(2027, 1, 3), null, null),
            new(Guid.NewGuid(), "보충", new(2027, 1, 4), new(2027, 2, 28), week, 4)
        ]));
    }

    [Fact]
    public void ProfileAndBackupRoundTripAllSemesterDataIncludingLinksAndSupplements()
    {
        var original = Sample();
        var bytes = ProfileJson.Serialize(original);
        var document = JsonNode.Parse(bytes)!;
        Assert.Equal(6, document["schemaVersion"]!.GetValue<int>());
        var semesters = document["profile"]!["semesterSets"]!;
        var vacations = semesters[0]!["vacations"]!;
        Assert.Empty(semesters[1]!["vacations"]!.AsArray());
        Assert.Equal(new[] { "vacationId", "name", "startDate", "endDate", "activePeriodCount", "timetable" },
            vacations[0]!.AsObject().Select(p => p.Key));
        Assert.Null(vacations[0]!["activePeriodCount"]);
        Assert.Null(vacations[0]!["timetable"]);
        Assert.Equal("2026-12-31", (string?)vacations[0]!["startDate"]);
        Assert.Equal("2027-02-28", (string?)vacations[1]!["endDate"]);
        Assert.Equal(WeeklyTimetable.CellCount, vacations[1]!["timetable"]!.AsArray().Count);
        var overrides = semesters[0]!["dateOverrides"]!.AsArray();
        Assert.Equal("Friday", (string?)overrides[^1]!["timetableSourceDay"]);
        Assert.Null(overrides[^1]!["timetable"]);
        var backup = ProfileBackupFile.Export(original);
        var envelope = JsonNode.Parse(backup)!;
        Assert.Equal(1, envelope["backupFileVersion"]!.GetValue<int>());
        Assert.Equal(6, envelope["profileSchemaVersion"]!.GetValue<int>());
        foreach (var loaded in new[] { ProfileJson.Deserialize(bytes), ProfileBackupFile.Import(backup) })
        {
            Assert.Equal(bytes, ProfileJson.Serialize(loaded));
            Assert.Equal(original.ActiveSemester.Vacations[1].VacationId, loaded.ActiveSemester.Vacations[1].VacationId);
            Assert.Equal(4, loaded.ActiveSemester.Vacations[1].ActivePeriodCount);
            Assert.Equal(new TimetableCellValue(" 보충\n물리 ", " 2반 "),
                loaded.ActiveSemester.Vacations[1].Supplementary![SchoolDay.Friday, 4].Value);
            Assert.Equal(SchoolDay.Friday, loaded.Overrides[^1].TimetableSourceDay);
            Assert.NotNull(loaded.Overrides[^1].Schedule);
        }
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void LegacyLoadDoesNotRewriteAndFirstSaveKeepsOneExactCopy(int version)
    {
        using var temp = new TempProfile();
        var bytes = UserPresetPersistenceTests.Fixture(version);
        File.WriteAllBytes(temp.File, bytes);
        var modified = File.GetLastWriteTimeUtc(temp.File);
        using var store = new JsonProfileStore(temp.Directory);
        var session = new ProfileSession(store);
        Assert.Equal(ProfileLoadState.Loaded, session.LoadResult.State);
        Assert.All(session.Current.SemesterSets, semester =>
        {
            Assert.Empty(semester.Vacations);
            Assert.All(semester.Overrides, entry => Assert.Null(entry.TimetableSourceDay));
        });
        if (version == 5)
        {
            var expected = JsonNode.Parse(bytes)!["profile"]!;
            var actual = JsonNode.Parse(ProfileJson.Serialize(session.Current))!["profile"]!;
            var semester = expected["semesterSets"]![0]!;
            semester["vacations"] = new JsonArray();
            foreach (var entry in semester["dateOverrides"]!.AsArray()) entry!["timetableSourceDay"] = null;
            Assert.True(JsonNode.DeepEquals(expected, actual));
        }
        Assert.Equal(bytes, File.ReadAllBytes(temp.File));
        Assert.Equal(modified, File.GetLastWriteTimeUtc(temp.File));
        Assert.Empty(Directory.GetFiles(temp.Directory, "profile-before-*.json"));
        Assert.Null(session.SaveLunch(true));
        Assert.Equal(6, JsonNode.Parse(File.ReadAllBytes(temp.File))!["schemaVersion"]!.GetValue<int>());
        Assert.Null(session.SaveLunch(false));
        var backup = Assert.Single(Directory.GetFiles(temp.Directory, "profile-before-*.json"));
        Assert.StartsWith(version == 5 ? "profile-before-schema6-" : "profile-before-table-", Path.GetFileName(backup));
        Assert.Equal(bytes, File.ReadAllBytes(backup));
    }

    [Theory]
    [InlineData(4)] [InlineData(5)]
    public void LegacyBackupsImportAndExportAsVersionSix(int version)
    {
        var bytes = UserPresetPersistenceTests.Fixture(version);
        var envelope = new JsonObject
        {
            ["backupFileVersion"] = 1, ["profileSchemaVersion"] = version,
            ["profile"] = JsonNode.Parse(bytes)!["profile"]!.DeepClone()
        };
        var restored = ProfileBackupFile.Import(Encoding.UTF8.GetBytes(envelope.ToJsonString()));
        Assert.Equal(ProfileJson.Serialize(ProfileJson.Deserialize(bytes)), ProfileJson.Serialize(restored));
        var exported = JsonNode.Parse(ProfileBackupFile.Export(restored))!;
        Assert.Equal(6, exported["profileSchemaVersion"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("both")] [InlineData("sourceMissing")] [InlineData("numericSource")] [InlineData("lowercase")]
    [InlineData("overlap")] [InlineData("reversed")] [InlineData("extra")] [InlineData("duplicateId")]
    [InlineData("tooMany")] [InlineData("zero")] [InlineData("missingWeek")] [InlineData("missingCount")]
    [InlineData("nullCell")] [InlineData("nullEntry")] [InlineData("incompleteWeek")] [InlineData("missingVacations")]
    [InlineData("missingNullableCount")] [InlineData("missingNullableWeek")]
    [InlineData("v5vacations")] [InlineData("v5source")]
    public void InvalidDataBlocksWritesAndPreservesOriginal(string kind)
    {
        var document = JsonNode.Parse(kind.StartsWith("v5", StringComparison.Ordinal)
            ? UserPresetPersistenceTests.Fixture(5) : ProfileJson.Serialize(Sample()))!;
        var semesters = document["profile"]!["semesterSets"]!;
        var semester = semesters[0]!;
        var overrides = semester["dateOverrides"]!.AsArray();
        var vacations = semester["vacations"];
        switch (kind)
        {
            case "both": overrides[0]!["timetableSourceDay"] = "Friday"; break;
            case "sourceMissing": overrides[0]!.AsObject().Remove("timetableSourceDay"); break;
            case "numericSource": overrides[^1]!["timetableSourceDay"] = "1"; break;
            case "lowercase": overrides[^1]!["timetableSourceDay"] = "friday"; break;
            case "overlap": vacations![1]!["startDate"] = "2027-01-03"; break;
            case "reversed": vacations![0]!["startDate"] = "2027-01-04"; break;
            case "extra": vacations![0]!["unexpected"] = true; break;
            case "duplicateId": vacations![1]!["vacationId"] = vacations[0]!["vacationId"]!.DeepClone(); break;
            case "tooMany": vacations![1]!["activePeriodCount"] = WeeklyTimetable.PeriodCount + 1; break;
            case "zero": vacations![1]!["activePeriodCount"] = 0; break;
            case "missingWeek": vacations![1]!["timetable"] = null; break;
            case "missingCount": vacations![1]!["activePeriodCount"] = null; break;
            case "nullCell": vacations![1]!["timetable"]![0] = null; break;
            case "nullEntry": vacations![0] = null; break;
            case "incompleteWeek": vacations![1]!["timetable"]!.AsArray().RemoveAt(0); break;
            case "missingVacations": semesters[1]!.AsObject().Remove("vacations"); break;
            case "missingNullableCount": vacations![0]!.AsObject().Remove("activePeriodCount"); break;
            case "missingNullableWeek": vacations![0]!.AsObject().Remove("timetable"); break;
            case "v5vacations": semester["vacations"] = new JsonArray(); break;
            case "v5source": overrides[0]!["timetableSourceDay"] = null; break;
        }
        using var temp = new TempProfile();
        var bytes = Encoding.UTF8.GetBytes(document.ToJsonString());
        File.WriteAllBytes(temp.File, bytes);
        using var store = new JsonProfileStore(temp.Directory);
        var session = new ProfileSession(store);
        Assert.Equal(ProfileLoadState.Invalid, session.LoadResult.State);
        Assert.NotNull(session.SaveLunch(true));
        Assert.Equal(bytes, File.ReadAllBytes(temp.File));
        Assert.Empty(Directory.GetFiles(temp.Directory, "profile-before-*.json"));
    }

    [Theory]
    [InlineData(5, "table")] [InlineData(5, "colors")] [InlineData(5, "clock")]
    [InlineData(6, "table")] [InlineData(6, "colors")] [InlineData(6, "clock")] [InlineData(6, null)]
    public void FirstMissingDisplayExtensionDeterminesTheOnlyBackup(int version, string? missing)
    {
        var node = JsonNode.Parse(version == 5 ? UserPresetPersistenceTests.Fixture(5) : ProfileJson.Serialize(Sample()))!;
        if (missing is not null)
            node["profile"]!["displayPresets"]![0]!["settings"]!.AsObject().Remove(missing);
        var bytes = Encoding.UTF8.GetBytes(node.ToJsonString());
        using var temp = new TempProfile();
        File.WriteAllBytes(temp.File, bytes);
        using var store = new JsonProfileStore(temp.Directory);
        var session = new ProfileSession(store);
        Assert.Null(session.SaveLunch(true));
        Assert.Null(session.SaveLunch(false));
        var files = Directory.GetFiles(temp.Directory, "profile-before-*.json");
        if (missing is null) Assert.Empty(files);
        else
        {
            var path = Assert.Single(files);
            Assert.StartsWith($"profile-before-{missing}-", Path.GetFileName(path));
            Assert.Equal(bytes, File.ReadAllBytes(path));
        }
    }

    [Fact]
    public void SavingVacationsReplacesOnlyTheActiveSemesterAndSurvivesRestart()
    {
        using var temp = new TempProfile();
        var original = Sample();
        var second = original.SemesterSets[1];
        var switched = original.WithSemesters(original.SemesterSets, second.SemesterId);
        var day = new DateOnly(2027, 3, 1);
        var vacation = new VacationPeriod(Guid.NewGuid(), "하루", day, day, null, null);
        using (var store = new JsonProfileStore(temp.Directory))
        {
            var session = new ProfileSession(store, switched);
            Assert.Null(session.SaveVacations([vacation]));
            Assert.Same(original.ActiveSemester, session.Current.SemesterSets[0]);
            Assert.Same(vacation, Assert.Single(session.Current.ActiveSemester.Vacations));
        }
        using var restart = new JsonProfileStore(temp.Directory);
        var loaded = restart.Load();
        Assert.Equal(ProfileLoadState.Loaded, loaded.State);
        Assert.Equal(ProfileJson.Serialize(switched.ReplaceSemester(second.WithVacations([vacation]))),
            ProfileJson.Serialize(loaded.Snapshot));
    }

    [Fact]
    public void FailedVacationSavePreservesCommittedProfileAndRetryUsesTheSameBackup()
    {
        using var temp = new TempProfile();
        var bytes = UserPresetPersistenceTests.Fixture(5);
        File.WriteAllBytes(temp.File, bytes);
        var fail = true;
        using var store = new JsonProfileStore(temp.Directory, stage =>
        {
            if (fail && stage == ProfileWriteStage.BeforeRename) throw new IOException("injected");
        });
        var session = new ProfileSession(store);
        var before = session.Current;
        var draft = Sample().ActiveSemester.Vacations;
        Assert.NotNull(session.SaveVacations(draft));
        Assert.Same(before, session.Current);
        Assert.Equal(bytes, File.ReadAllBytes(temp.File));
        fail = false;
        Assert.Null(session.SaveVacations(draft));
        Assert.Equal(draft, session.Current.ActiveSemester.Vacations);
        Assert.Equal(ProfileJson.Serialize(session.Current), File.ReadAllBytes(temp.File));
        Assert.Equal(bytes, File.ReadAllBytes(Assert.Single(Directory.GetFiles(temp.Directory, "profile-before-*.json"))));
    }

    [Fact]
    public void RestoreOverLegacyProfileAlsoSecuresOriginalBytesBeforeReplacement()
    {
        using var temp = new TempProfile();
        var original = UserPresetPersistenceTests.Fixture(5);
        File.WriteAllBytes(temp.File, original);
        using var store = new JsonProfileStore(temp.Directory);
        var session = new ProfileSession(store);
        Assert.Null(session.Restore(Sample(), _ => { }));
        Assert.Equal(original, File.ReadAllBytes(Assert.Single(Directory.GetFiles(temp.Directory, "profile-before-schema6-*.json"))));
    }
}
