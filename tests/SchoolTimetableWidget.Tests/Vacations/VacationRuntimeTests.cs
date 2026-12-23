using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Semesters;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Core.Time;
using SchoolTimetableWidget.Desktop.Features.CurrentStatus;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Features.Vacations;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.DateOverrides;
using SchoolTimetableWidget.Tests.Persistence;
using SchoolTimetableWidget.Tests.PeriodScheduleEditing;
using SchoolTimetableWidget.Tests.Time;
using SchoolTimetableWidget.Tests.Timetable;

namespace SchoolTimetableWidget.Tests.Vacations;

public class VacationRuntimeTests
{
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void DetachingVisibleLinkedCellKeepsAllHiddenSourceRows(bool supplementary)
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, 10, new("숨긴 금요일", "반"));
        var vacation = supplementary ? new VacationPeriod(Guid.NewGuid(), "방학", Wednesday, Wednesday, week) : null;
        var semester = new SemesterSet(Guid.NewGuid(), "학기", week, DayFixtures.Schedule(), [Link],
            vacation is null ? [] : [vacation]);
        var runtime = new ProfileRuntime(new(new Store(new([semester], semester.SemesterId, false))), () => { }, _ => { });
        runtime.Timetable.UpdateCurrent(Wednesday, null);
        var column = runtime.Timetable.Columns[2];
        Assert.Equal(7, column.Cells.Count);
        var session = runtime.Timetable.Editor.BeginEdit(column.Cells[0]);
        session.SubjectText = "직접 수정";
        Assert.True(session.TryApply());
        var saved = runtime.Overrides.Get(Wednesday)!;
        Assert.Null(saved.TimetableSourceDay);
        Assert.Equal("숨긴 금요일", saved.Timetable![10].SubjectText);
        Assert.Same(Link.Schedule, saved.Schedule);
    }

    private static readonly DateOnly Wednesday = DayFixtures.Monday.AddDays(2);
    private static readonly VacationPeriod Empty = new(Guid.NewGuid(), "방학", Wednesday, Wednesday, null, null);
    private static readonly VacationPeriod Classes = new(Guid.NewGuid(), "가을방학", DayFixtures.Monday,
        Wednesday.AddDays(2), DayFixtures.Week().WithCellValue(SchoolDay.Friday, 1, new("보충", "A")),
        [new(DayFixtures.Monday, 3, new("특강", "A"))]);
    private static readonly VacationPeriod FourPeriods = Classes.WithSupplementary(new(
        Classes.Supplementary!.Cells.Select(c => c.PeriodNumber <= 4 ? c : new TimetableCell(c.Day, c.PeriodNumber, new("", "")))));
    private static readonly DateSpecificOverride Link = new(Wednesday, null, DayFixtures.ShortSchedule(), SchoolDay.Friday);

    private static ProfileSnapshot Profile(VacationPeriod? vacation, params DateSpecificOverride[] entries)
    {
        var semester = new SemesterSet(Guid.NewGuid(), "학기", DayFixtures.Week(), DayFixtures.Schedule(),
            entries, vacation is null ? [] : [vacation]);
        return new([semester], semester.SemesterId, true);
    }

    private sealed class Store(ProfileSnapshot initial) : IProfileStore
    {
        public bool Fail { get; set; }
        public int Writes { get; private set; }
        public ProfileLoadResult Load() => new(initial, ProfileLoadState.Loaded, "test");
        public void Save(ProfileSnapshot snapshot)
        {
            Writes++;
            if (Fail) throw new IOException("test");
        }
    }

    [Fact]
    public void VacationScheduleUsesTheSemesterAtOpenAndRejectsChangedSources()
    {
        var initial = Profile(Empty);
        var store = new Store(initial);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var first = new VacationEditSession(runtime.Vacations, runtime.Timetable.CommittedTimetable, () => Wednesday);
        first.Selected!.UseSchedule = true;
        var change = runtime.ScheduleEditor.CreateSession();
        change.Rows[0].StartText = "08:05";
        change.AddPeriod();
        Assert.True(change.TryApply());
        Assert.False(first.TryApply());
        Assert.Equal("09:00", first.Selected.ScheduleDraft.Rows[0].StartText);
        Assert.Null(runtime.Vacations.Get(Wednesday)!.Schedule);
        var next = new VacationEditSession(runtime.Vacations, runtime.Timetable.CommittedTimetable, () => Wednesday);
        var draft = next.Selected!;
        draft.UseSchedule = true;
        Assert.Equal("08:05", draft.ScheduleDraft.Rows[0].StartText);
        Assert.Equal(8, draft.ScheduleDraft.Rows.Count);
        Assert.Equal("17:00", draft.ScheduleDraft.Rows[7].StartText);
        Assert.Null(runtime.Semesters.Create("다음 학기", false));
        Assert.False(next.TryApply());
        Assert.False(next.IsClosed);
        Assert.Contains("학기", next.ErrorText);
        Assert.Equal("08:05", draft.ScheduleDraft.Rows[0].StartText);
        Assert.Null(runtime.Session.Current.SemesterSets[0].Vacations[0].Schedule);
        Assert.Empty(runtime.Vacations.Items);
        Assert.Equal(2, store.Writes);
    }

    [Theory]
    [InlineData("direct")] [InlineData("link")] [InlineData("empty")] [InlineData("supplement")]
    public void VacationScheduleSaveRefreshesOnlyAfterSuccessAndDisablingRestoresSemesterTimes(string mode)
        => HighlightTestDispatcher.Run(() =>
    {
        var initial = mode switch
        {
            "direct" => Profile(Empty, new DateSpecificOverride(Wednesday, DayFixtures.Day(), null)),
            "link" => Profile(Empty, new DateSpecificOverride(Wednesday, null, null, SchoolDay.Friday)),
            "supplement" => Profile(Classes),
            _ => Profile(Empty)
        };
        var store = new Store(initial) { Fail = true };
        var clock = new FakeApplicationClock(DayFixtures.Time(9, 8, 10));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(store), () => loop!.RefreshNow(), _ => { });
        var model = runtime.Timetable;
        using var refresh = loop = new(clock, runtime.Resolve, header, model, () => true);
        refresh.RefreshNow();
        var before = mode == "empty" ? "방학 중" : "1교시까지 50분";
        Assert.Equal(before, header.StatusText);
        var session = new VacationEditSession(runtime.Vacations, model.CommittedTimetable, () => Wednesday);
        var draft = session.Selected!;
        Assert.False(draft.UseSchedule);
        draft.UseSchedule = true;
        draft.ScheduleDraft.Rows[0].StartText = "08:00";
        draft.ScheduleDraft.Rows[0].EndText = "08:30";
        Assert.False(session.TryApply());
        Assert.StartsWith("저장하지 못했습니다.", session.ErrorText);
        Assert.False(session.IsClosed);
        Assert.Same(initial, runtime.Session.Current);
        Assert.Null(runtime.Vacations.Get(Wednesday)!.Schedule);
        Assert.True(draft.UseSchedule);
        Assert.Equal("08:00", draft.ScheduleDraft.Rows[0].StartText);
        Assert.Equal(before, header.StatusText);
        Assert.Equal(1, clock.ReadCount);
        store.Fail = false;
        Assert.True(session.TryApply());
        Assert.Equal(2, clock.ReadCount);
        Assert.Equal(new TimeOnly(8, 30), runtime.Session.Current.ActiveSemester.Vacations[0].Schedule!.Periods[0].End);
        Assert.Equal(mode == "empty" ? "방학 중" : "1교시 · 종료까지 20분", header.StatusText);
        if (mode == "empty") Assert.DoesNotContain(model.Cells, c => c.IsCurrent);
        else Assert.Same(model.Columns[2].Cells[0], Assert.Single(model.Cells, c => c.IsCurrent));

        var reopen = new VacationEditSession(runtime.Vacations, model.CommittedTimetable, () => Wednesday);
        Assert.True(reopen.Selected!.UseSchedule);
        var first = reopen.Selected.ScheduleDraft.Rows[0];
        Assert.Equal("08:00", first.StartText);
        first.StartText = "bad";
        reopen.Selected.UseSchedule = false;
        Assert.True(reopen.TryApply());
        Assert.Null(runtime.Vacations.Get(Wednesday)!.Schedule);
        Assert.Null(runtime.Session.Current.ActiveSemester.Vacations[0].Schedule);
        Assert.Equal(3, store.Writes);
        Assert.Equal(3, clock.ReadCount);
        Assert.Equal(before, header.StatusText);
        Assert.DoesNotContain(model.Cells, c => c.IsCurrent);
    });

    [Fact]
    public void MidnightSelectsAndReleasesVacationTimesForADatedLesson() => HighlightTestDispatcher.Run(() =>
    {
        var vacation = Empty.WithSupplementary(WeeklyTimetable.Empty())
            .WithLessons([new(Wednesday, 3, new("특강", ""))]).WithSchedule(VariablePeriodEditorTests.Schedule(7));
        var runtime = new ProfileRuntime(new(new Store(Profile(vacation))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time(8, 23, 59, 59));
        var header = new CurrentStatusHeaderViewModel();
        var model = runtime.Timetable;
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, model, () => true);
        loop.RefreshNow();
        var columns = model.Columns;
        Assert.Equal("오늘 수업 종료", header.StatusText);
        foreach (var (time, status, highlighted) in new[]
        {
            (DayFixtures.Time(9, 0, 0), "3교시까지 10시간", false),
            (DayFixtures.Time(9, 10, 0), "3교시 · 종료까지 50분", true),
            (DayFixtures.Time(9, 10, 50), "오늘 수업 종료", false),
            (DayFixtures.Time(9, 23, 59, 59), "오늘 수업 종료", false),
            (DayFixtures.Time(10, 0, 0), "1교시까지 9시간", false)
        })
        {
            clock.CurrentSnapshot = time;
            loop.RefreshNow();
            Assert.Same(columns, model.Columns);
            Assert.Same(time.Date == Wednesday ? vacation.Schedule : runtime.Schedule.Current, loop.CurrentConfiguration!.Schedule);
            Assert.Equal(status, header.StatusText);
            if (highlighted) Assert.Same(columns[2].Cells[2], Assert.Single(model.Cells, c => c.IsCurrent));
            else Assert.DoesNotContain(model.Cells, c => c.IsCurrent);
        }
        Assert.Equal(6, clock.ReadCount);
    });

    [Fact]
    public void BothEndsOfWinterAreIncludedButSundayStillShowsWeekend() => HighlightTestDispatcher.Run(() =>
    {
        var winter = new VacationPeriod(Guid.NewGuid(), "겨울방학", new(2026, 12, 31), new(2027, 2, 28), null, null);
        var runtime = new ProfileRuntime(new(new Store(Profile(winter))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time());
        var header = new CurrentStatusHeaderViewModel();
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, runtime.Timetable, () => true);
        foreach (var date in new[] { winter.Start, winter.End })
        {
            clock.CurrentSnapshot = new(new DateTimeOffset(date.ToDateTime(new(9, 10)), TimeSpan.FromHours(9)),
                ApplicationTimeSource.PcLocalFallback, 0);
            loop.RefreshNow();
            Assert.Same(winter, loop.CurrentConfiguration!.Vacation);
            Assert.Equal(date == winter.Start ? "방학 중" : "오늘은 수업이 없습니다", header.StatusText);
            Assert.DoesNotContain(runtime.Timetable.Cells, c => c.IsCurrent);
        }
        Assert.Null(runtime.Resolve(winter.Start.AddDays(-1)).Vacation);
        Assert.Null(runtime.Resolve(winter.End.AddDays(1)).Vacation);
    });

    [Fact]
    public void MidnightIntoAndOutOfEmptyVacationUsesOneSnapshotAndKeepsViewedColumns() => HighlightTestDispatcher.Run(() =>
    {
        var timesOnly = new DateSpecificOverride(Wednesday, null, DayFixtures.ShortSchedule());
        var runtime = new ProfileRuntime(new(new Store(Profile(Empty, timesOnly))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time(8, 9, 10));
        var header = new CurrentStatusHeaderViewModel();
        var vm = runtime.Timetable;
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, vm, () => runtime.Lunch.Enabled);
        loop.RefreshNow();
        var columns = vm.Columns;
        Assert.Same(columns[1].Cells[0], Assert.Single(vm.Cells, c => c.IsCurrent));
        clock.CurrentSnapshot = DayFixtures.Time(8, 23, 59, 59);
        loop.RefreshNow();
        Assert.Equal("오늘 수업 종료", header.StatusText);
        foreach (var time in new[] { DayFixtures.Time(9, 0, 0), DayFixtures.Time(9, 13, 10), DayFixtures.Time(9, 23, 59, 59) })
        {
            clock.CurrentSnapshot = time;
            loop.RefreshNow();
            Assert.Equal("2026년 09월 09일", header.CurrentDateText);
            Assert.Equal("방학 중", header.StatusText);
            Assert.Same(columns[2], Assert.Single(columns, c => c.IsToday));
            Assert.All(columns[2].Cells, cell => Assert.Equal("", cell.DisplayText));
            Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
        }
        clock.CurrentSnapshot = DayFixtures.Time(10, 0, 0);
        loop.RefreshNow();
        Assert.Equal(6, clock.ReadCount);
        Assert.Equal("2026년 09월 10일", header.CurrentDateText);
        Assert.Equal("1교시까지 9시간", header.StatusText);
        Assert.Same(columns[3], Assert.Single(columns, c => c.IsToday));
        Assert.Equal("Thursday-1", columns[3].Cells[0].Value.SubjectText);
        Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
        clock.CurrentSnapshot = DayFixtures.Time(10, 9, 10);
        loop.RefreshNow();
        Assert.Same(columns, vm.Columns);
        Assert.Same(columns[3].Cells[0], Assert.Single(vm.Cells, c => c.IsCurrent));
    });

    [Theory]
    [InlineData(12, 49, "4교시 · 종료까지 1분", true)]
    [InlineData(12, 50, "오늘 수업 종료", false)]
    [InlineData(13, 10, "오늘 수업 종료", false)]
    [InlineData(14, 10, "오늘 수업 종료", false)]
    public void FourPeriodsStopCountdownLunchAndHighlightAtFourthEnd(int hour, int minute, string status, bool current)
        => HighlightTestDispatcher.Run(() =>
    {
        var runtime = new ProfileRuntime(new(new Store(Profile(FourPeriods))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time(9, hour, minute));
        var header = new CurrentStatusHeaderViewModel();
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, runtime.Timetable, () => runtime.Lunch.Enabled);
        loop.RefreshNow();
        Assert.Equal(status, header.StatusText);
        Assert.Equal(4, loop.CurrentConfiguration!.ActivePeriods.Count);
        if (current) Assert.Same(runtime.Timetable.Columns[2].Cells[3], Assert.Single(runtime.Timetable.Cells, c => c.IsCurrent));
        else Assert.DoesNotContain(runtime.Timetable.Cells, c => c.IsCurrent);
    });

    [Fact]
    public void SingleDatedLessonControlsCountdownHighlightEndAndNextDay() => HighlightTestDispatcher.Run(() =>
    {
        var tuesday = new DateOnly(2027, 1, 5);
        var vacation = new VacationPeriod(Guid.NewGuid(), "겨울", tuesday, tuesday.AddDays(1),
            WeeklyTimetable.Empty(), [new(tuesday, 3, new("물리", ""))]);
        var runtime = new ProfileRuntime(new(new Store(Profile(vacation))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time());
        var header = new CurrentStatusHeaderViewModel();
        var vm = runtime.Timetable;
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, vm, () => true);
        foreach (var (date, hour, minute, status, current) in new[]
        {
            (tuesday, 9, 0, "3교시까지 2시간", false),
            (tuesday, 11, 0, "3교시 · 종료까지 50분", true),
            (tuesday, 11, 50, "오늘 수업 종료", false),
            (tuesday.AddDays(1), 0, 0, "방학 중", false)
        })
        {
            clock.CurrentSnapshot = new(new DateTimeOffset(date.ToDateTime(new(hour, minute)), TimeSpan.FromHours(9)),
                ApplicationTimeSource.PcLocalFallback, 0);
            loop.RefreshNow();
            Assert.Equal(status, header.StatusText);
            Assert.Equal(date, Assert.Single(vm.Columns, c => c.IsToday).Date);
            var cell = vm.Columns[1].Cells[2];
            Assert.Equal("물리", cell.Value.SubjectText);
            if (current) Assert.Same(cell, Assert.Single(vm.Cells, c => c.IsCurrent));
            else Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
        }
        Assert.Equal(4, clock.ReadCount);
    });

    [Theory]
    [InlineData(false, 11, "쉬는시간 · 5교시까지 3시간")]
    [InlineData(false, 12, "쉬는시간 · 5교시까지 2시간")]
    [InlineData(false, 13, "쉬는시간 · 5교시까지 1시간")]
    [InlineData(true, 13, "점심시간 · 5교시까지 1시간")]
    public void LunchNeedsBothFourthAndFifthActive(bool fourth, int hour, string expected) => HighlightTestDispatcher.Run(() =>
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Wednesday, 2, new("수학", ""));
        if (fourth) week = week.WithCellValue(SchoolDay.Wednesday, 4, new("과학", ""));
        var vacation = Classes.WithSupplementary(week).WithLessons([new(Wednesday, 5, new("", "반"))]);
        var runtime = new ProfileRuntime(new(new Store(Profile(vacation))), () => { }, _ => { });
        var clock = new FakeApplicationClock(DayFixtures.Time(9, hour, 0));
        var header = new CurrentStatusHeaderViewModel();
        using var loop = new CurrentStatusRefreshLoop(clock, runtime.Resolve, header, runtime.Timetable, () => true);
        loop.RefreshNow();
        Assert.Equal(expected, header.StatusText);
        Assert.DoesNotContain(runtime.Timetable.Cells, c => c.IsCurrent);
    });

    [Fact]
    public void WeeklyTuesdayOnlyLeavesMondayOnVacationButEditable() => HighlightTestDispatcher.Run(() =>
    {
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Tuesday, 3, new("수학", ""));
        var vacation = Classes.WithLessons([]).WithSupplementary(week);
        var clock = new FakeApplicationClock(DayFixtures.Time());
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(new Store(Profile(vacation))), () => loop!.RefreshNow(), _ => { });
        var vm = runtime.Timetable;
        using (loop = new(clock, runtime.Resolve, header, vm, () => true))
        {
            loop.RefreshNow();
            Assert.Equal("방학 중", header.StatusText);
            Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
            Assert.Equal("수학", vm.Columns[1].Cells[2].Value.SubjectText);
            var cell = vm.Columns[0].Cells[4];
            Assert.Null(vm.Editor.GetEditBlock(cell));
            var edit = vm.Editor.BeginEdit(cell);
            edit.SubjectText = "추가";
            Assert.True(edit.TryApply());
            Assert.Equal("5교시까지 50분", header.StatusText);
        }
    });

    [Fact]
    public void BaseSourceChangesRefreshTodaysLinkedVacationStatusWithTheGrid() => HighlightTestDispatcher.Run(() =>
    {
        var store = new Store(Profile(Empty, Link));
        var clock = new FakeApplicationClock(DayFixtures.Time(9, 9, 10));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(store), () => loop!.RefreshNow(), _ => { });
        var vm = runtime.Timetable;
        using (loop = new(clock, runtime.Resolve, header, vm, () => true))
        {
            loop.RefreshNow();
            Assert.True(vm.Cells[2].IsCurrent);
            var edit = vm.Editor.BeginEdit(vm.Cells[4]);
            edit.SubjectText = edit.ClassText = "";
            Assert.True(edit.TryApply());
            Assert.Equal("", vm.Cells[2].DisplayText);
            Assert.Equal("2교시까지 50분", header.StatusText);
            Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
            Assert.True(vm.TryReplaceTimetable(vm.CommittedTimetable, WeeklyTimetable.Empty()));
            Assert.Equal("방학 중", header.StatusText);
            Assert.Equal(3, clock.ReadCount);
        }
    });

    [Fact]
    public void LinkedColumnsUseUnprojectedWeekAndImmediatelyFollowBaseEdits()
    {
        var monday = new DateSpecificOverride(DayFixtures.Monday, DayFixtures.Day(), null);
        var tuesday = new DateSpecificOverride(DayFixtures.Monday.AddDays(1), null, null, SchoolDay.Monday);
        var runtime = new ProfileRuntime(new(new Store(Profile(null, monday, tuesday, Link))), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        Assert.Equal("반복", vm.Cells[0].Value.SubjectText);
        Assert.Equal("Monday-1", vm.Cells[1].Value.SubjectText);
        Assert.Equal("수(금)", vm.Columns[2].WeekdayText);
        Assert.True(vm.Columns[2].IsDateOverride);
        Assert.Equal(vm.Cells[4].Value, vm.Cells[2].Value);
        var edit = vm.Editor.BeginEdit(vm.Cells[4]);
        edit.SubjectText = "원본 변경";
        Assert.True(edit.TryApply());
        Assert.Equal("원본 변경", vm.Cells[2].Value.SubjectText);
        Assert.Same(Link, runtime.Overrides.Get(Wednesday));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void EmptyVacationBlocksCellsUnlessATimetableIsPresent(bool timesOnly)
    {
        var store = new Store(Profile(Empty, timesOnly ? [new(Wednesday, null, DayFixtures.Schedule())] : []));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        Assert.Null(vm.Editor.GetEditBlock(vm.Cells[1]));
        Assert.Equal("방학 중인 날짜입니다. 이 날짜만 수업을 넣으려면 일과 > 날짜별 예외 설정을 사용해 주세요.",
            vm.Editor.GetEditBlock(vm.Cells[2]));
        Assert.Throws<InvalidOperationException>(() => vm.Editor.BeginEdit(vm.Cells[2]));
        Assert.Null(vm.Editor.ActiveSession);
        Assert.Equal(0, store.Writes);
    }

    [Theory]
    [InlineData("base")] [InlineData("empty")] [InlineData("classes")]
    public void LinkedCellDetachesOnlyCapturedDateWithEveryResolvedValueAndItsSchedule(string source)
    {
        var vacation = source switch { "classes" => Classes, "empty" => Empty, _ => null };
        var initial = Profile(vacation, Link);
        var store = new Store(initial);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var expected = DayTimetable.FromBase(vacation?.Supplementary ?? initial.Timetable, SchoolDay.Friday);
        Assert.Equal(expected.Values.Take(7), vm.Columns[2].Cells.Select(c => c.Value));
        Assert.Null(vm.Editor.GetEditBlock(vm.Cells[2]));
        var edit = vm.Editor.BeginEdit(vm.Cells[2]);
        Assert.Equal("편집 대상: 2026년 09월 09일 (금요일 시간표 연결 중)\n수요일 1교시\n적용하면 이 날짜만 따로 바뀝니다.", edit.TargetLabel);
        Assert.Equal(expected[1], edit.OriginalValue);
        vm.NextWeekCommand.Execute(null);
        edit.SubjectText = " 따로\n편집 ";
        Assert.True(edit.TryApply());
        var direct = Assert.Single(runtime.Session.Current.Overrides);
        Assert.Same(direct, runtime.Overrides.Get(Wednesday));
        Assert.Null(direct.TimetableSourceDay);
        Assert.Same(Link.Schedule, direct.Schedule);
        Assert.Equal(expected.WithCell(1, new(edit.SubjectText, expected[1].ClassText)).Values, direct.Timetable!.Values);
        Assert.Same(initial.Timetable, vm.CommittedTimetable);
        Assert.Same(vacation, runtime.Vacations.Get(Wednesday));
        Assert.Equal("Wednesday-1", vm.Cells[2].Value.SubjectText);
        vm.PreviousWeekCommand.Execute(null);
        Assert.Equal("수", vm.Columns[2].WeekdayText);
        Assert.Equal(edit.SubjectText, vm.Cells[2].Value.SubjectText);
        Assert.Null(vm.Editor.GetEditBlock(vm.Cells[2]));
        Assert.Equal(1, store.Writes);
    }

    [Fact]
    public void SupplementEditPublishesOnlyThatVacationAndUpdatesLinkedCellsImmediately()
    {
        var timesOnly = new DateSpecificOverride(Classes.End, null, DayFixtures.ShortSchedule());
        var initial = Profile(Classes, Link, timesOnly);
        var store = new Store(initial);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var edit = vm.Editor.BeginEdit(vm.Cells[4]);
        Assert.Equal("편집 대상: 가을방학 보충 시간표 (매주 반복)\n금요일 1교시", edit.TargetLabel);
        Assert.Equal("보충", edit.SubjectText);
        edit.ClassText = "B";
        Assert.True(edit.TryApply());
        var changed = Assert.Single(runtime.Session.Current.ActiveSemester.Vacations);
        Assert.Same(changed, runtime.Vacations.Get(Wednesday));
        Assert.Equal(Classes.VacationId, changed.VacationId);
        Assert.Same(Assert.Single(Classes.Lessons), Assert.Single(changed.Lessons));
        Assert.Equal(Enumerable.Range(1, PeriodSchedule.MinPeriods),
            runtime.Resolve(Classes.End).ActivePeriods.Select(p => p.PeriodNumber));
        Assert.Equal(new("보충", "B"), changed.Supplementary![SchoolDay.Friday, 1].Value);
        Assert.Equal(changed.Supplementary[SchoolDay.Friday, 1].Value, vm.Cells[4].Value);
        Assert.Equal(vm.Cells[4].Value, vm.Cells[2].Value);
        Assert.Same(Link, runtime.Overrides.Get(Wednesday));
        Assert.Same(timesOnly, runtime.Overrides.Get(Classes.End));
        Assert.Same(initial.Timetable, vm.CommittedTimetable);
        Assert.Equal(1, store.Writes);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void SaveFailureKeepsCellDraftAndAllPublishedValuesForRetry(bool linked)
    {
        var initial = Profile(Classes, Link);
        var store = new Store(initial) { Fail = true };
        var refreshes = 0;
        var runtime = new ProfileRuntime(new(store), () => refreshes++, _ => refreshes++);
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var items = runtime.Vacations.Items;
        var cell = vm.Cells[linked ? 2 : 4];
        var edit = vm.Editor.BeginEdit(cell);
        edit.SubjectText = "보존";
        Assert.False(edit.TryApply());
        Assert.StartsWith("저장하지 못했습니다.", edit.ErrorText);
        Assert.Same(edit, vm.Editor.ActiveSession);
        Assert.Equal("보존", edit.SubjectText);
        Assert.Equal(edit.OriginalValue, cell.Value);
        Assert.Same(initial, runtime.Session.Current);
        Assert.Same(items, runtime.Vacations.Items);
        Assert.Same(Link, runtime.Overrides.Get(Wednesday));
        Assert.Equal(0, refreshes);
        store.Fail = false;
        Assert.True(edit.TryApply());
        Assert.Equal("보존", cell.Value.SubjectText);
        Assert.Equal(1, refreshes);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ChangedSemesterIdRejectsCellEvenWhenAllSourceObjectsAreShared(bool linked)
    {
        var initial = Profile(Classes, Link);
        var other = new SemesterSet(Guid.NewGuid(), "다른 학기", initial.Timetable, initial.Schedule, [Link], [Classes]);
        var store = new Store(initial.WithSemesters([initial.ActiveSemester, other], initial.ActiveSemesterId));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var edit = vm.Editor.BeginEdit(vm.Cells[linked ? 2 : 4]);
        edit.SubjectText = "오래된 초안";
        Assert.NotNull(runtime.Semesters.Activate(other.SemesterId));
        // The normal selector is blocked by an open cell. Simulate a changed durable target underneath it.
        var switched = initial.WithSemesters([initial.ActiveSemester, other], other.SemesterId);
        Assert.Null(runtime.Session.SaveSemesters(switched));
        Assert.False(edit.TryApply());
        Assert.Same(switched, runtime.Session.Current);
        Assert.Equal(1, store.Writes);
    }

    [Theory]
    [InlineData(true, true)] [InlineData(true, false)]
    [InlineData(false, true)] [InlineData(false, false)]
    public void ReplacingVacationOrDateTargetRejectsOpenCell(bool linked, bool replaceVacation)
    {
        var store = new Store(Profile(Classes, Link));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var edit = vm.Editor.BeginEdit(vm.Cells[linked ? 2 : 4]);
        edit.ClassText = "다른 반";
        if (replaceVacation)
            Assert.True(runtime.Vacations.TryReplaceAll(runtime.Vacations.Items, [Classes.WithSupplementary(DayFixtures.Week())]));
        else
        {
            var date = linked ? Wednesday : Classes.End;
            Assert.True(runtime.Overrides.TryReplace(date, runtime.Overrides.Get(date), new(date, DayFixtures.Day(), null)));
        }
        var current = runtime.Session.Current;
        Assert.False(edit.TryApply());
        Assert.Same(current, runtime.Session.Current);
        Assert.Equal(1, store.Writes);
    }

    [Fact]
    public void ClearingLastDatedLessonEndsHighlightAndRestoresVacationStatus() => HighlightTestDispatcher.Run(() =>
    {
        var vacation = Classes.WithSupplementary(WeeklyTimetable.Empty());
        var clock = new FakeApplicationClock(DayFixtures.Time(hour: 11, minute: 0));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(new Store(Profile(vacation))), () => loop!.RefreshNow(), _ => { });
        var vm = runtime.Timetable;
        using (loop = new(clock, runtime.Resolve, header, vm, () => true))
        {
            loop.RefreshNow();
            var cell = Assert.Single(vm.Cells, c => c.IsCurrent);
            var edit = vm.Editor.BeginEdit(cell);
            edit.SubjectText = edit.ClassText = "";
            Assert.True(edit.TryApply());
            Assert.Equal("방학 중", header.StatusText);
            Assert.Empty(runtime.Vacations.Items[0].Lessons);
            Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
            Assert.Equal("", cell.DisplayText);
            Assert.Null(vm.Editor.GetEditBlock(cell));
            Assert.Equal(2, clock.ReadCount);
        }
    });

    [Fact]
    public void DatedEditRetriesThenClearingRevealsWeeklyCellAndKeepsOtherLessons()
    {
        var vacation = Classes.WithLessons([.. Classes.Lessons, new(Wednesday, 3, new("특강", "B"))]);
        var initial = Profile(vacation);
        var store = new Store(initial) { Fail = true };
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var cell = vm.Columns[2].Cells[2];
        var edit = vm.Editor.BeginEdit(cell);
        Assert.Equal("편집 대상: 가을방학 보충 시간표 (2026년 09월 09일만)\n수요일 3교시", edit.TargetLabel);
        Assert.Equal(new("특강", "B"), edit.OriginalValue);
        edit.SubjectText = "";
        Assert.False(edit.TryApply());
        Assert.StartsWith("저장하지 못했습니다.", edit.ErrorText);
        Assert.Same(initial, runtime.Session.Current);
        Assert.Same(edit, vm.Editor.ActiveSession);
        Assert.Equal("", edit.SubjectText);
        Assert.Equal(edit.OriginalValue, cell.Value);
        store.Fail = false;
        Assert.True(edit.TryApply());
        Assert.Equal(new("", "B"), cell.Value);
        Assert.Equal(cell.Value, runtime.Vacations.Items[0].Lessons[1].Value);
        Assert.Same(Classes.Supplementary, runtime.Vacations.Items[0].Supplementary);
        var clear = vm.Editor.BeginEdit(cell);
        clear.ClassText = "";
        Assert.True(clear.TryApply());
        Assert.Same(Classes.Lessons[0], Assert.Single(runtime.Vacations.Items[0].Lessons));
        Assert.Equal(Classes.Supplementary![SchoolDay.Wednesday, 3].Value, cell.Value);
        Assert.Equal(3, store.Writes);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ChangingDatedProvenanceRejectsOpenLessonOrWeeklyCell(bool hasLesson)
    {
        var weekly = Classes.WithLessons([]);
        var store = new Store(Profile(hasLesson ? Classes : weekly));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var cell = vm.Columns[0].Cells[2];
        var edit = vm.Editor.BeginEdit(cell);
        edit.SubjectText = "변경";
        var replacement = hasLesson ? weekly : Classes;
        Assert.True(runtime.Vacations.TryReplaceAll(runtime.Vacations.Items, [replacement]));
        Assert.False(edit.TryApply());
        Assert.Equal(1, store.Writes);
        Assert.Same(replacement, runtime.Session.Current.ActiveSemester.Vacations[0]);
        Assert.Equal(hasLesson ? "Monday-3" : "특강", cell.Value.SubjectText);
    }

    [Fact]
    public void LinkCannotDetachAnObsoleteBaseWeek()
    {
        var store = new Store(Profile(null, Link));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var edit = vm.Editor.BeginEdit(vm.Cells[2]);
        vm.RestoreValue(vm.CommittedTimetable.WithCellValue(SchoolDay.Friday, 2, new("새 수업", "")));
        Assert.False(edit.TryApply());
        Assert.Same(Link, runtime.Overrides.Get(Wednesday));
        Assert.Equal(0, store.Writes);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void ReconfiguringTheDisplayedVacationSourceRejectsTheOldCell(bool linked)
    {
        var store = new Store(Profile(Classes, Link));
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var edit = vm.Editor.BeginEdit(vm.Cells[linked ? 2 : 4]);
        vm.ConfigureVacations(_ => null);
        Assert.Equal("Friday-1", vm.Cells[2].Value.SubjectText);
        Assert.False(edit.TryApply());
        Assert.Equal(0, store.Writes);
    }

    [Fact]
    public void DetachingTodayRefreshesExtendedPeriodAndDateScheduleTogether() => HighlightTestDispatcher.Run(() =>
    {
        var clock = new FakeApplicationClock(DayFixtures.Time(9, 13, 10));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(new Store(Profile(FourPeriods, Link))), () => loop!.RefreshNow(),
            date => { if (loop!.CurrentDate == date) loop.RefreshNow(); });
        var vm = runtime.Timetable;
        using (loop = new(clock, runtime.Resolve, header, vm, () => runtime.Lunch.Enabled))
        {
            loop.RefreshNow();
            Assert.Equal("오늘 수업 종료", header.StatusText);
            var cell = vm.Columns[2].Cells[4];
            var edit = vm.Editor.BeginEdit(cell);
            edit.SubjectText = "추가 수업";
            Assert.True(edit.TryApply());
            Assert.Equal(2, clock.ReadCount);
            Assert.Equal("5교시 · 종료까지 40분", header.StatusText);
            Assert.Same(cell, Assert.Single(vm.Cells, c => c.IsCurrent));
            Assert.Equal("추가 수업", cell.Value.SubjectText);
            Assert.Equal("수", vm.Columns[2].WeekdayText);
        }
    });

    [Fact]
    public void SwitchAndVacationReplacementRefreshOnlyActiveSemesterAndRejectStaleLists() => HighlightTestDispatcher.Run(() =>
    {
        var initial = Profile(Empty);
        var store = new Store(initial);
        var clock = new FakeApplicationClock(DayFixtures.Time(9, 9, 10));
        var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null;
        var runtime = new ProfileRuntime(new(store), () => loop!.RefreshNow(), _ => { });
        var vm = runtime.Timetable;
        using (loop = new(clock, runtime.Resolve, header, vm, () => true))
        {
            loop.RefreshNow();
            var original = runtime.Vacations.Items;
            Assert.Equal("방학 중", header.StatusText);
            Assert.Null(runtime.Semesters.Create("다음", true));
            Assert.Empty(runtime.Vacations.Items);
            Assert.Equal(runtime.Semesters.ActiveSemesterId, runtime.Vacations.GetSemesterId!());
            Assert.Equal("Wednesday-1", vm.Cells[2].Value.SubjectText);
            Assert.True(vm.Cells[2].IsCurrent);
            Assert.False(runtime.Vacations.TryReplaceAll(original, [Classes]));
            Assert.Equal(1, store.Writes);
            Assert.True(runtime.Vacations.TryReplaceAll(runtime.Vacations.Items, [Empty]));
            Assert.Equal("방학 중", header.StatusText);
            Assert.False(vm.Cells[2].IsCurrent);
            Assert.Equal("", vm.Cells[2].DisplayText);
            Assert.True(runtime.Vacations.TryReplaceAll(runtime.Vacations.Items, [Classes]));
            Assert.Equal("보충", vm.Cells[4].Value.SubjectText);
            Assert.Equal("특강", vm.Columns[0].Cells[2].Value.SubjectText);
            var other = runtime.Semesters.ActiveSemesterId;
            Assert.Null(runtime.Semesters.Activate(initial.ActiveSemesterId));
            Assert.Same(Empty, Assert.Single(runtime.Vacations.Items));
            Assert.Equal("방학 중", header.StatusText);
            Assert.Equal("Friday-1", vm.Cells[4].Value.SubjectText);
            Assert.Equal(5, clock.ReadCount);
            Assert.Null(runtime.Semesters.Activate(other));
            Assert.Equal("특강", vm.Columns[0].Cells[2].Value.SubjectText);
            Assert.Equal(6, clock.ReadCount);
        }
    });

    [Fact]
    public void RestoreAndRecoveryRepublishVacationSourcesBeforeRefreshingTheViewedWeek()
    {
        using var temp = new TempProfile();
        using var store = new JsonProfileStore(temp.Directory);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var vm = runtime.Timetable;
        vm.UpdateCurrent(Wednesday, null);
        var backup = ProfileBackupFile.Export(Profile(Classes, Link));
        Assert.Null(runtime.Restore(ProfileBackupFile.Import(backup)));
        Assert.Equal("특강", vm.Columns[0].Cells[2].Value.SubjectText);
        Assert.Equal("보충", vm.Cells[2].Value.SubjectText);
        store.RestoreCheckpoint = stage =>
        {
            if (stage is RestoreStage.Complete or RestoreStage.RollbackWrite) throw new IOException("test");
        };
        Assert.NotNull(runtime.Restore(Profile(Empty)));
        Assert.True(runtime.Session.IsRecoveryRequired);
        store.RestoreCheckpoint = null;
        Assert.Null(runtime.Recover());
        Assert.Same(runtime.Resolve(Wednesday).Vacation, runtime.Vacations.Get(Wednesday));
        Assert.Equal(Classes.VacationId, Assert.Single(runtime.Vacations.Items).VacationId);
        Assert.Equal("특강", vm.Columns[0].Cells[2].Value.SubjectText);
        Assert.Equal("수(금)", vm.Columns[2].WeekdayText);
        Assert.Equal("보충", vm.Cells[2].Value.SubjectText);
    }
}
