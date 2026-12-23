# Project continuity

Tool-independent handoff entry point. Snapshot date: 2026-12-23.
Read this after [README](../README.md), then follow [Development](DEVELOPMENT.md).
This repository contains the implementation and authoritative project documentation.

## Authority and reading order

1. [Product Contract](PRODUCT-CONTRACT.md): approved product meaning and invariants.
2. [Accepted ADRs](adr/README.md): design decisions, including explicitly superseding follow-ups.
3. Current source and tests: evidence of what is actually implemented.
4. [Architecture](ARCHITECTURE.md), [Persistence](PERSISTENCE.md) and feature documents.
5. This current-state snapshot: navigation and verified baseline, not a replacement contract.
6. [Git history](PROJECT-HISTORY.md): why/when changes landed.

A contract/code discrepancy must be reported and resolved explicitly; tests alone cannot
approve a product change. Dated foundation records describe their original milestone:
later approved decisions supersede earlier exclusions. Historical “commit pending” or
native checkpoint text is evidence history, not a current continuation requirement.
[Legacy Golden Reference](LEGACY-REFERENCE.md) is immutable behavior/evidence reference,
not an implementation template. AI conversations, session memory and private notes are
not authoritative and are not needed to build or resume development.

## Verified implementation baseline

### Import and share files, Task 3 — 2026-12-23

[ADR 0040](adr/0040-variable-period-count.md) covers [spreadsheet input](TIMETABLE-BULK-INPUT.md)
and [share files](DATA-INTERCHANGE.md). Both spreadsheet formats accept 7–10
periods. The preview shows the resulting visible base week, including retained
lessons. Share files read v1 and v2 and write only visible rows in v2. Selecting
times replaces the entire semester schedule. Selecting the timetable replaces
only the rows common to the file and the resulting semester. Later lessons
remain stored. Share file menus and dialogs remain deferred. Date and vacation
editors show the missing-time note only above seven visible periods.

Windows checks used repository-local temporary data, fake clocks, in-memory
clipboard substitutes and unshown WPF objects.

- `dotnet build SchoolTimetableWidget.sln --no-restore -p:UseSharedCompilation=false`
  finished with **0 warnings, 0 errors**.
- `dotnet test SchoolTimetableWidget.sln --no-restore --no-build` with a
  `FullyQualifiedName` filter for TimetableImport, DataInterchange, MissingTimeNote
  and TimetableDataImportTests passed **263 tests, 0 failed, 0 skipped**.
- The same command filtered to the CurrentStatus, DataInterchange, DateOverrides,
  DisplaySettings, Periods, PeriodScheduleEditing, Persistence, SchoolDays, Semesters,
  Time, Timetable, TimetableImport, Vacations, WindowPlacement and WidgetMenu
  namespaces passed **1,570 tests, 0 failed, 0 skipped**, including the focused tests.
- Review then restored the import of school tables whose longest day is below seven
  periods. After that fix, outside the implementer's sandbox, the full Windows suite
  passed **1,719 tests, 0 failed, 0 skipped**. The Core-only suite, in a separate copy,
  passed **404 tests, 0 failed, 0 skipped**.
- **Native checks have not been performed for this change.**

### Vacation schedule editing, Task 2 — 2026-12-23

[ADR 0040](adr/0040-variable-period-count.md) and the [editor guide](DATE-OVERRIDES.md)
cover 방학 일과 시간 사용 in both vacation modes. Each vacation keeps its own draft.
Unchecked schedules save as null. Enabled schedules use the date editor's time rules.
Applying the list refreshes the displayed week and today's status after a successful
save. Task 3 above records the subsequent import and share changes.

Windows checks used repository-local temporary data, fake clocks and unshown WPF objects.

- `dotnet build SchoolTimetableWidget.sln --no-restore -p:UseSharedCompilation=false`
  finished with **0 warnings, 0 errors**.
- `dotnet test SchoolTimetableWidget.sln --no-restore --no-build` with a
  `FullyQualifiedName` filter covering CurrentStatus, DataInterchange, DateOverrides,
  DisplaySettings, Periods, PeriodScheduleEditing, Persistence, SchoolDays, Semesters,
  Time, Timetable, TimetableImport, Vacations, WindowPlacement and WidgetMenu passed
  **1,502 tests, 0 failed, 0 skipped**.
- Outside the implementer's sandbox, the full Windows suite then passed **1,643 tests,
  0 failed, 0 skipped**. The Core-only suite, in a separate copy, passed **347 tests,
  0 failed, 0 skipped**. **Native checks have not been performed for this change.**

### Variable period count and storage, Task 1 — 2026-12-23

