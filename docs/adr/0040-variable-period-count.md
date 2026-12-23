# ADR 0040 — Semester period count and vacation times

Status: **Accepted**

Date: 2026-12-23

The user approved the [design](../superpowers/specs/2026-12-23-period-count-vacation-schedule-design.md).
This record covers [Tasks 1–3](../superpowers/plans/2026-12-23-period-count-vacation-schedule.md).
It supersedes the fixed row counts in ADRs 0007, 0009, 0011, 0013, 0022 and 0025 and the timing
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
Both editors show the note about periods without times only when the semester
shows more than seven rows.

Publish only after saving. A count change updates visible cells, column references,
row labels, window sizing and the shared status refresh. Preserve the viewed week
and text size. Only the body scrolls, with weekday columns aligned to the viewport.

## Compatibility

Extend unshipped [profile v6](../PERSISTENCE.md) in place. Each vacation requires
`periodSchedule`, nullable. Store complete rows through the greater of the semester
count and each timetable's last filled period. Earlier profile versions remain
strictly seven periods. [Backup v1](../BACKUP-RESTORE.md) includes hidden data.

## Import and sharing

[Spreadsheet import](../TIMETABLE-BULK-INPUT.md) reads 7–10 periods. Copy a
standard template for the semester's visible count. For a school table, the source
count is the greater of seven and the longest day. Name each day that ends
earlier and fill its missing slots with blanks through that count.
Replace only the common prefix of source and semester.
Preview the resulting visible base week, including retained rows. Explain a
shorter source and warn when longer input has content beyond the visible rows.
Reject Apply if the captured semester, base week or visible count has changed.

[Share files](../DATA-INTERCHANGE.md) read strict v1 (seven periods) and v2.
Write v2 with only visible rows, including trailing blank rows. When both
components are present their counts must agree. Legacy conversion stays at seven.

When selected, the file's schedule replaces the semester schedule in full,
including its length. No old times are appended, so a later start from the old
schedule cannot cause an overlap. Keep the current schedule if unselected.
Then, if selected, replace timetable rows through the lesser of the file count
and the resulting semester count. Retain all later lessons, even those newly
hidden. Increasing the count makes them visible again. Date overrides and
vacations remain intact. Commit the selected changes together.

See [Continuity](../CONTINUITY.md) for automated evidence. Native checks are pending.
