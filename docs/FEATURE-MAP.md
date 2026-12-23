# Feature Map

The 2026-12-23 update adds vacation periods and weekday substitution
([ADR 0039](adr/0039-vacation-periods-and-weekday-substitution.md)) and variable
semester length ([ADR 0040](adr/0040-variable-period-count.md)). Both empty and
supplementary vacations support editing period times. Spreadsheet input and
share files support 7–10 periods.
[Continuity](CONTINUITY.md) records the automated checks. Native checks have not been
performed for this change.
[Product Contract](PRODUCT-CONTRACT.md) and [Accepted ADRs](adr/README.md) define the
requirements; this page tracks delivery, not approval. Historical progression is in
[Project History](PROJECT-HISTORY.md) and dated feature verification records.

## Implemented

| Feature | Current boundary / evidence |
| --- | --- |
| Windows WPF solution and CLI bootstrap | Three projects; [Development](DEVELOPMENT.md) |
| Mon–Fri × 7–10 periods | Independent subject/class cells, hidden rows retained, aligned scrolling and stable highlight. [Editing](TIMETABLE-EDITING-FOUNDATION.md) |
| School/Canonical bulk import and template copy | 7–10 period TSV and semester-sized template. Preview the resulting base week. Apply keeps later rows, dates and vacations. [Bulk](TIMETABLE-BULK-INPUT.md) |
| Base period editing | Add or remove the final period, warn before hiding classes, validate and save the whole schedule. [Periods](PERIOD-SCHEDULE-EDITING.md), [Persistence](PERSISTENCE.md) |
| Current Status Header/countdown/date/highlight | Shared snapshot, six Core states including Vacation, active periods with exact [start,end) boundaries, no tick-driven geometry changes. [Architecture](ARCHITECTURE.md) |
| KRISS Application Clock synchronization | IMPLEMENTED / AUTOMATED AND NETWORK VERIFIED; immediate PC fallback, bounded multi-sample NTP, atomic monotonic KST reference, last-good retention, single-flight retry and Windows resume; [policy/evidence](KRISS-TIME-SYNC.md) |
| Date timetable/period overrides and lunch | Inherited day, live weekday link or direct day, independent period times and global default-OFF lunch. [Overrides](DATE-OVERRIDES.md) |
| Vacation periods | 일과 › 방학 기간 설정... edits ranges, optional period times, repeating weeks and dated lessons. Vacation weekdays count only visible, nonblank cells with times and show 방학 중 when none remain. [Editor and cell behavior](DATE-OVERRIDES.md) |
| Week navigation / date columns / Today indicator | Exactly ±7 days, per-date provenance, browsing independent of actual status, no viewed-week persistence; [Navigation](WEEK-NAVIGATION.md) |
| Profile persistence / degraded handling | Writer v6, strict v1–v6 readers, exact copy before upgrade, preserve corrupt originals and block writes. [Persistence](PERSISTENCE.md) |
| Display presets and settings transaction | Four defaults, Time/Date/Weekday/Status typography, format/visibility, live Preview and last-Apply rollback; [Display](DISPLAY-SETTINGS.md) |
| User display presets | Stable IDs, Save As/select/rename/update/inactive delete, shared display/library transaction; [Display](DISPLAY-SETTINGS.md) |
| Bundled/system/online fonts | Licensed resources, installed families, explicit pinned download/local cache and fallback; [Fonts](FONT-CATALOG.md) |
| One-preset file sharing | .stwpreset v1, strict preview/collision decision, Draft until Apply; [Preset files](PRESET-IMPORT-EXPORT.md) |
| Full profile backup/restore and Recovery Required | .stwbackup v1 exports embedded v6 and reads v4–v6. All semesters/global data, full rollback, explicit recovery. [Backup](BACKUP-RESTORE.md) |
| Multiline screen fit | Content growth/shrink, monitor cap and body-only vertical scrolling; [Backup screen-fit evidence](BACKUP-RESTORE.md) |
| Window placement/preferred size | Machine-local state, completed gestures/reset, current monitor/DPI fit; [Placement](WINDOW-PLACEMENT.md) |
| Tray / single instance | X hides, explicit Exit, hidden refresh, secondary activation; [Lifecycle](TRAY-LIFECYCLE.md) |
| Windows autostart | Explicit tray toggle, exact per-user OS registration/read-back; [Autostart](AUTOSTART.md) |
| Semester Sets | Ordered stable identities, explicit switch/create/copy/rename/inactive delete, scoped edits and all-semester restore. New semesters start without vacations or date overrides. [Semesters](SEMESTER-SETS.md) |
| Widget appearance and window interaction | Independent 0–1 opacity for header/cell/current-period/border brushes (text stays opaque), separate header/cell typography, frameless transparent MainWindow kept below other apps by event-driven z-order, threshold body drag preserving double-click/F2 edit, move lock with resize kept, right-click **창 설정...** for preferred DIP size and lock; optional strict `table.version=1` and `moveLocked` extensions with pre-extension byte backups; [ADR 0026](adr/0026-widget-appearance-and-window-interaction.md), [partial native evidence](WINDOWS-NATIVE-VERIFICATION-2026-10-19.md) |
| Display colors | Eight opaque `#RRGGBB` colors: four table backgrounds, border, header/cell text and clock-area text; existing Draft/Preview/Apply, presets, preset files, profile and backup; optional strict `colors.version=1` with a pre-extension byte backup; [ADR 0027](adr/0027-display-colors.md). Native verification pending |
| Built-in color themes | Six themes (기본, 이전 앱 내 설정, 슬레이트/파랑 밝음·어두움) load colors and opacities into the Draft; no theme identity stored; [ADR 0028](adr/0028-display-color-themes.md). Native verification pending |
| Data interchange processing/transaction foundation | Seven-period legacy conversion. Read .stwshare v1/v2 and write visible rows in v2. Selected times replace the complete base schedule. Bounded reads and atomic writes. **UI not connected**. [Data interchange](DATA-INTERCHANGE.md) |

