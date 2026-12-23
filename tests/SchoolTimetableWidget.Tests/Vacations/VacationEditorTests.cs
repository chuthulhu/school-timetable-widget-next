using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Features.Vacations;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.DateOverrides;
using SchoolTimetableWidget.Tests.PeriodScheduleEditing;
using SchoolTimetableWidget.Tests.Persistence;
using SchoolTimetableWidget.Tests.Timetable;

namespace SchoolTimetableWidget.Tests.Vacations;

public class VacationEditorTests
{
    [Fact]
    public void VisibleLessonListAndChoicesFollowSemesterWhileHiddenLessonSurvivesApply() => HighlightTestDispatcher.Run(() =>
    {
        var vacation = Winter.WithSupplementary(WeeklyTimetable.Empty()).WithLessons(
            [new(Today, 9, new("보이는 수업", "")), new(Today, 10, new("숨긴 수업", ""))]);
        var schedule = VariablePeriodEditorTests.Schedule(9);
        var target = new RuntimeVacations([vacation], getBaseSchedule: () => schedule);
        var session = new VacationEditSession(target, WeeklyTimetable.Empty(), () => Today);
        var window = new VacationEditorWindow(session);
        try
        {
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(800, 1000)); root.Arrange(new Rect(0, 0, 800, 1000)); root.UpdateLayout(); Drain(window);
            Assert.Equal(9, ((ItemsControl)window.FindName("TimetableRows")).Items.Count);
            var lessons = (ItemsControl)window.FindName("LessonRows");
            Assert.Single(lessons.Items.Cast<object>());
            var row = (Grid)VisualTreeHelper.GetChild(lessons.ItemContainerGenerator.ContainerFromIndex(0), 0);
            var periods = Assert.Single(row.Children.OfType<ComboBox>());
            Assert.Equal(Enumerable.Range(1, 9), periods.Items.Cast<int>());
            Assert.Equal(9, periods.SelectedItem);
            session.Selected!.Rows[0].SubjectText = "수정";
            Click(window, "ApplyButton");
            Assert.True(session.IsApplied);
            Assert.Equal(new[] { 9, 10 }, target.Items[0].Lessons.Select(lesson => lesson.PeriodNumber));
        }
        finally { window.Close(); }
    });

    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly VacationPeriod Winter = new(Guid.NewGuid(), "겨울", Today, new(2027, 2, 28), null, null);

    [Theory]
    [InlineData(7, 10, Visibility.Collapsed)]
    [InlineData(8, 7, Visibility.Visible)]
    [InlineData(10, 10, Visibility.Visible)]
    public void MissingTimeNoteFollowsVisibleRowsEvenWhenVacationTimesDiffer(int visible, int stored, Visibility expected)
        => HighlightTestDispatcher.Run(() =>
    {
        var schedule = VariablePeriodEditorTests.Schedule(visible);
        var target = new RuntimeVacations([Winter.WithSchedule(VariablePeriodEditorTests.Schedule(stored))],
            getBaseSchedule: () => schedule);
        var window = new VacationEditorWindow(new(target, DayFixtures.Week(), () => Today));
        try
        {
            Drain(window);
            var panel = (StackPanel)window.FindName("SchedulePanel");
            Assert.Equal(Visibility.Visible, panel.Visibility);
            var note = Assert.Single(panel.Children.OfType<TextBlock>(),
                block => block.Text == "시각이 없는 교시는 이 날 수업으로 계산하지 않습니다.");
            Assert.Equal(expected, note.Visibility);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void VacationScheduleInputsSurviveTogglesModeAndSelectionChanges() => HighlightTestDispatcher.Run(() =>
    {
        var target = new RuntimeVacations([Winter]);
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Winter.End.AddDays(1));
        var window = new VacationEditorWindow(session);
        try
        {
            Drain(window);
            var toggle = Assert.IsType<CheckBox>(window.FindName("ScheduleToggle"));
            var panel = (FrameworkElement)window.FindName("SchedulePanel");
            Assert.Equal("방학 일과 시간 사용", toggle.Content);
            Assert.False(toggle.IsChecked);
            Assert.Equal(Visibility.Collapsed, panel.Visibility);
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            Drain(window);
            Assert.Equal(Visibility.Visible, panel.Visibility);
            var root = (FrameworkElement)window.Content;
            root.Measure(new Size(800, 680)); root.Arrange(new Rect(0, 0, 800, 680)); root.UpdateLayout(); Drain(window);
            var rows = (ItemsControl)window.FindName("ScheduleRows");
            Assert.Equal(7, rows.Items.Count);
            var row = (Grid)VisualTreeHelper.GetChild(rows.ItemContainerGenerator.ContainerFromIndex(0), 0);
            var inputs = row.Children.OfType<TextBox>().ToArray();
            Assert.Equal(new[] { "09:00", "09:50" }, inputs.Select(input => input.Text));
            inputs[0].Text = "08:15";
            inputs[1].Text = "08:55";
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, false);
            Drain(window);
            Assert.Equal(Visibility.Collapsed, panel.Visibility);
            ((RadioButton)window.FindName("SupplementChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            toggle.SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            Drain(window);
            Assert.True(session.Selected!.UseSupplementary);
            Assert.Equal(Visibility.Visible, panel.Visibility);
            Click(window, "AddButton"); Drain(window);
            Assert.False(toggle.IsChecked);
            ((ListBox)window.FindName("PeriodList")).SelectedIndex = 0;
            Drain(window);
            Assert.True(toggle.IsChecked);
            ((RadioButton)window.FindName("EmptyChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
            Drain(window);
            Assert.Equal(Visibility.Visible, panel.Visibility);
            Assert.Equal("수업이 있는 방학 날짜에 이 시각을 사용합니다. 날짜별로 정한 일과가 있으면 그 일과가 먼저입니다.",
                ((TextBlock)window.FindName("ScheduleNote")).Text);
            Assert.Null(Winter.Schedule);
            Click(window, "ApplyButton");
            Assert.True(session.IsApplied);
            Assert.True(target.Items[0].IsEmpty);
            var first = target.Items[0].Schedule!.Periods[0];
            Assert.Equal((new TimeOnly(8, 15), new TimeOnly(8, 55)), (first.Start, first.End));
            Assert.Null(target.Items[1].Schedule);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void NewVacationCopiesTheSemesterOnceAndKeepsTimeEditsWithSupplementaryClasses()
    {
        var schedule = VariablePeriodEditorTests.Schedule(10);
        var target = new RuntimeVacations(getBaseSchedule: () => schedule);
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        session.Add();
        var draft = session.Selected!;
        Assert.False(draft.UseSchedule);
        draft.UseSchedule = true;
        var rows = draft.ScheduleDraft.Rows;
        Assert.Equal(10, rows.Count);
        Assert.Equal("08:00", rows[0].StartText);
        Assert.Equal("17:50", rows[^1].EndText);
        Assert.False(draft.ScheduleDraft.CanAddPeriod);
        Assert.False(draft.ScheduleDraft.CanRemoveLastPeriod);
        rows[0].StartText = "07:45";
        draft.UseSupplementary = true;
        session.CopyBase();
        draft.AddLesson();
        draft.Lessons[0].SubjectText = "특강";
        draft.IsEmpty = true;
        draft.UseSchedule = false;
        draft.UseSupplementary = true;
        draft.UseSchedule = true;
        Assert.Equal("07:45", draft.ScheduleDraft.Rows[0].StartText);
        Assert.True(session.TryApply());
        var saved = Assert.Single(target.Items);
        Assert.Equal("특강", Assert.Single(saved.Lessons).Value.SubjectText);
        Assert.Equal("Monday-10", saved.Supplementary![SchoolDay.Monday, 10].Value.SubjectText);
        Assert.Equal(new TimeOnly(7, 45), saved.Schedule!.Periods[0].Start);
        Assert.Equal(new TimeOnly(8, 0), schedule.Periods[0].Start);
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void VacationTimeErrorsSelectTheNamedDraftAndBlockTheWholeListUntilCorrected(bool supplementary)
    {
        var writes = 0;
        var schedule = VariablePeriodEditorTests.Schedule(9);
        var target = new RuntimeVacations([Winter], _ => { writes++; return null; }, getBaseSchedule: () => schedule);
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Winter.End.AddDays(1));
        var winter = session.Selected!;
        winter.Name = " 겨울 특강 ";
        winter.UseSupplementary = supplementary;
        winter.UseSchedule = true;
        var rows = winter.ScheduleDraft.Rows;
        session.Add();
        var other = session.Selected!;
        other.Name = "봄";
        rows[7].StartText = rows[7].EndText = "";
        Assert.False(session.TryApply());
        Assert.Same(winter, session.Selected);
        Assert.Equal("'겨울 특강': 8교시 시작 시간이 올바르지 않습니다. 24시간제 HH:mm으로 입력하세요.", session.ErrorText);
        Assert.Equal("", rows[7].StartText);
        Assert.Equal("16:00", rows[8].StartText);
        rows[8].StartText = rows[8].EndText = "";
        rows[7].StartText = "15:00";
        Assert.False(session.TryApply());
        Assert.StartsWith("'겨울 특강': 8교시 종료 시간", session.ErrorText);
        rows[7].EndText = "15:50";
        rows[7].StartText = "14:49";
        Assert.False(session.TryApply());
        Assert.StartsWith("'겨울 특강': 7교시와 8교시", session.ErrorText);
        rows[7].StartText = rows[7].EndText = "";
        rows[6].EndText = "25:99";
        Assert.False(session.TryApply());
        Assert.StartsWith("'겨울 특강': 7교시 종료 시간", session.ErrorText);
        Assert.Equal("25:99", rows[6].EndText);
        Assert.False(session.IsClosed);
        Assert.Equal(0, writes);
        Assert.Same(Winter, Assert.Single(target.Items));
        rows[6].EndText = "14:50";
        Assert.True(session.TryApply());
        Assert.Equal(1, writes);
        Assert.Equal(7, target.Items[0].Schedule!.PeriodCount);
        Assert.Equal("봄", target.Items[1].Name);
    }

    [Fact]
    public void UnchangedVacationTimesPreserveExactHiddenTailAndEditingReplacesOnlyWithVisibleRows()
    {
        var times = new PeriodSchedule(VariablePeriodEditorTests.Schedule(10).Periods.Select(p =>
            new PeriodDefinition(p.PeriodNumber, p.Start.Add(TimeSpan.FromTicks(1)), p.End)));
        var target = new RuntimeVacations([Winter.WithSchedule(times)]);
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        var draft = session.Selected!;
        Assert.True(draft.UseSchedule);
        Assert.Equal(7, draft.ScheduleDraft.Rows.Count);
        draft.ScheduleDraft.Rows[0].StartText = "07:30";
        draft.ScheduleDraft.Rows[0].StartText = "08:00";
        draft.UseSupplementary = true;
        Assert.True(session.TryApply());
        Assert.Same(times, target.Items[0].Schedule);
        var edit = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        edit.Selected!.ScheduleDraft.Rows[0].StartText = "07:30";
        Assert.True(edit.TryApply());
        var saved = target.Items[0].Schedule!;
        Assert.Equal(7, saved.PeriodCount);
        Assert.Equal(new TimeOnly(7, 30), saved.Periods[0].Start);
        var longer = VariablePeriodEditorTests.Schedule(9);
        var expanded = new RuntimeVacations(target.Items, getBaseSchedule: () => longer);
        var reopen = new VacationEditSession(expanded, DayFixtures.Week(), () => Today);
        Assert.Equal(9, reopen.Selected!.ScheduleDraft.Rows.Count);
        Assert.All(reopen.Selected.ScheduleDraft.Rows.Skip(7), row =>
        {
            Assert.Empty(row.StartText);
            Assert.Empty(row.EndText);
        });
        Assert.True(reopen.TryApply());
        Assert.Same(saved, expanded.Items[0].Schedule);
    }

    [Fact]
    public void WholeListUsesApplicationDateAndRejectsNamedInvalidRangesBeforeOneSave()
    {
        var writes = 0;
        var target = new RuntimeVacations([Winter], _ => { writes++; return null; });
        var today = Today;
        var session = new VacationEditSession(target, DayFixtures.Week(), () => today);
        today = Winter.End;
        session.Add();
        var added = session.Selected!;
        Assert.Equal("방학", added.Name);
        Assert.Equal(today.ToDateTime(TimeOnly.MinValue), added.Start);
        Assert.Equal(added.Start, added.End);
        Assert.True(added.IsEmpty);
        added.Name = " 봄 ";
        added.End = added.Start!.Value.AddDays(-1);
        Assert.False(session.TryApply());
        Assert.Equal("'봄': 종료일이 시작일보다 빠릅니다.", session.ErrorText);
        added.End = added.Start.Value.AddDays(1);
        Assert.False(session.TryApply());
        Assert.Equal("'겨울'와(과) '봄'의 기간이 겹칩니다.", session.ErrorText);
        Assert.False(session.IsClosed);
        Assert.Same(added, session.Selected);
        Assert.Same(Winter, Assert.Single(target.Items));
        Assert.Equal(0, writes);
        added.Start = added.End;
        Assert.True(session.TryApply());
        Assert.True(session.IsApplied);
        Assert.False(session.TryApply());
        Assert.Equal(1, writes);
        Assert.Equal(Winter.VacationId, target.Items[0].VacationId);
        Assert.Equal("봄", target.Items[1].Name);
        Assert.True(target.Items[1].IsEmpty);
        Assert.Empty(target.Items[1].Lessons);
    }

    [Fact]
    public void IncompletePeriodBlocksOtherChangesAndCanBeCorrected()
    {
        var target = new RuntimeVacations([Winter]);
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        var draft = session.Selected!;
        draft.Name = " ";
        Assert.False(session.TryApply());
        draft.Name = new string('가', 81);
        Assert.False(session.TryApply());
        draft.Name = "겨울 보충";
        draft.Start = null;
        Assert.False(session.TryApply());
        Assert.Contains(draft.Name, session.ErrorText);
        Assert.Same(Winter, Assert.Single(target.Items));
        draft.Start = Today.ToDateTime(TimeOnly.MinValue);
        Assert.True(session.TryApply());
        Assert.Equal(draft.Name, Assert.Single(target.Items).Name);
    }

    [Fact]
    public void FailedSaveKeepsWeekAndLessonsForRetryThenEmptyDropsBothWithoutValidatingHiddenRows()
    {
        var fail = true;
        var refreshes = 0;
        var target = new RuntimeVacations([Winter], _ => fail ? "저장하지 못했습니다." : null, () => refreshes++);
        var week = DayFixtures.Week();
        var session = new VacationEditSession(target, week, () => Today);
        var draft = session.Selected!;
        draft.UseSupplementary = true;
        draft.AddLesson();
        draft.Lessons[0].PeriodNumber = 4;
        draft.Lessons[0].ClassText = " 1반 ";
        draft.Rows[0].SubjectText = " 보충\n수업 ";
        Assert.False(session.TryApply());
        Assert.Equal("저장하지 못했습니다.", session.ErrorText);
        Assert.Same(Winter, Assert.Single(target.Items));
        Assert.Equal(0, refreshes);
        Assert.False(session.IsClosed);
        Assert.Equal(" 보충\n수업 ", draft.Rows[0].SubjectText);
        Assert.Equal(" 1반 ", Assert.Single(draft.Lessons).ClassText);
        fail = false;
        Assert.True(session.TryApply());
        Assert.Equal(1, refreshes);
        var saved = Assert.Single(target.Items);
        Assert.Equal(4, Assert.Single(saved.Lessons).PeriodNumber);
        Assert.Equal(new("", " 1반 "), saved.Lessons[0].Value);
        Assert.Equal(" 보충\n수업 ", saved.Supplementary![SchoolDay.Monday, 1].Value.SubjectText);
        var reopen = new VacationEditSession(target, week, () => Today);
        Assert.Equal(" 보충\n수업 ", reopen.Selected!.Rows[0].SubjectText);
        var row = Assert.Single(reopen.Selected.Lessons);
        Assert.Equal(" 1반 ", row.ClassText);
        Assert.Equal(4, row.PeriodNumber);
        row.Date = null;
        reopen.Selected.IsEmpty = true;
        Assert.True(reopen.TryApply());
        Assert.Null(Assert.Single(target.Items).Supplementary);
        Assert.Empty(target.Items[0].Lessons);
    }

    [Fact]
    public void AddingCopiesWeekendOrMissingDateAndCapsPeriodWithoutCorrectingTheDraft()
    {
        var session = new VacationEditSession(new RuntimeVacations([Winter]), DayFixtures.Week(), () => Today);
        var draft = session.Selected!;
        draft.UseSupplementary = true;
        draft.Start = null;
        draft.AddLesson();
        var first = Assert.Single(draft.Lessons);
        Assert.Null(first.Date);
        Assert.Equal(1, first.PeriodNumber);
        draft.Start = Winter.End.ToDateTime(TimeOnly.MinValue);
        draft.Lessons.Clear();
        draft.AddLesson();
        first = Assert.Single(draft.Lessons);
        Assert.Equal(draft.Start, first.Date);
        first.PeriodNumber = PeriodSchedule.MinPeriods;
        draft.AddLesson();
        Assert.Equal(first.Date, draft.Lessons[1].Date);
        Assert.Equal(PeriodSchedule.MinPeriods, draft.Lessons[1].PeriodNumber);
        draft.Lessons[1].Date = null;
        draft.Lessons[1].PeriodNumber = 2;
        draft.AddLesson();
        Assert.Null(draft.Lessons[2].Date);
        Assert.Equal(3, draft.Lessons[2].PeriodNumber);
    }

    [Theory]
    [InlineData("missing")] [InlineData("weekend")] [InlineData("duplicate")] [InlineData("blank")]
    [InlineData("zero")] [InlineData("tooMany")] [InlineData("shortened")]
    public void InvalidLessonSelectsItsVacationAndNamesItsSlotUntilCorrected(string kind)
    {
        var date = new DateOnly(2027, 1, 5);
        var vacation = Winter.WithSupplementary(WeeklyTimetable.Empty()).WithLessons(
            [new(Today, 3, new("첫날", "")), new(date, 3, new("특강", ""))]);
        var writes = 0;
        var target = new RuntimeVacations([vacation], _ => { writes++; return null; });
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Winter.End.AddDays(1));
        var draft = session.Selected!;
        var row = draft.Lessons[1];
        switch (kind)
        {
            case "missing": row.Date = null; break;
            case "weekend": row.Date = draft.End; break;
            case "duplicate": row.Date = draft.Start; break;
            case "blank": row.SubjectText = ""; break;
            case "zero": row.PeriodNumber = 0; break;
            case "tooMany": row.PeriodNumber = PeriodSchedule.MinPeriods + 1; break;
            case "shortened": draft.End = date.AddDays(-1).ToDateTime(TimeOnly.MinValue); break;
        }
        session.Add();
        Assert.False(session.TryApply());
        Assert.Same(draft, session.Selected);
        Assert.Same(row, draft.Lessons[1]);
        Assert.Contains("겨울", session.ErrorText);
        Assert.Contains($"{row.PeriodNumber}교시", session.ErrorText);
        Assert.Contains(row.Date is { } day ? FormattableString.Invariant($"{day:yyyy-MM-dd}") : "날짜를 선택", session.ErrorText);
        Assert.False(session.IsClosed);
        Assert.Same(vacation, Assert.Single(target.Items));
        Assert.Equal(0, writes);
        draft.End = Winter.End.ToDateTime(TimeOnly.MinValue);
        row.Date = date.ToDateTime(TimeOnly.MinValue);
        row.PeriodNumber = 3;
        row.SubjectText = "수정";
        Assert.True(session.TryApply());
        Assert.Equal("수정", target.Items[0].Lessons[1].Value.SubjectText);
        Assert.Equal(1, writes);
    }

    [Theory]
    [InlineData(true)] [InlineData(false)]
    public void StaleSemesterOrListDoesNotWrite(bool switchSemester)
    {
        var id = Guid.NewGuid();
        var writes = 0;
        var target = new RuntimeVacations([Winter], _ => { writes++; return null; }) { GetSemesterId = () => id };
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        session.Selected!.Name = "다른 이름";
        if (switchSemester) id = Guid.NewGuid();
        else Assert.True(target.TryReplaceAll(target.Items, []));
        var current = target.Items;
        Assert.False(session.TryApply());
        Assert.Equal(switchSemester ? 0 : 1, writes);
        Assert.Same(current, target.Items);
        Assert.NotEmpty(session.ErrorText);
        Assert.Equal("다른 이름", session.Selected.Name);
    }

    [Fact]
    public void SemesterSwitchRejectsOpenVacationEditorWithoutChangingEitherSemester()
    {
        using var temp = new TempProfile();
        using var store = new JsonProfileStore(temp.Directory);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var session = new VacationEditSession(runtime.Vacations, runtime.Timetable.CommittedTimetable, () => Today);
        session.Add();
        Assert.Null(runtime.Semesters.Create("새 학기", true));
        var current = runtime.Session.Current;
        var bytes = File.ReadAllBytes(temp.File);
        Assert.False(session.TryApply());
        Assert.Same(current, runtime.Session.Current);
        Assert.All(current.SemesterSets, semester => Assert.Empty(semester.Vacations));
        Assert.Equal(bytes, File.ReadAllBytes(temp.File));
    }

    [Theory]
    [InlineData("CancelButton")] [InlineData("Close")] [InlineData("ApplyButton")]
    public void DeleteIsOnlyPublishedOnApply(string finish) => HighlightTestDispatcher.Run(() =>
    {
        var writes = 0;
        var target = new RuntimeVacations([Winter], _ => { writes++; return null; });
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        var window = new VacationEditorWindow(session);
        Drain(window);
        Assert.True(((Button)window.FindName("CancelButton")).IsCancel);
        Click(window, "DeleteButton");
        Assert.Empty(session.Periods);
        Assert.Same(Winter, Assert.Single(target.Items));
        Assert.Equal(0, writes);
        if (finish == "Close") window.Close(); else Click(window, finish);
        Assert.True(session.IsClosed);
        Assert.Equal(finish == "ApplyButton", session.IsApplied);
        Assert.Equal(session.IsApplied ? 1 : 0, writes);
        if (session.IsApplied) Assert.Empty(target.Items);
        else Assert.Same(Winter, Assert.Single(target.Items));
    });

    [Fact]
    public void DatePickerErrorLeavesTheNewPeriodSelectedForCorrection() => HighlightTestDispatcher.Run(() =>
    {
        var target = new RuntimeVacations();
        var session = new VacationEditSession(target, DayFixtures.Week(), () => Today);
        var window = new VacationEditorWindow(session);
        Drain(window);
        Assert.False(((Button)window.FindName("DeleteButton")).IsEnabled);
        Click(window, "AddButton"); Drain(window);
        var start = (DatePicker)window.FindName("StartInput");
        var end = (DatePicker)window.FindName("EndInput");
        Assert.True(start.IsEnabled);
        Assert.Equal(Today.ToDateTime(TimeOnly.MinValue), start.SelectedDate);
        Assert.Equal(start.SelectedDate, end.SelectedDate);
        start.SelectedDate = start.SelectedDate!.Value.AddDays(1);
        Click(window, "ApplyButton"); Drain(window);
        Assert.Equal("'방학': 종료일이 시작일보다 빠릅니다.", session.ErrorText);
        Assert.False(session.IsClosed);
        Assert.Empty(target.Items);
        end.SelectedDate = Winter.End.ToDateTime(TimeOnly.MinValue);
        Click(window, "ApplyButton");
        var saved = Assert.Single(target.Items);
        Assert.Equal(Today.AddDays(1), saved.Start);
        Assert.Equal(Winter.End, saved.End);
    });

    [Fact]
    public void AddCopyAndSwitchModesDaysAndPeriodsKeepAllTypedCellsUntilApply() => HighlightTestDispatcher.Run(() =>
    {
        var week = DayFixtures.Week();
        var target = new RuntimeVacations([Winter]);
        var session = new VacationEditSession(target, week, () => Winter.End.AddDays(1));
        var window = new VacationEditorWindow(session);
        Click(window, "AddButton"); Drain(window);
        var list = (ListBox)window.FindName("PeriodList");
        var panel = (FrameworkElement)window.FindName("SupplementPanel");
        Assert.Equal(1, list.SelectedIndex);
        Assert.Equal(Visibility.Collapsed, panel.Visibility);
        ((TextBox)window.FindName("NameInput")).Text = "봄방학";
        ((RadioButton)window.FindName("SupplementChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Drain(window);
        Assert.Equal(Visibility.Visible, panel.Visibility);
        Assert.Null(window.FindName("PeriodCount"));
        Assert.Equal("매주 반복", ((TextBlock)window.FindName("WeeklyHeading")).Text);
        Assert.Equal("특정 날짜 수업", ((TextBlock)window.FindName("LessonHeading")).Text);
        Assert.Equal("수업 추가", ((Button)window.FindName("AddLessonButton")).Content);
        Click(window, "AddLessonButton"); Drain(window);
        var lessons = (ItemsControl)window.FindName("LessonRows");
        Assert.Single(lessons.Items.Cast<object>());
        Click(window, "CopyButton");
        var days = (ComboBox)window.FindName("Weekday");
        Assert.Equal(WeeklyTimetable.DayCount, days.Items.Count);
        days.SelectedIndex = (int)SchoolDay.Friday; Drain(window);
        var rows = (ItemsControl)window.FindName("TimetableRows");
        Assert.Equal(PeriodSchedule.MinPeriods, rows.Items.Count);
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(800, 680)); root.Arrange(new Rect(0, 0, 800, 680)); root.UpdateLayout(); Drain(window);
        var lesson = (Grid)VisualTreeHelper.GetChild(lessons.ItemContainerGenerator.ContainerFromIndex(0), 0);
        var period = Assert.Single(lesson.Children.OfType<ComboBox>());
        Assert.Equal(Enumerable.Range(1, PeriodSchedule.MinPeriods), period.Items.Cast<int>());
        Assert.Equal(1, period.SelectedItem);
        var date = Assert.Single(lesson.Children.OfType<DatePicker>());
        Assert.Equal(session.Selected!.Start, date.SelectedDate);
        var nextDay = Winter.End.AddDays(2);
        ((DatePicker)window.FindName("EndInput")).SelectedDate = nextDay.ToDateTime(TimeOnly.MinValue);
        date.SelectedDate = nextDay.ToDateTime(TimeOnly.MinValue);
        period.SelectedItem = 4;
        var lessonFields = lesson.Children.OfType<TextBox>().ToArray();
        lessonFields[0].Text = "특강"; lessonFields[1].Text = " 3반 "; Drain(window);
        Click(window, "AddLessonButton"); Drain(window);
        root.UpdateLayout();
        Assert.Equal(5, session.Selected.Lessons[1].PeriodNumber);
        Assert.Equal(date.SelectedDate, session.Selected.Lessons[1].Date);
        var second = (Grid)VisualTreeHelper.GetChild(lessons.ItemContainerGenerator.ContainerFromIndex(1), 0);
        Assert.Single(second.Children.OfType<Button>()).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Drain(window);
        Assert.Single(session.Selected.Lessons);
        var first = rows.ItemContainerGenerator.ContainerFromIndex(0);
        var fields = ((Grid)VisualTreeHelper.GetChild(first, 0)).Children.OfType<TextBox>().ToArray();
        Assert.Equal(2, fields.Length);
        Assert.All(fields, field => Assert.True(field.AcceptsReturn));
        Assert.Equal("Friday-1", fields[0].Text);
        fields[0].Text = "물리"; fields[1].Text = " 2반 "; Drain(window);
        days.SelectedIndex = (int)SchoolDay.Tuesday; Drain(window);
        Assert.Equal("Tuesday-1", session.Selected!.Rows[0].SubjectText);
        ((RadioButton)window.FindName("EmptyChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Drain(window);
        Assert.Equal(Visibility.Collapsed, panel.Visibility);
        list.SelectedIndex = 0; Drain(window);
        Assert.Equal("겨울", session.Selected!.Name);
        list.SelectedIndex = 1; Drain(window);
        Assert.Equal(4, Assert.Single(session.Selected!.Lessons).PeriodNumber);
        Assert.Equal((int)SchoolDay.Tuesday, days.SelectedIndex);
        Assert.Equal("봄방학", session.Selected!.Name);
        ((RadioButton)window.FindName("SupplementChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Drain(window);
        root.UpdateLayout();
        var restored = (Grid)VisualTreeHelper.GetChild(lessons.ItemContainerGenerator.ContainerFromIndex(0), 0);
        Assert.Equal(4, Assert.Single(restored.Children.OfType<ComboBox>()).SelectedItem);
        Assert.Equal(nextDay.ToDateTime(TimeOnly.MinValue), Assert.Single(restored.Children.OfType<DatePicker>()).SelectedDate);
        Assert.Same(Winter, Assert.Single(target.Items));
        Click(window, "ApplyButton");
        Assert.True(session.IsApplied);
        var saved = target.Items[1];
        Assert.Equal("봄방학", saved.Name);
        Assert.Equal(4, Assert.Single(saved.Lessons).PeriodNumber);
        Assert.Equal(nextDay, saved.Lessons[0].Date);
        Assert.Equal(new("특강", " 3반 "), saved.Lessons[0].Value);
        Assert.Equal(new("물리", " 2반 "), saved.Supplementary![SchoolDay.Friday, 1].Value);
        Assert.Equal(week[SchoolDay.Monday, 1].Value, saved.Supplementary[SchoolDay.Monday, 1].Value);
        Assert.Equal("Friday-1", week[SchoolDay.Friday, 1].Value.SubjectText);
    });

    private static void Click(Window window, string name) =>
        ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static void Drain(Window window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}
