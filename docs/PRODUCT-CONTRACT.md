# School Timetable Widget Next — Product Contract v0.1

## Current reading guide

Current delivery and versions are summarized in [Continuity](CONTINUITY.md) and
[Feature Map](FEATURE-MAP.md). This contract retains dated approvals and their original
milestone exclusions; later approved follow-ups supersede those exclusions. A dated
in-memory-only or pre-implementation statement is not today's implementation status.
See [ADR index](adr/README.md) for all accepted decisions. No product behavior is changed
by this documentation consolidation.

## Status

**Approved baseline v0.1 (2026-09-08).**
이 문서는 `school-timetable-widget-next`의 authoritative Product Contract v0.1이다.
사용자가 P1–P10을 승인하고 A4/A5를 추가 승인하여 제품 계약 baseline을 확정했다.
2026-09-09 사용자가 A6 Current Status State Model을 추가 승인했다.
2026-09-09 사용자가 A7 Countdown Display Semantics를 추가 승인했다.
2026-09-09 사용자가 A8 Current Status Header Presentation Text를 추가 승인했다.
2026-09-09 사용자가 A9 Current Status Header Refresh Lifecycle을 추가 승인했다.
2026-12-23 사용자가 [방학 기간과 요일 대체](adr/0039-vacation-periods-and-weekday-substitution.md)를 승인했다.
2026-12-23 사용자가 [학기별 교시 수와 방학 일과](adr/0040-variable-period-count.md)를 승인했다.
승인된 planning handoff에서 이관했으며 제품 결정의 의미는 유지한다.
DEFERRED 구현 상세는 남아 있으며 모든 설계 완료, release-ready 또는 모든 상세의
implementation-ready를 뜻하지 않는다.

| Reference | Value |
| --- | --- |
| Legacy repository | `chuthulhu/school-timetable-widget` |
| Branch | `recovery-v1-release` |
| Golden Reference commit | `84de32a555633120bd6363a609a19cbc0a15e8ea` |
| Planning handoff commit | `a89d4ae8701788b744f89ee7b2407ba9df7ab488` |
| Recovery 판정 | COMPLETE AS GOLDEN REFERENCE; remaining MUST 0 |

Golden Reference는 사용자 동작·호환 입력·과거 결함의 증거다. Python 구현 template이 아니다.
기존 문서의 단계별 HEAD, 당시 미커밋/잔여 milestone 표현은 과거 기록으로 보존한다.
Legacy 근거는 Golden Reference 고정 commit에서 읽고, 승인된 계약의 이관 출처는 planning handoff commit으로 구분한다.
참조 범위와 읽기 방법은 [Legacy Reference](LEGACY-REFERENCE.md)를 따른다.

### Evidence sources

| Source | 이 문서에서 사용하는 근거 |
| --- | --- |
| [Recovery status](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/LEGACY-RECOVERY-STATUS.md) | 완료 판정, DPI/geometry 및 검증의 범위 |
| [Completion audit](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/RECOVERY-COMPLETION-AUDIT.md) | 정상 기능, known quirks, document-only/skip 구분 |
| [Feature map](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/FEATURE-MAP.md) | 5 JSON 의미, 데이터 소유권, sharing envelope |
| [Timetable spec](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/TIMETABLE-BEHAVIOR-SPEC.md) | 내용 왕복, 교시, 강조, 병합·AutoText 결함 |
| [Settings spec](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/SETTINGS-BEHAVIOR-SPEC.md) | Preview/Apply/Cancel, theme, precision, minimum |
| [Data lifecycle spec](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/DATA-LIFECYCLE-SPEC.md) | backup/restore/import, pending, partial failure |
| [Windows runbook](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/WINDOWS-REFERENCE-RUNBOOK.md) | tray/lifecycle, Windows evidence 및 미검증 범위 |

기존 automated/Qt object/native/source-only 증거의 등급을 그대로 구분한다.
특히 실제 notification delivery, autostart 등록/재로그인, 전체 lock/taskbar/overlap,
사라진 monitor, frozen 실행의 검증 완료를 주장하지 않는다. 이관된 문서는 새 .NET 구현의 검증 결과가 아니다.

## Product Goal

Windows 바탕화면에서 주간 시간표와 현재 수업을 빠르게 확인하고, 내용을 안전하게 편집하며,
모양·위치·크기를 유지하고, 기존 데이터를 새 제품으로 옮길 수 있는 작은 개인용 위젯을 만든다.
정상 사용자 의미는 유지하고, 호환 입력은 변환하며, 데이터 손실과 불명확한 저장 동작은 새로 설계한다.
세부 동작의 결정 상태는 아래 표를 따른다.

## Non-Goals

| 범위 | Status | 의미 |
| --- | --- | --- |
| QR 생성, QR image import, camera scan | OUT OF SCOPE — A3 APPROVED | 현재 제품에서 제외; 모바일 앱/동기화 workflow가 실제 범위에 들어올 때만 재검토 |
| 셀 병합·추정 span | OUT OF SCOPE — A2 APPROVED | 각 칸은 독립적이며 병합 요구가 생기면 명시적 merge metadata를 별도 설계 |
| Portable 필수 배포 | OUT OF SCOPE — A1 APPROVED | 초기 출시 필수조건이 아님; 영구 금지는 아님 |
| Legacy bugs 재현 | OUT OF SCOPE | 증거 보존과 제품 요구를 구분하는 사용자 지침; quirk를 자동 이식하지 않음 |
| Python source vendor / architecture copy | OUT OF SCOPE | [ADR 0001](adr/0001-golden-reference-policy.md)의 Accepted 정책 |
| System clock synchronization utility / Windows 시간 설정 변경 | OUT OF SCOPE — A5 APPROVED | 앱 내부 기준시각만 동기화. Windows system clock mutation 금지 |
| Time server 관리 UI / 임의 timezone·world clock | OUT OF SCOPE | 학교 시간표 위젯의 현재 제품 범위가 아님 |
| 모바일 sync | OUT OF SCOPE | 실제 제품 범위에 들어올 때 별도 검토; QR 재도입 근거가 아님 |
| 임의 Gap 이름 지정 | OUT OF SCOPE | 기본값은 긴 gap도 쉬는시간. 사용자 승인된 4→5교시 점심 표시 옵션은 아래 future presentation variant로 별도 계획 |

## Decision Status Legend

| Status | 의미 |
| --- | --- |
| APPROVED | 사용자가 명시적으로 확정한 결정. 다시 승인 요청하지 않음 |
| PROPOSED | 향후 추천안에 사용할 상태. 현재 P1–P10은 모두 APPROVED |
| DEFERRED | 해당 구현 단계의 ADR/UI 설계에서 결정 |
| OUT OF SCOPE | 현재 제품 범위에서 제외 |
| LEGACY EVIDENCE | 과거 동작의 근거이며 새 제품 요구가 아님 |

**MATCH / COMPATIBLE / REDESIGN은 이식 분류이며 승인 상태가 아니다.**
A1–A9, P1–P10 및 연결된 MATCH/COMPATIBLE/REDESIGN의 제품 수준 계약과 invariants는 APPROVED다.
명시적 DEFERRED 항목은 구현 단계에서 결정하며 승인 상태를 전파하지 않는다.
이 baseline의 승인 근거는 사용자 승인 결과다. 기존 RECOMMENDED, updater/build B 판정이나 테스트 존재만으로 승인한 것이 아니다.

## Approved Product Decisions

| ID | Status | 확정된 제품 결정 | 확정하지 않은 상세 |
| --- | --- | --- | --- |
| A1 | APPROVED | 일반 사용자 단위 설치형 기본 배포, Windows 시작 시 실행 옵션, 정상 uninstall, Portable 초기 필수 아님 | installer technology와 updater library는 DEFERRED; autostart 기본 OFF는 P7 |
| A2 | APPROVED | 월~금 × 학기별 7~10교시. 각 칸은 독립적이며 반복 문자열로 병합을 추론하지 않는다. 가져올 때 문자열을 보존한다. | ADR 0040. 향후 병합 요구가 생기면 새 metadata 기능으로 별도 검토 |
| A3 | APPROVED | QR 기능 제외. 공유는 PC ↔ PC 파일 기반을 기본으로 함 | 선택 공유는 P10, 파일 형식은 ADR 0025·0040 |
| A4 | APPROVED | Current Status Header: 요일 헤더 위의 독립된 고정 높이 영역에 현재 시각 `HH:mm:ss`(24시간제)와 학교 시간 상태를 항상 함께 표시 | countdown 의미는 A7, 한국어 presentation text는 A8; font/layout 구현, Upcoming 보조 강조는 DEFERRED |
| A5 | APPROVED | Application Clock / Standard Time Source: 공통 앱 시간원, KRISS 대한민국 표준시(KST) 우선, PC local time으로 즉시 시작 및 초기 동기화 불가 시 fallback, Windows system clock 변경 금지 | [ADR 0004](adr/0004-application-time-source.md), 2026-09-29 [ADR 0024](adr/0024-kriss-application-clock-sync.md)로 NTP/monotonic/last-good/retry/resume 상세 확정 |
| A6 | APPROVED | BeforeFirstPeriod, InPeriod, Break, AfterLastPeriod, Weekend, Vacation의 6개 상태와 아래 current/next/transition 계약 | ADR 0039에서 Vacation 추가. A7 countdown 계산과 표시 문구는 별도 책임 |
| A7 | APPROVED | Countdown Display Semantics: 초를 표시하지 않고 전체 남은 분을 floor; 양수 1분 미만은 LessThanMinute, 1시간 이상은 hours/minutes로 정규화, 0분 표시 없이 exact transition에 새 상태 사용 | 한국어 문자열 조합은 A8 Desktop presentation 책임; Header UI 미구현 |
| A8 | APPROVED | 한국어 단일 언어, CurrentTimeText/StatusText 분리, invariant `HH:mm:ss`, 아래 6개 상태 문구와 countdown 한국어 변환 | 표시 문구는 Desktop에서 처리. refresh lifecycle은 A9 |
| A9 | APPROVED | Current Status Header Refresh Lifecycle: 약 1초 DispatcherTimer, Start 즉시 refresh, cycle당 snapshot 1회와 동일 snapshot pipeline, 표시 ViewModel/loop 분리, missed tick replay 없음, 아래 Start/Stop/Dispose 계약 | Tray hide는 refresh 유지, Show 즉시 refresh (ADR 0020); KRISS resume 재동기화는 ADR 0024, notification resume은 유보 |

## Approved Decisions — P1–P10

| ID | Status | 승인된 제품 결정 | 상세 / 유보 경계 |
| --- | --- | --- | --- |
| P1 | APPROVED | WPF + .NET 10 LTS + CommunityToolkit.Mvvm | WinUI 3 비교 및 위험은 [ADR 0002](adr/0002-windows-desktop-stack.md); Phase 0 구조는 [ADR 0005](adr/0005-phase-zero-project-structure.md), installer·updater DEFERRED |
| P2 | APPROVED | Committed → Draft → Live Preview, 성공 Apply마다 baseline 갱신 | Theme/Reset도 동일 규칙; [ADR 0003](adr/0003-settings-transaction.md) |
| P3 | APPROVED | preferred size와 applied size 구분, Preview에서도 content minimum 재측정 | actual < minimum 금지; 화면보다 큰 minimum의 overflow UX는 DEFERRED |
| P4 | APPROVED | current-period 구간 `[start, end)` | 시작 포함·종료 제외; legacy exact-end inclusive를 의도적으로 변경 |
| P5 | APPROVED | 신규 설치 알림 OFF, 활성화 시 시작/사전 알림, 빈 수업 제외, 중복 방지, resume 후 지난 알림 몰아 보내지 않음 | scheduling policy와 Windows delivery 분리 |
| P6 | APPROVED | tray icon/show-hide/명시적 Exit 완전 종료, 사용자 세션당 instance 하나, 이동 잠금·resize 허용, taskbar 미표시 위젯 | X/Alt+F4는 hide; 두 번째 실행은 기존 instance 표시/활성화; ADR 0020 |
| P7 | APPROVED | 신규 설치 autostart OFF, tray에서 명시적 활성화 | OS registration이 source of truth; migration true로 자동 등록 금지; ADR 0021 |
| P8 | APPROVED | source 표시 → read-only parse → validation → 변환 preview/report → 사용자 선택 → 새 profile 1회 commit | 원본 불변, partial import 금지, corrupt ≠ missing, 자동 재import 금지 |
| P9 | APPROVED | 전체 profile backup/restore 및 legacy backup importer, committed revision 하나에서 backup | 전체 검증 후 restore, 실패 시 기존 상태 유지/완전 rollback; format 상세 DEFERRED |
| P10 | APPROVED | 시간표와 일과 시각을 선택적으로 파일 공유 | ADR 0025·0040. 공유 파일 v1·v2 읽기, v2 쓰기. 사용자용 메뉴와 대화상자는 보류 |

## MATCH Product Contracts

아래는 Golden Reference의 정상 사용자 의미를 추출한 APPROVED 제품 계약이다.
A4 Status Header, A5 Application Clock, A6 Current Status State Model, A7 Countdown Display Semantics, A8 Presentation Text 및 A9 Refresh Lifecycle은 새 제품 결정이며 legacy MATCH 증거로 분류하지 않는다.
각 성공 조건은 persistence 성공을 전제로 하며 실패를 성공처럼 처리하는 legacy quirk는 제외한다.

