# FAST / SLOW 판정 표시 구현 계획서

## 1. 작업 목적 및 요구사항
- 프로젝트: music_game (Unity 6.6, C#, URP, Mono, Input System)
- 목적: 입력이 노트 정타 시각보다 빨랐는지(FAST) 늦었는지(SLOW)를 플레이 중 판정 이미지와 함께 보조 정보로 보여 준다.
- 상태: 계획 확정 (2026-11-30 사용자 승인, 추천안) / 구현·Claude 검증 완료 (2026-11-30) / 사용자 확인 완료 (2026-11-30, PLAN.md 확인)

### 확정 사항 (2026-11-30 사용자 승인)
| 항목 | 확정값 |
|---|---|
| 표시 판정 | Great / Good만 (diff 양수 FAST, 음수 SLOW). Perfect·Miss·롱노트 끝·틱은 표시 안 함. 롱노트 시작은 일반 노트와 같은 기준 |
| 위치·모양 | 판정 이미지 바로 아래(JudgementImage 자식), Kanit 34, FAST #4DA6FF / SLOW #FF5A5A, 판정 이미지와 같은 시간·투명도 |
| 연동 | 새 이벤트 `OnHitTiming` 추가 (`OnJudged`·`OnTick` 시그니처 변경 없음) |

### 요구사항
- 정타 시각보다 빠른 입력은 FAST, 늦은 입력은 SLOW.
- 기존 Perfect / Great / Good / Miss 판정을 대체하지 않는 보조 표시.
- 오프셋이 적용된 판정 시간 기준, 노트 배속과 무관.
- 점수·콤보·정확도·랭크 계산에 영향 없음.
- 일반 노트·롱노트 표시 방식 고려, 기존 인게임 UI와 일관성 유지.
- 제외: 결과 화면 FAST/SLOW 통계(이번 범위 아님).

## 2. 기존 코드 분석 (2026-11-30, 로컬 소스 확인)
### 2.1 입력 시간 차이 계산 (`GameplayManager.HandleInput`)
- 레인 키가 눌리면 대기 노트 중 가장 가까운 노트를 고르고 `diff = note.Data.Time - songTime`을 구해 `JudgementWindow.TryGetJudgement(diff, ...)`로 등급을 정한다.
- **부호**: `diff > 0` → 정타보다 **먼저** 누름(FAST), `diff < 0` → **늦게** 누름(SLOW), `diff == 0` → 정타.
- 등급은 `|diff|`로만 정해진다(Perfect ≤ 50ms, Great ≤ 100ms, Good ≤ 150ms). 150ms 밖 입력은 판정하지 않고 무시(노트도 그대로).
- `diff`는 이 메서드 안의 지역 값이고, 판정 이벤트(`OnJudged(Judgement, int lane)`)로는 전달되지 않는다.

### 2.2 오프셋·배속
- `SongTime = audioSource.time - offsetSeconds`(음악 있는 곡). 오프셋은 플레이 시작 시 고정되어 노트 표시·판정·롱노트·AUTO가 모두 같은 `songTime`을 쓴다 → `diff`는 이미 오프셋이 반영된 값.
- 배속은 `FallSpeed`(노트 위치 계산: 생성·이동)에만 쓰이고 판정 시각에는 쓰이지 않는다 → `diff`는 배속과 무관.

### 2.3 롱노트·틱·Miss
| 판정 | 입력 시각 차이가 있는가 |
|---|---|
| 일반 노트 (입력) | 있음 (`diff`) |
| 롱노트 시작 (입력) | 있음 (`diff`, `Report(..., "head")`) |
| 롱노트 끝 | 없음 — 끝까지 누르면 자동 Perfect(`HandleHolds`), 일찍 떼면 Miss. 떼는 시각으로 등급을 정하지 않음 |
| 틱 | 없음 — 0.15초마다 자동 (`OnTick`) |
| 미입력 Miss | 없음 (`HandleMisses`) |

### 2.4 판정 이벤트 구독자
- `OnJudged(Judgement, int)`: `ScoreComboState`(점수·콤보), `ResultTransition`(결과 개수), `IngameHud`(판정 이미지·레인 빛), `AutoPlayer`(요약 로그). `OnTick`: `ScoreComboState`, `AutoPlayer`.
- 시그니처를 바꾸면 이 4곳을 모두 고쳐야 한다.

### 2.5 판정 표시 (`IngameHud`)
- `OnJudged`마다 `judgementImage`의 스프라이트를 바꾸고 0.4초 표시(처음 0.08초 1.15배 → 1배, 마지막 0.1초 옅어짐, 최대 알파 0.7). 크기는 F·J 두 레인 폭(월드 1.7)에 맞춤. 위치는 화면 가운데 (0, −150) 부근, 콤보(0, 120) 아래·판정선 위.
- 같은 프레임에 판정이 여러 번이면 **마지막 판정이 남는다**.
- 일시정지 중에는 모든 표시가 멈춘다(사라지지 않고 그대로). RESTART·곡 선택·결과 전환은 씬을 다시 불러오므로 표시가 남지 않는다.

### 2.6 AUTO TEST
- 2단계: 입력 시각에 ±0.2초 랜덤 오차 → FAST·SLOW, Great·Good·Miss가 섞여 나온다. 3단계: 정타(Perfect). 1단계: 범위 밖 먼저 누르기·안 치기.

### 2.7 결론
- 기존 `diff`를 그대로 쓰면 되고, 별도 판정 계산은 필요 없다. 전달 방법만 정하면 된다(4.2).

## 3. 작업 범위 및 수정 대상 파일
| 파일 | 구분 | 내용 |
|---|---|---|
| `Assets/Scripts/Gameplay/GameplayManager.cs` | 수정 | 새 이벤트 `OnHitTiming(Judgement, int lane, double diff)` 추가, `HandleInput`의 두 판정 지점(일반 노트·롱노트 시작)에서 호출 |
| `Assets/Scripts/Gameplay/IngameHud.cs` | 수정 | FAST/SLOW Text 표시 (판정 이미지와 같은 타이밍) |
| `Assets/Scenes/IngameScene.unity` | 수정 | `JudgementImage` 자식으로 `FastSlowText` 추가, `IngameHud`에 연결 |

- 수정하지 않음: `OnJudged`·`OnTick` 시그니처, `ScoreComboState`, `ResultTransition`, `AutoPlayer`, `Judgement`, 점수·랭크 공식, 오프셋·배속 코드, 다른 씬. 새 에셋 없음(기존 Kanit 폰트).

## 4. 상세 구현 방법 및 필요한 코드 스니펫
### 4.1 FAST / SLOW 기준 (추천안 — 사용자 확인 필요, 5절 결정 1·2)
| 판정 | 표시 |
|---|---|
| Perfect | 표시 안 함 (추천) |
| Great / Good | `diff > 0` FAST, `diff < 0` SLOW |
| Miss | 표시 안 함 (입력 시각이 없음) |
| 롱노트 시작 | 일반 노트와 같은 기준 |
| 롱노트 끝 | 표시 안 함 (입력 시각 차이가 없음, 2.3) |
| 틱 | 표시 안 함 |
| 범위 밖 입력(150ms 초과) | 판정 자체가 없어 표시 없음 (기존 동작) |
| 정타(`diff == 0`) | Perfect이므로 표시 없음 (Perfect도 표시하기로 하면 이 경우만 표시 안 함) |

- Perfect 미표시 이유: Perfect가 대부분인 플레이에서 화면이 덜 복잡하고, 타이밍 교정에 필요한 정보는 Great/Good에서 충분하다.

### 4.2 기존 시스템 연동 — 새 이벤트 추가 (기존 이벤트 변경 없음)
```csharp
// GameplayManager: 입력으로 판정된 경우만(일반 노트·롱노트 시작) 입력 시각 차이를 알린다. OnJudged 뒤에 호출.
// diff = 노트 시각 - 입력 시각(초, 오프셋 반영). 양수 = 빠름(FAST), 음수 = 늦음(SLOW)
public event Action<Judgement, int, double> OnHitTiming;

// HandleInput()
if (closest.Data.IsLong)
{
    ... // 기존 그대로 (Report(closest, result, "head"))
}
else
{
    Judge(closest, result); // 기존 그대로
}
OnHitTiming?.Invoke(result, lane, closestDiff); // 추가 1줄 (두 경우 공통)
```
- `OnJudged` 시그니처를 바꾸는 방법(구독자 4곳 수정)보다 영향이 작다. 다른 구독자는 아무것도 바뀌지 않는다.
- 순서: `OnJudged`(판정 이미지 교체) → `OnHitTiming`(FAST/SLOW). HUD는 **모든 판정에서 FAST/SLOW를 먼저 숨기고**, `OnHitTiming`이 오면 다시 표시한다 → 판정 이미지와 FAST/SLOW가 항상 같은 판정을 가리킨다.

### 4.3 HUD 표시
```csharp
[Header("FAST / SLOW")]
[SerializeField] private Text fastSlowText;                             // JudgementImage 자식
[SerializeField] private Color fastColor = new Color(0.30f, 0.65f, 1f); // #4DA6FF
[SerializeField] private Color slowColor = new Color(1f, 0.35f, 0.35f); // #FF5A5A

// HandleJudged()에 추가: 판정마다 일단 숨김 (Perfect·Miss·롱노트 끝은 다시 켜지지 않음)
if (fastSlowText != null) fastSlowText.gameObject.SetActive(false);

private void HandleHitTiming(Judgement judgement, int lane, double diff)
{
    if (fastSlowText == null || judgement == Judgement.Perfect || judgement == Judgement.Miss || diff == 0.0) return;
    bool fast = diff > 0.0;
    fastSlowText.text = fast ? "FAST" : "SLOW";
    fastSlowText.color = fast ? fastColor : slowColor;
    fastSlowText.gameObject.SetActive(true);
}

// UpdateJudgement(): 판정 이미지 알파를 바꿀 때 FAST/SLOW 알파도 같은 값으로
```
- 표시 시간·사라짐: 판정 이미지와 똑같이(0.4초, 마지막 0.1초 옅어짐, 최대 알파 0.7). `JudgementImage`의 자식이라 이미지가 숨으면 함께 숨고, 등장 확대(1.15배 → 1배)도 함께 적용된다.
- 연속 판정: 판정마다 처음부터 다시(판정 이미지와 같음). 동시 판정: 같은 프레임의 마지막 판정 기준(판정 이미지와 같음).
- 일시정지: 판정 이미지처럼 그대로 멈춤. RESTART·곡 선택·결과 전환: 씬 재로드로 남지 않음.

### 4.4 UI 배치 (추천안 — 사용자 확인 필요, 5절 결정 3)
| 항목 | 값 |
|---|---|
| 오브젝트 | `FastSlowText` (Text, `JudgementImage` 자식, Raycast Target 끔) |
| 위치 | 판정 이미지 **바로 아래** 가운데 (anchor 아래 가운데, pivot 위 가운데, y −4). 판정 이미지 크기가 바뀌어도 아래에 붙음 |
| 폰트·크기 | Kanit(기울임 굵은, 콤보 숫자와 같은 폰트) 34, 가운데 정렬, 넘침 허용. 구현 후 스크린샷 보고 조정 |
| 색 | FAST 파랑 #4DA6FF / SLOW 빨강 #FF5A5A, Outline 검정 알파 0.6 (콤보와 같은 방식) |
| 판정선과의 거리 | 판정 이미지(약 y −150) 아래이고 판정선(약 y −324) 위. 스크린샷으로 노트·판정선과 겹치지 않는지 확인 |

### 4.5 예상 문제 및 해결
| 문제 | 해결 |
|---|---|
| FAST/SLOW가 이전 판정 것이 남음 | 모든 판정(`OnJudged`)에서 먼저 숨기고, 입력 판정일 때만 다시 켬 |
| GOOD 이미지(노랑)와 SLOW(빨강)·GREAT(초록)와 FAST(파랑) 구분 | 판정 색과 겹치지 않는 파랑/빨강 사용. 스크린샷으로 확인 |
| 판정선·떨어지는 노트 가림 | 작은 글자 + 알파 0.7, 위치 확인 후 필요하면 y만 조정 |
| AUTO 3에서는 표시가 안 나옴 | 정상(전부 Perfect). 검증은 AUTO 2(±0.2초 랜덤)로 |

## 5. 구현 순서 및 진행 상태
- [x] 계획 확정 (2026-11-30, 추천안): Perfect·롱노트 끝·틱·Miss 미표시, 판정 이미지 아래 FAST 파랑 / SLOW 빨강 Kanit 34, 새 이벤트 `OnHitTiming`
- [x] 1단계: `GameplayManager` 이벤트 추가 → 컴파일 확인 (에러 0건)
- [x] 2단계: `IngameHud` 표시 → 컴파일 확인 (에러 0건)
- [x] 3단계: `IngameScene`에 `FastSlowText` 추가·연결 (`JudgementImage` 자식, 아래 가운데 anchor, y −4, 300×44, 참조 누락 0)
- [x] 4단계: 6절 테스트
- [x] 5단계: 결과 기록, 스크린샷 정리
- 완료: 계획, 구현, Claude 검증 / 진행 중: 없음 / 남은 작업: 사용자 확인 (7절)

## 6. 테스트 및 검증 방법
C = Claude가 Play 모드에서 직접 확인, U = 사용자 확인. "직접 호출"은 Play 중 `OnHitTiming`/`OnJudged` 순서대로 HUD 메서드를 호출해 표시를 읽는 방식, "AUTO 2"는 ±0.2초 랜덤 입력 플레이.

| # | 항목 | 조건 / 방법 | 기대 결과 | 담당 | 결과 |
|---|---|---|---|---|---|
| FS-01 | 정타 | 직접 호출 (Perfect, diff 0) | 표시 없음 | C | 통과 (Perfect diff 0 / +0.03 → 숨김. AUTO에서도 Perfect 판정 시 숨김) |
| FS-02 | 빠른 입력 | 직접 호출 (Great, diff +0.07) / AUTO 2 | FAST 파랑 | C | 통과 (직접 호출 Great +0.07 → FAST #4CA6FF / AUTO 2에서 diff 양수 Great·Good 모두 FAST) |
| FS-03 | 늦은 입력 | 직접 호출 (Good, diff −0.12) / AUTO 2 | SLOW 빨강 | C | 통과 (직접 호출 Good −0.12 → SLOW #FF5959 / AUTO 2에서 diff 음수 모두 SLOW) |
| FS-04 | 등급별 | AUTO 2 실행 중 판정마다 (이미지 등급, FAST/SLOW, diff 부호) 기록 | Perfect 없음, Great·Good은 diff 부호대로 | C | 통과 (Test Song 1 AUTO 2: 입력 판정 18회 — Perfect 5 숨김, Great FAST 3·SLOW 3, Good FAST 6·SLOW 1, 오류 0 / Test Song 2 AUTO 2: Good FAST 4·SLOW 1, 오류 0) |
| FS-05 | 범위 밖 입력 | AUTO 1 (0.25초 먼저 누르기) | 판정·표시 없음, 이후 Miss | C | 통과 (AUTO 1: 범위 밖 먼저 누르기는 판정 없음, 표시 프레임 0) |
| FS-06 | 미입력 Miss | AUTO 1 (안 치기) | MISS 이미지, FAST/SLOW 없음 | C | 통과 (AUTO 1: Miss 20회 모두 FAST/SLOW 없음) |
| FS-07 | 일반 노트 | AUTO 2 일반 노트 판정 | FS-04와 같음 | C | 통과 (FS-04와 같은 기록, 일반 노트 포함) |
| FS-08 | 롱노트 시작·끝 | AUTO 2 롱노트: 시작 Great/Good → FAST/SLOW, 끝 Perfect/Miss → 숨김 | 시작만 표시 | C | 통과 (입력 없는 판정(롱노트 끝·Miss) 7회 직후 모두 숨김 상태, 롱노트 시작은 입력 판정 기록에 포함되어 기준대로 표시) |
| FS-09 | 동시 노트 | 같은 프레임 두 판정 직접 호출 (Great FAST → Perfect) | 마지막 판정 기준(숨김) | C | 통과 (같은 프레임 Great SLOW → 롱노트 끝 Perfect: 숨김 / Great FAST → Miss: 숨김) |
| FS-10 | 연속 노트 | 연속 직접 호출 (FAST → SLOW) | 매번 갱신, 표시 시간 처음부터 | C | 통과 (FAST → SLOW 연속 직접 호출: 매번 갱신. AUTO 중 프레임 검사에서 표시될 때는 항상 판정 이미지가 GREAT/GOOD, 투명도 같음 — 불일치 0) |
| FS-11 | 오프셋 변경 | 오프셋 +100ms로 AUTO 3 | 모두 Perfect, FAST/SLOW 없음 (판정 기준 시각에 오프셋 반영) | C (실제 체감 U) | C 통과 (오프셋 +100ms 적용 확인(0.1초), kick Easy AUTO 3 음악 시간 직접 진행: 94판정 모두 Perfect, 121,600/186, 표시 0) / 체감 U 미검증 |
| FS-12 | 배속 변경 | 배속 x1.0 / x5.0으로 AUTO 3 | 둘 다 모두 Perfect, 표시 없음 (배속이 판정에 영향 없음) | C | 통과 (배속 x1.0·x5.0 각각 Test Song 1 AUTO 3: 모두 Perfect, 35,800/61, 표시 0) |
| FS-13 | 일시정지·재시작 | FAST 표시 중 일시정지 → 표시 멈춤 → RESTART | 재시작 후 표시 없음 | C | 통과 (FAST 표시 중 일시정지 → 10프레임 동안 그대로(알파 0.70) / RESTART 후 곡 시간 0.10초로 새로 시작, 표시 없음) |
| FS-14 | 곡 종료·결과 전환 | AUTO 2 끝까지 | 결과 화면 정상, 남은 표시 없음 | C | 통과 (AUTO 2 끝까지 → 결과 화면 정상 전환) |
| FS-15 | AUTO TEST | AUTO 2·3·1 각각 | 2: FAST·SLOW 모두 나옴 / 3: 없음 / 1: 없음 | C | 통과 (AUTO 2: FAST·SLOW 모두 나옴 / AUTO 3: 없음 / AUTO 1: 없음) |
| FS-16 | 회귀 | AUTO 3 기준값 (Test Song 1 35,800/61, Test Song 2 9,800/14, kick Normal 263,200/364), AUTO 요약 로그 "일치" | 기존과 같음 | C | 통과 (Test Song 1 35,800/61, Test Song 2 9,800/14, kick Easy 121,600/186 — 기준값과 같음. kick Normal 대신 kick Easy로 확인) |
| FS-17 | 실제 키 입력·화면 | 키보드로 일부러 빠르게/늦게 침, 표시 위치·색·가독성 | 표시가 맞고 노트·판정선을 가리지 않음 | U | 미검증 |

- 실제 키보드 입력과 체감은 AUTO로 판단하지 않고 U로 남긴다. 테스트로 바꾼 오프셋·배속은 원래 값으로 되돌린다.

## 7. 검증 결과 및 미해결 사항
### 7.1 검증 결과 (2026-11-30, Claude가 Play 모드에서 직접 실행)
- 컴파일 에러 0건, Play 모드 에러·경고 0건, `IngameHud` 참조 누락 0개.
- 검증 방식: Play 중 `OnJudged`·`OnHitTiming`에 기록용 구독을 HUD 뒤에 붙여, 판정마다 (등급, diff, FAST/SLOW 표시 상태·글자·색)을 기록하고 규칙과 비교. 매 프레임 끝에 "표시 중이면 판정 이미지가 GREAT/GOOD이고 투명도가 같은지"도 검사.
- 6절 FS-01~16 C 항목 모두 통과 (표 참고). 스크린샷: GREAT 아래 FAST(파랑), GOOD 아래 SLOW(빨강) — 판정선·콤보와 겹치지 않음.
- 테스트로 바꾼 배속(x1.0/x5.0)·오프셋(+100ms)은 원래 값(x5.0 / −15ms)으로 되돌림, 기록 값 변화 없음. 테스트 스크린샷 삭제.
- 계획과 다른 점: FS-16 회귀의 kick은 Normal 대신 Easy로 확인. FS-11은 음악이 있어야 오프셋이 적용되므로(음악 없는 곡은 오프셋 0) kick Easy로 확인.

### 7.2 사용자 확인 필요 (U)
- 실제 키보드로 일부러 빠르게/늦게 쳤을 때 FAST/SLOW가 맞게 나오는지, 오프셋을 바꿨을 때의 체감
- 글자 크기·색·위치(판정 이미지 아래) 가독성, 노트를 가리지 않는지
- 변경 이력: 2026-11-30 초안 작성 (로컬 소스 분석 기반) → 2026-11-30 추천안으로 확정 → 2026-11-30 구현·검증
