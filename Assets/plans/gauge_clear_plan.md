# 게이지(HP) 및 클리어·실패 구현 계획서

## 1. 작업 목적 및 요구사항
- 프로젝트: music_game (Unity 6.6, C#, URP, Mono, Input System), 기준 해상도 1920×1080
- 목적: 판정에 따라 HP가 오르내리고, HP 0%면 실패(FAILED), HP가 남은 채 곡을 끝내면 클리어(CLEAR)로 처리한다. DJMAX·EZ2ON 게이지 참고(그대로 복제하지 않음).
- 참고 디자인: 사용자 제공 인게임 UI 이미지(2026-11-30) — 레인 왼쪽 세로 HP 게이지, 위 `HP` 글자, 아래 `100%`.
- 상태: 계획 확정 (2026-11-30 사용자 승인, 추천안) / 구현·Claude 검증 완료 (2026-11-30) / 사용자 확인 완료 (2026-11-30, PLAN.md 확인)

### 확정 사항 (2026-11-30 사용자 승인)
| 항목 | 확정값 |
|---|---|
| HP 수치 | 시작 100, Perfect +1 / Great +0.5 / Good 0 / Miss −6, 틱 변화 없음, 0~100 제한, 위험 30% 이하 |
| 인게임 UI | 레인 왼쪽 세로 HP 게이지(정상 하늘 #33E6E6 / 위험 빨강 #FF4D6A, 위 `HP`, 아래 퍼센트). 이번엔 HP 게이지만 추가(참고 이미지의 배경·점수 패널·판정선 변경은 하지 않음) |
| 실패 연출 | 음악 즉시 정지, 노트 그 자리 정지, `FAILED` 1.5초 → 0.5초 페이드 → 결과 |
| 결과 화면 | RankPanel 오른쪽 위 CLEAR/FAILED, 실패 시 랭크 `-`·정확도 라벨 `ACCURACY (AT FAIL)`, 최종 HP 미표시, FC/AP는 클리어일 때만 |
| 기록 | 실패 플레이는 저장 안 함 (기록 구조 변경 없음) |
| 데이터 | `PlayResult`에 `Cleared`·`FinalHp` 추가 승인 |

### 요구사항
- 시작 HP 100%, 판정마다 회복·감소, 0~100% 제한, 인게임 실시간 표시, 위험 상태 표시.
- HP 0% → 실패. HP가 남은 채 정상 종료 → 클리어. 결과 화면에 CLEAR / FAILED.
- 일시정지 중 HP 변화 없음, 재시작 시 초기화.
- 판정·점수·콤보·RATE·FAST/SLOW 계산 유지, FULL COMBO / ALL PERFECT와 충돌 없음.
- 새 게이지 모드·난이도 추가 없음. 기존 인게임 UI 재배치 없음.

## 2. 기존 코드 분석 (2026-11-30, 로컬 소스 확인)
### 2.1 판정 이벤트 (`GameplayManager`)
- `OnJudged(Judgement, lane)`: 일반 노트 1회, 롱노트 2회(시작·끝), 미입력 Miss 1회(롱노트는 시작·끝 2회). `OnTick`: 롱노트 틱(Miss 없음, 판정 개수에 안 들어감). `OnHitTiming`: 입력 판정만.
- 롱노트: 끝까지 누르면 끝 Perfect, 종료 150ms 전보다 일찍 떼면 끝 Miss(`HandleHolds`), 시작을 놓치면 시작·끝 Miss.
- 같은 프레임 여러 판정은 `HandleInput → HandleHolds → HandleMisses` 순서로 하나씩 이벤트가 온다.

### 2.2 종료·전환 (`ResultTransition`)
- 정상 종료 조건: `gameplay.IsFinished`(모든 노트 판정·화면 정리) && `gameplay.IsMusicFinished` → 1초 대기 → 0.5초 검게 페이드 → `LoadResult()`(결과 생성·기록 저장·`ResultScene` 로드). `loading` 플래그로 1번만 실행.
- `IsTransitioning`이 true면 `PauseController.Pause()`가 무시된다.
- **도중에 멈추는 방법이 없다**: `GameplayManager`에는 정지(`TryPause`)만 있고, 플레이를 끝내는 기능은 없다. 실패하려면 노트 생성·입력·판정을 멈추는 기능이 필요하다.

### 2.3 결과·기록
- `PlayResult`: 점수·최대 콤보·판정 개수(생성 후 불변), `Accuracy`·`Rank`·`IsFullCombo`·`IsAllPerfect` 계산 속성, 기록 표시용 값. 클리어·실패 정보 없음.
- 기록(`record_save_plan.md`): AUTO가 아니고 곡을 알 때만 `PlayRecord.Apply` 후 저장. 최고값은 오르기만 함. 지금까지의 기록은 모두 "끝까지 완료한 플레이".
- 결과 화면(`result_ui_ux_plan.md`, `full_combo_plan.md`): RankPanel(RANK 라벨·랭크 글자·그 아래 ALL PERFECT/FULL COMBO), InfoPanel(점수·BEST/NEW BEST·콤보·정확도·판정 4줄), 오른쪽 위 곡 정보, 버튼 2개. RankPanel 오른쪽 위(RANK 라벨과 같은 줄)는 비어 있다.

### 2.4 인게임 화면 (2026-11-30 덤프)
- 레인 화면 x 약 744~1176, 판정선 화면 y 약 862. 레인 왼쪽(x 390~740)은 비어 있다(AUTO TEST 패널은 x 30~390, y 50~190).
- 가운데: 콤보(y 120), RATE(y −58), 판정 이미지(y −150) + FAST/SLOW. 오른쪽 위: 시간·점수 패널. 위: 진행 바.

### 2.5 AUTO TEST 영향
- AUTO 3(전부 Perfect): HP가 줄지 않아 기준값(Test Song 1 35,800/61 등) 그대로.
- AUTO 1(대부분 Miss): 중간에 실패한다 → 기존 기준값(Test Song 1 D 5,000/2, 판정 5·0·0·20)이 실패 시점까지의 값으로 바뀐다.
- AUTO 2(랜덤): 곡·회차에 따라 실패할 수 있다.

## 3. 작업 범위 및 수정 대상 파일 (추천안 기준)
| 파일 | 구분 | 내용 |
|---|---|---|
| `Assets/Scripts/Gameplay/HpGauge.cs` | 신규 | `OnJudged`로 HP 계산, 게이지 UI 갱신, HP 0이면 실패 알림 (`ScoreComboState`와 같은 "계산 + 표시" 방식) |
| `Assets/Scripts/Gameplay/GameplayManager.cs` | 수정 | `StopPlay()` 추가: 노트 생성·이동·입력·판정 중지, 음악 정지(실패용). `IsStopped` |
| `Assets/Scripts/Gameplay/ResultTransition.cs` | 수정 | 실패 경로: 실패 표시 → 대기 → 페이드 → 결과(실패) 로드. 실패 플레이는 기록 저장 안 함(결정 5). `IsTransitioning`에 실패 포함 |
| `Assets/Scripts/Gameplay/PlayResult.cs` | 수정 | `Cleared`(bool), `FinalHp`(float) 추가 — **[중요 — 사용자 승인 필요]** |
| `Assets/Scripts/Result/ResultScreen.cs` | 수정 | CLEAR / FAILED 표시, 실패 시 랭크 표시 방식, FULL COMBO / ALL PERFECT는 클리어일 때만 |
| `Assets/Scenes/IngameScene.unity` | 수정 | 레인 왼쪽 세로 HP 게이지(틀·채움·HP·퍼센트), 실패 안내 글자, `HpGauge` 연결 |
| `Assets/Scenes/ResultScene.unity` | 수정 | RankPanel 오른쪽 위 `ClearText` 추가·연결 |

- 수정하지 않음: 판정·점수·콤보·RATE·FAST/SLOW 계산, `ScoreComboState`, `IngameHud`, `AutoPlayer`, `PauseController`(기존 `IsTransitioning` 확인으로 실패 중 일시정지도 막힘), `PlayRecord`·`PlayRecordStore`(저장 구조 그대로), 곡 선택 화면, 에셋(새 이미지·폰트 없음), 프로젝트 설정.
- 다른 계획서에 남길 내용(변경 이력 한 줄씩, 승인 후): `result_screen_plan.md`(CLEAR/FAILED), `record_save_plan.md`(실패 플레이 저장 안 함), `full_combo_plan.md`(클리어일 때만 표시), `ingame_ui_ux_plan.md`(HP 게이지 추가), `auto_play_plan.md`(AUTO 1 기준값이 실패 결과로 바뀜).

## 4. 상세 구현 방법 및 필요한 코드 스니펫
### 4.1 HP 계산 (수치는 사용자 확인 필요 — 결정 1)
- 시작 100, 판정마다 더하고 0~100으로 자른다(`Mathf.Clamp`). 같은 프레임 여러 판정은 이벤트 순서대로 하나씩 반영.
- 추천: **노트 수와 상관없는 고정값** (곡 길이·노트 수가 달라도 규칙이 같아 이해하기 쉽다)

| 판정 | 추천 변화량 | 비고 |
|---|---|---|
| Perfect | +1.0% | |
| Great | +0.5% | |
| Good | 0 | 회복도 감소도 없음 |
| Miss | −6.0% | 가득 찬 상태에서 연속 Miss 17번이면 실패 |
| 롱노트 시작·끝 | 일반 판정과 같음 | 각각 `OnJudged` 1회씩 |
| 롱노트 틱 | 변화 없음 | `OnTick`은 구독하지 않음 |
| 롱노트 중도 해제 | 끝 Miss → −6% | 기존 판정 그대로 |
| 시작 놓친 롱노트 | 시작·끝 Miss 2회 → −12% | |

- 다른 안: 노트 수에 비례(예: Perfect 회복 = 100 ÷ 판정 수 × 2). 긴 곡에서 회복이 너무 작아지고, Test Song처럼 노트가 적은 곡은 크게 흔들린다.
- 위험 상태: HP 30% 이하 (추천).

```csharp
// HpGauge: 판정 결과로 HP를 바꾸고 게이지를 표시한다. HP 0이 되는 순간 1번만 OnFailed.
[SerializeField] private GameplayManager gameplay;
[SerializeField] private Image fill;        // Filled, Vertical, 아래에서 위로
[SerializeField] private Text percentText;  // "100%"
[SerializeField] private float perfectGain = 1f, greatGain = 0.5f, goodGain = 0f, missLoss = 6f;
[SerializeField] private float dangerThreshold = 30f;
[SerializeField] private Color normalColor, dangerColor;

public float Hp { get; private set; } = 100f;
public bool IsFailed { get; private set; }
public event System.Action OnFailed;

private void HandleJudged(Judgement judgement, int lane)
{
    if (IsFailed) return;                       // 실패 후에는 변화 없음 (판정 자체도 멈춤)
    Hp = Mathf.Clamp(Hp + Delta(judgement), 0f, 100f);
    if (Hp <= 0f) { IsFailed = true; OnFailed?.Invoke(); }
    Refresh();
}
```
- 일시정지 중에는 판정이 없어 HP가 그대로, 재시작·다른 곡은 씬 재로드로 100부터. 오프셋·배속은 판정 시각에만 쓰이므로 HP 규칙과 무관.

### 4.2 인게임 UI (참고 이미지 기준 — 결정 2)
| 오브젝트 | 위치 (화면 가운데 기준) | 크기 | 모양 |
|---|---|---|---|
| HpGaugeFrame | x −280, 세로 판정선 근처~위 (화면 y 약 100~840) | 84×740 | 어두운 반투명 바탕 + 하늘색 테두리(Outline), 내장 UISprite |
| └ HpLabel | 틀 안 위 | — | `HP`, Kanit 26, 흰색 |
| └ HpFill | 틀 안 가운데 | 44×620 | Image Filled Vertical(아래→위), 정상 #33E6E6(하늘), 위험 #FF4D6A(빨강) |
| └ HpPercentText | 틀 안 아래 | — | `100%`, Kanit 26, 게이지 색 |
| FailedText (평소 숨김) | 화면 가운데 (0, 40) | — | `FAILED`, Kanit 120, 빨강, 실패 시에만 표시 |

- 표시량: `fill.fillAmount = Hp / 100`. 변화 연출: 0.15초 동안 목표값으로 부드럽게(추천), 위험 상태는 색만 바꿈. 깜빡임 등 추가 연출은 넣지 않음(원하면 별도 승인).
- 레인 왼쪽 빈 곳이라 노트·판정선·콤보·점수·RATE·진행 바·FAST/SLOW·AUTO TEST 패널과 겹치지 않는다(구현 후 스크린샷 확인).
- **[중요 — 사용자 승인 필요]** 참고 이미지는 HP 게이지 외에도 배경(더 어두운 남색), 점수 패널(SCORE 탭 모양), 판정선 빛이 지금과 다르다. 이번 작업은 **HP 게이지만** 이미지처럼 추가하고 나머지는 바꾸지 않기를 추천한다. 나머지까지 이미지처럼 바꾸려면 새 스프라이트가 필요할 수 있어 `ingame_ui_ux_plan.md` 작업으로 따로 진행한다.

### 4.3 실패 처리 (연출·시간은 사용자 확인 필요 — 결정 3)
1. `HpGauge.OnFailed` → `ResultTransition`이 실패 확정(이미 전환 중이면 무시, 1번만).
2. `gameplay.StopPlay()`: 이후 `Update`에서 노트 생성·이동·입력·롱노트·Miss 처리 안 함 → 추가 판정이 없어 점수·콤보·RATE도 그대로 멈춤. 음악은 즉시 정지(추천) 또는 0.5초 페이드.
3. 화면에 남은 노트는 그 자리에 멈춘 채 둔다(추천, 페이드에 함께 가려짐).
4. 화면 가운데 `FAILED` 표시 → **1.5초 대기 → 0.5초 검게 페이드**(추천) → 실패 결과로 `ResultScene`.
5. 결과 데이터: 실패 시점까지의 점수·최대 콤보·판정 개수, `Cleared = false`, `FinalHp = 0`.

```csharp
// GameplayManager
public bool IsStopped { get; private set; }
public void StopPlay()                     // 실패 시 1번. 이후 Update는 아무것도 하지 않음
{
    if (IsStopped) return;
    IsStopped = true;
    if (UseAudioClock) audioSource.Stop();
}
// Update(): if (IsPaused || IsStopped) return;  (IsStopped만 추가)
```
- 정상 종료 조건(`IsFinished && IsMusicFinished`)을 기다리지 않는다. 실패와 정상 종료 대기는 `ResultTransition` 안에서 하나만 진행(`loading`, 실패 플래그로 중복 방지).

### 4.4 클리어 처리
- 정상 종료 조건은 그대로. 그때 HP > 0이면 `Cleared = true`, `FinalHp = Hp`.
- 마지막 노트로 HP 0 → 판정 순간 실패가 먼저 확정되므로 FAILED (정상 종료 대기는 판정이 모두 끝난 뒤 시작되므로 겹치지 않음).
- FULL COMBO / ALL PERFECT 조건은 그대로 두고, **결과 화면 표시·기록은 클리어일 때만**(실패는 곡을 끝내지 않았으므로).

### 4.5 결과 화면 (결정 4)
| 항목 | 추천 |
|---|---|
| CLEAR / FAILED | RankPanel 오른쪽 위(RANK 라벨과 같은 줄, x 560~760, y 186), Kanit 36. CLEAR #3DDC6A 초록 / FAILED #FF4D6A 빨강 |
| 최종 HP | 표시 안 함 |
| 실패 시 점수·판정 개수 | 실패 시점까지의 값을 그대로 표시 |
| 실패 시 정확도 | 실패 시점까지의 값. 라벨을 `ACCURACY` → `ACCURACY (AT FAIL)`처럼 구분 (곡 완료 정확도와 혼동 방지) |
| 실패 시 랭크 | 랭크 글자 대신 `-`(회색) — 곡을 끝내지 않아 랭크를 매기지 않음 |
| FULL COMBO / ALL PERFECT | 클리어일 때만 |
| RETRY / SONG SELECT | 기존 동작 그대로 |

```csharp
// PlayResult (승인 필요): 생성자에 bool cleared, float finalHp 추가 (기존 생성자는 cleared=true로 유지)
public bool Cleared { get; }
public float FinalHp { get; }
```

### 4.6 기록 저장 (결정 5)
- 추천: **실패한 플레이는 기록에 저장하지 않는다** (플레이 횟수·최고값·마지막 결과 모두 변화 없음, NEW BEST 없음). `PlayRecord` 구조는 그대로라 기존 기록과 호환된다. 기존 기록은 모두 완료한 플레이이므로 그대로 둔다.
- 클리어한 플레이: 지금과 같이 저장(NEW BEST 규칙 동일). AUTO는 지금처럼 저장 안 함.
- 다른 안: 실패도 플레이 횟수만 올리기 — `PlayRecord`에 필드 추가가 필요해 이번에는 넣지 않음.

### 4.7 예상 문제 및 해결
| 문제 | 해결 |
|---|---|
| 실패 전환과 정상 전환이 겹침 | `ResultTransition` 한 곳에서 처리, 실패 플래그·`loading`으로 1번만 |
| 실패 대기 중 일시정지 | `IsTransitioning`에 실패 포함 → `PauseController.Pause()` 무시 |
| AUTO 1 기준값이 바뀜 | 계획서·`auto_play_plan.md`에 새 기준(실패 시점 값) 기록. 판정·점수 회귀는 AUTO 3(실패 없음)으로 확인 |
| 실패 후 남은 노트가 회색 Miss 롱노트로 남음 | 페이드로 가려지고 씬이 바뀌어 사라짐 |
| 게이지가 노트를 가림 | 레인 밖에 배치, 스크린샷 확인 |

## 5. 구현 순서 및 진행 상태
- [x] 계획 확정 (2026-11-30, 추천안 6개 항목 모두 승인 — 1절 확정 사항)
- [x] 1단계: `HpGauge`·`GameplayManager.StopPlay` → 컴파일 확인 (에러 0건)
  - 계획에 더한 점: 실패가 확정된 프레임의 나머지 판정 알림(`Report`·`ReportTick`·`OnHitTiming`)도 `IsStopped`면 보내지 않음(같은 프레임 뒤 판정으로 점수가 바뀌지 않게). 음악은 `Stop` 대신 `Pause`로 멈춤(진행 바가 끝으로 튀지 않게)
- [x] 2단계: `PlayResult`·`ResultTransition`(실패 경로·저장 규칙) → 컴파일 확인 (에러 0건). `PlayResult`는 12개 인자 생성자 추가, 기존 10개 인자 생성자는 클리어·HP 100으로 연결(기존 호출 호환)
- [x] 3단계: `ResultScreen` CLEAR/FAILED → 컴파일 확인 (에러 0건)
- [x] 4단계: `IngameScene` 게이지(HpGaugeFrame: 하늘 테두리 + 안쪽 HpGaugeInner + HpLabel·HpTrack/HpFill·HpPercentText)·FailedText, `ResultScene` ClearText 추가·연결 (참조 누락 0)
  - 처음엔 틀에 Outline 효과를 썼는데 바탕 전체가 하늘색으로 덮여, 테두리 이미지 + 안쪽 어두운 바탕으로 바꿈
- [x] 5단계: 6절 테스트 (Test Song만 사용, 희망·kick 실행 안 함)
- [x] 6단계: 결과 기록, 관련 계획서 변경 이력 한 줄씩
- 완료: 계획, 구현, Claude 검증 / 진행 중: 없음 / 남은 작업: 사용자 확인 (7절)

## 6. 테스트 및 검증 방법
C = Claude가 Play 모드에서 직접 확인, U = 사용자 실제 플레이 확인. "판정 기록"은 `OnJudged`에 기록용 구독을 `HpGauge` 뒤에 붙여 판정마다 HP를 모으고 규칙으로 계산한 값과 비교. "직접 호출"은 HP를 낮게 만든 뒤 판정 이벤트를 넣는 방식. 희망·kick은 꼭 필요한 항목만.

| # | 항목 | 조건 / 방법 | 기대 결과 | 담당 | 결과 |
|---|---|---|---|---|---|
| HP-01 | 시작 HP | 곡 시작 직후 | 100%, 게이지 가득 | C | 통과 (시작 HP 100, 게이지 가득) |
| HP-02 | 판정별 변화 | AUTO 2 판정 기록 | 판정마다 규칙대로 (+1/+0.5/0/−6) | C | 통과 (Test Song 1·2 AUTO 1·2·3 판정 기록: 규칙과 다른 값 0) |
| HP-03 | 최대·최소 | 100%에서 Perfect / 낮은 HP에서 Miss 연속 | 100 넘지 않음, 0 아래 없음 | C | 통과 (AUTO 3: 100에서 Perfect가 이어져도 최대 100 / AUTO 1: 최소 0, 0 아래 없음) |
| HP-04 | 일반 노트 | AUTO 2 | HP-02와 같음 | C | 통과 (HP-02와 같은 기록) |
| HP-05 | 롱노트 시작·끝 | 롱노트 곡 AUTO 2 | 시작·끝 각각 반영 | C | 통과 (롱노트 곡 Test Song 1: 시작·끝 판정이 각각 반영) |
| HP-06 | 롱노트 틱 | 같은 실행, 틱 전후 HP | 변화 없음 | C | 통과 (틱 21~36회, 틱으로 HP가 바뀐 경우 0) |
| HP-07 | 롱노트 중도 해제 | AUTO 1(머리 후 바로 뗌) | 끝 Miss −6 | C | 통과 (AUTO 1: 롱노트 머리 Perfect +1 후 끝 Miss −6 반영) |
| HP-08 | 연속 Miss | AUTO 1 | 계속 감소 → 실패 | C | 통과 (AUTO 1: 판정 22번째에서 0% → 실패) |
| HP-09 | 동시 판정 | 같은 프레임 여러 판정 | 순서대로 모두 반영 | C | 통과 (같은 프레임 2판정: 9 → 3 → 0 순서대로 반영 — HP-12 확인 중) |
| HP-10 | 위험 상태 | HP 30% 이하 진입·회복으로 해제 | 색 바뀜·복귀 | C (색 느낌 U) | C 통과 (28%에서 게이지·퍼센트가 빨강 #FF4C6B, 30% 초과는 하늘 #33E6E6) / 색 느낌 U 미검증 |
| HP-11 | 0% 실패 | AUTO 1 | FAILED 표시 → 1.5초 → 페이드 → 결과 FAILED, 전환 1번 | C | 통과 (실패 프레임에 FAILED 표시·StopPlay, 게임 시간 2.00초 뒤 결과 FAILED, 전환 1번) |
| HP-12 | 마지막 노트로 실패 | 직접 호출: 마지막 판정 직전 HP를 낮춰 Miss | FAILED (CLEAR 아님) | C | 통과 (Test Song 2 AUTO 1에서 판정 6개 뒤 HP를 9로 낮춤 → 마지막 프레임 Miss 2개로 3 → 0, 결과 FAILED·CLEAR 아님) |
| HP-13 | 정상 클리어 | AUTO 3 / HP가 남은 AUTO 2 | 결과 CLEAR | C | 통과 (AUTO 3 CLEAR HP 100 / Test Song 1 AUTO 2 CLEAR HP 75) |
| HP-14 | 실패 후 입력·판정 | 실패 후 AUTO 입력 계속 | 판정·점수·콤보·RATE 변화 없음 | C | 통과 (실패 후 100프레임 동안 점수 4,000 고정, 실패 뒤 판정 이벤트 0) |
| HP-15 | 실패 후 음악·노트 | 실패 순간 | 음악 정지, 노트 생성·이동 정지 | C (소리 U) | C 통과 (실패 순간 `IsStopped`, 노트 생성·이동 정지 — 스크린샷에서 노트가 멈춘 채 FAILED 표시) / 음악 정지 소리 U 미검증 (Test Song은 음악 없음) |
| HP-16 | 결과 표시 | CLEAR / FAILED 각각 스크린샷 | 표시 위치·색, 실패 시 랭크 `-`·정확도 라벨 | C / U | C 통과 (CLEAR 초록·FAILED 빨강, 실패 시 랭크 `-`·`ACCURACY (AT FAIL)` 스크린샷) / U 미검증 |
| HP-17 | 실패 결과 값 | AUTO 1 실패 | 점수·판정 개수·정확도 = 실패 시점까지 | C | 통과 (AUTO 1 실패: 4,000 / 콤보 2 / 18.2% / 4·0·0·18 = 실패 시점까지) |
| HP-18 | 기록·NEW BEST | 실패 / 클리어 (`Apply` 경로는 직접 확인) | 실패: 기록 변화 없음·NEW BEST 없음 / 클리어: 기존 규칙 | C | 통과 (실패·AUTO 결과 모두 기록 변화 없음, NEW BEST 숨김. 클리어 저장 경로는 `!autoUsed && cleared` 조건만 추가) |
| HP-19 | 일시정지·재개 | HP 변한 뒤 일시정지 → 재개 | HP 유지 후 이어짐, 실패 대기 중 일시정지 불가 | C | 통과 (HP 94.50에서 일시정지 → 40프레임 동안 94.50, 재개 후 이어짐 / 실패 대기 중 일시정지 시도 → 무시됨) |
| HP-20 | 재시작 | RESTART / RETRY | HP 100, 실패 상태 해제 | C | 통과 (RETRY 후 HP 100·실패 상태 해제) |
| HP-21 | 다른 곡 | 곡 선택 → 다른 곡 | HP 100부터 | C | 통과 (다른 곡 시작 시 HP 100) |
| HP-22 | AUTO TEST | AUTO 1·2·3 | 1: 실패 / 2: 결과에 따라 / 3: 클리어 | C | 통과 (AUTO 1: 실패 / AUTO 2: 이번 실행은 클리어 / AUTO 3: 클리어) |
| HP-23 | 회귀 | AUTO 3 기준값(Test Song 1 35,800/61, Test Song 2 9,800/14), RATE·FAST/SLOW 동작 | 기존과 같음 | C | 통과 (Test Song 1 35,800/61, Test Song 2 9,800/14 기준값 같음, RATE·FAST/SLOW 표시 정상) |
| HP-24 | FC/AP 회귀 | AUTO 3 클리어 → ALL PERFECT / 실패 결과 → 표시 없음 | 클리어일 때만 표시 | C | 통과 (AUTO 3 클리어 → ALL PERFECT / 실패 결과 → 표시 없음) |
| HP-25 | 실제 플레이 | 키보드로 일부러 놓치기·회복, 게이지 가독성 | 체감 적절 | U | 미검증 |

## 7. 검증 결과 및 미해결 사항
### 7.1 검증 결과 (2026-11-30, Claude가 Play 모드에서 직접 실행)
- 컴파일 에러 0건, Play 모드 에러·경고 0건, 두 씬 참조 누락 0개.
- 검증 방식: `OnJudged`·`OnTick`에 기록용 구독을 `HpGauge` 뒤에 붙여 판정마다 HP를 모아 규칙(+1/+0.5/0/−6, 0~100)과 비교. 매 프레임 게이지 채움·색·퍼센트·실패 상태·점수를 기록.
- 6절 HP-01~24 C 항목 모두 통과 (표 참고).
- HP-12는 처음 두 번 테스트 절차 문제로 확인하지 못함(속성 private setter로 값이 안 바뀜 / 마지막 두 판정이 같은 프레임). 백킹 필드로 HP를 9로 낮추는 방식으로 다시 확인해 통과.
- 새 기준값: AUTO 1 Test Song 1은 이제 판정 22번째에서 실패 → FAILED, 4,000 / 2 / 18.2% / 4·0·0·18 (이전 완료 기준 D 5,000 / 20.0% / 5·0·0·20).
- 기록 값 변화 없음, 테스트 스크린샷 삭제.

### 7.2 사용자 확인 필요 (U)
- 실제 키보드 플레이: HP 회복·감소 체감, 실패까지의 여유(Miss −6)가 적절한지
- 게이지 위치·색·크기, 위험 상태 빨강, FAILED 표시·결과 화면 느낌
- 음악 있는 곡에서 실패 시 음악이 멈추는지 (Test Song은 음악 없음, 희망·kick 미실행)
- 변경 이력: 2026-11-30 초안 작성 (로컬 소스 분석 + 사용자 제공 인게임 UI 이미지) → 2026-11-30 추천안으로 확정 → 2026-11-30 구현·검증
