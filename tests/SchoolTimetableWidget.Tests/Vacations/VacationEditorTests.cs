using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Features.Vacations;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.DateOverrides;
using SchoolTimetableWidget.Tests.Persistence;
using SchoolTimetableWidget.Tests.Timetable;

namespace SchoolTimetableWidget.Tests.Vacations;

public class VacationEditorTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly VacationPeriod Winter = new(Guid.NewGuid(), "겨울", Today, new(2027, 2, 28), null, null);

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
        Assert.Null(target.Items[1].ActivePeriodCount);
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
    public void FailedSaveKeepsSupplementAndCountForRetryThenEmptyDropsBoth()
    {
        var fail = true;
        var refreshes = 0;
        var target = new RuntimeVacations([Winter], _ => fail ? "저장하지 못했습니다." : null, () => refreshes++);
        var week = DayFixtures.Week();
        var session = new VacationEditSession(target, week, () => Today);
        var draft = session.Selected!;
        draft.UseSupplementary = true;
        draft.ActivePeriodCount = 4;
        draft.Rows[0].SubjectText = " 보충\n수업 ";
        Assert.False(session.TryApply());
        Assert.Equal("저장하지 못했습니다.", session.ErrorText);
        Assert.Same(Winter, Assert.Single(target.Items));
        Assert.Equal(0, refreshes);
        Assert.False(session.IsClosed);
        Assert.Equal(" 보충\n수업 ", draft.Rows[0].SubjectText);
        fail = false;
        Assert.True(session.TryApply());
        Assert.Equal(1, refreshes);
        var saved = Assert.Single(target.Items);
        Assert.Equal(4, saved.ActivePeriodCount);
        Assert.Equal(" 보충\n수업 ", saved.Supplementary![SchoolDay.Monday, 1].Value.SubjectText);
        var reopen = new VacationEditSession(target, week, () => Today);
        Assert.Equal(" 보충\n수업 ", reopen.Selected!.Rows[0].SubjectText);
        reopen.Selected.IsEmpty = true;
        Assert.True(reopen.TryApply());
        Assert.Null(Assert.Single(target.Items).Supplementary);
        Assert.Null(target.Items[0].ActivePeriodCount);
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
        var count = (ComboBox)window.FindName("PeriodCount");
        Assert.Equal(Enumerable.Range(1, WeeklyTimetable.PeriodCount), count.Items.Cast<int>());
        count.SelectedItem = 4;
        Click(window, "CopyButton");
        var days = (ComboBox)window.FindName("Weekday");
        Assert.Equal(WeeklyTimetable.DayCount, days.Items.Count);
        days.SelectedIndex = (int)SchoolDay.Friday; Drain(window);
        var rows = (ItemsControl)window.FindName("TimetableRows");
        Assert.Equal(WeeklyTimetable.PeriodCount, rows.Items.Count);
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(800, 680)); root.Arrange(new Rect(0, 0, 800, 680)); root.UpdateLayout(); Drain(window);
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
        Assert.Equal(4, count.SelectedItem);
        Assert.Equal((int)SchoolDay.Tuesday, days.SelectedIndex);
        Assert.Equal("봄방학", session.Selected!.Name);
        ((RadioButton)window.FindName("SupplementChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Drain(window);
        Assert.Same(Winter, Assert.Single(target.Items));
        Click(window, "ApplyButton");
        Assert.True(session.IsApplied);
        var saved = target.Items[1];
        Assert.Equal("봄방학", saved.Name);
        Assert.Equal(4, saved.ActivePeriodCount);
        Assert.Equal(new("물리", " 2반 "), saved.Supplementary![SchoolDay.Friday, 1].Value);
        Assert.Equal(week[SchoolDay.Monday, 1].Value, saved.Supplementary[SchoolDay.Monday, 1].Value);
        Assert.Equal("Friday-1", week[SchoolDay.Friday, 1].Value.SubjectText);
    });

    private static void Click(Window window, string name) =>
        ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static void Drain(Window window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}