Latest recorded full Windows suite: 1,538 passed at `0893417` (GitHub Actions run for PR #21 on 2026-12-23).
CI evidence for main is recorded in [Continuity](CONTINUITY.md). Native approvals cover only scenarios documented in the
linked evidence. “Implemented” does not imply release readiness or all native paths verified.
Profile schemas v1–v5 in older milestone records describe prior writers.

## Remaining work

| Feature | Status / remaining boundary |
| --- | --- |
| Teacher profiles/groups | DEFERRED — FOUNDATION READY / NOT IMPLEMENTED; stable IDs, many-to-many references and (ProfileId, SemesterId) logical ownership; [Foundation](TEACHER-PROFILE-GROUP-FOUNDATION.md), [ADR 0023](adr/0023-teacher-profile-group-ownership.md) |
| Multi-teacher import | DEFERRED; future explicit creation/update mapping of several profiles and their relevant SemesterId timetables; current single-candidate Base import unchanged |
| KRISS diagnostic UX | Source/status UI remains deferred; no new setting or sync popup. Limited native UX accepted for current clock |
| Notification suspend/resume integration | DEFERRED; clock resync implemented under ADR 0024, notification replay/dedup remains separate |
| Class notifications | PLANNED; must consume the shared KRISS-capable Application Clock; scheduling/dedup/resume and actual Windows delivery remain; first-close tray notice is a different feature |
| Legacy migration / legacy backup import | Raw timetable/time processing and commit foundation implemented; source discovery, user preview/selection and full five-file/backup conversion remain PLANNED; native v1–v5 migration already implemented |
| Selective timetable/period file sharing | .stwshare v1/v2 processing implemented. User preview, selection and menu integration remain PLANNED. Presets and full backups use separate formats. |
| Installer and updater native acceptance | Velopack installer, CI artifacts, releases (ADR 0029) and automatic updates from stable GitHub Releases (ADR 0032) are implemented; real-PC install/uninstall and a real release-to-release update remain to verify. Signing, channels, MSI and the supported OS matrix remain DEFERRED |
| Widget appearance/window interaction native acceptance | Move lock and stay-below z-order are implemented (ADR 0026). Korean IME composition and 150/200% DPI remain unverified, and black text over dark desktop icons read poorly through transparent cells; [evidence](WINDOWS-NATIVE-VERIFICATION-2026-10-19.md) |
| Linked/user-defined themes and final visual design | PLANNED; colors (ADR 0027), the in-app graphical color adjustment window ([ADR 0035](adr/0035-in-app-color-adjustment.md)), built-in themes (ADR 0028), brush opacity and table typography (ADR 0026) are implemented. Linked or user-defined themes and a clock-area background are not. Native contrast/DPI/IME checks remain |
| Title / independent AM-PM typography, additional date formats/alignment/spacing | FUTURE; current AM-PM uses Time typography; implemented format/visibility subset is listed above |
| Arbitrary local font import / cache management UI | OPTIONAL FUTURE; curated bundled/online catalog is implemented |
| Small rectangular paste / date-target bulk import / .xlsx template export | FUTURE; current School/Canonical Base import and TSV template copy are implemented |
| Today button / calendar/date-click navigation / remember viewed week | DEFERRED candidates; current previous/next week and restart-current-week behavior are implemented |
| Upcoming highlight | OPTIONAL / DEFERRED; current highlight is implemented |
| Semester ranges/auto-selection/reorder/history and special school calendar | NOT IMPLEMENTED; current explicit Semester Sets do not infer dates from names |

No new implementation or schema change is authorized by this inventory.
[Continuity future boundary](CONTINUITY.md#future-teacher-profiles-and-groups--deferred-decision)
records the approved logical ownership; physical schema and selection design remain deferred.
Semester Sets remain COMPLETED; the teacher/group foundation adds no implemented feature.

## Clock/Status presentation — 2026-09-10

Compatibility anchor for the original ADR 0008 link. That dated requirement is now implemented
for the subset listed above (ADR 0014–0017); only the explicitly remaining customization
items in the roadmap are future work. Detailed historical evidence remains in
[Display Settings](DISPLAY-SETTINGS.md) and [Font Catalog](FONT-CATALOG.md).