[ADR 0040](adr/0040-variable-period-count.md) implements the first task of the
[approved plan](superpowers/plans/2026-12-23-period-count-vacation-schedule.md).
The semester schedule sets the visible count from seven through ten. The profile and
backup keep hidden cells and lessons. Each vacation in unreleased v6 now requires
`periodSchedule` (nullable). Date, vacation and semester schedules are selected in that
order. Task 2 adds the vacation schedule editor. Task 3 supersedes the original
seven-row import and share behavior, including how selected times are replaced.

Windows verification used repository-local temporary data and unshown WPF objects.

- `dotnet build SchoolTimetableWidget.sln --no-restore -p:UseSharedCompilation=false`
  finished with **0 warnings, 0 errors**.
- `dotnet test SchoolTimetableWidget.sln --no-restore --no-build` with a
  `FullyQualifiedName` filter covering CurrentStatus, DataInterchange, DateOverrides,
  DisplaySettings, Periods, PeriodScheduleEditing, Persistence, SchoolDays, Semesters,
  Time, Timetable, TimetableImport, Vacations, WindowPlacement and WidgetMenu passed
  **1,485 tests, 0 failed, 0 skipped**.
- The implementer's sandbox could not run the Core-only suite (NETSDK1005) and did not
  run the full suite. Both were then run outside it on the same tree. The full Windows
  suite passed **1,626 tests, 0 failed, 0 skipped**. The Core-only suite, in a separate
  copy, passed **342 tests, 0 failed, 0 skipped**.
- **Native checks have not been performed for this change**, including interaction,
  visible window resizing, scrolling and DPI.

### Vacation periods and weekday substitution — 2026-12-23

The user approved the [design](superpowers/specs/2026-12-23-vacation-weekday-substitution-design.md).
[ADR 0039](adr/0039-vacation-periods-and-weekday-substitution.md) records the decision.
일과 › 날짜별 예외 설정... offers a live weekday link or a direct day alongside the default.
일과 › 방학 기간 설정... edits inclusive empty or supplementary periods in one draft.
Task 6 adds 매주 반복 and 특정 날짜 수업. A dated lesson replaces just its own slot.
On vacation weekdays only nonblank resolved cells count, including direct and linked days.
An empty result shows 방학 중. The unshipped v6 format now requires a `lessons` array
for each vacation and no longer stores a period count.
The active semester owns both features. See [date and cell behavior](DATE-OVERRIDES.md).

[Profile v6](PERSISTENCE.md) reads v1–v6 and preserves the original bytes before upgrading
on write. [Backup v1](BACKUP-RESTORE.md) exports embedded v6 and reads v4–v6.

Task 6 verification on Windows used repository-local temporary data and unshown WPF objects.

- `dotnet build SchoolTimetableWidget.sln --no-restore -p:UseSharedCompilation=false`
  finished with **0 warnings, 0 errors**.
- `dotnet test SchoolTimetableWidget.sln --no-restore --no-build` passed **1,538 tests,
  0 failed, 0 skipped**. The focused vacation, v6 and date editor run passed 141 tests.
- The Core-only suite (`CoreOnlyTests=true`), run on Windows in a separate copy, passed
  **322 tests, 0 failed, 0 skipped**. Linux Core-only results come from CI and are not
  recorded here.

The app was not launched. **Native checks have not been performed for this change**,
including actual menu and date entry, Esc, title-bar X, IME and DPI.

### Color adjustment hue bar fix — 2026-11-05

The user reported on a real PC that the ADR 0035 hue bar could not be dragged. The bar had no
background, and its children are not hit-testable, so WPF hit testing skipped it. It now has a
transparent background. A regression test hit-tests both the square and the bar. The HSV readout
also moves to its own line, so it no longer wraps mid-word. Verification is CI-only.

### Tray menu look — 2026-11-05

[ADR 0038](adr/0038-tray-menu-look.md), a follow-up the user chose, gives the Windows Forms tray menu
the widget menu's light, rounded look through a custom renderer. Its items and behaviour are
unchanged. Verification is CI-only; no native check has been performed.

### User-arranged clock area — 2026-11-05

[ADR 0037](adr/0037-clock-area-layout.md) implements stage 4 and completes the approved UI
direction below. Date, weekday, time and status each choose a line (1–3), a position and an
order in display settings › 시계 › 배치. Each built-in style starts with its former arrangement,
including 디지털's three centered lines. Display payloads gain an optional strict `clock` object.
A colors-extended profile is backed up to `profile-before-clock-*.json` before its first clock
write. Verification is CI-only; no native check has been performed.

### Color adjustment window and menu look — 2026-11-05

