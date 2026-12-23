using SchoolTimetableWidget.Core.Features.CurrentStatus;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Core.Time;

namespace SchoolTimetableWidget.Tests.SchoolDays;

public class VariablePeriodTests
{
    private static readonly DateOnly Monday = new(2026, 9, 7);

    internal static PeriodSchedule Schedule(int count) => new(DefaultPeriodSchedule.Periods.Concat(
        Enumerable.Range(8, count - 7).Select(n => new PeriodDefinition(n, new(n + 9, 0), new(n + 9, 50)))));

    [Theory]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(10)]
    public void CompleteRowsArePaddedAndPreserveTheLastClass(int count)
    {
        Assert.Equal(7, PeriodSchedule.MinPeriods);
        Assert.Equal(10, PeriodSchedule.MaxPeriods);
        Assert.Equal(10, WeeklyTimetable.MaxPeriodCount);
        Assert.Equal(count, Schedule(count).PeriodCount);
        var week = new WeeklyTimetable(
            from period in Enumerable.Range(1, count).Reverse()
            from day in Enum.GetValues<SchoolDay>()
            select new TimetableCell(day, period, new("", period == count ? "반" : "")));
        var direct = new DayTimetable(week.Cells.Where(c => c.Day == SchoolDay.Monday)
            .Take(count).Select(c => c.Value));
        Assert.Equal(50, week.Cells.Count);
        Assert.Equal(10, direct.Values.Count);
        Assert.Equal(count, week.LastFilledPeriod);
        Assert.Equal(count, direct.LastFilledPeriod);
        Assert.Equal(0, WeeklyTimetable.Empty().LastFilledPeriod);
        Assert.Equal(0, direct.WithCell(count, new("", "")).LastFilledPeriod);
        Assert.Equal("반", direct[count].ClassText);
        Assert.Equal(direct.Values, DayTimetable.FromBase(week, SchoolDay.Monday).Values);
        Assert.All(week.Cells.Skip(count * 5), cell => Assert.True(cell.Value.IsBlank));
        Assert.All(direct.Values.Skip(count), value => Assert.True(value.IsBlank));
    }

    [Fact]
    public void LongSchedulesStillRejectReorderingAndOverlap()
    {
        var schedule = Schedule(10);
        Assert.Throws<ArgumentException>(() => new PeriodSchedule(schedule.Periods.Append(schedule.Periods[0])));
        Assert.Throws<ArgumentException>(() => new PeriodSchedule(schedule.Periods.Take(7).Append(schedule.Periods[8])));
        Assert.Throws<ArgumentException>(() => new PeriodSchedule(schedule.Periods.Take(9)
            .Append(new(10, new(18, 49), new(19, 10)))));
    }

    [Theory]
    [InlineData(7, 9, false)]
    [InlineData(7, 9, true)]
    [InlineData(9, 7, false)]
    [InlineData(9, 7, true)]
    public void SelectedTimesAreNotMergedAndOnlyVisibleTimedCellsCount(int visible, int timed, bool vacation)
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 8, new("수업", ""))
            .WithCellValue(SchoolDay.Monday, 9, new("", "반"));
        var selected = Schedule(timed);
        var range = vacation ? new VacationPeriod(Guid.NewGuid(), "방학", Monday, Monday, week, schedule: selected) : null;
        var result = EffectiveDayResolver.Resolve(Monday, week, Schedule(visible),
            vacation ? null : new(Monday, null, selected), range);
        Assert.Same(selected, result.Schedule);
        Assert.Equal(visible, result.VisiblePeriodCount);
        Assert.Equal(vacation, result.IsVacationDay);
        Assert.Equal(vacation ? 0 : 7, result.ActivePeriods.Count);
        Assert.Equal("반", result.Timetable[SchoolDay.Monday, 9].Value.ClassText);
    }

    [Fact]
    public void VacationScheduleIsIndependentOfLessonsAndWeekAndYieldsToDateTimes()
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, 8, new("수업", ""));
        var vacation = new VacationPeriod(Guid.NewGuid(), "방학", Monday, Monday.AddDays(6), null);
        var times = Schedule(8);
        var empty = vacation.WithSchedule(times);
        Assert.Null(vacation.Schedule);
        Assert.True(EffectiveDayResolver.Resolve(Monday, week, Schedule(10), null, empty).IsVacationDay);
        var linked = EffectiveDayResolver.Resolve(Monday, week, Schedule(10), new(Monday, null, null, SchoolDay.Friday), empty);
        Assert.Same(times.Periods[7], Assert.Single(linked.ActivePeriods));
        var classes = empty.WithSupplementary(week).WithLessons([new(Monday, 10, new("특강", ""))]);
        Assert.Same(times, classes.Schedule);
        Assert.True(EffectiveDayResolver.Resolve(Monday, week, Schedule(10), null, classes).IsVacationDay);
        var dateTimes = Schedule(10);
        var dated = EffectiveDayResolver.Resolve(Monday, week, Schedule(10), new(Monday, null, dateTimes), classes);
        Assert.Same(dateTimes.Periods[9], Assert.Single(dated.ActivePeriods));
        Assert.Single(classes.WithSchedule(null).Lessons);
        var weekend = EffectiveDayResolver.Resolve(Monday.AddDays(6), week, Schedule(7), null, empty);
        Assert.False(weekend.IsVacationDay);
        Assert.Equal(7, weekend.ActivePeriods.Count);
    }

    [Fact]
    public void AWholeRowCountCannotMaskAnInteriorHole()
    {
        var week = WeeklyTimetable.Empty();
        Assert.Throws<ArgumentException>(() => new WeeklyTimetable(week.Cells.Skip(1).Take(35)));
        Assert.Throws<ArgumentException>(() => new WeeklyTimetable(week.Cells.Take(49)));
        Assert.Throws<ArgumentException>(() => new WeeklyTimetable(week.Cells.Where(c => c.PeriodNumber != 8)));
    }

    [Fact]
    public void OnlyTuesdayAndThursdayHaveAnEighthPeriod()
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Tuesday, 8, new("수업", ""))
            .WithCellValue(SchoolDay.Thursday, 8, new("", "반"));
        foreach (var day in Enum.GetValues<SchoolDay>())
        {
            var date = Monday.AddDays((int)day);
            var result = EffectiveDayResolver.Resolve(date, week, Schedule(8), null);
            var status = CurrentStatusResolver.Resolve(new ApplicationTimeSnapshot(
                new DateTimeOffset(date.ToDateTime(new(17, 5)), TimeSpan.FromHours(9)),
                ApplicationTimeSource.PcLocalFallback, 0), result.ActivePeriods);
            Assert.Equal(day is SchoolDay.Tuesday or SchoolDay.Thursday
                ? CurrentStatusKind.InPeriod : CurrentStatusKind.AfterLastPeriod, status.Kind);
        }
    }

    [Fact]
    public void EmptyEighthIsAGapBeforeNinthWithoutRenumbering()
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 9, new(" ", ""));
        var result = EffectiveDayResolver.Resolve(Monday, week, Schedule(10), null);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 9 }, result.ActivePeriods.Select(p => p.PeriodNumber));
        var status = CurrentStatusResolver.Resolve(new(new DateTimeOffset(2026, 9, 7, 17, 5, 0,
            TimeSpan.FromHours(9)), ApplicationTimeSource.PcLocalFallback, 0), result.ActivePeriods);
        Assert.Equal(CurrentStatusKind.Break, status.Kind);
        Assert.Equal(9, status.NextPeriodNumber);
        Assert.Equal(new TimeOnly(18, 0), status.TransitionTime);
    }
}
