# Vacation Periods and Weekday Substitution Implementation Plan

> **For agentic workers:** implement task by task, test first. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Let a date run another weekday's timetable, and let date ranges show an empty or supplementary timetable.

**Architecture:** Core owns the new values and one effective-day resolution. Desktop keeps its per-feature runtime owners, persist-before-publish and captured edit targets. One profile schema bump (v6) stores both features.

**Tech Stack:** WPF, .NET 10, CommunityToolkit.Mvvm, xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-23-vacation-weekday-substitution-design.md`

## Global Constraints

- Follow `AGENTS.md`. No new dependencies, no direct clock reads, no edits outside this repository.
- Persist before publish. A failed save leaves committed state and the draft unchanged, and shows the existing error text.
- New code uses `WeeklyTimetable.PeriodCount` or a collection length, never a literal `7`.
- Exact copy: `방학 중` (header status), `수(금)` (weekday header form), `방학 기간 설정...` (menu item, under 일과 after 날짜별 예외 설정...).
- Never skip, delete or weaken an existing test. Update an expectation only where v6 or the approved spec changes it, and list each one in the report.
- Report Core/Linux, Windows automated and native evidence separately. Do not claim checks that were not run.

## Review Focus

1. A vacation spanning New Year (2026-12-31 to 2027-02-28): both end dates are inside.
2. The clock passing midnight into or out of a vacation: grid, header and highlight change together from one snapshot.
3. Switching semester while a vacation or linked-cell editor is open: Apply is rejected, nothing is saved.
4. A 4-period supplement with lunch display on: after period 4 the header says `오늘 수업 종료`, not lunch or a period 5 countdown.
5. Editing the source weekday while the linked date is on screen: the linked column updates at once.

---

### Task 1: Core values and resolution

**Files:**
- Create: `src/SchoolTimetableWidget.Core/Features/SchoolDays/VacationPeriod.cs`
- Modify: `DateSpecificOverride.cs`, `EffectiveDayConfiguration.cs`, `Features/Semesters/SemesterSet.cs`, `Features/CurrentStatus/CurrentStatusKind.cs`, `CurrentStatusResult.cs`, `Features/DataInterchange/TimetableDataPackage.cs` (all Core)
- Test: `tests/SchoolTimetableWidget.Tests/SchoolDays/VacationResolutionTests.cs`; add `SchoolDays\**\*.cs` to the Core-only allowlist in the test project

**Interfaces — produces:**
- `VacationPeriod(Guid vacationId, string name, DateOnly start, DateOnly end, WeeklyTimetable? supplementary, int? activePeriodCount)`; `bool IsEmpty`, `bool Contains(DateOnly)`, `VacationPeriod WithSupplementary(WeeklyTimetable)`. Name is trimmed, 1–80 characters. `end >= start`. `supplementary` and `activePeriodCount` are both null or both set, with count 1..`PeriodCount`.
- `DateSpecificOverride(DateOnly date, DayTimetable? timetable, PeriodSchedule? schedule, SchoolDay? timetableSourceDay = null)`; `SchoolDay? TimetableSourceDay`, `bool HasTimetable`. Setting both `timetable` and `timetableSourceDay` throws `ArgumentException`. A source equal to the date's own weekday is valid, because it restores a normal school day inside an empty vacation.
- `SemesterSet` gains a trailing `IEnumerable<VacationPeriod>? vacations = null`, `ReadOnlyCollection<VacationPeriod> Vacations` (sorted by start, no overlap, unique ids), `WithVacations(...)` and `VacationPeriod? VacationOn(DateOnly)`. Every other `With*` and `TimetableDataPackage.ApplyTo` keeps `Vacations`.
- `EffectiveDayResolver.Resolve(date, baseTimetable, baseSchedule, dateOverride, VacationPeriod? vacation = null)` returns a configuration with added `VacationPeriod? Vacation`, `bool IsVacationDay` and `IReadOnlyList<PeriodDefinition> ActivePeriods`. `ProjectTimetable` gains the same optional vacation argument and still replaces only that date's weekday column.
- `CurrentStatusKind.Vacation`, `CurrentStatusResult.Vacation()` with no period or transition.

**Resolution rules:**

| Override timetable | Vacation | Column shown | Active periods | `IsVacationDay` |
| --- | --- | --- | --- | --- |
| none | none | Base weekday | all | false |
| none | empty | blank cells | all | true |
| none | supplementary | supplementary weekday | 1..count | false |
| source day | none or empty | Base source weekday | all | false |
| source day | supplementary | supplementary source weekday | 1..count | false |
| direct | none or empty | direct cells | all | false |
| direct | supplementary | direct cells | 1..max(count, last non-blank period) | false |

A schedule override replaces times in every row and never clears `IsVacationDay`.

- [ ] Write one theory case per table row, plus: inclusive ends across New Year, overlap rejected, adjacent ranges accepted, source weekday edits visible through the link, one-date overrides on the source weekday not followed, `With*` and import preserving vacations. Core-only run fails to compile.
- [ ] Implement. Run `dotnet test tests/SchoolTimetableWidget.Tests/SchoolTimetableWidget.Tests.csproj -p:CoreOnlyTests=true`; expect all pass.

### Task 2: Profile v6 and backups

**Files:**
- Modify: `Infrastructure/Persistence/ProfileJson.cs`, `JsonProfileStore.cs`, `Features/Persistence/ProfileBackupFile.cs`, `ProfileSession.cs` (Desktop)
- Test: `tests/.../Persistence/ProfileV6Tests.cs`, new fixture `tests/.../DisplaySettings/profile-v5.json`

**Interfaces — produces:** `ProfileSession.SaveVacations(IReadOnlyCollection<VacationPeriod>) : string?`

**Format:** semester gains required `vacations[]` of `{vacationId, name, startDate, endDate, activePeriodCount, timetable}`. `timetable` uses the existing `Cell` shape, or null together with `activePeriodCount`. Each date override gains required nullable `timetableSourceDay` (canonical weekday name). v5 keeps its own strict DTOs without these fields.

- [ ] Tests: v6 round trip of both features; the v5 fixture and v1–v4 load with no vacations and are not rewritten at load; v4/v5/v6 backups import and new exports carry 6; rejected with original bytes intact: both timetable forms set, overlap, reversed dates, unknown field, count out of range, count without timetable; version 7 is `Unsupported`.
- [ ] Before the first v6 write over a v1–v5 file, keep exact original bytes once. Use the existing `table`/`colors`/`clock` name when that extension is missing, otherwise `profile-before-schema6-*.json`. A v6 file follows the existing extension checks and makes no schema backup. Test both.
- [ ] Implement; the persistence tests pass on Windows.

### Task 3: Runtime, header and week view

**Files:**
- Create: `Features/Vacations/RuntimeVacations.cs` (Desktop), modelled on `RuntimeDateOverrides`
- Modify: `ProfileRuntime.cs`, `CurrentStatusRefreshLoop.cs`, `CurrentStatusHeaderFormatter.cs`, `WeeklyTimetableViewModel.Navigation.cs`, `TimetableDateColumn.cs`, `WeeklyTimetableEditor.cs`, `DateOverrideEditor.cs`, `WeeklyTimetableView.xaml.cs`
- Test: `tests/.../Vacations/VacationRuntimeTests.cs`

**Interfaces — produces:**
- `RuntimeVacations`: `IReadOnlyList<VacationPeriod> Items`, `VacationPeriod? Get(DateOnly)`, `bool TryReplaceAll(IReadOnlyList<VacationPeriod> expected, IReadOnlyList<VacationPeriod> candidate)`, `string? CommitError`, `Func<Guid>? GetSemesterId`, internal `RestoreValues`.
- `WeeklyTimetableViewModel.ConfigureVacations(Func<DateOnly, VacationPeriod?>)`. `ConfigureDateOverrides` keeps its current behavior.
- `TimetableDateColumn.WeekdayText` returns `수(금)` when a source day is set.
- `WeeklyTimetableEditor.GetEditBlock(TimetableCellViewModel) : string?`, non-null only for an empty-vacation date without an override timetable: `방학 중인 날짜입니다. 이 날짜만 수업을 넣으려면 일과 > 날짜별 예외 설정을 사용해 주세요.` The view shows it in a message box instead of opening the editor, and `BeginEdit` throws for such a cell.

**Behavior:** the refresh loop passes `ActivePeriods` to status, countdown, lunch and highlight, and uses `CurrentStatusResult.Vacation()` when `IsVacationDay` on a weekday; weekends stay `Weekend`. Cell targets: a supplementary cell edits that vacation, labelled `편집 대상: {name} 보충 시간표\n{label}`; a linked cell is labelled `편집 대상: {date} (금요일 시간표 연결 중)\n{label}\n적용하면 이 날짜만 따로 바뀝니다.` and Apply stores the seven resolved values, with the edit, as a direct override, keeping any schedule override. In both labels, `{label}` gives the edited column's weekday and period (e.g. `수요일 3교시`). Both capture semester, date and the source objects at open and reject stale targets. Semester switch, restore and recovery publish vacations with the other values.

- [ ] Tests: each Review Focus line; both cell targets and their stale rejection; the empty-vacation block; failed save leaves state unchanged; semester switch shows only that semester's vacations.
- [ ] Implement; the Windows suite passes.

### Task 4: Editors and menu

**Files:**
- Create: `Features/Vacations/VacationEditSession.cs`, `VacationEditorWindow.xaml(.cs)`, `VacationCommands.cs`
- Modify: `DateOverrideEditSession.cs`, `DateOverrideEditorWindow.xaml(.cs)`, `WeeklyTimetableView.xaml(.cs)`, `App.xaml.cs`
- Test: `tests/.../Vacations/VacationEditorTests.cs`, extend `DateOverrides/DateOverrideViewTests.cs`, `WidgetMenu/WidgetContextMenuTests.cs`

**Date editor:** replace the timetable check box with three radio choices: 기본 시간표, 다른 요일 시간표 (a 월~금 combo box), 직접 편집. The seven rows are enabled only for 직접 편집 and start from what the date currently shows. 전체 예외 해제 returns to 기본 시간표 and still requires 적용. Keep the schedule check box as is.

**Vacation editor:** the period list is on the left with 추가 and 삭제; the selected period is on the right: 이름, 시작일, 종료일, 빈 시간표 or 보충 시간표. 보충 시간표 shows 교시 수 (1–7), a 요일 combo box with subject/class rows, and 기본 시간표 복사. Everything is one draft; 적용 validates and saves the whole list once and closes, 취소/X/Esc discard it. Errors name the period: `'{name}': 종료일이 시작일보다 빠릅니다.`, `'{a}'와(과) '{b}'의 기간이 겹칩니다.` A new period defaults to `방학`, today's application date for both dates, and 빈 시간표.

- [ ] Tests: each choice saves the right form; the draft survives an error and can be corrected; cancel saves nothing; delete saves only on 적용; switching 보충 to 빈 and back before 적용 keeps typed cells; menu item order and enabled state.
- [ ] Implement; the Windows suite passes.

### Task 5: Contract and documentation

- [ ] Add `docs/adr/0039-vacation-periods-and-weekday-substitution.md` (Accepted, 2026-12-23, authority: the user's decision above) and index it.
- [ ] Update `PRODUCT-CONTRACT.md` (status kinds, empty-cell highlight exception, overrides, persistence), `ARCHITECTURE.md`, `PERSISTENCE.md`, `BACKUP-RESTORE.md`, `DATE-OVERRIDES.md`, `FEATURE-MAP.md` and `CONTINUITY.md`. State that native checks have not been done.

---

### Task 6: Supplementary classes on specific dates and periods

Added after the user tried the build. This task supersedes `activePeriodCount` and the active-period columns in Tasks 1–5. v6 has never shipped, so change its shape in place and keep the version at 6.

**Files:**
- Create: `src/SchoolTimetableWidget.Core/Features/SchoolDays/VacationLesson.cs`
- Modify: `VacationPeriod.cs`, `EffectiveDayConfiguration.cs` (Core); `ProfileJson.cs`, `VacationEditSession.cs`, `VacationEditorWindow.xaml(.cs)`, `WeeklyTimetableEditor.cs`, `DateOverrideEditor.cs`, `CurrentStatusRefreshLoop.cs` and `CurrentStatusHeaderFormatter.cs` where needed (Desktop)
- Docs: `docs/adr/0039-*.md`, `PRODUCT-CONTRACT.md`, `DATE-OVERRIDES.md`, `PERSISTENCE.md`, `ARCHITECTURE.md`, `CONTINUITY.md`
- Test: existing vacation resolution, runtime, editor and v6 persistence tests

**Interfaces:**
- `VacationLesson(DateOnly date, int periodNumber, TimetableCellValue value)`: a weekday, a period in 1..`PeriodCount`, and a value that is not blank. Blank means both texts are empty.
- `VacationPeriod(Guid vacationId, string name, DateOnly start, DateOnly end, WeeklyTimetable? supplementary, IEnumerable<VacationLesson>? lessons = null)`; `IReadOnlyList<VacationLesson> Lessons` sorted by date then period; `WithLessons(...)`; `WithSupplementary` keeps lessons. Lessons require a supplementary week (it may be all blank), lie inside the range and have unique (date, period). `ActivePeriodCount` is removed. `IsEmpty` still means `Supplementary is null`.
- `EffectiveDayConfiguration.ActivePeriods`: on a weekday with a vacation, the schedule periods whose resolved cell is not blank; otherwise all schedule periods. `IsVacationDay`: a weekday with a vacation and no active period. Weekends never have `IsVacationDay` and keep all periods.
- v6 vacation object: `vacationId`, `name`, `startDate`, `endDate`, `timetable` (null or full week), `lessons` (array, never null; items `date`, `periodNumber`, `subjectText`, `classText`). `activePeriodCount` is removed.

**Resolution on a vacation weekday:** a direct day supplies the cells; then a link reads the source weekday of the supplementary week, or of the base week in an empty vacation, without lessons; then the supplementary weekday with that date's lessons replacing their cells; then blank. The active-period rule applies to the result in every case.

**Editor:** under 보충 시간표, two labelled sections. `매주 반복` keeps the weekday selector, rows and 기본 시간표 복사. `특정 날짜 수업` lists rows of date, period, 교과, 반 and a delete button, with `수업 추가`. A new row takes the last row's date and next period (capped at the last period), or the start date and period 1. Remove the 교시 수 control. Invalid rows reject Apply with the vacation name and the row's date and period in the message, keep the draft and select that vacation.

Edge cases (from the read-only design check):
- Switching between 보충 시간표 and 빈 시간표 before 적용 keeps the lesson rows. Applying 빈 시간표 drops the weekly week and all lesson rows together, without validating the hidden rows.
- 수업 추가 copies its source date as is: it does not move a weekend date to a weekday, and an empty source date gives an empty date. 적용 then reports the row.
- A row without a date is invalid. Its message gives the vacation name, the period and that the date is missing.

**Cell labels:** a weekly cell reads `편집 대상: {name} 보충 시간표 (매주 반복)\n수요일 3교시`. A dated lesson reads `편집 대상: {name} 보충 시간표 ({yyyy년 MM월 dd일}만)\n수요일 3교시`. Clearing both texts of a dated lesson removes it.

- [ ] Write failing tests first:
  - Only period 3 on 2027-01-05: before it the header counts down to period 3, during it period 3 is highlighted, after it `오늘 수업 종료`. 2027-01-06 with no lesson is `방학 중`.
  - Periods 2 and 5 with lunch display on: the gap is never reported as lunch or a class unless periods 4 and 5 are both active.
  - A lesson replaces the weekly cell on its date only, and the next week still shows the weekly cell.
  - A weekly supplement with only Tuesday period 3: Monday is `방학 중`.
  - A direct day or link on a vacation date counts non-blank cells only; an all-blank direct day is `방학 중`. Outside a vacation, blank cells still count as periods.
  - Rejected: weekend, outside the range, duplicate date and period, blank lesson, period out of bounds. Shrinking the range past a lesson rejects Apply and names the lesson.
  - Cell edit of a lesson, of a weekly cell, and clearing a lesson; stale targets and failed saves rejected as before.
  - v6 round trip, exact property names, null or malformed `lessons` rejected, backup and restore keep lessons, semester switch and base import keep them.
- [ ] Implement, update the docs above, run the Core-only and full Windows suites, and commit.