| ID | 영역 | 새 제품에서 유지할 사용자 의미 | Reference / 관련 결정 |
| --- | --- | --- | --- |
| M1 | Timetable | 학기 일과 길이에 따라 월~금 35~50칸을 표시하고 숨긴 수업을 보존한다. 빈 칸을 허용한다. SubjectText/ClassText에 한글/Unicode, 앞뒤 공백, 공백만 있는 문자열, 줄바꿈을 보존한다. 교과 다음에 반을 표시하고 빈 문자열이면 구분 줄바꿈을 생략한다. | A2, R3, ADR 0040 |
| M2 | Editing | Save 성공 즉시 화면에 반영하고 재시작 후 유지. Cancel/X는 미저장 편집만 폐기 | Timetable spec; R16 |
| M3 | Period/time | 기본 7교시, 학기마다 7~10교시 편집. 날짜별 일과, 방학 일과, 학기 일과 순으로 하나만 사용한다. 교시 수나 오늘 수업을 바꾸면 저장 성공 직후 상태와 강조를 갱신한다. | P4 `[start,end)`, A5 공통 clock, ADR 0040 |
| M4 | Highlight | 오늘이 표시된 평일에는 시각이 있는 현재 교시 한 칸을 강조한다. 평소 1~7교시는 빈 칸도 포함한다. 8교시 이후와 방학 평일에는 교과나 반이 있어야 한다. 숨긴 교시, 쉬는 시간, 주말에는 강조하지 않는다. | ADR 0039·0040, R4, R5 |
| M5 | Appearance | font/colors/opacity live preview, Apply 후 persistence, restart restore. header/body 및 highlight의 설정 의미 유지 | Settings spec; transaction은 P2, 크기/minimum은 P3 |
| M6 | Window | move, resize, geometry restore, hide/show, DPI/multi-monitor의 자연스러운 크기 변화와 왕복 안정성 | Recovery status / Windows runbook; P3/P6 |
| M7 | Data | 사용자 profile backup/restore, 파일 기반 timetable/time sharing | Data lifecycle spec; P8/P9/P10. legacy에 JSON export UI가 있었다고 주장하지 않음 |

| 기본 교시 | 시간 |
| --- | --- |
| 1 | 09:00–09:50 |
| 2 | 10:00–10:50 |
| 3 | 11:00–11:50 |
| 4 | 12:00–12:50 |
| 5 | 14:00–14:50 |
| 6 | 15:00–15:50 |
| 7 | 16:00–16:50 |

P4 예: 09:00:00 및 09:49:59는 1교시, 09:50:00은 쉬는 시간 또는 그 시각에 시작하는 다음 교시다.
기존 Timetable spec의 exact-end inclusive MATCH 표기는 **LEGACY EVIDENCE**로만 유지한다.
새 제품은 **APPROVED P4 `[start,end)`**를 A5 Application Clock이 제공하는 날짜·시각에 적용한다.
Current-period, break, countdown, notification scheduling은 같은 clock과 같은 interval semantics를 따른다.
UI 갱신 지연 허용치와 clock/resume 처리 세부는 DEFERRED다.

## Current Status State Model

**APPROVED — A6 (2026-09-09 사용자 명시적 승인).** Core 결과는 immutable 상태 사실이며
`Kind`, `CurrentPeriodNumber` (`int?`), `NextPeriodNumber` (`int?`), `TransitionTime` (`TimeOnly?`)을 제공한다.
ADR 0039에서 Vacation을 추가해 상태는 아래 6개다. current/next/transition의 잘못된 조합을 생성하지 못하도록 제한한다.

| Kind | 의미 | CurrentPeriodNumber | NextPeriodNumber | TransitionTime |
| --- | --- | --- | --- | --- |
| BeforeFirstPeriod | 평일 첫 교시 시작 전 | null | 첫 교시 번호 | 첫 Start |
| InPeriod | 평일 현재 교시의 [Start, End) 안 | 현재 교시 번호 | null | 현재 End |
| Break | 평일 두 교시 사이 공백 | null | 시간상 다음 교시 번호 | 다음 Start |
| AfterLastPeriod | 평일 마지막 교시 종료 이후 | null | null | null |
| Weekend | 토요일/일요일 | null | null | null |
| Vacation | 날짜별 예외까지 반영한 뒤 수업이 하나도 없는 방학 평일 | null | null | null |

TransitionTime은 현재 상태가 다음 상태로 바뀌는 예정 local school time이며 날짜가 없다.
이는 countdown duration이 아니다. 상태 결과/Resolver는 countdown 계산·정규화를 하지 않으며
별도 A7 계산기가 담당한다. Core는 display/localized string, 색상, WPF type 또는 notification 정보를 제공하지 않는다.
점심시간을 별도 상태로 만들거나 gap 길이로 추론하지 않는다. 기본 profile의 13:00은
Break, Next=5, TransitionTime=14:00이다. 공휴일/휴업일/특별일정 상태는 이번 범위에 추가하지 않는다.

하나의 `ApplicationTimeSnapshot`에서 얻은 local Date/TimeOfDay와 그 날짜의 방학 여부, 유효 교시로 계산한다.
주말은 방학 중에도 Weekend다. 빈 방학 평일에 시각만 변경해도 Vacation을 유지한다.
Clock을 다시 읽거나 source/revision/offset 자체로 분기하지 않는다. P4의 tick 정밀도 `[start,end)`를
유지한다. 정확한 End에는 종료한 교시가 current가 아니며, End와 다음 Start가 맞닿으면
즉시 다음 InPeriod가 되어 Break가 생기지 않는다.

입력 순서나 번호 크기가 아니라 Start 기준 시간 순서로 첫/다음/마지막 교시를 결정한다.
전체 schedule 검증은 주말 판정보다 먼저 수행하여 null entry, 중복 번호 및 겹침을 거부한다.
번호/구간 자체는 PeriodDefinition 생성 시 검증한다. Current Status 계산은 최소 한 교시가 필요하여
빈 definitions를 `ArgumentException`으로 거부한다. 유효한 부분 정의(예: 2, 4교시)는 제공한
schedule 기준으로 계산한다. 이 계산 API의 허용이 persisted profile의 유효성 승인을 뜻하지 않는다.
일과 전체의 번호와 순서, 가져오기 형식은 별도로 검증한다.
기존 CurrentPeriodResolver의 빈 입력 → null 계약은 유지한다.

## Countdown Display Semantics

**APPROVED — A7 (2026-09-09 사용자 명시적 승인).** Current Status Header의 현재 시각은
별도로 `HH:mm:ss` 24시간제로 표시하며 countdown에는 초를 직접 표시하지 않는다.

- 정확한 양수 duration이 1분 이상이면 전체 남은 분을 floor(내림)한다.
  `wholeMinutes = remainingTicks / TimeSpan.TicksPerMinute`의 정수 나눗셈을 사용한다.
- `0 < duration < 1분`은 `LessThanMinute` 의미다. 표시 예는 "1분 미만"이다.
- 전체 분을 `Hours = wholeMinutes / 60`, `Minutes = wholeMinutes % 60`으로 정규화한다.
  1시간 이상은 H시간 M분 의미이며 remainder가 0이면 H시간 의미다.
  예: 1시간 10분 → "1시간 10분", 2시간 00분 → "2시간".
- "0분", "0시간 0분" 또는 상태 전환 중 잠깐 countdown 0을 표시하지 않는다.
  정확한 transition 시각에는 동일 snapshot으로 구한 새 Current Status를 즉시 사용한다.

| 상태 | TransitionTime / countdown 의미 |
| --- | --- |
| BeforeFirstPeriod | 첫 교시 Start까지 |
| InPeriod | 현재 교시 End까지 |
| Break | 다음 교시 Start까지; 긴 gap과 선택적 점심 표시에도 동일한 countdown 의미 적용 |
| AfterLastPeriod / Weekend / Vacation | countdown 없음 (`null`) |

Core는 작은 immutable semantic value만 제공한다. `LessThanMinute = true`이면 Hours/Minutes는 0/0,
그 외에는 Hours >= 0, Minutes 0..59이며 Hours == 0이면 Minutes >= 1이다.
잘못된 필드 조합의 public 생성·변경을 허용하지 않는다. Exact duration은 내부 tick 계산에만 쓰고
결과에 보관하지 않는다. 한국어 예시 문자열, "종료까지"/"N교시까지", localization과 Header 문구 조합은
A8 Desktop presentation 책임이며 Core 타입에 저장하거나 반환하지 않는다. Notification scheduling으로 확장하지 않는다.

계산기는 caller가 상태 계산에 사용한 **동일한 ApplicationTimeSnapshot**을 받는다.
Clock/schedule 재조회, resolver 재호출, source/revision/offset 분기를 하지 않는다.
TransitionTime과 TimeOfDay는 같은 local school day이며 tick 차이를 직접 계산한다.
자정 wrap-around를 지원하지 않으며 PeriodDefinition의 Start < End 계약을 유지한다.
TransitionTime이 있는데 snapshot.TimeOfDay >= TransitionTime이면 잘못된 argument 조합이므로
`ArgumentException` (`status`)으로 거부한다. 이는 stale/inconsistent input 오용 방어이며 정상 UX가 아니다.
날짜·schedule provenance 전체를 검사하지 않으므로 동일 snapshot 전달은 caller 책임이다.

| 기본 profile 시각 | 상태 | 표시 의미 예 |
| --- | --- | --- |
| 08:42:11 | BeforeFirstPeriod | 17분 |
| 09:23:18 | InPeriod(1) | 26분 |
| 09:49:59 및 09:49:59.9999999 | InPeriod(1) | 1분 미만 |
| 09:50:00 | Break | 10분 |
| 09:54:07 | Break | 5분 |
| 12:50:00 | Break | 1시간 10분 |
| 13:59:00 / 13:59:01 | Break | 1분 / 1분 미만 |
| 16:50:00 | AfterLastPeriod | countdown 없음 |

## Current Status Header Presentation Text

**APPROVED — A8 (2026-09-09 사용자 명시적 승인, Phase 0.6 구현 전에 기록).**
v1은 한국어 단일 언어다. Header 결과는 `CurrentTimeText`와 `StatusText`라는 별도 텍스트로
제공하며 하나의 giant string으로 합치지 않는다. `CurrentTimeText`는 snapshot.LocalTime의
24시간제 `HH:mm:ss`이며 culture와 무관하게 zero-padding과 콜론을 유지한다(예: `09:05:07`).
Timezone/source/revision이나 오전/오후·AM/PM을 Header에 넣지 않는다.

| Kind | StatusText |
| --- | --- |
| BeforeFirstPeriod | `{NextPeriodNumber}교시까지 {CountdownText}` |
| InPeriod | `{CurrentPeriodNumber}교시 · 종료까지 {CountdownText}` |
| Break | `쉬는시간 · {NextPeriodNumber}교시까지 {CountdownText}` |
| AfterLastPeriod | `오늘 수업 종료` |
| Weekend | `오늘은 수업이 없습니다` |
| Vacation | `방학 중` |

구분자는 양쪽 공백을 포함한 ` · `이며 교시 번호는 Arabic digit + `교시`(1교시, 2교시 등)다.
Core `CountdownDisplayValue`를 아래와 같이 변환하며 floor나 duration을 다시 계산하지 않는다.

| CountdownDisplayValue | CountdownText |
| --- | --- |
| LessThanMinute == true | `1분 미만` |
| Hours == 0, Minutes > 0 | `{Minutes}분` |
| Hours > 0, Minutes == 0 | `{Hours}시간` |
| Hours > 0, Minutes > 0 | `{Hours}시간 {Minutes}분` |

예: `17분`, `1분 미만`, `1시간`, `1시간 10분`, `2시간`, `1시간 1분`.
Core invariant상 정상 입력에서는 `0분`이나 `0시간 0분`을 생성하지 않는다.
BeforeFirstPeriod/InPeriod/Break는 countdown 필수, AfterLastPeriod/Weekend/Vacation은 countdown이 없어야 한다.
잘못된 null/non-null 조합은 명시적으로 거부한다. Current/Next 번호와 countdown 필드의
Core invariant는 신뢰한다. Caller가 동일 snapshot으로 계산한 status/countdown을 전달할 책임을 갖는다.
Formatter는 clock 읽기, resolver 호출, schedule 조회, countdown 계산 및 source/revision 판단을 하지 않는다.

한국어 production 표시 문자열은 Desktop formatter 한 곳에 집중한다. Core는 localized text를 소유하지 않는다.
`.resx`, localization service, culture switch, resource provider 등 다국어 infrastructure는 현재 범위 밖이다.
A8 formatter foundation은 UI type, Header ViewModel/XAML, timer/polling/live update, Highlight UI를 포함하지 않는다.

## Current Status Header Refresh Lifecycle

**APPROVED — A9 (2026-09-09 사용자 명시적 승인, Phase 0.7 구현 전에 기록).**
기본 cadence는 DispatcherTimer의 약 1초(`TimeSpan.FromSeconds(1)`)다. 정확한 1000ms deadline을
보장하는 real-time timer가 아니다. ViewModel은 이미 계산된 CurrentTimeText/StatusText 표시 상태만
소유하며 clock, schedule, 계산기, timer 또는 layout 상태를 소유하지 않는다. 같은 문자열을 다시
적용할 때 불필요한 PropertyChanged를 발생시키지 않는다. 초기 빈 문자열은 구현 초기값이며
사용자-visible placeholder 계약이 아니다.

