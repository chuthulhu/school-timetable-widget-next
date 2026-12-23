using SchoolTimetableWidget.Core.Features.DataInterchange;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Semesters;
using SchoolTimetableWidget.Core.Features.Timetable;

namespace SchoolTimetableWidget.Tests.SchoolDays;

public class VacationResolutionTests
{
    private static readonly DateOnly Wednesday = new(2027, 1, 6);
    private static readonly PeriodSchedule Schedule = new(DefaultPeriodSchedule.Periods);
    private static readonly WeeklyTimetable Base = Week("기본");
    private static readonly WeeklyTimetable Supplement = Week("보충");
    private static readonly VacationPeriod Winter = new(Guid.NewGuid(), " 겨울방학 ",
        new(2026, 12, 31), new(2027, 2, 28), null, null);
    private static readonly VacationPeriod Classes = new(Guid.NewGuid(), "보충",
        Winter.Start, Winter.End, Supplement, 4);

    private static WeeklyTimetable Week(string name) => new(WeeklyTimetable.Empty().Cells.Select(c =>
        new TimetableCell(c.Day, c.PeriodNumber, new($"{name} {c.Day}", $"{c.PeriodNumber}반"))));

    [Theory]
    [InlineData("none", "none", "기본 Wednesday", WeeklyTimetable.PeriodCount, false)]
    [InlineData("none", "empty", "", WeeklyTimetable.PeriodCount, true)]
    [InlineData("none", "classes", "보충 Wednesday", 4, false)]
    [InlineData("link", "none", "기본 Friday", WeeklyTimetable.PeriodCount, false)]
    [InlineData("link", "empty", "기본 Friday", WeeklyTimetable.PeriodCount, false)]
    [InlineData("link", "classes", "보충 Friday", 4, false)]
    [InlineData("direct", "none", "직접", WeeklyTimetable.PeriodCount, false)]
    [InlineData("direct", "empty", "직접", WeeklyTimetable.PeriodCount, false)]
    [InlineData("direct", "classes", "직접", 6, false)]
    public void OnlyRequestedColumnChangesAndScheduleIsIndependent(string form, string range,
        string subject, int count, bool isVacationDay)
    {
        var vacation = range switch { "empty" => Winter, "classes" => Classes, _ => null };
        var direct = DayTimetable.FromBase(WeeklyTimetable.Empty(), SchoolDay.Wednesday)
            .WithCell(1, new("직접", "")).WithCell(6, new("", "2반"));
        var alternate = new PeriodSchedule(Schedule.Periods.Select(p =>
            new PeriodDefinition(p.PeriodNumber, p.Start.AddMinutes(-10), p.End.AddMinutes(-10))));
        foreach (var times in new PeriodSchedule?[] { null, alternate })
        {
            DateSpecificOverride? entry = form switch
            {
                "link" => new(Wednesday, null, times, SchoolDay.Friday),
                "direct" => new(Wednesday, direct, times),
                _ => times is null ? null : new(Wednesday, null, times)
            };
            var result = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, entry, vacation);
            Assert.Same(vacation, result.Vacation);
            Assert.Same(entry, result.DateOverride);
            Assert.Equal(form != "none", entry?.HasTimetable ?? false);
            Assert.Equal(isVacationDay, result.IsVacationDay);
            Assert.Same(times ?? Schedule, result.Schedule);
            Assert.Equal((times ?? Schedule).Periods.Take(count), result.ActivePeriods);
            foreach (var cell in Base.Cells)
            {
                var expected = cell.Day != SchoolDay.Wednesday ? cell.Value :
                    form == "direct" ? direct[cell.PeriodNumber] :
                    new TimetableCellValue(subject, subject == "" ? "" : $"{cell.PeriodNumber}반");
                Assert.Equal(expected, result.Timetable[cell.Day, cell.PeriodNumber].Value);
            }
        }
    }

    [Fact]
    public void ShortDirectDayDoesNotShortenSupplementAndSameDayLinkRestoresBase()
    {
        var day = DayTimetable.FromBase(WeeklyTimetable.Empty(), SchoolDay.Wednesday).WithCell(1, new("수업", ""));
        var result = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, day, null), Classes);
        Assert.Equal(4, result.ActivePeriods.Count);
        var link = new DateSpecificOverride(Wednesday, null, null, SchoolDay.Wednesday);
        var restored = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, link, Winter);
        Assert.False(restored.IsVacationDay);
        Assert.Equal(Base.Cells.Select(c => c.Value), restored.Timetable.Cells.Select(c => c.Value));
        Assert.Throws<ArgumentException>(() => new DateSpecificOverride(Wednesday, day, null, SchoolDay.Friday));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DateSpecificOverride(Wednesday, null, null, (SchoolDay)99));
    }

    [Fact]
    public void LinkTracksWeekEditsAndIgnoresOverridesOnSourceDate()
    {
        var link = new DateSpecificOverride(Wednesday, null, null, SchoolDay.Monday);
        var monday = new DateSpecificOverride(Wednesday.AddDays(-2), DayTimetable.FromBase(Supplement, SchoolDay.Monday), null);
        var semester = new SemesterSet(Guid.NewGuid(), "학기", Base, Schedule, [monday, link]);
        var edited = semester.WithTimetable(Base.WithCellValue(SchoolDay.Monday, 1, new("새 수업", "A")));
        foreach (var item in new[] { semester, edited })
        {
            var resolved = EffectiveDayResolver.Resolve(Wednesday, item.Timetable, item.Schedule,
                item.Overrides.Single(e => e.Date == Wednesday));
            Assert.Equal(item.Timetable[SchoolDay.Monday, 1].Value, resolved.Timetable[SchoolDay.Wednesday, 1].Value);
        }
        var changed = Classes.WithSupplementary(Supplement.WithCellValue(SchoolDay.Monday, 1, new("변경", "B")));
        Assert.Equal(Classes.VacationId, changed.VacationId);
        Assert.Equal(Classes.ActivePeriodCount, changed.ActivePeriodCount);
        Assert.Equal("변경", EffectiveDayResolver.ProjectTimetable(Base, link, changed)[SchoolDay.Wednesday, 1].Value.SubjectText);
    }

    [Fact]
    public void VacationBoundariesAreInclusiveAcrossNewYearAndAdjacentRangesAreSorted()
    {
        var next = new VacationPeriod(Guid.NewGuid(), "하루", Winter.End.AddDays(1), Winter.End.AddDays(1), null, null);
        var semester = new SemesterSet(Guid.NewGuid(), "학기", Base, Schedule, [], [next, Winter]);
        Assert.Equal("겨울방학", Winter.Name);
        Assert.True(Winter.IsEmpty);
        Assert.False(Classes.IsEmpty);
        Assert.Equal(new[] { Winter, next }, semester.Vacations);
        Assert.Null(semester.VacationOn(Winter.Start.AddDays(-1)));
        Assert.Same(Winter, semester.VacationOn(Winter.Start));
        Assert.Same(Winter, semester.VacationOn(Wednesday));
        Assert.Same(Winter, semester.VacationOn(Winter.End));
        Assert.Same(next, semester.VacationOn(next.Start));
        Assert.Null(semester.VacationOn(next.End.AddDays(1)));
        Assert.Throws<ArgumentException>(() => semester.WithVacations([Winter,
            new(Guid.NewGuid(), "겹침", Winter.End, next.End, null, null)]));
        Assert.Throws<ArgumentException>(() => semester.WithVacations([Winter,
            new(Winter.VacationId, "중복", next.Start, next.End, null, null)]));
    }

    [Fact]
    public void DateAloneSelectsTheVacationColumnAndWeekendsHaveNoColumn()
    {
        var projected = EffectiveDayResolver.ProjectTimetable(Winter.Start, Base, null, Winter);
        Assert.Equal(new TimetableCellValue("", ""), projected[SchoolDay.Thursday, 1].Value);
        Assert.Same(Base[SchoolDay.Friday, 1], projected[SchoolDay.Friday, 1]);
        Assert.Same(Base, EffectiveDayResolver.ProjectTimetable(Winter.End, Base, null, Winter));
    }

    [Fact]
    public void VacationRequiresValidIdentityNameDatesAndPairedSupplement()
    {
        var id = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => new VacationPeriod(Guid.Empty, "방학", Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "  ", Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, new string('가', 81), Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "방학", Winter.End, Winter.Start, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "방학", Wednesday, Wednesday, null, 1));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "방학", Wednesday, Wednesday, Base, null));
        foreach (var count in new[] { 0, WeeklyTimetable.PeriodCount + 1 })
            Assert.Throws<ArgumentOutOfRangeException>(() => new VacationPeriod(id, "방학", Wednesday, Wednesday, Base, count));
    }

    [Fact]
    public void SemesterChangesAndImportPreserveVacations()
    {
        var semester = new SemesterSet(Guid.NewGuid(), "학기", Base, Schedule, []);
        Assert.Empty(semester.Vacations);
        var withVacation = semester.WithVacations([Classes]);
        var changed = withVacation.WithName("새 이름").WithTimetable(WeeklyTimetable.Empty())
            .WithSchedule(new(DefaultPeriodSchedule.Periods)).WithOverrides([new(Wednesday, null, Schedule)]);
        Assert.Same(Classes, Assert.Single(changed.Vacations));
        var imported = new TimetableDataPackage(Base, Schedule).ApplyTo(changed, true, true);
        Assert.Same(Classes, Assert.Single(imported.Vacations));
    }
}
