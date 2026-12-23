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
        Winter.Start, Winter.End, Supplement);

    private static WeeklyTimetable Week(string name) => new(WeeklyTimetable.Empty().Cells.Select(c =>
        new TimetableCell(c.Day, c.PeriodNumber, new($"{name} {c.Day}", $"{c.PeriodNumber}반"))));

    [Theory]
    [InlineData("none", "none", "기본 Wednesday", PeriodSchedule.MinPeriods, false)]
    [InlineData("none", "empty", "", 0, true)]
    [InlineData("none", "classes", "보충 Wednesday", PeriodSchedule.MinPeriods, false)]
    [InlineData("link", "none", "기본 Friday", PeriodSchedule.MinPeriods, false)]
    [InlineData("link", "empty", "기본 Friday", PeriodSchedule.MinPeriods, false)]
    [InlineData("link", "classes", "보충 Friday", PeriodSchedule.MinPeriods, false)]
    [InlineData("direct", "none", "직접", PeriodSchedule.MinPeriods, false)]
    [InlineData("direct", "empty", "직접", 2, false)]
    [InlineData("direct", "classes", "직접", 2, false)]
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
            var periods = (times ?? Schedule).Periods;
            Assert.Equal(count, result.ActivePeriods.Count);
            Assert.Equal(form == "direct" && vacation is not null
                ? periods.Where(p => p.PeriodNumber is 1 or 6) : periods.Take(count), result.ActivePeriods);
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
    public void VacationTimesDoNotCreateClassesInAnEmptyWeek()
    {
        var vacation = Winter.WithSchedule(VariablePeriodTests.Schedule(9));
        var result = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, null, vacation);
        Assert.Same(vacation.Schedule, result.Schedule);
        Assert.Empty(result.ActivePeriods);
        Assert.True(result.IsVacationDay);
    }

    [Theory]
    [InlineData(false, false, 9)]
    [InlineData(true, false, 8)]
    [InlineData(false, true, 7)]
    [InlineData(true, true, 7)]
    public void DateThenVacationThenSemesterSuppliesAllTimesForEveryClassSource(
        bool vacationTimes, bool dateTimes, int firstHour)
    {
        var times = vacationTimes ? Shift(-1) : null;
        var specific = dateTimes ? Shift(-2) : null;
        var empty = Winter.WithSchedule(times);
        var direct = DayTimetable.FromBase(Base, SchoolDay.Wednesday);
        var days = new[]
        {
            EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, direct, specific), empty),
            EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, null, specific, SchoolDay.Friday), empty),
            EffectiveDayResolver.Resolve(Wednesday, Base, Schedule,
                specific is null ? null : new(Wednesday, null, specific), Classes.WithSchedule(times))
        };
        foreach (var day in days)
        {
            Assert.Equal(new TimeOnly(firstHour, 0), day.ActivePeriods[0].Start);
            Assert.Same(specific ?? times ?? Schedule, day.Schedule);
            Assert.Equal(day.Schedule.Periods, day.ActivePeriods);
        }

        static PeriodSchedule Shift(int hours) => new(Schedule.Periods.Select(p =>
            new PeriodDefinition(p.PeriodNumber, p.Start.AddHours(hours), p.End.AddHours(hours))));
    }

    [Fact]
    public void ShortDirectDayUsesOnlyItsOwnCellsAndSameDayLinkRestoresBase()
    {
        var day = DayTimetable.FromBase(WeeklyTimetable.Empty(), SchoolDay.Wednesday).WithCell(1, new("수업", ""));
        var result = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, day, null), Classes);
        Assert.Same(Schedule.Periods[0], Assert.Single(result.ActivePeriods));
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
        var dated = Classes.WithLessons([new(Wednesday, 1, new("날짜", ""))]);
        var changed = dated.WithSupplementary(Supplement.WithCellValue(SchoolDay.Monday, 1, new("변경", "B")));
        Assert.Equal(Classes.VacationId, changed.VacationId);
        Assert.Same(Assert.Single(dated.Lessons), Assert.Single(changed.Lessons));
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
        var weekend = EffectiveDayResolver.Resolve(Winter.End, Base, Schedule, null, Winter);
        Assert.False(weekend.IsVacationDay);
        Assert.Equal(Schedule.Periods, weekend.ActivePeriods);
    }

    [Fact]
    public void BlankDirectAndLinkedDaysAreVacationOnlyInsideTheRange()
    {
        var blank = WeeklyTimetable.Empty();
        var emptyDay = DayTimetable.FromBase(blank, SchoolDay.Wednesday);
        foreach (var entry in new DateSpecificOverride[]
        {
            new(Wednesday, emptyDay, null), new(Wednesday, null, null, SchoolDay.Monday)
        })
        {
            var ordinary = EffectiveDayResolver.Resolve(Wednesday, blank, Schedule, entry);
            Assert.False(ordinary.IsVacationDay);
            Assert.Equal(Schedule.Periods, ordinary.ActivePeriods);
            foreach (var vacation in new[] { Winter, Classes.WithSupplementary(blank) })
            {
                var resolved = EffectiveDayResolver.Resolve(Wednesday, blank, Schedule, entry, vacation);
                Assert.True(resolved.IsVacationDay);
                Assert.Empty(resolved.ActivePeriods);
            }
        }
    }

    [Fact]
    public void VacationRequiresValidIdentityNameDatesAndLessonsWithAWeek()
    {
        var id = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => new VacationPeriod(Guid.Empty, "방학", Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "  ", Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, new string('가', 81), Wednesday, Wednesday, null, null));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "방학", Winter.End, Winter.Start, null, null));
        var lesson = new VacationLesson(Wednesday, 1, new("수업", ""));
        Assert.Throws<ArgumentException>(() => new VacationPeriod(id, "방학", Wednesday, Wednesday, null, [lesson]));
        Assert.Empty(new VacationPeriod(id, "방학", Wednesday, Wednesday, Base, null).Lessons);
        foreach (var period in new[] { 0, WeeklyTimetable.MaxPeriodCount + 1 })
            Assert.Throws<ArgumentOutOfRangeException>(() => new VacationLesson(Wednesday, period, lesson.Value));
        foreach (var date in new[] { Winter.End.AddDays(-1), Winter.End })
            Assert.Throws<ArgumentException>(() => new VacationLesson(date, 1, lesson.Value));
        Assert.Throws<ArgumentException>(() => new VacationLesson(Wednesday, 1, new("", "")));
        Assert.Throws<ArgumentNullException>(() => new VacationLesson(Wednesday, 1, null!));
        Assert.Throws<ArgumentException>(() => Classes.WithLessons([null!]));
        Assert.Throws<ArgumentException>(() => Classes.WithLessons([lesson, new(Wednesday, 1, new("", "반"))]));
        foreach (var date in new[] { Winter.Start.AddDays(-1), Winter.End.AddDays(1) })
            Assert.Throws<ArgumentException>(() => Classes.WithLessons([new(date, 1, lesson.Value)]));
    }

    [Fact]
    public void LessonsAreCopiedAndSortedAndOnlyReplaceTheirOwnSlot()
    {
        var nextWednesday = Wednesday.AddDays(14);
        var first = new VacationLesson(Wednesday, 1, new("", "반"));
        var third = new VacationLesson(Wednesday, 3, new(" ", ""));
        var later = new VacationLesson(nextWednesday, 1, new("다른 날", ""));
        var input = new List<VacationLesson> { later, third, first };
        var vacation = Classes.WithLessons(input);
        input.Clear();
        Assert.Equal(new[] { first, third, later }, vacation.Lessons);
        Assert.Empty(Classes.Lessons);
        Assert.Same(Supplement, vacation.Supplementary);
        var result = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, null, Schedule), vacation);
        Assert.Equal(first.Value, result.Timetable[SchoolDay.Wednesday, 1].Value);
        Assert.Equal(Supplement[SchoolDay.Wednesday, 2].Value, result.Timetable[SchoolDay.Wednesday, 2].Value);
        Assert.Equal(third.Value, result.Timetable[SchoolDay.Wednesday, 3].Value);
        Assert.Equal(Schedule.Periods, result.ActivePeriods);
        var following = new DateOnly(2027, 1, 13);
        var week = EffectiveDayResolver.ProjectTimetable(following, Base, null, vacation);
        Assert.Equal(Supplement[SchoolDay.Wednesday, 1].Value, week[SchoolDay.Wednesday, 1].Value);
        Assert.Equal(Supplement[SchoolDay.Wednesday, 3].Value, week[SchoolDay.Wednesday, 3].Value);
    }

    [Fact]
    public void DirectAndLinkedDaysIgnoreBothSourceAndTargetLessons()
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 3, new("", "반"));
        var vacation = Classes.WithSupplementary(week).WithLessons(
            [new(Wednesday.AddDays(-2), 3, new("월", "")), new(Wednesday, 2, new("수", ""))]);
        var linked = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule,
            new(Wednesday, null, null, SchoolDay.Monday), vacation);
        Assert.Equal(3, Assert.Single(linked.ActivePeriods).PeriodNumber);
        Assert.Equal(new("", "반"), linked.Timetable[SchoolDay.Wednesday, 3].Value);
        Assert.Equal(new("", ""), linked.Timetable[SchoolDay.Wednesday, 2].Value);
        var sameDay = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule,
            new(Wednesday, null, null, SchoolDay.Wednesday), vacation);
        Assert.True(sameDay.IsVacationDay);
        Assert.Empty(sameDay.ActivePeriods);
        var direct = DayTimetable.FromBase(week, SchoolDay.Wednesday);
        var blank = EffectiveDayResolver.Resolve(Wednesday, Base, Schedule, new(Wednesday, direct, null), vacation);
        Assert.True(blank.IsVacationDay);
        Assert.Empty(blank.ActivePeriods);
        Assert.Equal(direct.Values, DayTimetable.FromBase(blank.Timetable, SchoolDay.Wednesday).Values);
    }

    [Fact]
    public void SemesterChangesAndImportPreserveVacations()
    {
        var semester = new SemesterSet(Guid.NewGuid(), "학기", Base, Schedule, []);
        Assert.Empty(semester.Vacations);
        var classes = Classes.WithLessons([new(Wednesday, 3, new("물리", ""))]);
        var withVacation = semester.WithVacations([classes]);
        var changed = withVacation.WithName("새 이름").WithTimetable(WeeklyTimetable.Empty())
            .WithSchedule(new(DefaultPeriodSchedule.Periods)).WithOverrides([new(Wednesday, null, Schedule)]);
        Assert.Same(classes, Assert.Single(changed.Vacations));
        var imported = new TimetableDataPackage(Base, Schedule).ApplyTo(changed, true, true);
        Assert.Same(classes, Assert.Single(imported.Vacations));
        Assert.Equal("물리", Assert.Single(imported.Vacations[0].Lessons).Value.SubjectText);
    }
}