[ADR 0035](adr/0035-in-app-color-adjustment.md) implements stage 3. Clicking a color swatch in
display settings opens an in-app popup. It has a saturation/brightness square, a hue bar, the
hex box, recommended colors, run-local recent colors and contrast checks that only warn.
선택/outside click keeps the color and 취소/Esc restores it; neither saves. [ADR 0036](adr/0036-modern-context-menu-theme.md)
restyles WPF right-click menus with the mock-up's light rounded look. No storage format changed.
Verification is CI-only; no native check has been performed.

### Display settings left section list — 2026-11-05

[ADR 0034](adr/0034-display-settings-section-layout.md) implements stage 2 of the approved UI
direction below. The display settings window now has a left list of four sections: 스타일, 시계,
시간표 글꼴 and 색상·투명도. Color rows pair each swatch and hex box with its opacity slider. A
% readout and inline errors are added. Theme buttons show color strips, and preset management
moves into an expander. No setting or storage format changed. Verification is CI-only; no native
check has been performed.

### Unified widget right-click menu — 2026-11-05

[ADR 0033](adr/0033-unified-widget-context-menu.md) replaces the two right-click menus with one shared
menu, grouped into 학기, 시간표, 일과, 표시 설정, 창 and 데이터. It adds 위치 고정 / 위치 고정 풀기
(the ADR 0019 movement lock, saved at once) and 위젯 숨기기 (the close-to-tray path). The cell tooltip
is shortened. No storage format changed. This session could not download the .NET SDK, so nothing
was built or run locally. Verification must come from the Windows CI job. No native check has been
performed.

### Approved UI direction, not yet implemented — 2026-11-05

The user reviewed interactive mock-ups and approved the following. Each item still needs its own
ADR and contract update before implementation (AGENTS.md rules 4–5).

- **Display settings window: left-list layout.** Implemented by ADR 0034 (see above); kept here
  as the approved description.
  - Sections in a left list: 스타일, 시계, 시간표 글꼴, 색상·투명도.
  - 스타일 separates presets, which save everything, from themes, which load colors and
    opacity only. Theme buttons show color strips. Preset management moves behind 관리 ▾.
  - 색상·투명도 puts each target on one row: swatch, `#RRGGBB` and its opacity slider with a %
    readout. Invalid input is reported next to its field.
- **In-app color adjustment window.** Implemented by ADR 0035 (see above).
  - Clicking a swatch opens an owned in-app popup, not the Windows color dialog.
  - It holds a hue bar, a saturation/brightness square (pointer and arrow keys), the `#RRGGBB`
    box, a before/after sample, 24 recommended colors and recently used colors.
  - Changes preview at once. 선택 keeps the color; 취소 restores the previous one. Neither saves:
    the settings window's 적용/확인 still does.
  - A low text/background contrast only warns: under 4.5:1 cautions, under 3:1 warns. It never
    blocks. The warning notes that a background below 100% opacity makes real contrast depend
    on the desktop.
  - No alpha input, so R11 holds. A screen eyedropper is deferred.
- **Clock-area layout.** Implemented by ADR 0037 (see above), with up to three lines so the
  digital style keeps its look (user decision 2026-11-05).
  - Each element (날짜, 요일, 시간, 상태) gets its own show/hide, position
    (왼쪽, 가운데 or 오른쪽) and order. Elements in the same position follow list order.
  - One-line and two-line arrangements must both be possible.
  - When space runs out, the status shrinks first, then the weekday, then the date. The time is
    never truncated.
  - The default must reproduce today's look: everything left-aligned, in the order 날짜, 요일,
    시간, 상태.
  - This adds display configuration and so extends the profile, preset and backup payloads. It
    needs a new ADR following the ADR 0027 optional-extension pattern.

### Releases — 2026-11-04

