using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.CurrentStatus;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Tests.DateOverrides;
using SchoolTimetableWidget.Tests.SchoolDays;
using SchoolTimetableWidget.Tests.Time;

namespace SchoolTimetableWidget.Tests.Timetable;

public class VariablePeriodRuntimeTests
{
    [Fact]
    public void RecoveryPublishesDifferentCountAndClearsPreviousCurrentCell() => HighlightTestDispatcher.Run(() =>
    {
        var initial = new ProfileSnapshot(WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 8, new("", "3반")),
            VariablePeriodTests.Schedule(8), [], false);
        var clock = new FakeApplicationClock(DayFixtures.Time(hour: 17));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(new RecoveryStore(initial)), () => loop!.RefreshNow(), _ => { });
        using var refresh = loop = new(clock, runtime.Resolve, header, runtime.Timetable, () => false);
        refresh.RefreshNow();
        var current = Assert.Single(runtime.Timetable.Cells, c => c.IsCurrent);
        Assert.Null(runtime.Recover());
        Assert.Equal(7, runtime.Timetable.VisiblePeriodCount);
        Assert.Equal(35, runtime.Timetable.Cells.Count);
        Assert.False(current.IsCurrent);
        Assert.Equal("오늘 수업 종료", header.StatusText);
        Assert.Equal(2, clock.ReadCount);
    });

    private sealed class RecoveryStore(ProfileSnapshot initial) : IProfileStore, IProfileRecoveryStore
    {
        public ProfileLoadResult Load() => new(initial, ProfileLoadState.RecoveryRequired, "test");
        public bool CanRestore => false;
        public bool CanRecover => true;
        public ProfileRestoreResult Recover(ProfileSnapshot temporary, Action<ProfileSnapshot> publish)
        {
            var previous = ProfileSnapshot.Defaults();
            publish(previous);
            return new(new(previous, ProfileLoadState.Loaded, "test"), null);
        }
        public void Save(ProfileSnapshot snapshot) => throw new NotSupportedException();
        public ProfileRestoreResult Restore(ProfileSnapshot previous, ProfileSnapshot candidate, Action<ProfileSnapshot> publish) =>
            throw new NotSupportedException();
        public void ExportBackup(ProfileSnapshot current, string destination) => throw new NotSupportedException();
    }

    private sealed class Store(ProfileSnapshot initial) : IProfileStore
    {
        public ProfileLoadResult Load() => new(initial, ProfileLoadState.Loaded, "test");
        public void Save(ProfileSnapshot snapshot) { }
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void EditingTodaysEighthPeriodImmediatelyRefreshesStatusAndHighlight(bool linked) =>
        HighlightTestDispatcher.Run(() =>
        {
            var initial = new ProfileSnapshot(WeeklyTimetable.Empty(), VariablePeriodTests.Schedule(8),
                linked ? [new(DayFixtures.Monday, null, null, SchoolDay.Friday)] : [], false);
            var clock = new FakeApplicationClock(DayFixtures.Time(hour: 17));
            var header = new CurrentStatusHeaderViewModel();
            CurrentStatusRefreshLoop? loop = null;
            var runtime = new ProfileRuntime(new(new Store(initial)), () => loop!.RefreshNow(), _ => { });
            var model = runtime.Timetable;
            using var refresh = loop = new(clock, runtime.Resolve, header, model, () => false);
            refresh.RefreshNow();
            var target = model.Columns[0].Cells[7];
            var source = model.Columns[linked ? 4 : 0].Cells[7];
            Assert.Equal("오늘 수업 종료", header.StatusText);
            var edit = model.Editor.BeginEdit(source);
            edit.ClassText = "3반";
            Assert.True(edit.TryApply());
            Assert.Equal(2, clock.ReadCount);
            Assert.Equal("8교시 · 종료까지 40분", header.StatusText);
            Assert.Same(target, Assert.Single(model.Cells, c => c.IsCurrent));
            var clear = model.Editor.BeginEdit(source);
            clear.ClassText = "";
            Assert.True(clear.TryApply());
            Assert.Equal(3, clock.ReadCount);
            Assert.Equal("오늘 수업 종료", header.StatusText);
            Assert.False(target.IsCurrent);
        });

    [Theory]
    [InlineData("week")] [InlineData("date")] [InlineData("supplementary")] [InlineData("lesson")]
    public void RemovingRowsWarnsOnlyAboutNewlyHiddenClassesAndRestoresThem(string source)
    {
        var date = DayFixtures.Monday;
        var blank = WeeklyTimetable.Empty();
        var week = blank.WithCellValue(SchoolDay.Monday, 9, new("", "반"));
        var snapshot = ProfileSnapshot.Defaults();
        var semester = snapshot.ActiveSemester.WithSchedule(VariablePeriodTests.Schedule(10));
        semester = source switch
        {
            "week" => semester.WithTimetable(week),
            "date" => semester.WithOverrides([new(date, DayTimetable.FromBase(week, SchoolDay.Monday), null)]),
            "supplementary" => semester.WithVacations([new(Guid.NewGuid(), "방학", date, date, week)]),
            _ => semester.WithVacations([new(Guid.NewGuid(), "방학", date, date, blank, [new(date, 9, new("", "반"))])])
        };
        var runtime = new ProfileRuntime(new(new Store(snapshot.ReplaceSemester(semester))), () => { }, _ => { });
        runtime.Timetable.UpdateCurrent(date, null);
        var draft = runtime.ScheduleEditor.CreateSession();
        draft.RemoveLastPeriod();
        Assert.Empty(draft.HiddenContentNotice);
        draft.RemoveLastPeriod();
        Assert.StartsWith("9교시 이후", draft.HiddenContentNotice);
        Assert.True(draft.TryApply());
        Assert.Equal(8, runtime.Timetable.Columns[0].Cells.Count);
        var next = runtime.ScheduleEditor.CreateSession();
        next.RemoveLastPeriod();
        Assert.Empty(next.HiddenContentNotice);
        next.AddPeriod(); next.AddPeriod();
        Assert.True(next.TryApply());
        Assert.Equal("반", runtime.Timetable.Columns[0].Cells[8].Value.ClassText);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ApplyingShorterSemesterClearsAnActiveNinthEvenWhenTheSpecificScheduleStaysLong(bool vacation) =>
        HighlightTestDispatcher.Run(() =>
        {
            var date = DayFixtures.Monday;
            var times = VariablePeriodTests.Schedule(9);
            var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 9, new("수업", ""));
            var snapshot = ProfileSnapshot.Defaults();
            var semester = snapshot.ActiveSemester.WithSchedule(times).WithTimetable(week);
            semester = vacation ? semester.WithVacations([new(Guid.NewGuid(), "방학", date, date, week, schedule: times)])
                : semester.WithOverrides([new(date, null, times)]);
            var header = new CurrentStatusHeaderViewModel();
            var clock = new FakeApplicationClock(DayFixtures.Time(hour: 18));
            CurrentStatusRefreshLoop? loop = null;
            var runtime = new ProfileRuntime(new(new Store(snapshot.ReplaceSemester(semester))), () => loop!.RefreshNow(), _ => { });
            using var refresh = loop = new(clock, runtime.Resolve, header, runtime.Timetable, () => false);
            refresh.RefreshNow();
            var ninth = Assert.Single(runtime.Timetable.Cells, c => c.IsCurrent);
            Assert.Equal("9교시 · 종료까지 40분", header.StatusText);
            var edit = runtime.ScheduleEditor.CreateSession();
            edit.RemoveLastPeriod(); edit.RemoveLastPeriod();
            Assert.True(edit.TryApply());
            Assert.Equal(2, clock.ReadCount);
            Assert.Equal(vacation ? "방학 중" : "오늘 수업 종료", header.StatusText);
            Assert.Same(times, refresh.CurrentConfiguration!.Schedule);
            Assert.False(ninth.IsCurrent);
            Assert.Equal(35, runtime.Timetable.Cells.Count);
            runtime.Timetable.NextWeekCommand.Execute(null);
            runtime.Timetable.PreviousWeekCommand.Execute(null);
            Assert.DoesNotContain(runtime.Timetable.Cells, c => c.IsCurrent);
        });

    [Theory]
    [InlineData(false, 7, 9)] [InlineData(true, 7, 9)]
    [InlineData(false, 9, 7)] [InlineData(true, 9, 7)]
    public void MissingOrHiddenTimesNeverHighlightExtraCells(bool vacation, int visible, int timed) =>
        HighlightTestDispatcher.Run(() =>
        {
            var date = DayFixtures.Monday;
            var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 9, new("수업", ""));
            var snapshot = ProfileSnapshot.Defaults();
            var semester = snapshot.ActiveSemester.WithSchedule(VariablePeriodTests.Schedule(visible)).WithTimetable(week);
            var times = VariablePeriodTests.Schedule(timed);
            semester = vacation ? semester.WithVacations([new(Guid.NewGuid(), "방학", date, date, week, schedule: times)])
                : semester.WithOverrides([new(date, null, times)]);
            var runtime = new ProfileRuntime(new(new Store(snapshot.ReplaceSemester(semester))), () => { }, _ => { });
            var header = new CurrentStatusHeaderViewModel();
            using var loop = new CurrentStatusRefreshLoop(new FakeApplicationClock(DayFixtures.Time(hour: 18)),
                runtime.Resolve, header, runtime.Timetable, () => false);
            loop.RefreshNow();
            Assert.Equal(vacation ? "방학 중" : "오늘 수업 종료", header.StatusText);
            Assert.Equal(visible, runtime.Timetable.Columns[0].Cells.Count);
            Assert.DoesNotContain(runtime.Timetable.Cells, c => c.IsCurrent);
        });
}
