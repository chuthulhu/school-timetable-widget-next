using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.Persistence;
using SchoolTimetableWidget.Desktop.Infrastructure.Persistence;
using SchoolTimetableWidget.Tests.Persistence;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;
using SchoolTimetableWidget.Desktop.Features.CurrentStatus;
using SchoolTimetableWidget.Desktop.Features.Timetable;
using SchoolTimetableWidget.Tests.Time;
using SchoolTimetableWidget.Tests.Timetable;
namespace SchoolTimetableWidget.Tests.DateOverrides;

// Unshown STA objects/events/bindings; no keyboard, IME, focus, pixels or native-X claim.
public class DateOverrideViewTests
{
    [Theory]
    [InlineData(7, Visibility.Collapsed)]
    [InlineData(8, Visibility.Visible)]
    [InlineData(10, Visibility.Visible)]
    public void MissingTimeNoteFollowsVisibleRows(int visible, Visibility expected) => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides();
        var schedule = SchoolDays.VariablePeriodTests.Schedule(visible);
        var editor = new DateOverrideEditor(store, DayFixtures.Week, () => schedule, _ => { });
        var window = new DateOverrideEditorWindow(editor, DayFixtures.Monday);
        try
        {
            Click(window, "BeginButton");
            ((CheckBox)window.FindName("ScheduleToggle")).IsChecked = true;
            Layout((FrameworkElement)window.Content);
            var note = Assert.Single(Descendants<TextBlock>((FrameworkElement)window.Content),
                block => block.Text == "시각이 없는 교시는 이 날 수업으로 계산하지 않습니다.");
            Assert.Equal(expected, note.Visibility);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void DateScheduleExplainsFallbackAndCopiesVacationTimes() => HighlightTestDispatcher.Run(() =>
    {
        var date = DayFixtures.Monday;
        var vacation = new VacationPeriod(Guid.NewGuid(), "방학", date, date, null, schedule: DayFixtures.ShortSchedule());
        var store = new RuntimeDateOverrides();
        var editor = new DateOverrideEditor(store, DayFixtures.Week, DayFixtures.Schedule, _ => { }, _ => vacation);
        var window = new DateOverrideEditorWindow(editor, date);
        try
        {
            Click(window, "BeginButton"); Layout((FrameworkElement)window.Content);
            Assert.Contains(Descendants<TextBlock>((FrameworkElement)window.Content),
                block => block.Text.Contains("체크 해제 후 적용하면 방학 일과 또는 기본 일과로 돌아갑니다."));
            ((CheckBox)window.FindName("ScheduleToggle")).IsChecked = true;
            Drain(window);
            Assert.Equal("13:00", window.Session!.ScheduleDraft.Rows[4].StartText);
            Click(window, "ApplyButton");
            Assert.Same(vacation.Schedule, store.Get(date)!.Schedule);
            var reopen = editor.CreateSession(date);
            reopen.UseSchedule = false;
            Assert.True(reopen.TryApply());
            Assert.Null(store.Get(date));
        }
        finally { window.Close(); }
    });

    [Fact]
    public void DateSelectionLocksTargetAndBothIndependentTogglesBindCompleteDrafts() => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides(); var refreshes = 0;
        var editor = new DateOverrideEditor(store, DayFixtures.Week, DayFixtures.Schedule, _ => refreshes++);
        var window = new DateOverrideEditorWindow(editor, DayFixtures.Monday);
        try
        {
            Layout((FrameworkElement)window.Content);
            var picker = (DatePicker)window.FindName("DateInput");
            Assert.Equal(DayFixtures.Monday.ToDateTime(TimeOnly.MinValue), picker.SelectedDate);
            Assert.False(((Button)window.FindName("ApplyButton")).IsEnabled);
            Click(window, "BeginButton"); Layout((FrameworkElement)window.Content);
            Assert.False(picker.IsEnabled); Assert.NotNull(window.Session);
            Assert.Equal(7, ((ItemsControl)window.FindName("TimetableRows")).Items.Count);
            Assert.Equal(7, ((ItemsControl)window.FindName("ScheduleRows")).Items.Count);
            var timetable = (RadioButton)window.FindName("DirectChoice"); var schedule = (CheckBox)window.FindName("ScheduleToggle");
            Assert.True(((RadioButton)window.FindName("DefaultChoice")).IsChecked);
            Assert.False(((ItemsControl)window.FindName("TimetableRows")).IsEnabled);
            Assert.False(((ComboBox)window.FindName("SourceDay")).IsEnabled);
            Assert.False(timetable.IsChecked); Assert.False(schedule.IsChecked);
            timetable.SetCurrentValue(ToggleButton.IsCheckedProperty, true); schedule.IsChecked = true; Drain(window);
            Assert.True(((ItemsControl)window.FindName("TimetableRows")).IsEnabled);
            Assert.True(window.Session.UseTimetable); Assert.True(window.Session.UseSchedule);
            var fields = Descendants<TextBox>((ItemsControl)window.FindName("TimetableRows")).ToArray();
            Assert.Equal(14, fields.Length); Assert.All(fields, f => Assert.True(f.AcceptsReturn));
            fields[0].Text = "한글\n수업"; fields[1].Text = " 반 "; Drain(window);
            var times = Descendants<TextBox>((ItemsControl)window.FindName("ScheduleRows")).ToArray();
            Assert.Equal(14, times.Length); times[8].Text = "invalid"; Drain(window);
            Click(window, "ApplyButton"); Drain(window);
            Assert.Null(store.Get(DayFixtures.Monday)); Assert.NotEmpty(((TextBlock)window.FindName("ErrorMessage")).Text);
            times[8].Text = "13:00"; times[9].Text = "13:50"; Drain(window); Click(window, "ApplyButton");
            Assert.True(window.Session.IsApplied); Assert.Equal(1, refreshes);
            Assert.Equal("한글\n수업", store.Get(DayFixtures.Monday)!.Timetable![1].SubjectText);
            Assert.Equal(" 반 ", store.Get(DayFixtures.Monday)!.Timetable![1].ClassText);
            Assert.Null(store.Get(DayFixtures.Monday)!.TimetableSourceDay);
        }
        finally { window.Close(); }
    });
    [Fact]
    public void LinkReopensWithResolvedRowsAndDefaultKeepsIndependentTimes() => HighlightTestDispatcher.Run(() =>
    {
        var date = DayFixtures.Monday.AddDays(2);
        var store = new RuntimeDateOverrides([new(date, DayFixtures.Day(), DayFixtures.ShortSchedule())]);
        var editor = new DateOverrideEditor(store, DayFixtures.Week, DayFixtures.Schedule, _ => { });
        var window = new DateOverrideEditorWindow(editor, date);
        Click(window, "BeginButton"); Layout((FrameworkElement)window.Content);
        Assert.True(((RadioButton)window.FindName("DirectChoice")).IsChecked);
        ((RadioButton)window.FindName("LinkedChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Drain(window);
        var source = (ComboBox)window.FindName("SourceDay");
        Assert.True(source.IsEnabled);
        Assert.Equal(WeeklyTimetable.DayCount, source.Items.Count);
        Assert.Equal(new[] { "월", "화", "수", "목", "금" }, source.Items.Cast<WeekdayChoice>().Select(d => d.Label));
        Assert.False(((ItemsControl)window.FindName("TimetableRows")).IsEnabled);
        source.SelectedIndex = (int)SchoolDay.Friday;
        Click(window, "ApplyButton");
        var link = store.Get(date)!;
        Assert.Null(link.Timetable);
        Assert.Equal(SchoolDay.Friday, link.TimetableSourceDay);
        Assert.Equal(DayFixtures.ShortSchedule().Periods.Select(p => (p.Start, p.End)), link.Schedule!.Periods.Select(p => (p.Start, p.End)));

        window = new DateOverrideEditorWindow(editor, date);
        Click(window, "BeginButton"); Layout((FrameworkElement)window.Content);
        Assert.True(((RadioButton)window.FindName("LinkedChoice")).IsChecked);
        Assert.Equal((int)SchoolDay.Friday, ((ComboBox)window.FindName("SourceDay")).SelectedIndex);
        Assert.Equal("Friday-1", window.Session!.TimetableRows[0].SubjectText);
        ((RadioButton)window.FindName("DefaultChoice")).SetCurrentValue(ToggleButton.IsCheckedProperty, true);
        Click(window, "ApplyButton");
        Assert.False(store.Get(date)!.HasTimetable);
        Assert.Equal(link.Schedule.Periods.Select(p => (p.Start, p.End)), store.Get(date)!.Schedule!.Periods.Select(p => (p.Start, p.End)));
    });

    [Theory]
    [InlineData(false, false, "", "")]
    [InlineData(false, true, "Friday-1", "Friday-3")]
    [InlineData(true, false, "월 보충", "날짜 수업")]
    [InlineData(true, true, "금 보충", "")]
    public void DirectDraftStartsFromDisplayedVacationDateEvenOutsideViewedWeek(bool classes, bool linked,
        string subject, string third)
    {
        using var temp = new TempProfile(); using var store = new JsonProfileStore(temp.Directory);
        var runtime = new ProfileRuntime(new(store), () => { }, _ => { });
        var date = DayFixtures.Monday;
        runtime.Timetable.UpdateCurrent(date.AddDays(10), null);
        Assert.True(runtime.Timetable.TryReplaceTimetable(runtime.Timetable.CommittedTimetable, DayFixtures.Week()));
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 1, new("월 보충", "A"))
            .WithCellValue(SchoolDay.Friday, 1, new("금 보충", "B"));
        Assert.True(runtime.Vacations.TryReplaceAll(runtime.Vacations.Items,
            [new(Guid.NewGuid(), "방학", date, date, classes ? week : null,
                classes ? [new(date, 3, new("날짜 수업", ""))] : null)]));
        if (linked) Assert.True(runtime.Overrides.TryReplace(date, null, new(date, null, null, SchoolDay.Friday)));
        var session = runtime.DateEditor.CreateSession(date);
        Assert.Equal(subject, session.TimetableRows[0].SubjectText);
        Assert.Equal(third, session.TimetableRows[2].SubjectText);
        session.UseTimetable = true;
        Assert.True(session.TryApply());
        var entry = runtime.Overrides.Get(date)!;
        Assert.Null(entry.TimetableSourceDay);
        Assert.Equal(subject, entry.Timetable![1].SubjectText);
        Assert.Equal(third, entry.Timetable[3].SubjectText);
    }

    [Fact]
    public void FailedLinkedSaveKeepsChoiceAndRejectsChangedVacationOnRetry()
    {
        var date = DayFixtures.Monday;
        var vacation = new VacationPeriod(Guid.NewGuid(), "겨울", date, date, null, null);
        var attempts = 0;
        var store = new RuntimeDateOverrides(persist: _ => { attempts++; return "저장하지 못했습니다."; });
        var editor = new DateOverrideEditor(store, DayFixtures.Week, DayFixtures.Schedule,
            _ => throw new Exception("No refresh"), _ => vacation);
        var draft = editor.CreateSession(date);
        draft.UseLinked = true;
        draft.SourceDay = SchoolDay.Friday;
        Assert.False(draft.TryApply());
        Assert.Equal("저장하지 못했습니다.", draft.ErrorText);
        Assert.False(draft.IsClosed);
        Assert.True(draft.UseLinked);
        Assert.Equal(SchoolDay.Friday, draft.SourceDay);
        vacation = null;
        Assert.False(draft.TryApply());
        Assert.Contains("변경", draft.ErrorText);
        Assert.Null(store.Get(date));
        Assert.Equal(1, attempts);
    }

    [Fact]
    public void RemoveLinkedTimetableResetsChoiceButOnlyApplyClearsTheEntry() => HighlightTestDispatcher.Run(() =>
    {
        var link = new DateSpecificOverride(DayFixtures.Monday, null, DayFixtures.Schedule(), SchoolDay.Monday);
        var store = new RuntimeDateOverrides([link]);
        var window = new DateOverrideEditorWindow(new(store, DayFixtures.Week, DayFixtures.Schedule, _ => { }), link.Date);
        Click(window, "BeginButton"); Layout((FrameworkElement)window.Content);
        Click(window, "RemoveButton"); Drain(window);
        Assert.True(((RadioButton)window.FindName("DefaultChoice")).IsChecked);
        Assert.False(((CheckBox)window.FindName("ScheduleToggle")).IsChecked);
        Assert.Same(link, store.Get(link.Date));
        Click(window, "ApplyButton");
        Assert.Null(store.Get(link.Date));
    });
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void CancelButtonOrProgrammaticCloseDiscardsBothDrafts(bool cancel) => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides();
        var window = new DateOverrideEditorWindow(new(store, DayFixtures.Week, DayFixtures.Schedule, _ => throw new Exception()), DayFixtures.Monday);
        Click(window, "BeginButton"); var session = window.Session!;
        session.UseSchedule = session.UseTimetable = true; session.TimetableRows[0].SubjectText = "draft";
        Assert.True(((Button)window.FindName("CancelButton")).IsCancel);
        Assert.False(((Button)window.FindName("ApplyButton")).IsDefault);
        if (cancel) Click(window, "CancelButton"); else window.Close();
        Assert.True(session.IsClosed); Assert.False(session.IsApplied); Assert.Null(store.Get(DayFixtures.Monday));
    });
    [Fact]
    public void WeekendRejectedAndExplicitDateChangeDiscardsUnappliedDraft() => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides();
        var window = new DateOverrideEditorWindow(new(store, DayFixtures.Week, DayFixtures.Schedule, _ => { }), new(2026, 9, 12));
        try
        {
            Click(window, "BeginButton"); Assert.Null(window.Session);
            Assert.Contains("주말", ((TextBlock)window.FindName("DateError")).Text);
            var picker = (DatePicker)window.FindName("DateInput"); picker.SelectedDate = new DateTime(2026, 9, 17);
            Click(window, "BeginButton"); var first = window.Session!;
            first.UseTimetable = true; first.TimetableRows[0].SubjectText = "discard";
            Click(window, "ChangeDateButton"); Assert.True(first.IsClosed); Assert.True(picker.IsEnabled);
            picker.SelectedDate = new DateTime(2026, 9, 18); Click(window, "BeginButton");
            Assert.Equal(new DateOnly(2026, 9, 18), window.Session!.Date);
            Assert.Equal("Friday-1", window.Session.TimetableRows[0].SubjectText);
            Assert.Null(store.Get(new(2026, 9, 17)));
        }
        finally { window.Close(); }
    });
    [Fact]
    public void RemoveAllRequiresExplicitApplyAndThenReturnsToBase() => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides(); var original = new DateSpecificOverride(DayFixtures.Monday, DayFixtures.Day(), DayFixtures.ShortSchedule());
        store.TryReplace(original.Date, null, original);
        var window = new DateOverrideEditorWindow(new(store, DayFixtures.Week, DayFixtures.Schedule, _ => { }), original.Date);
        try
        {
            Click(window, "BeginButton"); Click(window, "RemoveButton");
            Assert.False(window.Session!.UseTimetable); Assert.False(window.Session.UseSchedule);
            Assert.Same(original, store.Get(original.Date));
            Click(window, "ApplyButton"); Assert.Null(store.Get(original.Date)); Assert.True(window.Session.IsApplied);
        }
        finally { window.Close(); }
    });
    [Fact]
    public void DateAndLunchMenusBindSuppliedRuntimeAndUpdateHeaderWithoutNativeInput() => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides(); var vm = new WeeklyTimetableViewModel(DayFixtures.Week());
        var clock = new FakeApplicationClock(DayFixtures.Time()); var header = new CurrentStatusHeaderViewModel();
        CurrentStatusRefreshLoop? loop = null; var option = new LunchPresentationOption(() => loop!.RefreshNow());
        using (loop = new(clock, date => EffectiveDayResolver.Resolve(date, vm.CommittedTimetable, DayFixtures.Schedule(), store.Get(date)), header, vm, () => option.Enabled))
        {
            loop.RefreshNow();
            var view = new WeeklyTimetableView { DataContext = vm, LunchOption = option,
                DateEditor = new(store, () => vm.CommittedTimetable, DayFixtures.Schedule, _ => loop.RefreshNow()), GetCurrentDate = () => loop.CurrentDate };
            view.ContextMenu.PlacementTarget = view; Layout(view.ContextMenu);
            var edit = Assert.Single(SchoolTimetableWidget.Desktop.Features.WidgetMenu.WidgetContextMenu.AllItems(view.ContextMenu), m => m.Command == DateOverrideCommands.Edit);
            var lunch = Assert.Single(SchoolTimetableWidget.Desktop.Features.WidgetMenu.WidgetContextMenu.AllItems(view.ContextMenu), m => m.Command == DateOverrideCommands.Lunch);
            Assert.Same(view, edit.CommandTarget);
            Assert.True(DateOverrideCommands.Edit.CanExecute(null, view)); Assert.True(lunch.IsCheckable); Assert.False(lunch.IsChecked);
            DateOverrideCommands.Lunch.Execute(null, view); Drain(view);
            Assert.True(option.Enabled); Assert.True(lunch.IsChecked); Assert.StartsWith("점심시간", header.StatusText);
            Assert.Equal(2, clock.ReadCount); Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
            DateOverrideCommands.Lunch.Execute(null, view); Drain(view);
            Assert.False(lunch.IsChecked); Assert.StartsWith("쉬는시간", header.StatusText);
        }
    });
    [Fact]
    public void EffectiveProjectionUsesStableControlsAndLunchHighlightDoesNotAlterGeometry() => HighlightTestDispatcher.Run(() =>
    {
        var store = new RuntimeDateOverrides(); var week = DayFixtures.Week(); var vm = new WeeklyTimetableViewModel(week);
        var entry = new DateSpecificOverride(DayFixtures.Monday, DayFixtures.Day(), null); store.TryReplace(entry.Date, null, entry);
        vm.ConfigureDateOverrides(store.Get);
        var clock = new FakeApplicationClock(DayFixtures.Time()); var header = new CurrentStatusHeaderViewModel();
        using var loop = new CurrentStatusRefreshLoop(clock, date => EffectiveDayResolver.Resolve(date, week, DayFixtures.Schedule(), store.Get(date)), header, vm, () => true);
        vm.Editor.DateEditor = new(store, () => week, DayFixtures.Schedule, _ => loop.RefreshNow());
        loop.RefreshNow(); var view = new WeeklyTimetableView { DataContext = vm }; Layout(view);
        var controls = Descendants<TimetableCellControl>(view).ToArray(); Assert.Equal(35, controls.Length);
        var rectangles = controls.Select(c => new Rect(c.TranslatePoint(new Point(), view), c.RenderSize)).ToArray();
        Assert.StartsWith("점심시간", header.StatusText); Assert.DoesNotContain(vm.Cells, c => c.IsCurrent);
        clock.CurrentSnapshot = DayFixtures.Time(7, 14, 0); loop.RefreshNow(); Layout(view);
        Assert.Same(vm.Cells[20], Assert.Single(vm.Cells, c => c.IsCurrent));
        Assert.Equal(controls, Descendants<TimetableCellControl>(view));
        Assert.Equal(rectangles, controls.Select(c => new Rect(c.TranslatePoint(new Point(), view), c.RenderSize)));
        var session = vm.Editor.BeginEdit(vm.Cells[20]); var dialog = new CellEditorWindow(session);
        try
        {
            Layout((FrameworkElement)dialog.Content);
            Assert.Contains(Descendants<TextBlock>((FrameworkElement)dialog.Content), t => t.Text.Contains("편집 대상: 2026년 09월 07일"));
        }
        finally { dialog.Close(); }
    });
    private static void Click(Window window, string name) => ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    private static void Drain(DispatcherObject obj) => obj.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    private static void Layout(FrameworkElement root)
    { Drain(root); root.Measure(new Size(760, 800)); root.Arrange(new Rect(0, 0, 760, 800)); root.UpdateLayout(); Drain(root); }
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T item) yield return item;
            foreach (var descendant in Descendants<T>(child)) yield return descendant;
        }
    }
}