| Release | Commit | Notes |
| --- | --- | --- |
| [v0.1.0](https://github.com/chuthulhu/school-timetable-widget-next/releases/tag/v0.1.0) | `bd6c7c464e3729543a967f73d73383e562c77b36` | First release; includes the installer (ADR 0029), automatic updates (ADR 0032) and all features merged up to PR #11 |
| v0.1.1 | the commit carrying this entry | Released right after v0.1.0 to exercise the first release-to-release automatic update |
| v0.2.0 | the merge commit of PR #13 | Unified right-click menu with 위치 고정 and 위젯 숨기기 (ADR 0033); released at the user's request before the native checks listed in ADR 0033 |
| v0.3.0 | the merge commit of PR #14 | Display settings window with a left section list (ADR 0034); released at the user's request before the native checks listed in ADR 0034 |
| v0.4.0 | the merge commit of PR #15 | In-app color adjustment window (ADR 0035) and modern right-click menu look (ADR 0036); released at the user's request before the native checks listed in those ADRs |
| v0.5.0 | the merge commit of PR #17 | User-arranged clock area (ADR 0037, PR #16, adds the profile `clock` object) and tray menu look (ADR 0038); released at the user's request before the native checks listed in those ADRs |
| v0.5.1 | the merge commit of PR #18 | Fixes the color adjustment hue bar, which ignored the pointer and was clipped by 10 DIPs (reported on a real PC) |
| v0.6.0 | the merge commit of PR #22 | Vacation periods with empty or supplementary timetables and their own period times, weekday substitution by link (PR #21), and semesters with 7–10 periods (PR #22). Writes profile v6, which v0.5.1 and earlier cannot read |

**v0.1.0 assets.** The release carries six files: `SchoolTimetableWidgetNext-win-Setup.exe`
(about 83 MB, the file users install), `SchoolTimetableWidgetNext-win-Portable.zip`,
`SchoolTimetableWidgetNext-0.1.0-full.nupkg`, and the update feed `releases.win.json`,
`RELEASES` and `assets.win.json`.

**How v0.1.0 was produced.** It came from the manual `installer.yml` run 41809023267 with
`release_version=0.1.0`. The installer job succeeded on the first attempt. The release job
then hit GitHub API errors three times between 09:41 and 09:44 UTC: HTTP 500, then 502, then
500. The second attempt created the tag before failing. After a 20-minute pause, the fourth
attempt succeeded.

**How to release.** Agent sessions cannot push tags. Release by running `installer.yml` on
`main` with `release_version`, or by publishing a release in the GitHub UI (ADR 0029). Every
release must be a plain SemVer stable version, so the updater offers it. A failed release job
that already created the tag can be re-run as is; `gh release create` reuses the existing tag.

**Not yet verified.**
- No real-PC install of v0.1.0, and no update from v0.1.0 to a later release, has been
  observed.
- Code signing is absent, so SmartScreen warns on first run.

### Automatic updates — 2026-11-04

[ADR 0032](adr/0032-automatic-updates.md) lets an installed copy update from stable GitHub
Releases:

- It checks one minute after start, then every six hours, or on demand from the tray's
  업데이트 확인.
- A newer release downloads in the background.
- The release installs at the next start, or at once when the user chooses 업데이트 후 다시
  시작 in the tray, which uses the normal exit path.
- User data is untouched.

v0.1.0 is the first release and includes the updater. Verification is CI-only. A real
release-to-release update has not been performed yet.

### Application and tray icon — 2026-11-03

[ADR 0031](adr/0031-app-and-tray-icon.md) replaces the generic tray icon and gives the
executable, the shortcuts and the setup program an icon: concept A, chosen by the user, with
teal rounded tiles and an amber current tile. Verification is CI-only, recorded on the pull
request.

### Tile layout and semester menu — 2026-11-03

At the user's request, [ADR 0030](adr/0030-tile-layout-and-semester-menu.md) makes these
changes:

- Table slots are separate rounded tiles: a 4-DIP gap and a 6-DIP radius.
- The line under the clock area is removed.
- Semester switching and 학기 관리... move into a 학기 submenu on both right-click menus.

Verification is CI-only, recorded on the pull request.

### School import with shorter days — 2026-11-02

The user reported that a real school timetable export failed to import. Its header ran
1–7, 1–7, 1–6, 1–7, 1–7: Wednesday ended at period 6. School import now accepts day groups
of fewer than seven periods. It imports their missing periods as empty slots and names
those days in the evidence ([ADR 0007 amendment](adr/0007-bulk-timetable-input.md)).
Verification is CI-only, recorded on the pull request. No native clipboard check from
Excel has been performed.

### Velopack installer — 2026-11-02

[ADR 0029](adr/0029-velopack-installer.md) adds a per-user, self-contained Velopack installer.

- **Installation.** The pack ID is `SchoolTimetableWidgetNext` and the app installs to
  `%LOCALAPPDATA%\SchoolTimetableWidgetNext\current`. User data in
  `%LOCALAPPDATA%\SchoolTimetableWidget` is always kept.
- **Startup.** `Program.Main` runs Velopack hooks before WPF and single-instance startup.
- **Uninstall.** It removes the autostart Run value only when that value launches the
  installed executable.
- **Builds.** `.github/workflows/installer.yml` builds the installer as an artifact on every
  PR and main push. Running it manually with `release_version` creates the tag and GitHub Release; publishing a release in the UI also attaches the installer.

There is no updater or code signing yet. Verification is CI-only, recorded on the implementing
pull request. No real-PC install or uninstall has been performed. That check is required
before the first tagged release.

### Display color themes — 2026-10-30

[ADR 0028](adr/0028-display-color-themes.md) adds six built-in themes:

- 기본.
- 이전 앱 내 설정: the user's own legacy `style_settings.json` at the Golden Reference,
  confirmed by the user.
- 슬레이트 and 파랑, light and dark: from the guideline palettes in
  `chuthulhu/physichu-platform` `guides/_core/tokens.json` (`_core@1.4.1-draft`, commit
  `cfb1712`).

A theme loads colors and opacities into the Draft only. Nothing is stored as a theme
identity, and storage formats are unchanged. Verification is CI-only, recorded on the
implementing pull request. No native rendering or readability check has been performed.

### Display colors — 2026-10-26

[ADR 0027](adr/0027-display-colors.md) adds eight editable opaque `#RRGGBB` colors. Four are
table backgrounds, plus the border, header text, cell text and clock-area text. Background and
border transparency stays with the ADR 0026 opacity sliders. The user approved free colors
including text colors and deferred themes. Display payloads gain an optional strict
`colors.version=1` object. Profile v5, preset v1 and backup v1 stay the outer versions. A
table-extended profile is backed up to `profile-before-colors-*.json` before its first colors
write. Defaults reproduce the previous fixed look.

Verification is CI-only for this change. The cloud session could not install the SDK, so no
local build or test ran. Results are those of the GitHub Actions run on the implementing pull
request. No native Windows rendering, contrast, DPI or IME check has been performed.

### Main integration — 2026-10-26

The user requested that every open branch be reviewed and merged into main or removed.
Both open draft PRs were integrated with merge commits, so the commit SHAs that evidence
records cite remain valid on main:

| Change | main commit | Notes |
| --- | --- | --- |
| [PR #2](https://github.com/chuthulhu/school-timetable-widget-next/pull/2): data interchange foundation ([ADR 0025](adr/0025-data-interchange-foundation.md)) plus widget appearance and window interaction ([ADR 0026](adr/0026-widget-appearance-and-window-interaction.md)) | `9cd52ee323a78af46b6510071c177f0fd53ff24e` | Head `d34aec3`; latest application source `5f90852`, whose evidence is below |
| [PR #3](https://github.com/chuthulhu/school-timetable-widget-next/pull/3): cloud development setup from PR #1 plus CI hang protection | `9a48beab9a923f75ff8e2ac6c9c1c1c153d89480` | PR #1 closed as superseded; its commit `c6e9047` is preserved |

PR #3 changed no application source, tests or schema. It added the
[Cloud development](CLOUD-DEVELOPMENT.md) setup, secret/user-data ignore rules and
`scripts/setup-codex.sh`. It dropped PR #1's standalone `windows-ci.yml` because it duplicated
the Windows job of `.github/workflows/data-verification.yml`, which is the only CI workflow.
That Windows job now fails a test that hangs for five minutes (`--blame-hang-timeout 5m`)
instead of waiting for the job limit. The job limit dropped from 20 to 12 minutes, and a newer
push to the same ref cancels an older run. An earlier run (38130020903) had hung without
output until its 20-minute limit. The fake-task race believed responsible was fixed in `5f90852`.

GitHub Actions [run 40270698876](https://github.com/chuthulhu/school-timetable-widget-next/actions/runs/40270698876)
on the PR #3 head `9c6b7f3` passed both the Linux Core-only job and the full Windows suite
job. Per-test counts were not read from that run's log. No local build or test ran during
the integration: the cloud session could not install the SDK because `dot.net` returned 403.
Native evidence is unchanged by the integration. The 2026-10-19 laptop record below remains
partial: Korean IME and 150/200% DPI are still unverified. The
`codex/data-interchange` and `codex/cloud-development-setup` branches were deleted after
merge. Their content is fully on main.

### Laptop Windows verification — 2026-10-19

Source `5f90852e263b61ec44813ae925769b9e192e4398` was checked on a Windows x64
laptop with SDK 10.0.402. Debug restore/build succeeded with zero warnings/errors;
the full Windows suite passed **1,294/1,294** and the isolated bootstrap passed
**18 cases** on 2026-10-19. These are prior execution results, not tests rerun for
this documentation update. [Dated native verification](WINDOWS-NATIVE-VERIFICATION-2026-10-19.md)
records timestamps, the 19-item scope and local evidence filenames.

Synthetic TEMP-profile checks confirmed scoped editing/save/restart, preview/cancel,
independent typography, body drag, tray lifecycle and left-edge resizing with movement
lock both off and on. After verifying foreground and coordinate ownership, transparent
cell double-click also opened its editor. Earlier unproductive pointer attempts are
not established product defects. At 21:26–21:30 KST, actual screen-region captures
confirmed desktop composition through transparent cells; black text overlapping dark
desktop icons had poor readability. Actual Korean IME composition and 150/200% DPI
remain unverified. This is partial native verification, not all-item acceptance or a
completed end-user installation/deployment. Diagnostic processes exited through the tray;
normal profile/autostart remained untouched. No screenshots or user data are committed.

### Data interchange foundation — 2026-10-07

User instruction: continue development while excluding direct native desktop behavior
changes. [Data interchange](DATA-INTERCHANGE.md) and [ADR 0025](adr/0025-data-interchange-foundation.md)
add raw legacy timetable/time conversion with supplementation reports, strict `.stwshare`
v1, selected Base replacement, bounded source reads and atomic export, and one reviewed
snapshot commit before runtime publication. **User-facing commands/dialogs are deferred.**
Profile v5, existing backup/preset formats and all native window/tray/input/OS code remain
unchanged. Full five-file legacy migration and teacher/group implementation remain deferred.

Local Linux evidence: Core-only baseline 215 tests; current suite 299 passed, 0 failed/skipped.
Full Windows-targeted source also compiled on Linux, warnings/errors 0. GitHub Actions
[run 37587681532](https://github.com/chuthulhu/school-timetable-widget-next/actions/runs/37587681532)
at `904aa668ab62a71c13b642820503dd2d7a0b2a6b` passed Linux Core 299 and full Windows
1,263 tests (0 failed/skipped), Windows build warnings/errors 0, and 18 isolated bootstrap
cases. These verify data/runtime transactions on a Windows runner, not native user-PC input,
tray/window interaction or rendering acceptance.
An independent clone of committed source at `2071161` repeated both local checks;
[committed-checkout evidence](CONTINUITY-VERIFICATION.md) records the exact scope.

Independent source review found two incorrect integration-test assumptions: schedule-only
replacement does not emit timetable ContentChanged, and restart must release the original
profile-store lease first. Initial Windows CI additionally exposed a locked-file test assuming
only IOException; it now accepts the documented file-access failure variants while retaining
original-byte and temporary-cleanup assertions. All corrected tests passed on Windows.
No additional actionable production finding was reported.

Remote push was initially blocked by automatic approval review. On 2026-10-07 the user
authorized GitHub upload/push/updates after security review. Review of changed files and
commit diffs found no credential/privacy signatures or actual user-data files; the connected
GitHub repository identity and ownership matched origin. The `codex/data-interchange` branch
is uploaded with [draft PR #2](https://github.com/chuthulhu/school-timetable-widget-next/pull/2).
Subsequent GitHub uploads/pushes/updates are authorized after security review; main merge
and native desktop operations are separate.

The sandbox originally denied VSTest local sockets; the same test assembly's xUnit
in-process runner succeeded. With network permissions VSTest also ran. NuGet's initial
audit warning cleared after a force restore routed through the inherited proxy. No audit
suppression, system network/clock changes or native desktop launch was used.

### Previous accepted KRISS milestone — 2026-09-29

KRISS implementation (2026-09-29): **IMPLEMENTED / AUTOMATED AND NETWORK VERIFIED**,
limited native UX accepted. Base checkout: clean main/origin/main
`1438e163c2b2b8fbba3ef8b1c3b4093987a46ec0`. That implementation had 1,161 passing tests
(78 new), zero failures/skips and build warnings/errors. Official endpoint readback and three
production-parser NTP responses succeeded in the actual-user execution boundary; default
sandbox UDP timed out. Evidence and next actions: [KRISS time sync](KRISS-TIME-SYNC.md).
User native acceptance was explicitly received; the isolated app exited normally and final
production inventory/autostart readback was unchanged. Committed-checkout evidence is in
[Continuity verification](CONTINUITY-VERIFICATION.md); app push precedes registry refresh.

| Item | Value |
| --- | --- |
| Repository / development branch | chuthulhu/school-timetable-widget-next / main |
| Verified implementation commit | da3aedca70bd4e5668ffdf7e331a62b34f743733 — feat: add KRISS application clock synchronization |
| Product maturity | IN_DEVELOPMENT; local Windows desktop application, no hosted service |
| Stack | WPF, .NET 10 LTS, CommunityToolkit.Mvvm 8.4.2 |
| SDK selection | global.json: 10.0.400, latestFeature, stable only |
| Profile writer / supported readers | schema v5 / strict v1–v5; v1–v4 upgrade in memory, next successful save writes v5 |
| Standalone preset | .stwpreset, presetFileVersion 1, one user display preset |
| Full backup | .stwbackup, backupFileVersion 1; new exports embed profileSchemaVersion 5; embedded v4/v5 accepted |
| Machine-local files | window-state.json v1, tray-state.json v1; OS autostart registration separately |
| Automated baseline | 1,161 passed, 0 failed/skipped; build warnings/errors 0 |
| Baseline native evidence | KRISS UX accepted 2026-09-29; [scope and limitations](KRISS-TIME-SYNC.md); previous Semester Sets evidence retained |

The implementation SHA deliberately identifies the last application change, not the
self-referential SHA of this documentation commit. Use `git rev-parse HEAD` for the checked-out
documentation revision and `git log -1 -- README.md docs/CONTINUITY.md` for its handoff commit.
The platform project registry pins the subsequently verified/pushed handoff revision.
[Continuity verification](CONTINUITY-VERIFICATION.md) records this milestone's fresh-checkout gate.

## Current capabilities and source entry points

| Capability | Implementation / evidence |
| --- | --- |
| 50 independent Mon–Fri × ten cells, seven to ten visible rows, lossless Subject/Class text | Core Features/Timetable; [editing](TIMETABLE-EDITING-FOUNDATION.md), [ADR 0040](adr/0040-variable-period-count.md) |
| School/Canonical bulk input, strict parsing, preview, atomic Apply, template copy | Core/Desktop Features/TimetableImport; [bulk input](TIMETABLE-BULK-INPUT.md). Captured active-semester Base target only |
| Editable semester schedule of seven to ten periods | Core Features/Periods and Desktop Features/PeriodScheduleEditing; [period editing](PERIOD-SCHEDULE-EDITING.md) |
| Current Status Header, six states, countdown, date-aware highlight | Core/Desktop Features/CurrentStatus and Core Time; one shared Application Clock snapshot per refresh; initial PC fallback then KRISS-derived KST, [sync](KRISS-TIME-SYNC.md) |
| Independent date timetable and date period overrides, optional lunch | Core Features/SchoolDays, Desktop Features/DateOverrides; [date overrides](DATE-OVERRIDES.md) |
| Vacation periods and weekday links | Core Features/SchoolDays and Features/Semesters, Desktop Features/Vacations, Features/DateOverrides and Features/Timetable. [ADR 0039](adr/0039-vacation-periods-and-weekday-substitution.md) |
| Previous/next week and independent per-date columns | Desktop Features/Timetable; [week navigation](WEEK-NAVIGATION.md). Actual status remains tied to today |
| Display customization and named user presets | Desktop Features/DisplaySettings; [display settings](DISPLAY-SETTINGS.md). Preview/Apply/OK/Cancel and stable preset IDs; table typography/opacity ([ADR 0026](adr/0026-widget-appearance-and-window-interaction.md)) eight RGB colors ([ADR 0027](adr/0027-display-colors.md)) and built-in themes ([ADR 0028](adr/0028-display-color-themes.md)) |
| Bundled/system/online fonts | Features/Fonts, Infrastructure/Fonts and Windows/FontLibrary; [catalog/licenses](FONT-CATALOG.md). Explicit download, local rendering, safe fallback |
| One-preset import/export | DisplayPresetFile and display Draft library; [preset format](PRESET-IMPORT-EXPORT.md) |
| Full-profile backup/restore, degraded mode, Recovery Required | Features/Persistence and Infrastructure/Persistence; [backup/recovery](BACKUP-RESTORE.md) |
| Multiline screen fit, preferred placement/size | Infrastructure/Windows/WindowContentMinimum, WindowPlacementController; [placement](WINDOW-PLACEMENT.md) |
| Tray show/hide, explicit Exit and per-user/session single instance | Features/TrayLifecycle and Infrastructure/Windows; [lifecycle](TRAY-LIFECYCLE.md) |
| Explicit Windows autostart | Features/Autostart, WindowsAutoStartRegistrationStore; [autostart](AUTOSTART.md) |
| Semester Sets | Core Features/Semesters, Desktop Features/Semesters and ProfileSnapshot; [semester ownership](SEMESTER-SETS.md) |
| KRISS synchronization | Desktop Infrastructure/Time, WindowsResumeSignal and App composition; official NTP, no system clock mutation or persisted correction; [ADR 0024](adr/0024-kriss-application-clock-sync.md) |

Repository paths in this table are relative to the corresponding project under `src/`.
Tests mirror the feature areas under `tests/SchoolTimetableWidget.Tests/`.
`App.xaml.cs` is the composition/lifetime entry; MainWindow composes feature views.
Core remains independent of WPF/Toolkit/Desktop. Full tests reference Core and Desktop on
Windows; explicit CoreOnlyTests mode runs the selected pure tests on Linux.

## Persistence boundaries

| Boundary | Owned data |
| --- | --- |
| Portable profile | Ordered Semester Sets, stable semester IDs/names and active ID. Each semester owns a base timetable, base schedule, date overrides including weekday links, and vacations. Display settings, user presets/font identities and lunch are global. |
| Machine-local convenience | Preferred window placement/size, tray notice receipt, Windows autostart OS registration, downloaded font cache |
| Local recovery evidence | Pre-restore snapshot, preserved corrupt original and recovery-required marker; safety material, never a disposable cache |
| Derived/runtime only | Current time/status/countdown/highlight, effective projections, viewed week, hidden tray state, applied geometry, Draft/Preview and font availability |

Production profile location is `%LOCALAPPDATA%/SchoolTimetableWidget/profile.json`.
A whole backup contains portable profile inputs only: every semester and the active ID.
It excludes window/tray state, autostart, font bytes/cache and browsing state.
A preset file contains one design and logical font references, not timetable/profile data.
See [Persistence](PERSISTENCE.md), [ADR 0019](adr/0019-machine-local-window-placement.md),
[ADR 0021](adr/0021-per-user-windows-autostart.md) and [ADR 0022](adr/0022-semester-ownership.md).

## Safety contracts to preserve

- Validate the complete candidate and **persist before publish**. Failed Apply retains prior
  commitment and retryable Draft. [Persistence](PERSISTENCE.md), [ADR 0003](adr/0003-settings-transaction.md).
- No partial restore or silent acceptance. Preserve recovery evidence; marker-first startup
  and explicit recovery are required after double failure. [Backup/Restore](BACKUP-RESTORE.md).
- Corrupt is not missing: preserve original bytes, use labeled degraded defaults, block writes.
  A degraded-origin rollback returns to degraded state, not a claim of healthy recovery.
- **Close != exit; hide != suspend.** X/Alt+F4 hides; tray Exit terminates; hidden refresh
  continues. Elect a single instance before profile/UI startup. [Lifecycle](TRAY-LIFECYCLE.md).
- Feature code must not read DateTime.Now/DateTimeOffset.Now directly. Only the PC fallback
  adapter reads wall time; consumers share one snapshot. [ADR 0004](adr/0004-application-time-source.md).
- Preserve legacy source unchanged. Do not vendor legacy implementation/history.
  [ADR 0001](adr/0001-golden-reference-policy.md).
- Machine-local UI/OS state is not portable profile state. Restore cannot change autostart
  or preferred geometry. Missing fonts preserve logical identity.

## Future teacher profiles and groups — deferred decision

**DEFERRED — FOUNDATION READY (2026-09-29); NOT IMPLEMENTED.**
[Teacher Profile / Group Foundation](TEACHER-PROFILE-GROUP-FOUNDATION.md) and
[ADR 0023](adr/0023-teacher-profile-group-ownership.md) now settle stable opaque
ProfileId/GroupId, many-to-many ProfileId references and logical teacher timetable ownership
by (ProfileId, SemesterId). School/semester schedules should not be duplicated per teacher.

The current product is still implicit single-teacher. This foundation left Semester Sets,
backup v1 and ActiveSemester semantics unchanged.
Physical nesting, selection hierarchy/UX, global versus per-profile active semester and
future migration/backup compatibility remain deferred. No implementation authorization,
teacher schema, migration code or speculative types are introduced by this foundation.

Foundation verification (2026-09-29): `dotnet restore`, `dotnet build --no-restore` and
`dotnet test --no-build --logger "console;verbosity=normal"` exited 0; 1,083 passed,
0 failed/skipped, build warnings/errors 0. Changed-document local file/heading links and
`git diff --check` passed. Diff scope is README/docs/ADR only: production source, tests,
schema, importer and recovery code are unchanged. Self-audit found no outstanding P1/P2
or contract conflict within this scope. No native input/rendering verification was performed.

## Resuming safely

Future notifications must consume this same Application Clock. Their scheduling/dedup/resume/
delivery milestone remains separate. Teacher Profile/Group stays FOUNDATION ONLY / DEFERRED.

Read the contract/ADR for the feature, inspect current code/tests and check the working tree.
Follow DEVELOPMENT for restore/build/test; use its fresh-checkout procedure to detect hidden
local dependencies. Record methods precisely: automated WPF object/event tests are not native
keyboard/IME/rendering, OS login or all-monitor/DPI evidence. Historical native limitations,
including suppressed tray balloons and the semester final hash-comparison limitation, remain
in their feature evidence documents; no missing local log is needed to understand them.

Keep durable decisions/results in the repository, update the current Feature Map and this
snapshot when implementation changes, and retain important evidence before cleanup.
Build output is reproducible; unknown files, sole backups, production profiles, font/license
source assets and recovery evidence must not be treated as generated disposable output.
