using SchoolTimetableWidget.Core.Features.Periods;
using SchoolTimetableWidget.Core.Features.SchoolDays;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.DateOverrides;
using SchoolTimetableWidget.Desktop.Features.PeriodScheduleEditing;
using SchoolTimetableWidget.Desktop.Features.Vacations;

namespace SchoolTimetableWidget.Tests.PeriodScheduleEditing;

public class VariablePeriodEditorTests
{
    internal static PeriodSchedule Schedule(int count) => new(Enumerable.Range(1, count)
        .Select(p => new PeriodDefinition(p, new TimeOnly(7 + p, 0), new TimeOnly(7 + p, 50))));

    [Fact]
    public void AddRemoveSuggestTimesRespectLimitsAndNoticeDoesNotBlockApply()
    {
        PeriodSchedule? saved = null;
        var session = new PeriodScheduleEditSession(Schedule(8), value => { saved = value; return true; },
            hasHiddenContent: count => count < 8);
        session.RemoveLastPeriod();
        Assert.False(session.CanRemoveLastPeriod);
        Assert.Equal("8교시 이후에 적어 둔 수업이 숨겨집니다. 교시를 다시 늘리면 돌아옵니다.", session.HiddenContentNotice);
        Assert.True(session.TryCreateCandidate(out _));
        Assert.Empty(session.ErrorText);
        session.AddPeriod();
        Assert.Empty(session.HiddenContentNotice);
        Assert.Equal("15:00", session.Rows[7].StartText);
        Assert.Equal("15:50", session.Rows[7].EndText);
        session.AddPeriod(); session.AddPeriod(); session.AddPeriod();
        Assert.Equal(10, session.Rows.Count);
        Assert.False(session.CanAddPeriod);
        Assert.True(session.TryApply());
        Assert.Equal(10, saved!.PeriodCount);
    }

    [Theory]
    [InlineData("bad")] [InlineData("23:10")] [InlineData("23:00")]
    public void NewPeriodLeavesBothFieldsBlankWhenSuggestionCannotFit(string end)
    {
        var session = new PeriodScheduleEditSession(Schedule(7), _ => true);
        session.Rows[6].EndText = end;
        session.AddPeriod();
        Assert.Empty(session.Rows[7].StartText);
        Assert.Empty(session.Rows[7].EndText);
    }

    [Fact]
    public void FailedSaveRetainsAddedRowsAndCommittedCount()
    {
        var runtime = new RuntimePeriodSchedule(Schedule(7), _ => "저장 실패");
        var session = new PeriodScheduleEditor(runtime, () => throw new Exception()).CreateSession();
        session.AddPeriod();
        Assert.False(session.TryApply());
        Assert.Equal(8, session.Rows.Count);
        Assert.Equal(7, runtime.Current.PeriodCount);
        Assert.False(session.IsClosed);
    }

    [Fact]
    public void DateVisibleEditPreservesHiddenDayAndUnchangedScheduleTail()
    {
        var date = new DateOnly(2026, 12, 31);
        var tail = Schedule(10);
        var day = new DayTimetable(Enumerable.Range(1, 10).Select(p => new TimetableCellValue($"수업{p}", "")));
        DateSpecificOverride? saved = null;
        var session = new DateOverrideEditSession(date, WeeklyTimetable.Empty(), Schedule(7), new(date, day, tail),
            value => { saved = value; return true; });
        Assert.Equal(7, session.TimetableRows.Count);
        Assert.Equal(7, session.ScheduleDraft.Rows.Count);
        session.TimetableRows[0].SubjectText = "수정";
        Assert.True(session.TryApply());
        Assert.Same(tail, saved!.Schedule);
        Assert.Equal("수업10", saved.Timetable![10].SubjectText);
    }

    [Fact]
    public void DateScheduleAllowsTrailingBlanksButRejectsInternalGapAndDropsChangedTail()
    {
        var date = new DateOnly(2026, 12, 31);
        var session = new DateOverrideEditSession(date, WeeklyTimetable.Empty(), Schedule(10), new(date, null, Schedule(10)), _ => true);
        session.ScheduleDraft.Rows[7].StartText = session.ScheduleDraft.Rows[7].EndText = "";
        Assert.False(session.TryApply());
        session.ScheduleDraft.Rows[8].StartText = session.ScheduleDraft.Rows[8].EndText = "";
        session.ScheduleDraft.Rows[9].StartText = session.ScheduleDraft.Rows[9].EndText = "";
        Assert.True(session.ScheduleDraft.TryCreateCandidate(out var candidate));
        Assert.Equal(7, candidate!.PeriodCount);
        var reduced = new DateOverrideEditSession(date, WeeklyTimetable.Empty(), Schedule(7), new(date, null, Schedule(10)), _ => true);
        reduced.ScheduleDraft.Rows[0].StartText = "07:55";
        Assert.True(reduced.ScheduleDraft.TryCreateCandidate(out candidate));
        Assert.Equal(7, candidate!.PeriodCount);
    }

    [Fact]
    public void DateScheduleStartsFromVacationAndPadsMissingVisibleTimesWithBlanks()
    {
        var date = new DateOnly(2026, 12, 31);
        var vacationSchedule = Schedule(7);
        var vacation = new VacationPeriod(Guid.NewGuid(), "방학", date, date, null, schedule: vacationSchedule);
        var session = new DateOverrideEditSession(date, WeeklyTimetable.Empty(), Schedule(9), null, _ => true, vacation: vacation);
        session.UseSchedule = true;
        Assert.Equal(9, session.ScheduleDraft.Rows.Count);
        Assert.Empty(session.ScheduleDraft.Rows[7].StartText);
        Assert.True(session.ScheduleDraft.TryCreateCandidate(out var candidate));
        Assert.Same(vacationSchedule, candidate);
    }

    [Fact]
    public void VacationVisibleEditsKeepHiddenWeekLessonsAndScheduleAndValidateHiddenDates()
    {
        var date = new DateOnly(2026, 12, 31);
        var schedule = Schedule(10);
        var week = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 10, new("숨김", ""));
        var vacation = new VacationPeriod(Guid.NewGuid(), "방학", date, date.AddDays(5), week,
            [new(date.AddDays(5), 10, new("숨긴 특강", ""))], schedule);
        var semester = Schedule(7);
        var target = new RuntimeVacations([vacation], getBaseSchedule: () => semester);
        var session = new VacationEditSession(target, WeeklyTimetable.Empty(), () => date);
        var draft = session.Selected!;
        Assert.Equal(7, draft.Rows.Count);
        Assert.Empty(draft.VisibleLessons);
        Assert.Equal(Enumerable.Range(1, 7), draft.PeriodNumbers);
        Assert.Single(draft.Lessons);
        draft.End = date.ToDateTime(TimeOnly.MinValue);
        Assert.False(session.TryApply());
        Assert.Contains("수업이 방학 기간을 벗어났습니다.", session.ErrorText);
        draft.End = vacation.End.ToDateTime(TimeOnly.MinValue);
        session.CopyBase();
        draft.Rows[0].SubjectText = "수정";
        Assert.True(session.TryApply());
        Assert.Equal("숨김", target.Items[0].Supplementary![SchoolDay.Monday, 10].Value.SubjectText);
        Assert.Equal(10, Assert.Single(target.Items[0].Lessons).PeriodNumber);
        Assert.Same(schedule, target.Items[0].Schedule);
        var empty = new VacationEditSession(target, week, () => date);
        empty.Selected!.IsEmpty = true;
        Assert.True(empty.TryApply());
        Assert.Same(schedule, target.Items[0].Schedule);
    }
}