별도 Desktop refresh loop가 clock, 주입된 schedule, ViewModel과 DispatcherTimer를 조립한다.
한 RefreshNow cycle은 IApplicationClock.GetSnapshot()을 정확히 한 번 호출한다. 같은 snapshot의
날짜로 시간표와 일과를 결정하고, 방학 평일에 유효 교시가 없으면 Vacation을 사용한다.
그 밖에는 CurrentStatusResolver가 유효 교시로 상태를 구한다. 그 결과로 countdown과 현재 칸을
정하고 Header와 시간표에 반영한다. 중간 clock 재조회는 없다.

| Action | Lifecycle 의미 |
| --- | --- |
| Start | 실행 중이 아니면 즉시 RefreshNow 1회, 그 뒤 timer 시작 |
| 실행 중 Start | no-op; 추가 즉시 refresh 또는 중복 timer 시작 없음 |
| Stop | timer 중지; 반복 호출 가능 |
| Stop 후 Start | 현재 snapshot으로 즉시 새 refresh; 과거 missed tick 재생 없음 |
| RefreshNow | timer 실행 여부와 무관하게 현재 상태를 즉시 재계산; timer를 시작하지 않음 |
| Dispose | timer 중지, Tick handler 해제; 반복 Dispose 가능, 이후 Start/RefreshNow는 명시적으로 거부 |

Timer Tick 하나당 현재 snapshot 기반 refresh 하나만 실행한다. 지연·일시 정지 후 elapsed tick을
세거나 과거 시각을 순서대로 재생하지 않는다. 예를 들어 09:49:58 이후 현재가 09:50:03이면
한 번 계산하여 09:50:03의 Break를 적용한다. Windows system clock은 변경하지 않는다.

Loop 생성과 lifecycle/RefreshNow 호출은 소유 WPF dispatcher thread에서 수행하며 timer Tick도
같은 thread에서 ViewModel을 갱신한다. Background worker, generic scheduler 또는 별도
SynchronizationContext abstraction을 도입하지 않는다. Tray hide 중에도 refresh는 유지하며 Show에서
RefreshNow를 호출한다 (ADR 0020). Suspend/resume detection/integration은 **DEFERRED**다. Editable period persistence의 schedule source 교체 방식도 별도 설계다.

Phase 0.7은 ViewModel + live refresh loop foundation이다. Header XAML/rendering/layout,
실제 App activation/wiring, Highlight 및 KRISS sync 완료를 뜻하지 않는다.

## Current Status Header

**APPROVED — A4.** 월/화/수/목/금 요일 헤더 위에 시간표 grid와 독립된 고정 높이의 Status Header를 둔다.
시간표에 새 칸이나 행을 추가하지 않는 별도 UI 영역이다.
항상 현재 시각 `HH:mm:ss`(24시간제)와 현재 학교 시간 상태를 함께 표시한다.
현재 시각·날짜·학교 상태·countdown은 모두 A5의 동일한 Application Clock을 사용한다.

| 상태 | 현재 시각 예 | 학교 상태 예 | Current body cell |
| --- | --- | --- | --- |
| 평일 수업 전 | 08:42:11 | 1교시까지 17분 | 강조 없음 |
| 수업 중 | 09:23:18 | 1교시 · 종료까지 26분 | 해당 요일의 현재 교시 한 칸을 강조한다. 방학 밖에서는 1~7교시의 빈 칸도 포함한다. |
| 쉬는시간 | 09:54:07 | 쉬는시간 · 2교시까지 5분 | 강조 없음 |
| 긴 교시간 공백 | 13:07:42 | 쉬는시간 · 5교시까지 52분 | 강조 없음 |
| 마지막 수업 이후 | 16:58:26 | 오늘 수업 종료 | 강조 없음 |
| 주말 | 11:24:03 | 오늘은 수업이 없습니다 | 강조 없음 |
| 수업이 없는 방학 평일 | 09:23:18 | 방학 중 | 강조 없음 |

표는 기본 교시 profile의 UX 예이며 countdown의 내림·정규화 의미는 A7을 따른다.
수업 중 countdown은 현재 교시 종료까지, 수업 전/쉬는시간은 다음 교시 시작까지의 남은 시간을 뜻한다.
P4 `[start,end)`에 따라 정확한 종료 시각에는 종료한 교시를 current로 강조하지 않는다.
주말에는 시각상 수업 구간과 겹쳐도 주말 상태를 표시하며 current 강조가 없다.
Gap 길이로 점심시간을 추론하지 않는다. 기본값에서는 4→5교시 공백도 일반적인 쉬는시간이다. 후속 승인된 점심 표시 옵션을 켜도 Core 상태는 Break다.
사용자가 gap 이름을 붙이는 기능은 현재 계약 밖의 별도 feature다.

**APPROVED layout invariants:** 상태/시각 변경으로 Header 높이가 흔들리지 않는다.
초 단위 갱신으로 widget 전체 geometry가 바뀌지 않고, 시각 문자열 폭 변화도 layout을 흔들지 않는다.
가능하면 tabular numeral 특성을 활용하는 방향이며 font/layout 구현은 DEFERRED다.
시계 갱신으로 매초 시간표 전체의 배치를 다시 측정하지 않는다.
Current highlight 변경도 layout measurement를 바꾸지 않는다.

**DEFERRED:** 다음 교시 Upcoming 보조 highlight는 optional UX candidate이며 필수가 아니다.
Current와 Upcoming을 혼동하지 않는다. 한국어 presentation text는 A8로 확정했으며 font/layout 구현은 남아 있다.
현재 시각의 초 표시(`HH:mm:ss`)는 A4, countdown의 초 생략·내림·1분 미만·시간/분 의미는 A7 APPROVED다.

## Application Time Source

**APPROVED — A5**, [ADR 0004](adr/0004-application-time-source.md).
기본적으로 KRISS 대한민국 표준시(KST)에 동기화한 앱 내부 시간을 authoritative clock으로 사용한다.
앱 시작은 시간 서버 응답을 기다리지 않는다:

1. PC local time으로 즉시 시간표와 Header를 표시한다.
2. Background에서 KRISS 대한민국 표준시 동기화를 시도한다.
3. 성공하면 공통 Application Clock을 synchronized KST 기준으로 전환한다.
4. 동기화가 불가능하면 PC local time fallback을 사용한다. 시작 시 실패하면 PC 시각을 계속 사용한다.
5. 동기화 실패가 앱 시작이나 기본 시간표 사용을 막지 않는다.

앱은 **Windows system clock을 변경하지 않으며**, 동기화에 관리자 권한이나 시스템 clock mutation을 요구하지 않는다.
동기화 성공 뒤 매초 서버를 조회하지 않는다. 동기화한 reference에서 앱 내부 clock이 자연스럽게 진행한다.
가능하면 monotonic elapsed-time source로 wall clock 변경/timer jitter 영향을 줄이는 방향이며,
구체적 monotonic source와 시간 보정 알고리즘은 DEFERRED다.

### Single Application Clock

**APPROVED architecture invariant:** 하나의 공통 application time abstraction을 사용한다.
이름은 ApplicationClock 또는 TimeProvider 같은 개념 예시이며 구현 type을 확정하지 않는다.
Header의 `HH:mm:ss`, current-period, break, 다음 교시 countdown, 수업 종료,
weekday/date, notification scheduling은 모두 이 source를 사용한다.
기능별 직접 `DateTime.Now` / `DateTimeOffset.Now` 읽기를 금지한다.
PC fallback을 읽는 clock 경계 외부에서 별도 system clock을 사용하지 않는다.
Header는 KRISS, period calculator는 PC 시각, notification은 별도 clock을 읽는 구조는 허용하지 않는다.

모든 기능은 동일한 clock source/revision을 관찰한다. 한 번의 관련 상태 계산은 일관된 날짜·시각 snapshot을 사용하여
자정이나 sync 전환 중 서로 다른 source의 결과를 섞지 않는다. 여기서 clock revision은 동기화 reference/source의
일관성을 뜻하며 persistence의 committed profile revision과 구분한다. 구체적인 전파/주입 방식은 DEFERRED다.
Current-period와 break/countdown/notification scheduling은 같은 clock과 APPROVED `[start,end)` 경계를 따른다.

### Synchronization Details UX

**APPROVED:** 메인 Header는 현재 시간 + 학교 상태에 집중한다. 기술 동기화 상태를 상시 반복 노출하지 않는다.
시간 기준, 마지막 동기화, fallback 여부는 Settings 또는 tooltip/status detail에서 확인 가능하게 한다.
예: `시간 기준: 대한민국 표준시(KRISS) / 마지막 동기화: 13:02:14`.
Fallback 예: `시간 기준: PC 시각 / 표준시 동기화 실패 / 다음 동기화 시 다시 시도`.
예시 문구는 정확한 재시도 주기를 약속하지 않는다. 상세 표시 위치는 DEFERRED다.

**DEFERRED — Time Synchronization ADR / implementation spike:** 공식 KRISS endpoint, NTP client,
timeout, retry 횟수, periodic resync interval, drift correction, abrupt correction vs slew,
offline cache, monotonic 구현, test injection mechanism, suspend/resume 처리 상세.
공식 endpoint는 실제 구현 시 당시 공식 KRISS 문서로 재확인한다. 이 계획 문서에 임의 endpoint를 hard-code하지 않는다.
후속 spike는 clock 보정 시 상태 jump, fallback 오차, network 차단, resume와 notification 중복/지난 알림 억제를 검증해야 한다.

## COMPATIBILITY Requirements

