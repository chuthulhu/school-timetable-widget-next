# ADR 0040 — Semester period count and vacation times

Status: **Accepted**

Date: 2026-12-23

The user approved the [design](../superpowers/specs/2026-12-23-period-count-vacation-schedule-design.md).
This record covers [Tasks 1 and 2](../superpowers/plans/2026-12-23-period-count-vacation-schedule.md).
It supersedes the fixed row counts in ADRs 0009, 0011, 0013 and 0022 and the timing
rules in [ADR 0039](0039-vacation-periods-and-weekday-substitution.md).

## Decision

The semester schedule has 7–10 consecutive periods. Its length alone determines the
visible rows. New semesters take the first seven times from the active semester.
The optional timetable copy includes hidden cells. Weekly and daily values hold ten
rows so reducing the schedule never discards classes. Before Apply, warn about newly
hidden base cells, direct days, supplementary weeks and dated lessons. Re-expanding
the schedule reveals the classes. Only the last time row can be removed.

For each date, resolve the timetable as in ADR 0039. Independently choose one complete
schedule in order of precedence, date override, vacation, semester. A vacation can
have its own times even with an empty week. Never fill missing times from another
schedule. Limit computation to the visible rows with times. On ordinary weekdays
count the first seven unconditionally and later periods only with a subject or class.
On vacation weekdays count only filled cells. Preserve gaps and period numbers.
An empty vacation weekday remains `방학 중`. Weekends retain Weekend.

Keep hidden values when editing visible rows or detaching a link. Validate the dates
of hidden lessons. A date schedule may end with empty pairs after period seven.
Keep the original schedule, including its hidden tail and exact times, when visible
fields are unchanged. An edit to those times replaces it with the entered prefix.

In 방학 기간 설정, both 빈 시간표 and 보충 시간표 offer 방학 일과 시간 사용.
Each vacation has an independent time draft seeded from its stored times or the
semester schedule. Apply the same visible-row, trailing-blank and unchanged-tail
rules as for date schedules. Keep edits across mode changes and toggles. When
unchecked, skip time validation and save a null schedule. When checked, a time
error selects the vacation and names it in the message. Reject the whole list
if the semester, its schedule or the original vacation list changed during editing.

Publish only after saving. A count change updates visible cells, column references,
row labels, window sizing and the shared status refresh. Preserve the viewed week
and text size. Only the body scrolls, with weekday columns aligned to the viewport.

## Compatibility

Extend unshipped [profile v6](../PERSISTENCE.md) in place. Each vacation requires
`periodSchedule`, nullable. Store complete rows through the greater of the semester
count and each timetable's last filled period. Earlier profile versions remain
strictly seven periods. [Backup v1](../BACKUP-RESTORE.md) includes hidden data.

School and canonical imports, legacy data and share v1 still use seven periods.
Applying these inputs keeps later cells, including hidden ones. Applying a v1 time
component also retains later semester times. Overlap rejects the whole candidate.
Wider import and share formats remain Task 3.

See [Continuity](../CONTINUITY.md) for automated evidence. Native checks are pending.
