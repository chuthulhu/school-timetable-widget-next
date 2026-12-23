# Period Count and Vacation Schedule Implementation Plan

> **For agentic workers:** implement task by task, test first. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Let a semester run 7 to 10 periods a day, and let a vacation use its own period times.

**Architecture:** The semester's `PeriodSchedule` length is the only period count. Timetable values always hold ten rows in memory; views and status use the visible count. One effective-day resolution picks the schedule and active periods.

**Tech Stack:** WPF, .NET 10, CommunityToolkit.Mvvm, xUnit v3.

**Spec:** `docs/superpowers/specs/2026-12-23-period-count-vacation-schedule-design.md`

## Global Constraints

- Follow `AGENTS.md`. No new dependencies, no direct clock reads, no edits outside this repository.
- Persist before publish. A failed save leaves committed state and the draft unchanged.
- A 7-period semester keeps its current appearance, behaviour and stored cell arrays.
- No literal `7`, `10`, `35` or `50` for period or cell counts outside the constants below, codecs for old formats, and tests.
- Never skip, delete or weaken an existing test. Update an expectation only where the spec changes it, and list each one.
- Report Core-only, full Windows and native evidence separately. Do not claim checks that were not run.
- One branch, one PR, one commit or more per task. Run the full Windows suite after each task.

## Review Focus

1. A 9-period vacation or date schedule after the semester drops to 7: no hidden period is highlighted, counted or thrown on.
2. A 7-period date or vacation schedule in a 9-period semester: periods 8 and 9 have no time that day and are not counted; nothing is merged or overlapped.
3. Filling or clearing an ordinary day's period 8 cell today: header and highlight change at once, not on the next tick.
4. Editing visible cells of a direct day, a linked day or a vacation week whose periods 8–10 are hidden: hidden cells survive.
5. Switching semester, restoring a backup or recovering with a different period count: rows, window minimum height, header and highlight all follow, with no stale current cell.

---

### Task 1: Variable period count and storage

**Files:** Core `Periods`, `Timetable`, `SchoolDays`; Desktop `ProfileJson.cs`, `ProfileRuntime.cs`, `ProfileBackupActions.cs`, `PeriodScheduleEditing/*`, `Timetable/*`, `DateOverrides/*`, `Vacations/*`, `CurrentStatusHeaderView.xaml.cs`; matching tests. Docs: new ADR 0040 and its index entry, `PRODUCT-CONTRACT.md` (A2, M1, M3, M4 and related rows), `ARCHITECTURE.md`, `PERSISTENCE.md`, `PERIOD-SCHEDULE-EDITING.md`, `DATE-OVERRIDES.md`, `BACKUP-RESTORE.md`, `FEATURE-MAP.md`, `CONTINUITY.md`.

**Interfaces — produces:**
- `PeriodSchedule.MinPeriods = 7`, `PeriodSchedule.MaxPeriods = 10`, `int PeriodCount`. Length 7..10, numbered 1..N in order, no overlap. `PeriodDefinition` numbers 1..10. `DefaultPeriodSchedule` stays 7.
- `WeeklyTimetable.MaxPeriodCount = 10` replaces `PeriodCount`; `WeeklyTimetable` always has 50 cells and `DayTimetable` 10. A constructor or factory pads complete 7–10 row input with blanks; incomplete rows are rejected. Provide `int LastFilledPeriod` (0 when blank).
- `VacationLesson` periods 1..10. `VacationPeriod` gains trailing `PeriodSchedule? schedule = null`, `PeriodSchedule? Schedule` and `WithSchedule(...)`; every other `With*` keeps it. It is independent of `Supplementary`.
- `EffectiveDayConfiguration`: `int VisiblePeriodCount` = the semester schedule's count; `Schedule` = date override, then vacation, then semester. `ActivePeriods` = periods of `Schedule` numbered 1..min(visible, `Schedule.PeriodCount`) that are either non-blank, or numbered 1..7 on a weekday outside a vacation. Weekends keep `Weekend`, with a non-empty schedule. `IsVacationDay` is unchanged: a vacation weekday with no active period.

**Storage (v6, still unreleased, changed in place):**
- `periodSchedule` arrays hold 7..10 entries. `timetable` arrays (semester, override, vacation) hold complete rows 1..K, K in 7..10; write K = max(semester period count, last filled period, 7). A 7-period semester with nothing hidden still writes 35 cells.
- `vacations[]` gains required key `periodSchedule` (null or 7..10 entries), after `endDate`. `lessons[].periodNumber` is 1..10.
- v1–v5 readers stay strict at 35 cells and 7 periods, and pad in memory. Backup envelope stays v1.

