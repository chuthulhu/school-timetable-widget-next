# ADR 0039 — Vacation periods and weekday substitution

Status: **Accepted**

Date: 2026-12-23

Authority: The user chose 「설계안대로 구현」 for the
[vacation and weekday substitution design](../superpowers/specs/2026-12-23-vacation-weekday-substitution-design.md).
After trying the build, the user requested lessons on specific dates and periods.
This amendment replaces the planned period count before v6 ships.

## Context

A school can run Friday's classes on a Wednesday. A copy would stop following Friday's
edits. During a vacation the school may have no classes or a shorter supplementary week.
Creating another semester would require manual switching. Generating a separate exception
for each vacation weekday would scatter a single timetable across many dates.

## Decision

Extend [ADR 0011](0011-effective-day-and-date-overrides.md) and
[ADR 0013](0013-viewed-week-and-date-header.md). Each weekday date can inherit its timetable,
link to a weekday or hold a complete direct day. Period times remain independently overridable.
Resolve each displayed date from its semester's original inputs in this order.

1. A direct day supplies the cells. A link reads the source weekday from the applicable
   supplementary week or, otherwise, the semester's base week. It never follows a source
   date's exception or a dated lesson on either date. Linking to the date's own weekday
   is valid. Show links as `수(금)`.
2. Without a timetable exception, a vacation supplies blank cells or its supplementary
   weekday. A dated lesson replaces the matching slot on that date alone.
3. Outside a vacation the semester's base weekday applies.

Each semester owns its own named, non-overlapping, inclusive ranges, sorted by start date.
On every vacation weekday, filter the effective schedule to the resolved cells with a
nonempty subject or class. Preserve period numbers and gaps. No active periods means
`Vacation` (`방학 중`), no countdown and no highlight, even with a direct day, link or time
exception. Weekends keep `Weekend`. Outside vacation weekdays the schedule stays complete.
Status, lunch, countdown and highlight use those periods and one Application Clock snapshot.
Lunch requires both periods four and five. There is no separate vacation schedule.

Cell editing follows the displayed source. In an empty vacation without a timetable
exception, direct users to date exceptions. A supplementary cell targets the dated
lesson when present. Clearing both
fields removes that lesson and reveals the weekly value. Other supplementary cells edit
the repeating week, even on a day without active periods. Editing a linked cell first warns
the user, then saves all resolved cells as a direct day for that date alone on Apply.
Keep the date's schedule. Capture semester and source at open and reject stale targets.

Under 일과, add 방학 기간 설정... immediately after 날짜별 예외 설정... in the shared
[ADR 0033 menu](0033-unified-widget-context-menu.md). The vacation editor stages the
whole list. Apply validates and persists once before publishing and closing. Failed saves
keep the draft and committed inputs. Cancel, X and Esc discard the draft.
The editor keeps both 매주 반복 and 특정 날짜 수업 across mode changes. Each lesson
requires a weekday inside the range, a unique date and period, and a subject or class.
Shortening the range past a lesson blocks Apply and identifies the row. Applying 빈 시간표
discards both parts without validating the hidden rows.

## Storage and consequences

[ADR 0022](0022-semester-ownership.md) gains per-semester vacations. New semesters start
without vacations or date overrides. Base imports retain both. Profile v6 stores both
features with a required `lessons` array per vacation. A null week requires an empty array.
A complete blank week supports dated lessons alone. Read v1–v5 in memory without rewriting
on load. Preserve exact original bytes before the first v6 write as described in
[Persistence](../PERSISTENCE.md).
[ADR 0018 backups](0018-profile-backup-recovery-required.md) keep envelope v1, export
embedded v6 and accept embedded v4, v5 and v6. Restore, rollback and recovery retain the
whole collection. Older readers may reject v6.

## Verification scope

[Continuity](../CONTINUITY.md) records the automated checks. Native checks have not been
performed for this change.
