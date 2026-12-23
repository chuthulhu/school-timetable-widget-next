using System.Runtime.InteropServices;
using SchoolTimetableWidget.Core.Features.Timetable;
using SchoolTimetableWidget.Core.Features.TimetableImport;
using SchoolTimetableWidget.Desktop.Development;
using SchoolTimetableWidget.Desktop.Features.Timetable;
using SchoolTimetableWidget.Desktop.Features.TimetableImport;
using SchoolTimetableWidget.Desktop.Infrastructure.Windows;

namespace SchoolTimetableWidget.Tests.TimetableImport;

public class ImportTransactionTests
{
    [Theory]
    [InlineData(TimetableImportMode.School, 7)] [InlineData(TimetableImportMode.Canonical, 7)]
    [InlineData(TimetableImportMode.School, 9)] [InlineData(TimetableImportMode.Canonical, 9)]
    public void SevenPeriodImportPreservesHigherRowsInTheTarget(TimetableImportMode mode, int visible)
    {
        var original = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Tuesday, 8, new("eight", ""))
            .WithCellValue(SchoolDay.Friday, 10, new("", "ten"));
        var model = new WeeklyTimetableViewModel(original, visiblePeriodCount: visible);
        var actions = new TimetableImportActions(new MemoryClipboard());
        var session = actions.CreateSession(model, mode);
        session.LoadText(mode == TimetableImportMode.School ? ImportFixtures.SchoolText() : CanonicalTimetableImporter.CreateTemplate());
        if (mode == TimetableImportMode.School)
        {
            session.SelectedCandidate = session.Candidates[0];
            session.MappingConfirmed = true;
        }
        Assert.True(session.TryApply());
        Assert.Equal(visible * 5, session.Preview!.Cells.Count);
        Assert.Equal(model.Cells.Select(c => c.Value), session.Preview.Cells.Select(c => c.Value));
        Assert.Equal(visible * 5, model.Cells.Count);
        Assert.Equal(original.Cells.Skip(35).Take((visible - 7) * 5).Select(c => c.Value),
            model.Cells.Skip(35).Select(c => c.Value));
        Assert.Equal(original.Cells.Skip(35).Select(c => c.Value), model.CommittedTimetable.Cells.Skip(35).Select(c => c.Value));
        Assert.Equal(session.SelectedCandidate!.Timetable.Cells.Take(35).Select(c => c.Value),
            model.CommittedTimetable.Cells.Take(35).Select(c => c.Value));
    }

    [Fact]
    public void ShortSchoolWeekClearsMissingSlotsWithinItsRangeAndKeepsLaterRows()
    {
        var original = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Monday, 8, new("지울 수업", ""))
            .WithCellValue(SchoolDay.Tuesday, 9, new("유지할 수업", ""))
            .WithCellValue(SchoolDay.Friday, 10, new("", "숨긴 반"));
        var model = new WeeklyTimetableViewModel(original, visiblePeriodCount: 9);
        var session = new TimetableImportActions(new MemoryClipboard()).CreateSession(model, TimetableImportMode.School);
        session.LoadText(ImportFixtures.SchoolDays(7, 8, 6, 8, 7).ToTsv());
        Assert.Equal("1~8교시 적용", session.ApplyLabel);
        session.SelectedCandidate = Assert.Single(session.Candidates);
        Assert.Contains("원본은 1~8교시입니다. 9교시부터는 현재 시간표를 유지합니다.", session.Evidence);
        Assert.Contains("월 7교시까지", session.Evidence);
        Assert.True(session.Preview!.CommittedTimetable[SchoolDay.Monday, 8].Value.IsBlank);
        Assert.Equal("교과 14", session.Preview.CommittedTimetable[SchoolDay.Tuesday, 8].Value.SubjectText);
        Assert.Equal("유지할 수업", session.Preview.CommittedTimetable[SchoolDay.Tuesday, 9].Value.SubjectText);
        session.MappingConfirmed = true;
        Assert.True(session.TryApply());
        Assert.Same(session.Preview.CommittedTimetable, model.CommittedTimetable);
        Assert.Equal("숨긴 반", model.CommittedTimetable[SchoolDay.Friday, 10].Value.ClassText);
    }

    [Theory]
    [InlineData(8, 9, "")]
    [InlineData(9, 9, "")]
    [InlineData(10, 8, "")]
    [InlineData(10, 8, "반만")]
    [InlineData(10, 7, " ")]
    public void PreviewMatchesSavedRangeIncludingEmptySourceRowsAndHiddenTargetCells(int source, int visible, string last)
    {
        var rows = ImportFixtures.Canonical(source);
        rows[1][1] = "새 교과";
        rows[source][10] = last;
        var original = WeeklyTimetable.Empty().WithCellValue(SchoolDay.Friday, 8, new("기존 8", ""))
            .WithCellValue(SchoolDay.Friday, 9, new("기존 9", ""))
            .WithCellValue(SchoolDay.Friday, 10, new("기존 10", ""));
        WeeklyTimetable? saved = null;
        var model = new WeeklyTimetableViewModel(original, next => { saved = next; return null; }, visible);
        var session = new TimetableImportActions(new MemoryClipboard()).CreateSession(model, TimetableImportMode.Canonical);
        session.LoadText(new ClipboardTable(rows).ToTsv());
        var applied = Math.Min(source, visible);
        Assert.Equal($"1~{applied}교시 적용", session.ApplyLabel);
        Assert.DoesNotContain("35셀", session.SelectedCandidate!.Label);
        if (source < visible)
            Assert.Contains($"원본은 1~{source}교시입니다. {source + 1}교시부터는 현재 시간표를 유지합니다.", session.Evidence);
        else Assert.DoesNotContain("유지합니다", session.Evidence);
        if (source > visible && last.Length > 0)
            Assert.Contains($"현재 학기는 {visible}교시여서 {visible + 1}교시부터는 적용되지 않습니다. 먼저 일과 시간 편집에서 교시를 추가해 주세요.", session.Evidence);
        else Assert.DoesNotContain("적용되지 않습니다", session.Evidence);
        Assert.Equal(visible * 5, session.Preview!.Cells.Count);
        Assert.Same(original, model.CommittedTimetable);
        Assert.Null(saved);
        Assert.True(session.TryApply());
        Assert.Same(session.Preview.CommittedTimetable, saved);
        Assert.Same(saved, model.CommittedTimetable);
        Assert.Equal(session.Preview.Cells.Select(c => c.Value), model.Cells.Select(c => c.Value));
        Assert.Equal("새 교과", saved![SchoolDay.Monday, 1].Value.SubjectText);
        Assert.All(saved.Cells.Where(c => c.PeriodNumber > 1 && c.PeriodNumber <= applied), c => Assert.True(c.Value.IsBlank));
        Assert.Equal(original.Cells.Skip(applied * 5).Select(c => c.Value), saved.Cells.Skip(applied * 5).Select(c => c.Value));
    }

    [Fact]
    public void RereadAndCandidateChangeRefreshRangeAndOverflowNotice()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty(), visiblePeriodCount: 8);
        var session = new TimetableImportActions(new MemoryClipboard()).CreateSession(model, TimetableImportMode.School);
        var table = ImportFixtures.SchoolDays(8, 8, 8, 8, 10);
        var rows = table.Rows.Select(row => new[] { "" }.Concat(row).ToArray()).ToList();
        rows[1][0] = "교과";
        rows[2][0] = "반";
        rows.Add(["교과", .. Enumerable.Repeat("", table.ColumnCount)]);
        rows.Add(["반", .. Enumerable.Repeat("", table.ColumnCount)]);
        session.LoadText(new ClipboardTable(rows).ToTsv());
        Assert.Equal(2, session.Candidates.Count);
        session.SelectedCandidate = session.Candidates[0];
        Assert.Contains("9교시부터는 적용되지 않습니다", session.Evidence);
        session.SelectedCandidate = session.Candidates[1];
        Assert.DoesNotContain("적용되지 않습니다", session.Evidence);
        session.LoadText(ImportFixtures.SchoolText());
        Assert.Null(session.SelectedCandidate);
        Assert.Equal("1~7교시 적용", session.ApplyLabel);
        session.SelectedCandidate = session.Candidates[0];
        Assert.Contains("8교시부터는 현재 시간표를 유지합니다", session.Evidence);
    }

    [Fact]
    public void ReadingSelectingAndConfirmingDoNotMutateOriginalAndCancelIsTerminal()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var original = model.CommittedTimetable;
        var actions = new TimetableImportActions(new MemoryClipboard());
        var session = actions.CreateSession(model, TimetableImportMode.School);
        session.LoadText(ImportFixtures.SchoolText());
        Assert.Null(session.SelectedCandidate);
        Assert.False(session.CanApply);
        session.SelectedCandidate = session.Candidates[1];
        Assert.False(session.CanApply);
        session.MappingConfirmed = true;
        Assert.True(session.CanApply);
        Assert.Equal(35, session.Preview!.Cells.Count);
        Assert.Same(original, model.CommittedTimetable);
        Assert.All(model.Cells, c => Assert.Equal(new("", ""), c.Value));
        session.CancelCommand.Execute(null);
        Assert.True(session.IsClosed);
        Assert.False(session.TryApply());
        session.LoadText(CanonicalTimetableImporter.CreateTemplate());
        Assert.Same(original, model.CommittedTimetable);
    }

    [Fact]
    public void EveryNotificationSeesAllThirtyFiveReplacementsAndStableHighlight()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var controls = model.Cells.ToArray();
        var original = model.CommittedTimetable;
        model.SetCurrentCell((SchoolDay.Wednesday, 4));
        var session = new TimetableImportActions(new MemoryClipboard()).CreateSession(model, TimetableImportMode.School);
        session.LoadText(ImportFixtures.SchoolText());
        session.SelectedCandidate = session.Candidates[1]; session.MappingConfirmed = true;
        var replacement = session.SelectedCandidate.Timetable;
        var notifications = 0;
        foreach (var cell in model.Cells)
            cell.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is not ("Value" or "DisplayText")) return;
                notifications++;
                Assert.Same(replacement, model.CommittedTimetable);
                Assert.Equal(replacement.Cells.Take(35).Select(c => c.Value), model.Cells.Select(c => c.Value));
                Assert.Equal(replacement.Cells.Take(35).Select(c => TimetableCellFormatter.Format(c.Value)), model.Cells.Select(c => c.DisplayText));
                Assert.True(model.Cells[17].IsCurrent);
                Assert.Single(model.Cells, c => c.IsCurrent);
                Assert.False(session.TryApply());
                Assert.False(model.TryReplaceTimetable(replacement, original));
            };
        Assert.True(session.TryApply());
        Assert.Equal(70, notifications);
        Assert.True(session.IsApplied);
        Assert.Equal(controls, model.Cells);
        Assert.All(original.Cells, c => Assert.Equal(new("", ""), c.Value));
        session.Cancel();
        Assert.Same(replacement, model.CommittedTimetable);
    }

    [Fact]
    public void SwitchingCandidateRequiresNewConfirmationAndRefreshesPreview()
    {
        var session = new TimetableImportSession(TimetableImportMode.School, _ => true);
        session.LoadText(ImportFixtures.SchoolText());
        session.SelectedCandidate = session.Candidates[0]; session.MappingConfirmed = true;
        var previous = session.Preview;
        session.SelectedCandidate = session.Candidates[1];
        Assert.False(session.MappingConfirmed); Assert.False(session.CanApply);
        Assert.NotSame(previous, session.Preview);
        Assert.Equal(session.Candidates[1].Timetable.Cells.Take(35).Select(c => c.Value), session.Preview!.Cells.Select(c => c.Value));
    }

    [Fact]
    public void SingleCellEditingWorksAfterImportAndOldSessionsCannotOverwriteNewWeek()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var actions = new TimetableImportActions(new MemoryClipboard());
        var session = actions.CreateSession(model, TimetableImportMode.School);
        session.LoadText(ImportFixtures.SchoolText(1)); session.SelectedCandidate = session.Candidates[0]; session.MappingConfirmed = true;
        var edit = model.Editor.BeginEdit(model.Cells[0]);
        Assert.False(session.TryApply());
        edit.Cancel();
        Assert.True(session.TryApply());
        var replacement = model.CommittedTimetable;
        edit = model.Editor.BeginEdit(model.Cells[34]);
        Assert.Equal(replacement.Cells[34].Value, edit.OriginalValue);
        edit.SubjectText = "수정"; edit.ClassText = "새 반";
        Assert.True(edit.TryApply());
        Assert.Equal(new("수정", "새 반"), model.Cells[34].Value);
        Assert.Equal(replacement.Cells.Take(34).Select(c => c.Value), model.Cells.Take(34).Select(c => c.Value));
        Assert.False(session.TryApply());
    }

    [Fact]
    public void StaleWholeWeekBaselineRejectsBeforeChangingAnySlot()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var session = new TimetableImportActions(new MemoryClipboard()).CreateSession(model, TimetableImportMode.Canonical);
        session.LoadText(CanonicalTimetableImporter.CreateTemplate());
        var edit = model.Editor.BeginEdit(model.Cells[12]); edit.SubjectText = "다른 변경"; Assert.True(edit.TryApply());
        var current = model.CommittedTimetable;
        Assert.False(session.TryApply()); Assert.False(session.IsClosed); Assert.NotEmpty(session.ErrorText);
        Assert.Same(current, model.CommittedTimetable);
        Assert.Equal(current.Cells.Take(35).Select(c => c.Value), model.Cells.Select(c => c.Value));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedReReadClearsOldCandidateAndCannotApplyStaleData(bool clipboardFailure)
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var original = model.CommittedTimetable;
        var clipboard = new MemoryClipboard { Text = CanonicalTimetableImporter.CreateTemplate() };
        var actions = new TimetableImportActions(clipboard);
        var session = actions.CreateSession(model, TimetableImportMode.Canonical);
        actions.ReadClipboard(session); Assert.True(session.CanApply);
        clipboard.Fail = clipboardFailure; clipboard.Text = "bad input";
        actions.ReadClipboard(session);
        Assert.Empty(session.Candidates); Assert.Null(session.SelectedCandidate); Assert.Null(session.Preview);
        Assert.NotEmpty(session.ErrorText); Assert.False(session.TryApply());
        Assert.Same(original, model.CommittedTimetable);
    }

    [Fact]
    public void TemplateAndDevelopmentSamplesFollowSemesterCount()
    {
        var clipboard = new MemoryClipboard();
        var actions = new TimetableImportActions(clipboard, BulkImportPreviewData.Create);
        Assert.Contains("10행 × 11열", actions.CopyTemplate(9));
        Assert.Equal(9, CanonicalTimetableImporter.Import(ClipboardTable.Parse(clipboard.Text)).PeriodCount);
        var standard = ClipboardTable.Parse(BulkImportPreviewData.Create(TimetableImportMode.Canonical, 10));
        var school = ClipboardTable.Parse(BulkImportPreviewData.Create(TimetableImportMode.School, 10));
        Assert.Equal(10, CanonicalTimetableImporter.Import(standard).PeriodCount);
        Assert.All(SchoolTimetableImporter.Import(school), candidate => Assert.Equal(10, candidate.PeriodCount));
    }

    [Fact]
    public void TemplateCopyOnlyWritesWhenExplicitlyInvokedAndReportsFailure()
    {
        var clipboard = new MemoryClipboard();
        var actions = new TimetableImportActions(clipboard);
        Assert.Equal(0, clipboard.Writes);
        Assert.Contains("복사했습니다", actions.CopyTemplate());
        Assert.Equal(1, clipboard.Writes);
        Assert.Equal(50, CanonicalTimetableImporter.Import(ClipboardTable.Parse(clipboard.Text)).Timetable.Cells.Count);
        clipboard.Fail = true;
        Assert.Contains("복사하지 못했습니다", actions.CopyTemplate());
        Assert.Equal(1, clipboard.Writes);
    }

    [Fact]
    public void NullReplacementRejectsAndFreshOwnerHasNoPersistence()
    {
        var model = new WeeklyTimetableViewModel(WeeklyTimetable.Empty());
        var original = model.CommittedTimetable;
        Assert.Throws<ArgumentNullException>(() => model.TryReplaceTimetable(original, null!));
        Assert.Same(original, model.CommittedTimetable);
        Assert.True(model.TryReplaceTimetable(original, SchoolTimetableImporter.Import(new(ImportFixtures.School()))[0].Timetable));
        Assert.All(new WeeklyTimetableViewModel(WeeklyTimetable.Empty()).Cells, c => Assert.Equal(new("", ""), c.Value));
    }

    internal sealed class MemoryClipboard : ISpreadsheetClipboard
    {
        public string Text { get; set; } = "";
        public bool Fail { get; set; }
        public int Writes { get; private set; }
        public string ReadText() => Fail ? throw new ExternalException("busy") : Text;
        public void WriteText(string text)
        {
            if (Fail) throw new ExternalException("busy");
            Text = text; Writes++;
        }
    }
}