**Editing:**
- 일과 시간 편집: buttons `교시 추가` (disabled at 10) and `마지막 교시 삭제` (disabled at 7). A new row suggests previous end + 10 minutes for 50 minutes, or blank text if the previous end is invalid or the result passes midnight. When Apply would hide filled cells or lessons in any of the four places, show `8교시 이후에 적어 둔 수업이 숨겨집니다. 교시를 다시 늘리면 돌아옵니다.` with the actual first hidden period number in the draft as soon as the row is removed. It is a notice, not an error, and does not block Apply.
- Applying a new count updates rows, status, highlight and window minimum height together.
- Date and vacation editors show rows and period choices 1..visible count, and keep hidden rows and hidden lessons in the draft and on save. A hidden lesson does not appear in the lesson list. Validation still applies to it: shrinking the vacation range past it is rejected with the existing message.
- Date schedule rows show 1..visible count. Rows from 8 up may be left blank only as a trailing run, meaning the schedule ends there; show `시각이 없는 교시는 이 날 수업으로 계산하지 않습니다.` If the visible rows are unchanged, keep the stored schedule object, including any longer tail. If they changed, save the visible rows only.
- Turning on a date's own schedule copies the vacation schedule if there is one, otherwise the semester schedule.
- A linked cell edit builds its direct day from all ten source rows.

**View:** period headers and body rows bind to the visible count. The body scroll bar must not shift body columns against the weekday headers. Header width reservation allows a two-digit period (`점심시간 · 10교시까지 23시간 59분`). Text size is never changed automatically.

- [ ] Write failing tests for the interfaces, the storage rules (round trip at 7, 8 and 10; hidden rows; malformed counts and missing `periodSchedule` rejected; old versions unchanged), the five Review Focus lines, Tuesday/Thursday-only period 8 with Monday ending after period 7, an empty period 8 between 7 and 9, and view layout at 10 rows with and without a scroll bar.
- [ ] Implement, update docs, run Core-only and full Windows suites, commit.

### Task 2: Vacation schedule editing

**Files:** Desktop `Vacations/*`, `Timetable/WeeklyTimetableView.xaml.cs`, `Persistence/ProfileRuntime.cs`; tests; ADR 0040 and `DATE-OVERRIDES.md`.

- `방학 기간 설정` gains a checkbox `방학 일과 시간 사용` for both 빈 시간표 and 보충 시간표, with period start and end rows below it when on. Turning it on for the first time copies the semester schedule. Turning it off keeps the rows in the draft and saves null.
- Below the rows: `수업이 있는 방학 날짜에 이 시각을 사용합니다. 날짜별로 정한 일과가 있으면 그 일과가 먼저입니다.`
- Rows follow the date-schedule rules in Task 1, including trailing blanks and the unchanged-tail rule. Time errors use the existing schedule messages, prefixed with the vacation name, select that vacation and keep the draft. Rows are not validated when the checkbox is off.
- The date editor's note becomes `체크 해제 후 적용하면 방학 일과 또는 기본 일과로 돌아갑니다.`

- [ ] Write failing tests: precedence in every combination of date, vacation and semester schedules; empty vacation with a direct day and with a link uses the vacation schedule; an empty vacation without classes stays `방학 중`; toggle, switch between 빈 and 보충, invalid times, failed save, stale semester; countdown, highlight, midnight entry and exit use the vacation times.
- [ ] Implement, update docs, run both suites, commit.

### Task 3: Import and share files

**Files:** Core `TimetableImport/*`, `DataInterchange/*`; Desktop `TimetableImport/*`, `Development/BulkImportPreviewData.cs`; tests; `TIMETABLE-BULK-INPUT.md`, `DATA-INTERCHANGE.md`, ADR 0040, `CONTINUITY.md`.

- The standard template is (N+1) rows by 11 columns for the semester's N. The importer reads 7..10 periods. The school-wide table reads up to 10 periods per day; a day shorter than the table's longest day is blank there and the evidence text says so. Existing 7-period input yields the same result as today.
- With source count K and semester count N: replace periods 1..min(K, N). If K < N keep K+1..N and say `원본은 1~{K}교시입니다. {K+1}교시부터는 현재 시간표를 유지합니다.` If K > N and the extra periods have content, say `현재 학기는 {N}교시여서 {N+1}교시부터는 적용되지 않습니다. 먼저 일과 시간 편집에서 교시를 추가해 주세요.` Hidden periods above N are always kept. The preview shows the exact result. Replace the fixed `35셀` copy with `1~{min(K, N)}교시`.
- Share file v1 stays readable and strict. Write v2, with 7..10 periods and only visible rows. When both parts are present their counts must match. Applying a package replaces the schedule only if chosen, then timetable periods 1..min(package count, resulting semester count). The legacy importer stays 7-period and pads.

- [ ] Write failing tests for K below, equal to and above N, hidden rows kept, preview equal to the committed result, uneven days, 11 periods and a sixth day rejected, v1 read, v2 round trip and malformed v2 rejected.
- [ ] Implement, update docs, run both suites, commit.