**APPROVED — P8/P9.** 기존 JSON 의미를 읽고 새 내부 schema로 변환한다.
파일명/Qt 객체/저장 방식까지 새 내부 구조로 유지하는 요구는 없다.
기준은 [Feature map](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/FEATURE-MAP.md)과 [Data lifecycle spec](https://github.com/chuthulhu/school-timetable-widget/blob/84de32a555633120bd6363a609a19cbc0a15e8ea/docs/DATA-LIFECYCLE-SPEC.md)이다.

| ID | Legacy input | 보존할 의미 / 변환 경계 |
| --- | --- | --- |
| C1 | `widget_settings.json` | position, size, is_position_locked, screen_info, auto_start_enabled. source DPI가 없으므로 정확한 design geometry 복원을 주장하지 않고 변환 가정·보정을 보고. autostart는 P7 |
| C2 | `style_settings.json` | 6종 색상, header/cell/current-period/border opacity 0–255, theme, header/cell font. 개별 font 누락 시 구 font_family/font_size fallback 의미를 읽음. RGB/opacity 수치를 불필요하게 재양자화하지 않음 |
| C3 | `timetable_data.json` | 한국어 요일 → 문자열 교시 key → 문자열. 누락 셀은 빈 셀로 변환하고 report에 표시. 원문 전체를 SubjectText에, ClassText는 empty로 변환; 임의 parsing 없음. 반복 문자열·공백·newline 그대로 보존. merge/span 복원 안 함(A2) |
| C4 | `time_settings.json` | 문자열 교시 → start/end. 정상 legacy `9:00` 등 읽을 수 있는 시각은 명시적 정규화 보고. 누락 교시는 기본 profile로 보충하고 보고. invalid/reversed/overlap/extra period는 조용히 적용하지 않음 |
| C5 | `notification_settings.json` | notification_enabled, next_period_warning, warning_minutes 선호 읽기. 신규 설치 OFF와 구 선호 변환을 구분하고 실제 delivery는 별도 사용자 설정/OS 상태에 따름 |
| C6 | legacy backup folders | 위 5파일 및 선택적 description.txt를 입력으로 읽음. 일부 파일만 있는 folder는 누락을 보고하고 전체 변환 candidate를 검증. 기존 profile과 암묵적 부분 혼합 금지 |
| C7 | sharing envelope의 JSON 부분 | DEFERRED — PC 파일 입력의 COMPATIBLE 후보이며 실제 지원 상세는 후속 format 검토에서 결정. `timetable`/`time_settings` 최상위 category를 식별하고 선택한 내용만 명시적으로 변환 |

raw timetable JSON과 sharing envelope는 서로 다른 입력이다:

```json
{"월": {"1": "국어\n2층"}}
```

```json
{"timetable": {"월": {"1": "국어\n2층"}}, "time_settings": {"1": {"start": "09:00", "end": "09:50"}}}
```

첫 예는 C3, 둘째는 C7이다. 잘못된 shape를 빈 시간표로 성공 처리하지 않는다.
Legacy QR은 envelope의 UTF-8 JSON을 Base64로 감싼 **LEGACY EVIDENCE**다.
Base64 payload decoder, QR image/camera compatibility는 필수 migration blocker가 아니며 현재 기능 범위 밖이다(A3).
Legacy의 이미 손실된 문자열/alpha나 없는 merge metadata를 복원할 수 있다고 약속하지 않는다.

## REDESIGN Requirements

왼쪽은 **LEGACY EVIDENCE**이며 오른쪽은 새 desired contract다.
오른쪽의 제품 수준 계약은 **APPROVED**, 명시한 구현 상세는 **DEFERRED**다. 기존 quirk를 새 요구로 자동 승격하지 않는다.

| ID | Legacy evidence | 새 desired contract / 관련 결정 |
| --- | --- | --- |
| R1 | Timetable L1/L2: `A,A,B` open/save → `A,A,A`, merge 인접 셀 overwrite | A2 APPROVED: 병합 기능 제외, 독립 셀 문자열 무손실 유지 |
| R2 | Timetable L3–L5: 반복값 추정 span 초과/분할 예외/일부 병합 누락 | A2 APPROVED: inferred merge/span logic 제외 |
| R3 | Timetable L10: QLabel AutoText가 `<b>과목</b>` 태그를 해석 | 입력 그대로 plain text 표시. markup 실행/해석 안 함 |
| R4 | Timetable L6: 같은 period이면 날짜가 바뀌어도 금요일 강조 잔존 | 날짜와 시각을 함께 재평가; 주말/쉬는 시간은 no-highlight |
| R5 | Timetable highlight border가 HFW required height를 +2px 늘릴 수 있음 | 강조 전후 layout measurement/geometry 불변; 그리는 방식은 DEFERRED |
| R6 | Timetable L8: invalid QTime이 새벽과 매칭, reversed/overlap 검증 없음 | 형식·범위·관계 검증 후 저장/계산. 잘못된 시간은 오류를 표시하고 commit 차단. 허용 관계 세부는 time ADR에서 DEFERRED |
| R7 | Timetable exact-end inclusive | P4 APPROVED: A5 공통 clock에 `[start,end)` 적용. 기존 exact-end inclusive는 LEGACY EVIDENCE / REDESIGN |
| R8 | Settings Apply 후 최초 rollback baseline 유지 | P2: 마지막 성공 Apply마다 committed/baseline 갱신 |
| R9 | Theme 선택이 Preview 값까지 whole-style 즉시 저장 | P2: Theme도 Draft/Preview, Apply 전 저장 없음 |
| R10 | Opacity percent↔byte 절삭 및 rollback signal 재진입으로 값 손실 | 편집하지 않은 값과 rollback baseline을 정확히 보존. 표시 변환이 원본 값을 덮어쓰지 않음 |
| R11 | Color picker alpha를 HexRgb 변환에서 손실 | alpha 입력 지원과 저장 표현을 일치시킴. 지원하지 않으면 해당 입력을 제공하지 않음; representation은 DEFERRED |
| R12 | Font Preview required height 증가에도 actual 유지, clipping | P3: Preview마다 minimum 재측정, actual ≥ content minimum; overflow UX 별도 설계 |
| R13 | Settings requested size/control과 실제 크기의 불일치 | P3: preferred/applied 차이와 보정 이유를 사용자에게 표현 |
| R14 | 위치 Reset target이 Cancel 뒤 남고 실제 위치와 불일치 | P2: Reset은 Draft만 변경; owned runtime position도 Cancel/실패 baseline으로 복원 |
| R15 | 일부 저장만 atomic/debounce, 나머지 직접 write | 일관된 committed revision과 저장 성공/실패 경계. persistence 기술은 DEFERRED |
| R16 | Timetable/time 저장 실패를 삼키고 Accepted 가능 | 실패는 오류 표시, 편집값 유지, 성공/종료로 가장하지 않음 |
| R17 | Non-transactional backup/restore, disk/runtime/restart 혼합 | P9: 단일 committed revision backup, 완전한 restore 검증·적용, restart도 같은 의미 |
| R18 | 두 번째 copy 실패 시 일부 restore만 남고 rollback 없음 | P8/P9: 기존 committed state 유지 또는 완전 rollback, partial commit 금지 |
| R19 | Widget pending intent가 restore 뒤 새 save를 만들어 덮어씀 | P8/P9: 이전 revision의 UI intent/pending write를 차단·정리한 뒤 전환; 과거 baseline의 Cancel도 복원 결과를 덮지 않음 |
| R20 | Backup 이름 충돌, 기존 folder 재사용으로 stale files 잔존 | P9: snapshot 간 파일 혼합 금지, 충돌을 명시적으로 처리. naming/metadata는 DEFERRED |
| R21 | Malformed profile partial state, corrupt를 빈 데이터/성공으로 취급, stale import payload | P8/P9: corrupt ≠ missing, 완전 검증 전 commit 금지. 실패한 입력에 이전 payload를 성공 대상으로 남기지 않음 |
| R22 | Updater running1.0.0/release1.0.1 불일치, TEMP 실행만으로 교체 미완료 | 일관된 제품 version identity와 확인 가능한 update 결과를 갖도록 재설계. updater 제공 범위/기술/서명·rollback 전략은 DEFERRED |
| R23 | Single-instance guard 없음; process killer는 guard가 아님 | P6: 사용자/profile당 writer 하나, 두 번째 실행은 기존 instance 표시/활성화 |
| R24 | 쉬는 시간 예고 callback 누락, 실제 toast는 미검증 | P5: scheduling과 delivery 분리, 시작/사전 알림·dedup·resume 정책을 독립 검증 |

R1–R7/R16은 Timetable spec, R8–R14는 Settings spec, R15/R17–R21은 Data lifecycle spec,
R22–R24는 Completion audit 및 Windows runbook에 근거한다. 개선 상세는 현재 .NET 검증 결과가 아니다.

## Data Safety Principles

**APPROVED — P2/P8/P9/P10 및 R15–R21.**
Commit은 검증과 persistence가 성공하여 하나의 새 revision을 authoritative state로 확정한 시점이다.
UI, runtime, 저장 데이터의 revision 관계를 설명할 수 있어야 하며, Preview는 명시적으로 구분한다.
Save/Import/Restore 실패는 성공처럼 보이지 않아야 한다. 선택 작업 전체가 성공하거나 기존 상태를 유지한다.
여러 legacy 파일을 읽더라도 새 profile에 partial committed state를 남기지 않는다.

Preview를 backup에 몰래 포함하지 않는다. 적용되지 않은 편집이 있으면 committed revision을 대상으로 함을 알린다.
Migration/restore 중에는 기존 Draft, geometry intent, debounce write가 새 revision을 덮어쓰지 않아야 한다.
동시 작업을 막을지, Draft를 폐기/재기준화할지의 구체적 UI/동시성 방식은 DEFERRED다.
프로세스 중단/전원 손실을 포함한 내구성 구현과 복구 방식은 persistence ADR에서 검증하며,
현재 Python의 atomic widget file 하나를 전체 transaction 증거로 사용하지 않는다.

## Settings Transaction Contract

**APPROVED — P2**, [ADR 0003](adr/0003-settings-transaction.md)와 동일한 승인 계약이다.

| Action | Draft / preview / owned runtime | Persistence / committed / rollback baseline |
| --- | --- | --- |
| Open | 마지막 committed state에서 Draft와 baseline 복사 | 저장 없음 |
| Preview | Draft를 visual runtime에 적용. font/layout 변경은 P3 minimum 재측정 | persistence 없음; committed/baseline 불변 |
| Theme | 다른 appearance와 같은 Draft/Preview | 즉시 whole-style save 없음 |
| Display Reset | Draft 변경, preview하는 owned state도 추적. 창 위치/크기 초기화는 ADR 0019의 별도 즉시 동작 | Apply 전 저장/OS 변경 없음 |
| Apply 성공 | 검증한 결과 반영, controls 동기화, dialog 유지 | persistence 성공 후 committed와 rollback baseline을 같은 새 결과로 갱신 |
| OK | Apply 수행, 성공한 경우에만 닫기 | Apply와 같은 성공 경계 |
| Cancel / X | 마지막 성공 Apply baseline으로 controls + preview + owned runtime state 완전 복원 후 닫기 | baseline 이전으로 되돌리지 않음; 새 저장/OS 부작용 없음 |
| 검증/저장 실패 | Draft/dialog 유지, 오류 표시, 수정/재시도 가능 | committed/baseline 불변, partial commit 없음 |

표시 설정의 모든 열기 진입점(Ctrl+,, ContextMenu, 동일 command)은 하나의 창 소유권
경계를 사용한다. 이미 열려 있으면 기존 창을 활성화하고 새 창/세션을 생성하지 않는다.
중복 열기는 Draft, Preview, 마지막 Apply baseline 및 Draft 프리셋 목록을 보존하며
저장하지 않는다. 닫은 뒤 다시 열면 committed에서 새 세션을 시작한다.
**APPROVED — 2026-09-11 P2 duplicate-open follow-up.**

예: 10pt에서 Open → 18pt Apply 성공 → 24pt Preview → Cancel/X는 18pt로 돌아간다.
18pt Apply가 실패하면 24pt 편집을 계속할 수 있으나 Cancel 기준은 여전히 10pt다.
Preview와 UI 변환만으로 opacity/alpha를 잃거나 signal 재진입으로 baseline을 바꾸지 않는다.
별도 timetable/time editor에서 성공한 Save를 Settings Cancel이 되돌리는 의미는 없다.
OS registration/delivery 실패는 profile persistence 실패와 구분하며 아래 lifecycle 원칙을 따른다.

## Window / Tray Contract

**APPROVED — P3/P6.**
사용자가 요청한 preferred size와 현재 content/layout이 허용하는 applied size를 구분한다.
Preview에서도 font/wrap/layout 변화에 따라 minimum을 재측정하며 actual < content minimum을 허용하지 않는다.
Controls는 두 크기 관계와 보정 이유를 알 수 있게 한다. 화면보다 큰 minimum을 처리할 overflow UX는 DEFERRED다.
DPI/monitor 전환은 preferred geometry를 누적 변형하지 않으며 hide/show와 restart도 저장 의도를 유지한다.
Legacy 저장값에 source DPI가 없는 경우 변환 보고에서 불확실성을 밝힌다.

Tray icon과 show/hide toggle을 제공하고 명시적 Exit는 widget/icon 및 소유 process를 완전히 종료한다.
Lock은 이동만 잠그고 resize는 허용한다. taskbar 미표시 desktop-widget 방향을 유지한다.
Legacy Bottom/Tool/Frameless flags 자체나 always-on-top을 새 제품 기본값으로 확정하지 않는다.
두 번째 실행은 같은 Windows 사용자/세션의 기존 instance를 표시하거나 활성화하며 profile/UI를 추가로 열지 않는다.
MainWindow X/Alt+F4는 기존 창을 Hide하며, tray 종료는 완전히 종료한다 (ADR 0020).
열린 editor/modal이 있으면 해당 창을 활성화하고 Hide/Exit를 보류한다. 시스템 종료는 막지 않는다.
사라진 monitor는 ADR 0019를 따르며 z-order는 DEFERRED다.

## Migration Contract

**APPROVED — P8.**

1. Legacy profile/backup을 탐지하고 실제 source 경로와 입력 종류를 표시한다.
2. 원본을 read-only로 읽는다. 접근 실패, 파일 없음, corrupt/wrong-schema를 구분한다.
3. 새 schema 후보 전체를 검증한다. 문자열은 보존하고 missing/default 보충, 지원 밖 key, geometry 가정을 보고한다.
4. Conversion preview/report를 보여주고 가져올 내용을 사용자가 선택한다. 오류가 있으면 commit하지 않는다.
5. 검증한 선택 결과를 새 profile에 한 번 commit한다. 실패하면 partial profile을 활성화하지 않는다.
6. 성공 후 자동 재import하지 않는다. 원본 파일 이동/수정/삭제 금지. legacy 앱 자체를 재구성하지 않는다.

DEFERRED: importer version, source hash, import 결과/revision 등 provenance 기록의 항목·schema와
source가 검토 중 바뀐 경우의 재검증 방식은 후속 persistence/importer 설계에서 결정한다.
기존 `auto_start_enabled=true`는 report의 선호이며 즉시 Windows 등록을 바꾸지 않는다(P7).
알림의 legacy 기본 true/true/5는 LEGACY EVIDENCE이고 신규 설치 기본 OFF 계약을 덮지 않는다(P5).

## Backup / Restore Contract

**APPROVED — P9.**
전체 profile의 시간표·교시·appearance·lock·notification 선호를 backup/restore 대상으로 한다. geometry는 ADR 0019에 따라 machine-local window state로 분리하며 backup/restore에서 제외한다. Autostart는 ADR 0021에 따라 OS registration으로만 관리하며 profile/backup에서 제외한다.
실제 OS Startup registration이나 알림 전달 상태는 profile 값과 구분하며 backup 파일만으로 복원 성공을 주장하지 않는다.
새 backup은 하나의 committed revision을 담고 Preview/서로 다른 시점/stale files를 섞지 않는다.
성공한 snapshot과 실패한 불완전 출력을 구별한다. 충돌이 기존 backup을 조용히 덮어쓰지 않게 한다.

Restore는 전체 입력 검증과 대체 내용 검토 후 적용한다. 성공 시 runtime과 persisted state가 같은 revision을 따른다.
실패하면 기존 committed state를 유지하거나 완전 rollback한다. 과거 UI pending intent가 이후 덮어쓰지 못한다.
Legacy backup folder도 먼저 conversion candidate로 만든 뒤 같은 성공/실패 경계를 따른다.
누락 파일을 현재 runtime과 암묵적으로 섞는 legacy restore는 재현하지 않는다.
Manifest/schema/checksum, archive 여부, naming, durability/recovery 구현은 format ADR에서 DEFERRED다.

## Sharing Scope

[ADR 0040](adr/0040-variable-period-count.md)에 따라 공유 파일 v1은 7교시로만 읽고,
v2는 7~10교시로 읽고 쓴다. 내보낼 때는 학기에 보이는 교시만 담는다. 시간표와 일과가
함께 있으면 교시 수가 같아야 한다.

일과를 선택하면 파일의 일과 전체로 학기 일과를 바꾼다. 기존 학기의 뒤쪽 시각은 붙이지 않는다.
일과를 선택하지 않으면 기존 일과를 유지한다. 시간표를 선택하면 파일과 적용 후 학기의 교시 수 중
작은 쪽까지만 기본 시간표를 바꾼다. 이후 수업은 그대로 저장한다. 교시 수가 줄어 가려진 수업은
교시를 다시 늘리면 보인다.

**APPROVED — A3:** PC ↔ PC 파일 기반 공유. QR 생성/이미지 import/camera scan 제외.
**APPROVED — P10:** timetable와 period/time settings를 각각 또는 함께 내보내고 가져온다.
파일 공유는 전체 profile backup과 구분한다. 선택하지 않은 category는 유지하고, 선택한 내용은 검증 후 함께 commit한다.
가져올 범위, 대체/누락 보충 결과를 먼저 보여주며 취소/실패는 기존 committed state를 바꾸지 않는다.
원시 timetable JSON은 C3에 따라 처리한다. Legacy sharing JSON envelope 지원 상세는 C7의 DEFERRED 후보이며,
지원할 경우 raw timetable과 구분한다. P10의 선택적 파일 export/import 기능 자체는 APPROVED다.
사용자용 파일 선택과 적용 전 미리보기 화면은 DEFERRED다.

2026-10-07 data-processing follow-up: [ADR 0025](adr/0025-data-interchange-foundation.md)
defines `.stwshare` v1 with complete optional timetable/period components, strict UTF-8
validation, a 4 MiB limit, lossless native tick precision and selected Base-only replacement.
Raw C3/C4 legacy conversion and supplementation reports are implemented as processing
foundation. User-facing preview/selection, source discovery and full five-file migration
remain deferred. This follow-up adds no native desktop interaction or profile v6.

## Installation / Lifecycle

**APPROVED — A1:** 일반 사용자 단위 설치, Windows 시작 시 실행 옵션, 정상 uninstall.
Portable은 초기 필수 요구가 아니다. 관리자 권한 의존 최소화는 설계 방향이며 실제 installer 권한 요건은 **DEFERRED**다.
A5의 시간 동기화는 이와 별개로 관리자 권한이나 Windows system clock 변경에 의존하지 않는다.
**APPROVED — 2026-11-02 / [ADR 0029](adr/0029-velopack-installer.md):** Velopack 사용자 단위 설치,
self-contained runtime, 관리자 권한 없음. 설치 위치는 `%LOCALAPPDATA%\SchoolTimetableWidgetNext`이다.
제거는 프로그램 파일과 이 설치가 등록한 자동 시작 값만 지우며, `%LOCALAPPDATA%\SchoolTimetableWidget`의
사용자 데이터는 항상 보존한다. 설치 파일은 CI artifact로 만들고, 버전 태그로 게시한 GitHub Release에 첨부해 배포한다.
**APPROVED — 2026-11-04 / [ADR 0032](adr/0032-automatic-updates.md):** 설치본은 안정 GitHub Release를 시작 1분 뒤와 6시간마다 확인하고 백그라운드로 내려받는다. 실행 중에는 설치하지 않으며, 다음 실행 때 적용하거나 사용자가 트레이의 '업데이트 후 다시 시작'을 고르면 정상 종료 후 적용·재실행한다. 사용자 데이터는 건드리지 않는다.
**DEFERRED:** 코드 서명, 업데이트 채널/단계 배포, 강제 업데이트, MSI/기업 배포, 지원 Windows 버전.

**APPROVED — P7 / ADR 0021:** 신규 설치 autostart 기본 OFF. Tray에서 사용자가 명시적으로 켠다.
Migration true는 보고용이며 OS 변경을 일으키지 않는다. Restore는 autostart registry를 읽거나 변경하지 않는다.
**APPROVED — P5:** 신규 설치 알림 기본 OFF. 활성화하면 시작·사전 알림을 제공하되 빈 수업 제외,
중복 방지, sleep/resume 이후 지난 알림 몰아서 보내지 않음을 지킨다. whitespace-only를 빈 수업으로 볼지는
notification ADR에서 DEFERRED이며 원본 문자열을 trim하는 근거가 되지 않는다.

OS side effects(autostart/notifications/update)는 profile preference와 실제 OS state를 별도로 표현한다.
Profile 저장 성공이 OS 등록/전달 성공을 뜻하지 않는다. 외부 효과 실패는 오류/불일치를 드러내고 재시도 가능하게 한다.
OS 실패 시 preference 재조정/보상 순서의 기술 상세는 해당 adapter ADR에서 DEFERRED다.
정상 Exit는 pending 사용자 저장을 처리하고 소유 자원을 정리한다. 저장 실패를 숨긴 채 종료 성공으로
표시하지 않는다. 강제 종료/전원 손실의 내구성은 별도 검증하며 legacy aggressive process killer를 가져오지 않는다.

## Architecture

**APPROVED — P1:** WPF + .NET 10 LTS + CommunityToolkit.Mvvm.
**APPROVED — Phase 0 B안:** Desktop/Core/Tests 3 projects, Desktop → Core와 Tests → Core.
Phase 0.6은 기존 Tests에 Desktop 참조를 추가해 presentation을 검증하며 Tests target은 net10.0-windows다.
Core는 WPF/Toolkit/Desktop에 독립적이며 Toolkit은 Desktop만 참조한다.
Feature-oriented 구성은 project 내부 폴더/namespace로 표현하고 Windows adapter를 Desktop 경계에 둔다.
거대한 AppState/MainWindowViewModel 및 Shared/Utils dumping ground를 금지한다.
A5의 공통 application clock 사용은 APPROVED invariant이며 type/배치/주입 방식만 DEFERRED다.
세부 모듈·폴더·type·schema 및 DI/installer/updater 선택은 DEFERRED다.
확정 project 구조와 남은 결정은 [Architecture](ARCHITECTURE.md),
[ADR 0005](adr/0005-phase-zero-project-structure.md)에 정리한다. Legacy Feature Map의 예시만으로 구조를 확정하지 않는다.

## Product-Level Invariants

I1–I14는 승인된 P1–P10에 맞춰 APPROVED로 정규화했다.
I15–I20은 A4/A5의 새 APPROVED invariant다. 구현 acceptance 기준이며 실행 검증 완료를 뜻하지 않는다.

| ID | Status | Invariant |
| --- | --- | --- |
| I1 | APPROVED | User-visible state와 persisted committed state의 차이는 명시적 Preview 외에도 이유/revision으로 설명 가능해야 한다 |
| I2 | APPROVED — P2 | Apply 성공 후 Cancel/X는 마지막 성공 Apply가 기준이다 |
| I3 | APPROVED | 실패한 Save/Import/Restore를 성공처럼 표시하지 않는다 |
| I4 | APPROVED — P8/P9 | Restore/import 실패가 일부 committed state만 남기지 않는다 |
| I5 | APPROVED — P8 | Migration은 legacy source data를 수정·이동·삭제하지 않는다 |
| I6 | APPROVED | 사용자 시간표 text를 암묵적으로 trim하거나 HTML/render transformation하지 않는다 |
| I7 | APPROVED — A2 | Repeated strings는 merge metadata가 아니다. 셀 간 내용을 자동 합치거나 덮어쓰지 않는다 |
| I8 | APPROVED — P3/P6 | DPI/monitor 변경은 preferred geometry를 누적 변형하지 않는다 |
| I9 | APPROVED | Visual highlight는 layout measurement를 바꾸지 않는다 |
| I10 | APPROVED — P2 | Settings Preview는 Theme/Reset을 포함해 Apply 전 persistence를 발생시키지 않는다 |
| I11 | APPROVED — P5/P7 | Autostart/notifications/update의 preference와 실제 OS state를 구분한다 |
| I12 | APPROVED — reference policy | Golden Reference quirk는 explicit REDESIGN review 없이 새 test expectation이 될 수 없다 |
| I13 | APPROVED — P2 | Cancel은 persisted data를 몰래 바꾸지 않는다 |
| I14 | APPROVED — P3 | Preview를 포함하여 actual size가 content minimum보다 작아지지 않는다 |
| I15 | APPROVED — A4 | Header의 초/상태 변경은 높이·문자열 폭·widget geometry/layout을 흔들지 않고, 매초 시간표 전체 layout 재측정을 요구하지 않는다 |
| I16 | APPROVED — A5 | 현재 시각/current-period/break/countdown/수업 종료/weekday/date/notification scheduling은 하나의 application clock을 사용한다 |
| I17 | APPROVED — A5 | 표준시 동기화 실패는 앱 시작과 기본 시간표 사용을 막지 않는다 |
| I18 | APPROVED — A5 | 앱은 Windows system clock을 변경하지 않으며 시간 동기화에 관리자 권한을 요구하지 않는다 |
| I19 | APPROVED — A5 | KRISS 동기화 unavailable 시 PC local time fallback을 사용한다 |
| I20 | APPROVED — A5 | 서버 동기화 주기와 무관하게 모든 기능은 동일 clock source/revision을 관찰하고 관련 상태 계산에 일관된 날짜·시각 snapshot을 사용한다 |

## Deferred Design Details

이 표는 지금 승인 요청하는 결정 목록이 아니다. 해당 구현 단계 전에 ADR/UX 검토로 정한다.

| 관련 결정 | Status | 후속 결정 |
| --- | --- | --- |
| A1/P1/P7 | DEFERRED | installer technology, 권한 실증, OS 지원 범위, runtime 배포, uninstall 데이터 정책 |
| P1/R22 | DEFERRED | updater 범위/library, version identity 구현, update 검증/복구 |
| P2/P8/P9 | PARTLY RESOLVED | Native storage and full backup/Recovery Required: ADR 0012/0018/0022. Legacy migration provenance and concurrency remain DEFERRED |
| P3/P6 | DEFERRED | z-order (main close는 ADR 0020, placement는 ADR 0019로 확정) |
| P4/P5 | PARTLY RESOLVED | Complete chronological period validation: ADR 0009. OS resume, notification empty-class policy and delivery remain DEFERRED |
| P9/P10 | PARTLY RESOLVED | Full backup v1 and recovery: ADR 0018/0022. Selective timetable/time sharing format and UX remain DEFERRED |
| P10/C7 | DEFERRED | legacy sharing JSON envelope의 실제 지원 상세; raw timetable JSON과 구분 |
| A4/A7/A8/A9 | PARTLY RESOLVED | Header wiring and display/font/presets implemented; ADR 0014–0017. Upcoming highlight and remaining customization stay DEFERRED; multilingual infrastructure outside scope |
| A9 | DEFERRED | suspend/resume detection/integration (Tray visibility lifecycle은 ADR 0020으로 확정) |
| A5 | DEFERRED | 공식 endpoint 재확인, NTP client, timeout/retry/resync, drift/correction/slew, offline cache, monotonic 구현, test injection, suspend/resume 처리 |
| A5 | DEFERRED | Settings/tooltip/status detail 중 sync 상세 표시 위치 |

## Repository Baseline

| Gate | 현재 상태 |
| --- | --- |
| P1–P10 미승인 blocker | 0 — 모두 APPROVED |
| Golden Reference remaining MUST | 0 — COMPLETE AS GOLDEN REFERENCE |
| Product-level approval blocker | 0 — A1–A9 및 연결된 계약 확정 |
| 저장소 상태 | IN_DEVELOPMENT — 방학 기간·요일 대체 구현, profile v6. 현재 기능/검증은 CONTINUITY와 FEATURE-MAP 참조. Release-ready를 뜻하지 않음 |
| 남은 결정 | DEFERRED implementation decisions; 해당 기능 구현 전 ADR/spike/UX 검토 |

이 baseline은 release-ready나 모든 구현 상세 확정을 뜻하지 않는다.
QR compatibility 또는 legacy bug 수리를 새 blocker로 추가하지 않는다.
Phase 0 이후에도 해당 기능 구현 전에 관련 DEFERRED 결정을 검토한다.

## Timetable Editing Foundation — approved 2026-09-10

사용자가 한 셀 편집 UX와 persistence 제외를 명시적으로 승인했다.
[ADR 0006](adr/0006-single-cell-in-memory-editing.md)을 따른다.

- 선택/대상 셀 더블클릭 또는 F2로 한 셀 전용 편집창을 연다.
- 현재 SubjectText/ClassText를 각각의 교과/반 Draft에 복사한다. Apply 전 원본/본문은 불변이다.
- Multiline, 한글/Unicode/newline/앞뒤 공백/whitespace-only를 보존하며
  trim/자동 정규화/markup 해석을 하지 않는다. Enter는 줄바꿈, Tab은 다음 입력/버튼으로 이동한다.
- 명시적 적용 버튼으로 해당 셀 하나의 두 field를 atomic하게 in-memory commit하고 성공 후 닫는다.
  취소/X는 두 Draft를 모두 폐기한다. Esc 취소는 허용한다. Apply shortcut은 추가하지 않는다.
- 이 단계의 committed는 실행 중 수용된 snapshot이다. M2의 저장/재시작 유지 계약을
  구현한 것이 아니며 UI에 실행 중에만 유지됨을 표시한다. Persistence는 다음 milestone이다.
- 여러 셀 일괄 편집, persistence, Date Override, 날짜 표시, undo/redo 시스템,
  Settings는 현재 범위 밖이다. 편집 선택과 current highlight는 독립적이다.
- 날짜별 timetable/schedule 독립 override와 동일 clock snapshot 기반 effective
  configuration 및 별도 CurrentDateText는 ARCHITECTURE의 future constraint로 유지한다.

### Structured cell value — approved scope adjustment 2026-09-10

Core canonical value는 `SubjectText`와 `ClassText` 두 non-null plain string이다.
두 필드 모두 empty/Unicode/newline/앞뒤 공백/whitespace-only를 그대로 보존한다.
기존 단일 Content API는 제거하며, runtime compatibility shim을 영구 구조로 두지 않는다.
향후 legacy import는 원문 전체 → SubjectText, ClassText = empty로 옮기며 임의 parsing하지 않는다.
기본 Desktop 표시 후보를 이번 foundation에 적용한다: 두 필드가 모두 정확히 nonempty이면
SubjectText + newline + ClassText, 한쪽이 정확히 empty이면 다른 필드만 표시한다.
Whitespace-only는 empty로 취급하지 않고 원래 newline도 합치거나 정규화하지 않는다.
이 display projection은 역변환/편집 원본이 아니다. Highlight identity는 계속 SchoolDay + PeriodNumber다.
Date Override와 Bulk Input을 위한 값 재사용은 허용하되 미래 hierarchy를 선제 구현하지 않는다.
Bulk Input의 별도 future 요구는 ARCHITECTURE/FEATURE-MAP에 기록한다.

## Bulk Timetable Input — approved 2026-09-10

The user authorized School and Canonical spreadsheet text import, template copy,
candidate selection, preview and atomic Apply. [ADR 0007](adr/0007-bulk-timetable-input.md)
defines detection and confirmation. [ADR 0040](adr/0040-variable-period-count.md)
extends both modes to 7–10 periods.

- Both importers preserve SubjectText/ClassText and the source row count K,
  including trailing blanks. The semester has N visible periods.
- School detects a unique sequence of five day groups at any column, validates
  available weekday evidence and offers structurally supported two-row candidates.
  K is the greater of seven and the longest day. Name every day that ends
  before K and fill its missing cells through K.
  Ambiguity requires explicit selection/confirmation or a validation error.
- Canonical copy produces (N+1)×11. Import requires (K+1)×11 with exact headers
  and ordered labels 1–K.
- Preview shows the resulting N rows. Apply replaces rows 1–min(K,N) once.
  Explain retained rows when K < N. Warn if any out-of-range source cell has
  content when K > N. Preserve all hidden rows. Cancel/X/Escape and invalid
  input leave the week unchanged.
- Clipboard copy occurs only through an explicit template-copy action. The editor
  retains ordinary text paste; whole-table Ctrl+V belongs only to the timetable.
- Apply saves the active semester before publishing. Date overrides and vacations survive.

Earlier Editing Foundation exclusions describe that completed milestone, not a
prohibition on this subsequently authorized Bulk milestone.

## Current Date / Future Clock Presentation — approved 2026-09-10

사용자 추가 요청 및 [ADR 0008](adr/0008-clock-status-presentation.md)을 따른다.
기존 Editing Foundation의 날짜 표시 제외는 당시 범위이며, 이번에는 날짜 기반 표시를 구현한다.

- `CurrentDateText`의 현재 canonical 기본 표시는 `yyyy년 MM월 dd일`이다
  (예: `2026년 09월 10일`). Culture에 의해 달력/숫자/형식이 바뀌지 않는다.
- `CurrentDateText`, `CurrentTimeText`, `StatusText`는 독립 값이다. Date/time/status와
  highlight는 동일 ApplicationTimeSnapshot에서 파생한다. 현재 HH:mm:ss와 A8 문구는 유지한다.
- 현재 한 줄 compact/standard Header는 교체 가능한 layout candidate다.
  v1 final clock design이나 반드시 한 줄이라는 architecture contract가 아니다.
- Ordinary second tick은 Header 높이, status 위치, timetable geometry를 바꾸지 않는다.
  사용자 preset/setting 변경은 의도적인 re-layout과 preferred size 변경을 허용한다.
- Future presets(Standard/Large Digital/Compact/Minimal), 12/24시간, 초/AM-PM/date/
  weekday/status 표시 선택, 날짜 형식, 독립 font size/weight/alignment/spacing,
  digital typography와 Settings persistence는 PLANNED다. 이름과 세부 UX는 후속 결정이다.
  A4/A8의 항상 표시/24시간 기본은 현재 표시 후보의 기본이며 미래 선택 옵션을 금지하지 않는다.
- Core는 시간 사실/status/countdown만, Desktop은 표시 방식만 담당한다.
  미래 AM/PM/weekday도 snapshot을 재사용하며 별도 clock read를 추가하지 않는다.
- 이번 범위에 전체 Settings object/schema/UI/persistence, preset 구현, 미사용 속성,
  third-party font dependency를 포함하지 않는다. Period Schedule Editing Foundation의
  원래 범위를 display Settings까지 확대하지 않는다.

### Future per-element font sources — approved 2026-09-10

Title/Time/AmPm/Date/Weekday/Status별로 Bundled/System/Online font source와 family를
독립 선택할 수 있어야 한다. Local Font File은 optional future다. Header 전체에
하나의 FontFamily를 강제하지 않으며 Core에 font 설정을 넣지 않는다.

Online은 사용자 요청에 의한 approved HTTPS source → 다운로드 → 검증/app-local cache
→ local/private font resolution을 따른다. Remote HTTP FontFamily/startup CDN 호출/
normal clock rendering의 network 의존은 금지한다. Missing font/cache/offline/download
실패에는 safe fallback을 사용하고 crash/blank text/시간표·상태 사용 불가를 방지한다.

Preset/font 설정은 stable source/family/provider identity를 사용하며 machine absolute
path/font binary에 종속되지 않는다. TTF/OTF 등 Desktop asset을 우선 고려하되 WPF/.NET 10
지원 형식은 실제 milestone의 spike에서 확정한다. WOFF/WOFF2 지원을 추측하지 않는다.
Bundled/Online font license·배포 조건을 검증하고 가능한 provider/family/license/version-source
metadata를 추적한다. License 불명확 font를 자동 다운로드/재배포하지 않는다.

현재는 future requirement와 coupling 회피만 반영하며 font manager/Settings UI,
system picker/online browser/downloader/cache/font persistence/custom preset persistence는
구현하지 않는다. 자세한 방향은 ARCHITECTURE/FEATURE-MAP 및 ADR 0008 후속 기록을 따른다.

## Base Period Schedule Editing — updated 2026-12-23

[ADR 0009](adr/0009-editable-base-period-schedule.md) records the user-approved editing policy.
[ADR 0040](adr/0040-variable-period-count.md) extends it to 7–10 periods.
Committed schedules contain consecutive periods from one, with Start < End and
previous End <= next Start. Gaps/touching are allowed; reversed chronological order
and overlap reject the entire Apply, without silent reorder or renumbering. General
Core resolver support for unordered calculation inputs remains unchanged.

An owned HH:mm editor opens from `일과 시간 편집...` in the timetable context
menu. Read-only period numbers, independent invalid-capable text Draft, complete
parse/validation, Korean field/pair errors, durable Apply-and-close and
Cancel/X/Escape discard are required. Failure keeps both runtime and the editor Draft.
Successful replacement immediately refreshes Header/countdown/highlight together
using one clock and one schedule snapshot. Timetable SubjectText/ClassText are unchanged.

교시 추가는 직전 종료 10분 뒤부터 50분을 제안한다. 종료 시각을 읽을 수 없거나 같은 날에
끝나지 않으면 두 칸을 비운다. 마지막 교시만 지울 수 있다. 기본 시간표, 직접 편집한 날짜,
방학 반복 시간표, 날짜 수업 중 새로 숨겨질 내용이 있으면 초안에 바로 알린다. 적용은 가능하며
다시 늘리면 수업이 돌아온다. 저장 후 표시 행 수와 창의 최소 높이를 함께 갱신한다.

## Optional Lunch Break Presentation — approved future requirement 2026-09-10

[ADR 0010](adr/0010-optional-lunch-break-presentation.md)의 요구를 일과 메뉴의 점심시간 표시 옵션으로 구현했다.

- 옵션 기본값은 **OFF**다. OFF이면 모든 Break에 기존
  `쉬는시간 · {Next}교시까지 {Countdown}`을 표시한다. 긴 gap은 기본적으로 ordinary Break다.
- ON이고 CurrentStatusKind가 Break이며, 해당 날짜의 유효 교시에 4교시와 5교시가 모두 있고
  `Period 4 End <= snapshot.TimeOfDay < Period 5 Start`일 때만
  `점심시간 · 5교시까지 {Countdown}`을 표시한다.
- 4교시 End == 5교시 Start이면 lunch interval은 없다. 시작/종료 시각이나 gap 길이를
  hard-code하지 않고 PeriodNumber 4/5 identity와 그 effective interval을 사용한다.
- 기본 일과 변경 및 날짜별 override 모두 해당 날짜의 effective schedule을 따른다.
  Header/Countdown/Highlight가 사용한 바로 그 clock snapshot + effective schedule snapshot을
  재사용하며, 표시 판단을 위해 clock이나 schedule source를 다시 읽지 않는다.
- 점심 표시는 상태를 추가하지 않는다. ADR 0039의 Vacation에는 적용하지 않는다.
  `CurrentStatusKind.Lunch`는 추가하지 않는다. Lunch는 Break의 Desktop presentation variant다.
- Countdown은 기존 방식으로 다음 5교시 시작까지 계산한다. Floor/LessThanMinute/시간·분
  의미와 highlight 동작을 바꾸지 않는다. Weekend/BeforeFirst/InPeriod/AfterLast에는 영향 없다.

## Effective Day / Date Overrides — approved 2026-09-10

The original [ADR 0011](adr/0011-effective-day-and-date-overrides.md) native review covered
direct days and independent schedules. [ADR 0039](adr/0039-vacation-periods-and-weekday-substitution.md)
extends this contract. Native checks have not been performed for the extension.

- DateOnly identifies a weekday exception. Timetable and period schedule are independently
  optional: neither/base, timetable only, schedule only, or both. Base data is unchanged.
- 기본 시간표 inherits the date's vacation or base weekday. 다른 요일 시간표 links to a
  Monday–Friday source. 직접 편집 alone enables the visible rows, initialized from what the
  date currently shows. It saves a complete immutable snapshot. The schedule checkbox
  remains independent. A new date schedule copies vacation times when present, otherwise
  semester times. Only trailing time pairs after period seven may be blank. Keep an
  unchanged schedule intact. Changed times replace it with the entered visible prefix.
- F2/double-click follows displayed provenance. Schedule-only exceptions do not change it.
  The editor labels and captures semester, source, date, weekday and period at open.
  Midnight never retargets it. See the vacation and link rules below.
- Both drafts validate before one date replacement. 전체 예외 해제 selects 기본 시간표
  and clears the schedule checkbox. Only 적용 removes the date entry. Invalid Apply,
  Cancel/X/Escape and stale targets leave committed runtime values unchanged. Success closes.
- Date selection precedes editing. 이 날짜 편집 loads and fixes the selected weekday date;
  다른 날짜 선택 (초안 폐기) explicitly discards that Draft. Weekends are rejected and remain
  Weekend regardless of the clock time; special school Saturdays are future calendar work.
- One Application Clock snapshot and one effective resolution feed status/countdown,
  independent date/time/status strings, grid and highlight. Today Apply/remove immediately
  refreshes; future date edits do not refresh today's presentation. Midnight selects the new date.
- School/Canonical import always replaces Base only. Its dialog explicitly labels that
  target and retains date overrides and vacations. Date import target selection remains PLANNED.
- The global lunch option defaults OFF. ON labels Break as 점심시간 only when both periods
  are active and Period4.End <= time < Period5.Start (ADR 0010). Touching has no lunch.
  Lunch has no highlighted cell. Overrides and the option persist across restarts.

Verification/evidence scope: [Date Overrides](DATE-OVERRIDES.md).

## Vacation periods and weekday substitution — approved 2026-12-23

사용자가 [설계안](superpowers/specs/2026-12-23-vacation-weekday-substitution-design.md)을 승인했다.
[ADR 0039](adr/0039-vacation-periods-and-weekday-substitution.md)를 따른다.

- 학기마다 이름(앞뒤 공백 제거 후 1~80자)과 시작일·종료일을 가진 방학을 여러 개 둔다.
  양 끝을 포함하고 해가 바뀌어도 적용한다. 하루짜리와 바로 이어지는 기간은 허용하고 겹치면 저장하지 않는다.
- 일과 메뉴의 날짜별 예외 설정... 다음에 방학 기간 설정...을 둔다. 추가하면 이름은 방학,
  두 날짜는 Application Clock의 오늘, 유형은 빈 시간표다. 추가·삭제·수정은 모두 한 초안에서 한다.
  보충 시간표에서 매주 반복할 월~금 시간표와 특정 날짜 수업을 함께 편집한다. 한쪽만 써도 된다.
  기본 시간표 복사는 반복 시간표 초안에만 반영한다. 같은 날짜와 교시에 두 수업이 있으면
  그날만 날짜 수업을 표시한다. 빈 시간표로 전환했다 돌아와도 적용 전에는 두 초안이 남는다.
  빈 시간표를 적용하면 숨긴 수업을 검증하지 않고 두 초안을 함께 버린다.
- 빈 시간표와 보충 시간표 모두에서 방학 일과 시간 사용을 선택할 수 있다. 처음 켜면 학기 일과를
  복사한다. 시간표 유형을 바꾸거나 체크를 해제해도 초안은 유지한다. 체크를 해제한 채 적용하면
  시각을 검증하지 않고 방학 일과를 해제한다. 날짜별 일과와 마찬가지로 학기 교시 수만큼 표시하고
  8교시부터는 끝에서 연속된 시작·종료 쌍만 비울 수 있다. 시각을 바꾸지 않으면 숨긴 교시까지
  보존하고 바꾸면 화면에서 입력한 교시까지만 저장한다. 시각 오류가 있으면 해당 방학을 선택하고
  오류 앞에 방학 이름을 표시한다.
- 날짜 수업은 방학 기간 안의 평일과 교시로 지정한다. 같은 날짜·교시는 한 번만 넣을 수 있고
  교과나 반 중 하나는 있어야 한다. 수업 추가는 마지막 행의 날짜와 다음 교시를 쓰되 마지막
  교시를 넘지 않는다. 첫 행은 시작일과 1교시다. 날짜가 주말이거나 비어 있어도 그대로 둔다.
  날짜가 없거나 기간을 줄여 수업이 기간 밖으로 나가는 등 잘못된 행이 있으면 적용을 막고
  해당 방학을 선택한다. 오류에는 방학 이름, 날짜(또는 날짜 누락), 교시를 표시한다.
- 적용은 전체 목록을 검증하고 한 번 저장한 뒤 화면에 반영하고 닫는다. 오류에는 해당 기간을
  표시한다. 학기나 원본이 바뀌면 적용을 거부한다. 저장 실패 시 기존 값과 초안을 유지하고
  오류를 표시한다. 취소·X·Esc는 저장하지 않는다.
- 날짜별 시간표 예외가 방학보다, 방학이 기본 시간표보다 우선한다. 연결은 보충 기간이면 보충
  시간표의 해당 요일, 그 밖에는 학기 기본 시간표의 해당 요일을 따른다. 같은 요일도 연결할 수 있다.
  원본 요일 수정은 즉시 반영한다. 연결에는 어느 날짜의 예외나 날짜 수업도 섞지 않는다. 머리글은 `수(금)`처럼
  표시한다. 일과 시각은 날짜별 일과, 방학 일과, 학기 일과 순으로 처음 있는 일과를 쓴다.
  빈 방학도 별도 일과를 가질 수 있다. 학기와 선택한 일과 중 짧은 쪽까지만 계산하며 시각을 섞지 않는다.
- 빈 방학 평일에 시간표 예외가 없으면 칸을 비우고 편집 대신 날짜별 예외 설정을 안내한다.
  보충 시간표에서 날짜 수업을 편집할 때는 해당 날짜를, 나머지 칸에는 매주 반복을 표시한다.
  날짜 수업의 교과와 반을 모두 지우면 그 수업만 삭제되어 반복 시간표가 다시 보인다.
  연결된 칸은 적용 전에 대상을 안내하고, 적용하면
  숨긴 칸까지 포함한 원본 요일 전체에 수정값을 반영해 그 날짜만 직접 편집으로 바꾼다. 원본 요일과 일과 예외는 유지한다.
  날짜와 보충 시간표를 편집할 때 숨긴 칸과 날짜 수업은 보존한다. 기간을 줄여 숨긴 수업이 범위 밖으로 나가면 적용을 막는다.
- 방학 평일에는 직접 편집과 연결까지 반영한 뒤 교과와 반이 모두 빈 문자열인 칸을 제외한다.
  공백 문자는 보존한다. 남은 교시 번호와 시각으로 상태·카운트다운·점심·강조를 계산한다.
  3교시만 있으면 `3교시까지`로 시작해 종료 시각부터 `오늘 수업 종료`다. 2·5교시만 있으면
  그 사이는 쉬는시간이다. 수업이 없으면 `방학 중`이며 카운트다운과 강조가 없다.
  방학 밖에서는 1~7교시만 빈 칸도 센다. 주말에는 방학 중에도 Weekend를 유지한다.

이 변경의 네이티브 검사는 수행하지 않았다.

## Native local profile persistence — 2026-09-11

The original native review covered [ADR 0012](adr/0012-native-local-profile-persistence.md)
storage and load-failure behavior. The v6 extension has no native verification.

앱을 종료했다 다시 실행해도 기본 시간표(교과/반), 기본 일과, 날짜별 시간표·요일 연결·일과 예외, 방학 기간과 보충 시간표,
점심 표시 옵션이 유지된다. 성공한 적용은 전체 profile 저장 성공 후 runtime에 반영한다.
저장 실패 시 기존 runtime을 유지하고 오류와 Draft를 남긴다. Cancel/Preview/refresh/종료는
저장하지 않는다. CurrentStatus/Highlight/Countdown/날짜·시각/EffectiveDay는 저장하지 않는다.

Missing file means normal first run (empty week, default seven periods, no overrides or vacations,
lunch OFF) and permits saving. Supported valid files restore completely before the
first window is constructed. Corrupt JSON, semantic invalidity and unsupported schema
preserve the original without modification/rename/delete/overwrite and block all saves.
The app runs with explicitly labeled temporary defaults; Apply/remove and lunch changes
cannot publish. The notice includes load failure, temporary defaults, original unchanged,
saving unavailable and the profile path. No partial load or automatic recovery occurs.
Access/path failures also fail closed with understandable presentation, not stack traces.

Production uses per-user LocalApplicationData/SchoolTimetableWidget/profile.json,
UTF-8 schema 6 (originally 1), with a logical profile object and complete validation. No user data lives
in the repository/executable/CWD. Same-directory complete temporary write, Flush(true),
close and final rename precede publication; a leased lock prevents cooperating second
writers. Minimal writer exclusion does not implement P6 second-instance activation UX.

See [Persistence](PERSISTENCE.md) for the current writer, supported readers and evidence.
The [backup and recovery contract](BACKUP-RESTORE.md) covers explicit restore.

## Week Navigation + Date Header — approved 2026-09-11

**IMPLEMENTED — AUTOMATED VERIFIED / USER NATIVE UX APPROVED.** [ADR 0013](adr/0013-viewed-week-and-date-header.md),
[verification and scope](WEEK-NAVIGATION.md). This supersedes the earlier single-today
projection restriction in Effective Day / Date Overrides, using the previously approved
future week-browsing requirement.

- ViewedWeekStart is transient timetable UI state, initialized to the Monday containing
  the Application Clock's actual local date. Weekend startup shows that same week's Mon–Fri.
- Previous/Next navigate exactly −7/+7 days. Five two-line headers show invariant unpadded
  M/d above 월/화/수/목/금, with arrows at the sides and five equal aligned body columns.
- Each DateOnly independently resolves its direct day, weekday link, vacation or base
  weekday. A link adds the source to the weekday header. Schedule overrides cannot change cell provenance.
- CurrentDateText remains yyyy년 MM월 dd일. CurrentTimeText, status, countdown and lunch
  continue to follow the actual clock and today's effective schedule during all browsing.
- Current cell highlight requires exact actual-date membership in the displayed five dates.
  Other weeks have zero highlighted cells. Today header indication is independent and
  changes background only, preserving layout geometry.
- Midnight and week boundaries update actual state/Today/highlight without auto-navigation.
  Clock ticks never rebuild the cells or the five column objects.
- F2/double-click captures the displayed source and exact target at editor open.
  Navigation cannot retarget the open Draft. Base edits also refresh dates linked to that source.
- School/Canonical bulk import remains Base-only. Date-click/calendar/Today actions are deferred.
- Viewed week is NOT persisted. Restart initializes the actual current
  week, while saved future overrides reappear when their exact dates are browsed.

Native UX approved 2026-09-11; arrow/header visual polish is deferred to the future
styling/display milestone by explicit user decision, without expanding this implementation.

## Display Settings / Presets — approved 2026-09-11

**IMPLEMENTED — PENDING NATIVE REVIEW**. [ADR 0014](adr/0014-display-presets-and-schema-v2.md),
[behavior and evidence](DISPLAY-SETTINGS.md). This supersedes earlier PLANNED/no-Settings
statements only for this requested milestone and updates A4/A8's presentation defaults.

Four presets (표준/디지털/컴팩트/미니멀) apply initial values to Draft, then permit independent
Time/Date/Weekday/Status font, size, weight and style. Layout never enforces a particular font.
System family selection and safe missing-family fallback are implemented. 24/12-hour,
Korean AM/PM, seconds and date/weekday/status visibility are configurable. Full current date,
time and status stay separate, deriving from the same shared ApplicationTimeSnapshot.
Week navigation M/d/weekday column format and all Core status/countdown semantics are unchanged.

P2 Preview/Apply/OK/Cancel/X and last-successful-Apply baseline apply to all display changes,
preset selection and Reset. Reset previews defaults of the selected preset. Font/layout changes
remeasure the existing content minimum; normal ticks retain geometry. Oversized header width
can scroll without crashing or forcing unbounded window width. Preferred geometry persistence
and full responsive layout remain outside this milestone.

Schema 2 adds display input to the whole profile; strict v1 compatibility injects Standard
defaults without rewriting on load or losing any original input. Next successful user save
writes v2. Saving failure retains disk/committed/baseline and the editable preview; no partial
commit. No downgrade support. Existing missing/corrupt/unsupported safety rules remain.

Built-in preset and per-element/system font implementation awaits native review. Bundled and
online catalogs/download/cache, custom font import, named user presets and full colors/themes
remain PLANNED. Final Fluent redesign is deferred.

## User-defined display presets — approved 2026-09-11

**IMPLEMENTED — NATIVE REVIEW CONFIRMED**. The explicit user milestone and
[ADR 0015](adr/0015-user-display-presets-and-schema-v3.md) extend the display foundation.
Save As, selection, rename, explicit update and confirmed deletion operate on named user
styles with stable Guid identity; built-ins remain immutable. Names are trimmed/NFC,
nonblank, up to 60 UTF-16 units, with case-insensitive uniqueness among user styles.
Save As selects the captured style. Later changes leave its saved template unchanged.
Reset restores the selected template. Delete targets an inactive user style through a
small picker and confirmation; active-style deletion is blocked with guidance to switch first.

The display and user library share Preview/Apply/OK/Cancel/X and one durable save boundary.
Cancel discards all changes after the last successful Apply, including library management.
Save failure keeps old disk/commitment and retryable Draft. Schema v3 validates the whole
library and active reference. Strict v1/v2 load remains writable without startup rewrite;
next save writes v3 with all original user inputs preserved. Missing fonts use existing
fallback without changing identity. Preset import/export, bundled/online fonts remain PLANNED.
This section supersedes prior named-preset PLANNED and schema-v2-current statements.

## Bundled and online font catalog — approved 2026-09-11

The explicit milestone and [ADR 0016](adr/0016-bundled-and-downloaded-fonts.md) implement the earlier font-source
requirements for Time/Date/Weekday/Status: 앱 제공 글꼴, Windows 글꼴, 온라인 글꼴, independently per element.
A curated catalog permits explicit verified download and local private rendering. Startup/ticks need no
network. Missing/corrupt cache uses fallback without invalidating/replacing saved identities or presets.
Cancel rolls back display/library but retains complete reusable downloads. V4 stores source/family/FamilyId;
strict v1/v2/v3 load remains writable without rewrite. Full contract, licenses and evidence: [Font Catalog](FONT-CATALOG.md).
Native UX was approved by the user on 2026-09-11. Earlier bundled/online PLANNED statements are superseded only for this scope.

## User display preset files — approved 2026-09-14

The explicit milestone and [ADR 0017](adr/0017-display-preset-files.md) add one-user-preset
`.stwpreset` import/export inside Display Settings. Preset file v1 is independent of profile
schema v4 and carries only stable ID, user name and complete display/font-reference settings.
It is not a profile backup and contains no timetable, schedule, date exception, lunch, clock,
path, machine/account information or font bytes. Import is bounded, strict, previewed and
explicit; it performs no automatic download or activation. Same-ID update/copy/cancel and
name-only rename confirmation prevent silent overwrite. Imported values remain Draft until
Apply/OK; Cancel/X and save failure preserve the existing P2 transaction guarantees.

## Full profile recovery policy — 2026-09-15

The user approved Recovery Required as the exceptional outcome when restore publication and
its compensating rollback write both fail: preserve the previous valid revision and persistent
marker, block mutation, prioritize recovery at startup and require explicit previous-state
recovery. No silent candidate acceptance or automatic retry. This extends P9 and ADR 0012;
[ADR 0018](adr/0018-profile-backup-recovery-required.md) records the accepted policy and the
approved degraded-origin exact-byte rollback. [Backup / Restore](BACKUP-RESTORE.md) records the
implemented boundaries and verification.

### Degraded-origin recovery approval — 2026-09-15 (supersedes pending subcase)

The user explicitly approved exact corrupt-original rollback. Successful explicit retry clears
Recovery Required but returns to the original degraded/write-blocked state, with backup restore
available again. It never labels temporary defaults as healthy recovered data. Failure preserves
original/marker and blocks mutation; startup prioritizes the marker. ADR 0018 records this
accepted policy. The invalid-backup UI exception P2 is fixed and the automated suite passes;
normal/degraded restore, restart persistence and screen-fit UX are user-approved.

## Main window auto height and screen fit — approved 2026-09-15

When accepted timetable or display content needs more vertical space, MainWindow grows from
the user's preferred height to the measured content height while it fits in the work area of
the monitor containing the window. The usable work area includes taskbar reservations and is
converted from physical pixels with that window's current per-monitor DPI. Growth near the
bottom edge moves the window upward only as far as needed to keep it inside that work area.

If the complete content exceeds the work area, the window is capped there and only the
timetable body (period labels and visible cells) scrolls vertically. The weekday columns
stay aligned with the body even when a scrollbar appears. Text size stays fixed. Status and week
navigation remain visible. Cell text is never clipped as the fallback. When content becomes
shorter, height returns to the retained user-preferred height rather than overwriting that
preference. User resize cannot make actual height smaller than the applicable content/work-area
minimum. Monitor/work-area/DPI changes recalculate the cap.

Remeasure requests follow layout-affecting content/configuration events, including cell/import,
effective week/date content, display/font/preset changes and profile restore. They are coalesced
after WPF binding/layout publication. Ordinary clock/countdown ticks do not request window
geometry changes.

## Machine-local window placement — approved 2026-09-16

[ADR 0019](adr/0019-machine-local-window-placement.md) supersedes earlier placement deferrals,
geometry-in-backup wording and position-reset-in-Settings wording. Window move/resize/reset
is immediate machine-local UI preference, outside Display Settings Draft/Apply/Cancel.
Window state is not profile data and never enters .stwbackup. Full restore preserves local
preferred bounds; changed content affects only applied bounds.

Completed normal-state user gestures set preferred DIP size and monitor-relative position.
Automatic content growth, temporary size caps and upward screen fit do not overwrite intent.
Content shrink returns to preferred bounds where possible. Remember a best-effort monitor hint;
missing monitor falls back to primary and clamps within current work area. Negative virtual
coordinates and current monitor DPI are supported. No numeric Settings UI is added.
The context-menu reset (창 › 창 위치·크기 초기화, [ADR 0033](adr/0033-unified-widget-context-menu.md)) affects only window intent. Invalid local state uses safe defaults
without profile degradation. See [Window Placement](WINDOW-PLACEMENT.md) for evidence status.

## Tray lifecycle contract — 2026-09-16

[ADR 0020](adr/0020-tray-lifecycle-single-instance.md) resolves the previously deferred P6
lifecycle: normal X/Alt+F4 hides the existing widget; only tray 종료 explicitly exits.
System session ending allows termination. Hidden runtime keeps refreshing; show preserves
the viewed week, fits current monitors without changing preferred placement and activates
best effort. The widget uses no taskbar button. Open editors/native modal popups block
hide/Exit and are brought forward without discarding Draft.
Production is one instance per current Windows user/session. Secondary signals the primary
before any profile/UI startup, then exits. First close notice receipt is machine-local,
outside portable data. No autostart or class notifications in this scope.
[Full lifecycle contract and evidence](TRAY-LIFECYCLE.md).

## Windows autostart contract — 2026-09-17

[ADR 0021](adr/0021-per-user-windows-autostart.md): explicit per-user HKCU Run registration,
independent of portable data. Tray checkbox refreshes OS state; stale repair requires a click.
Failure never implies success. Startup always shows MainWindow with existing placement/tray,
taskbar and degraded/recovery behavior. Hidden state is runtime only. X/Exit/second launch
never change registration. No installer/updater, hidden start, delay, scheduler, service,
elevation or policy bypass. [Contract and evidence](AUTOSTART.md).

## Semester Sets — approved 2026-09-18

[ADR 0022](adr/0022-semester-ownership.md) supersedes prior single-dataset and semester
PLANNED entries for this milestone. Implementation/verification: [Semester Sets](SEMESTER-SETS.md).

Profile contains one or more ordered SemesterSets and a valid ActiveSemesterId. Each stable
GUID identifies a user-named semester containing its base week, 7–10 periods and independent
date timetable/period overrides, plus its vacation periods. Semester names are plain labels, trimmed on input, nonblank, at most
80 UTF-16 code units and unique by ordinal case-insensitive comparison. Vacation dates never select a semester.

A right-click 학기 submenu ([ADR 0030](adr/0030-tile-layout-and-semester-menu.md); formerly a compact main selector; first item of the single widget menu since [ADR 0033](adr/0033-unified-widget-context-menu.md)) explicitly switches after successful whole-profile persistence. Viewed
week and global style remain unchanged; actual Application Clock today resolves the active
semester for status/countdown/highlight. Editors pin semester ID plus source/date/slot and reject
stale targets. Bulk import is captured-semester Base-only and identifies the target in preview.

Create defaults to an empty timetable, copies the first seven active base periods and never copies date overrides or vacations.
The optional default-OFF timetable copy copies only base cells. Creation and activation are one
transaction. Rename preserves ID/data/order. Delete requires confirmation and rejects active or
last semester. No fallback activation, reorder, undo/trash or multi-teacher implementation.

Lunch, display and preset/font selections remain global. Window/tray/autostart and cache/recovery
state remain separate. v1-v4 profiles load as one neutral 기본 학기 without startup rewriting;
v5 preserves all semesters. Profiles v1–v5 load without vacations or links. Before the first v6
write, preserve one exact copy of the original bytes under the applicable display extension
name or `profile-before-schema6-*.json`. Failure blocks the write. Schema v6 requires each
semester's `vacations`, each vacation's nullable `periodSchedule` and `timetable` and non-null `lessons` array,
and each override's nullable `timetableSourceDay`. All semesters must
validate or the whole profile degrades. Backup envelope v1 exports embedded profile v6 and
accepts v4, v5 and v6. Restore, rollback and recovery preserve all semesters and global data.

## Teacher Profile / Group foundation — approved 2026-09-29

**FOUNDATION ONLY / IMPLEMENTATION DEFERRED.** The explicit foundation-only milestone and
[ADR 0023](adr/0023-teacher-profile-group-ownership.md) approve the minimum future contract in
[Teacher Profile / Group Foundation](TEACHER-PROFILE-GROUP-FOUNDATION.md).
TeacherTimetableProfile uses stable opaque ProfileId independent of DisplayName;
TimetableGroup uses stable opaque GroupId and ProfileId references with many-to-many membership.
Rename preserves identity/membership; group deletion does not delete profiles or timetables.
Teacher-specific weekly/date timetables belong logically to (ProfileId, SemesterId).
Base/date PeriodSchedules have school/semester meaning and should not be duplicated per teacher.

SemesterSet ownership and ActiveSemester semantics remain valid and unchanged.
The product still has an implicit single teacher, with no default-teacher UI. Physical JSON
nesting, selector hierarchy/UX, selected-profile persistence, per-profile/global active semester
and future schema/backup compatibility remain deferred. Future migration must preserve all
existing teacher timetable data across every semester under one implicit/default profile;
future full backups include all profiles, groups and semester-specific teacher timetable data.
Future school-wide import can create/update multiple profiles and their relevant semester
weeks with explicit identity mapping; current importer behavior stays unchanged.
This foundation authorizes no teacher-specific schema, migration, UI, importer or backup changes.


## Widget appearance and window interaction — approved 2026-10-08

The user approved this implementation scope explicitly. [ADR 0026](adr/0026-widget-appearance-and-window-interaction.md)
supersedes earlier exclusions for table typography, brush opacity, movement lock and numeric size.
Implementation was initially source/cross-build verified. Scoped Windows runtime and
native checks were subsequently executed on 2026-10-19; [dated evidence and remaining
limits](WINDOWS-NATIVE-VERIFICATION-2026-10-19.md) distinguish those checks from complete
native acceptance. This evidence update does not change the approved behavior below.

- Table header background, ordinary cell background, current-period background and border have
  independent finite 0–1 opacity. Only brushes receive it; text and Window.Opacity stay opaque.
- Header and cell typography use independent logical font identities and existing fallback/catalog
  behavior. Existing Preview/Apply/OK/Cancel, user presets and save-before-publish remain authoritative.
- Only MainWindow is frameless with a transparent layered surface and stays below other applications.
  Event-driven z-order correction uses no timer or foreground activation. Suspend correction while
  WPF or native modal dialogs are open; settings, cell editing and file dialogs retain normal chrome.
- A single click keeps cell focus. Body movement starts after the system DIP drag threshold;
  double-click and F2 editing are preserved. Inputs, buttons, selectors, scrollbar/thumb and the
  six-DIP resize rim are excluded. Move lock blocks movement while keeping resize available.
  A one-alpha table hit surface preserves blank-cell input even with zero-alpha configurable
  brushes (interactive table composite alpha has a 1/255 floor); unused fully transparent main
  areas retain native transparent-area behavior.
- Right-click **위치 고정** / **위치 고정 풀기** ([ADR 0033](adr/0033-unified-widget-context-menu.md)) toggles the same movement lock and saves it at once; a failed save keeps the previous lock and warns.
- Right-click **창 설정...** edits preferred width/height in DIPs and movement lock. Apply persists
  before changing intent; failure keeps the previous preference and retryable input. Cancel/X
  discards unapplied fields. Geometry reset retains movement lock. Current content, DPI and taskbar
  work-area fitting remain separate from preferred size and never overwrite it automatically.
- Profile schemas 1–5, preset v1 and backup v1 remain readable. An optional strict `table.version=1`
  extends display payloads; absent means defaults, null/incomplete/unknown means invalid and blocked
  writes. Both active display and user presets preserve new values across save/export/import/restore.
  Existing strict readers reject the extension rather than silently dropping it. Window-state v1
  adds optional `moveLocked` (absent is false); invalid/unknown local state preserves bytes and blocks
  subsequent writes while allowing startup with runtime defaults.
- Before the first write that extends a valid existing profile/window-state, flush an exact-byte,
  uniquely named `profile-before-table-*.json` / `window-state-before-lock-*.json` backup beside it.
  Backup failure blocks that write. Existing pre-restore recovery protections continue to apply.
  Loading alone never rewrites data; no automatic restoration of an older backup is allowed.

Timetable/semester/date override inputs, raw source material, data interchange internals, clock,
tray lifecycle and operating-user settings are outside this code change. Actual Windows transparent
rendering/input, editing versus drag, tray return, dialog visibility and 100/150/200% DPI remain
required acceptance checks; cross-build and unshown WPF tests do not establish those outcomes.

## Display colors — approved 2026-10-26

The user approved freely editable colors including text colors; themes are deferred.
[ADR 0027](adr/0027-display-colors.md) records the design. This fulfils the color part of M5.

- Eight colors are editable:
  - Table backgrounds: header, today's header, ordinary cell and current period.
  - Table border.
  - Text: table header, table cell, and one clock-area color for time, AM/PM, date, weekday
    and status.
- Each color is opaque `#RRGGBB`. Background and border transparency stays with the existing
  opacity sliders. Text is never faded, and no alpha input is offered (R11).
- Defaults reproduce the previous appearance with fixed RGB values. Built-in presets use the
  defaults.
- Colors follow the existing Draft/Preview/Apply/OK/Cancel/Reset transaction. They are saved
  with user presets, preset files, the profile and full backups. Invalid text names the color,
  keeps the last valid preview and blocks Apply.
- Display payloads gain an optional strict `colors` object (`version: 1` plus eight colors).
  Absent means defaults. A null, incomplete, unknown-field, unknown-version or malformed object
  means invalid: writes are blocked and the bytes are preserved. Before the first write that
  adds colors to a table-extended profile, the store flushes an exact-byte
  `profile-before-colors-*.json` beside it.
- Themes, named palettes, a graphical picker and legacy color migration remain future work.

Contrast over real desktops, the dialog at 100/150/200% DPI and keyboard/IME input in the
color boxes remain native acceptance checks.

## Clock-area layout — approved 2026-11-05

[ADR 0037](adr/0037-clock-area-layout.md). **APPROVED — user decision 2026-11-05.**

- Date, weekday, time and status each choose a line (1–3), a position (left, center, right)
  and an order. Elements on the same line and position follow list order. The time is always
  shown; the other elements keep their show options.
- Each built-in style starts with its former arrangement, so existing settings keep their look.
  Choosing a style or 기본값으로 loads that style's arrangement into the Draft. The arrangement
  follows the existing Draft/Preview/Apply/OK/Cancel/Reset transaction. It is saved with user
  presets, preset files, the profile and full backups.
- Only a non-centered status shrinks, with an ellipsis. The time is never truncated, and the
  widget's minimum width keeps the date and weekday whole.
- Display payloads gain an optional strict `clock` object (`version: 1` plus four element
  slots). Absent means the stored style's arrangement. Invalid means writes are blocked and the
  bytes are preserved. Before the first write that adds `clock` to a colors-extended profile, the
  store flushes an exact-byte `profile-before-clock-*.json`.

## Display color themes — approved 2026-10-30

The user approved built-in themes based on their own legacy color settings and on the
guideline palettes. [ADR 0028](adr/0028-display-color-themes.md) records the sources and the
mapping.

- The settings dialog offers six themes: 기본, 이전 앱 내 설정, 슬레이트 밝음, 슬레이트 어두움,
  파랑 밝음 and 파랑 어두움.
- Loading a theme fills the eight colors and the four brush opacities in the Draft and
  previews them. Apply/OK saves the values. Cancel restores the last applied state. Values
  stay individually editable.
- No theme identity is stored. Profile, preset files and backups keep only the values.
  Built-in display presets are unchanged.
- 이전 앱 내 설정 reproduces the user's legacy `style_settings.json` exactly, including its
  0–255 opacities. It has no separate today header or clock color, so those reuse the header
  background and the text color.
- Guideline themes are opaque, and their table text keeps at least 4.5:1 contrast.
- The clock area has no background, so readability over the real desktop remains a native
  acceptance check.
