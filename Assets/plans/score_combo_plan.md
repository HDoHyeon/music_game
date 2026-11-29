# 점수 및 콤보 시스템 구현 계획서

## 1. 작업 목적 및 요구사항
- 프로젝트: music_game (Unity 6.6, C#, URP, Mono, Input System)
- 목적: 판정 결과를 점수와 콤보로 반영한다.
- 상태: 구현 완료 / 사용자 확인 완료 (2026-11-15, PLAN.md 확인)
- 이 문서는 개발 진행에 따라 수정한다. 작업 범위 확대는 사용자 확인 후 반영한다.

### 요구사항
- 판정 결과를 점수와 콤보로 반영한다.
- 기존 기능을 보존하고 요청 범위에 필요한 변경만 수행한다.
- 확정 사항 (2026-11-15 사용자 승인):

| 항목 | 확정값 |
|---|---|
| 판정별 점수 | Perfect 1000 / Great 700 / Good 300 / Miss 0 |
| 콤보 | Perfect·Great·Good이면 +1, Miss면 0으로 초기화 |
| 롱노트 틱 점수 (2026-11-15 추가, `long_note_plan.md`) | 틱 1회마다 롱노트 시작 판정 등급 점수의 30% (Perfect 300 / Great 210 / Good 90), 콤보 +1 |
| 최대 콤보 (2026-11-15, `result_screen_plan.md`) | 플레이 중 가장 높았던 콤보(틱 포함)를 `MaxCombo`로 기록 |
| 초기화 시점 | 플레이 시작 시 (`Start`) |
| 화면 표시 | Canvas(Screen Space Overlay) + 기본 uGUI `Text` 2개. 점수 오른쪽 위, 콤보 화면 중앙 위쪽, 콤보 0이면 숨김 |
| 결과 화면 전달 | `Score`, `Combo` 읽기 전용 속성만 공개. 실제 전달은 `result_screen_plan.md` |

### 확장 요구사항: 실시간 정확도(RATE) 표시 (2026-11-30 추가)
- 상태: 계획 확정 (2026-11-30 사용자 승인, 추천안) / 구현·Claude 검증 완료 (2026-11-30, kick 회귀만 중단) / 사용자 확인 완료 (2026-11-30, PLAN.md 확인). 위 확정 사항과 기존 구현은 그대로 유지한다.
- 확정: 공식은 `PlayResult.CalcAccuracy`로 분리해 공유, 집계·표시는 `ScoreComboState`, 배경 이미지 없음. 표시 위치는 처음 ScorePanel 아래였으나 구현 후 사용자 요청으로 레인 가운데(콤보와 판정 이미지 사이)에 숫자만 작고 흐리게 표시(4.1 UI 배치).
- 인게임 화면에 `RATE`와 지금까지 판정된 노트의 정확도를 실시간 표시한다 (DJMAX RATE 참고, 그대로 복제하지 않음).
- 시작 시 `100.00%`, 판정마다 갱신, 소수 둘째 자리.
- 아직 판정되지 않은 노트와 롱노트 틱은 계산에 넣지 않는다.
- 결과 화면과 같은 가중치·공식 (Perfect 100 / Great 70 / Good 30 / Miss 0, `PlayResult.Accuracy`).
- 곡 진행률·노트 처리율·점수 달성률과는 별개.
- 일시정지 중 유지, 재시작 시 초기화. 곡 종료 시 결과 화면 정확도와 일치(표시 자릿수 반올림 차이만 허용).
- AUTO TEST에서도 동작. 점수·콤보·판정·랭크 계산은 바꾸지 않는다.

## 2. 기존 코드 분석
- `GameplayManager`(`Assets/Scripts/Gameplay/GameplayManager.cs`)가 판정 확정 시 `event Action<Judgement, int> OnJudged`(판정, 레인)를 노트당 1회 호출한다. `Note.IsJudged` 플래그로 중복 판정을 막는다.
- `Judgement` enum: Perfect, Great, Good, Miss (`Judgement.cs`).
- UI: `com.unity.ugui` 2.6.0 설치. TMP Essential Resources는 미임포트 → 에셋 추가 없이 쓸 수 있는 기본 `UnityEngine.UI.Text`(내장 폰트 `LegacyRuntime.ttf`) 사용.
- 씬: `IngameScene`에 Canvas 없음.

### 실시간 정확도 확장을 위한 분석 (2026-11-30, 로컬 소스·씬 확인)
- **기존 정확도 공식**: `PlayResult.Accuracy => Total == 0 ? 0f : (Perfect * 100f + Great * 70f + Good * 30f) / Total` (`Total` = 판정 4종 합, 틱 제외). 랭크(`Rank`)도 이 값을 쓴다. 결과 화면은 `ToString("F1")`로 표시.
- **판정 개수**: `OnJudged`가 일반 노트 1회, 롱노트 2회(시작·끝), 미입력 Miss 1회(롱노트는 2회)로 호출된다. 틱은 `OnTick`으로 따로 와서 `OnJudged`에 섞이지 않는다 (`full_combo_plan.md` 2.1).
- **집계 위치**: 결과용 개수는 `ResultTransition`이 `OnJudged`로 따로 센다. `ScoreComboState`는 지금 개수를 세지 않는다.
- **같은 이벤트로 세면 결과와 일치**: 실시간 RATE도 `OnJudged`로 세면 `ResultTransition`과 같은 개수가 되므로, 곡 종료 시 값이 결과 화면과 같다.
- **재사용**: 공식이 `PlayResult`의 인스턴스 속성 안에 있어 개수만으로 바로 부를 수 없다. 공식을 정적 메서드로 꺼내 `PlayResult.Accuracy`와 RATE가 함께 쓰면 공식이 한 곳에만 남는다(4.1, 동작 변화 없음).
- **판정 0개일 때**: `PlayResult.Accuracy`는 0, RATE는 요구사항상 100.00% → RATE 쪽에서 0개일 때만 100으로 표시.
- **일시정지·재시작**: 일시정지 중에는 판정 이벤트가 없어 값이 그대로다. RESTART·RETRY는 씬을 다시 불러와 `ScoreComboState.Start`에서 초기화된다.
- **인게임 HUD 배치 (2026-11-30 Play 모드 덤프, 화면 오른쪽 위 기준)**:

  | 오브젝트 | 위치 (anchor 오른쪽 위) | 크기 | 비고 |
  |---|---|---|---|
  | TimeText | (−30, 0) | 300×44 | "00:02 / 00:12" |
  | ScorePanel | (−30, −56) | 420×130 | `S C O R E` 라벨(Kanit 22, #C7C7FF) + ScoreText(Kanit 56, 흰색, 오른쪽 정렬) |
  | ProgressBg | 위쪽 가운데 (−130, −12) | 1620×12 | 진행 바 |
  | AutoTestPanel | 왼쪽 위 (30, −50) | 360×140 | |

  - ScorePanel 아래(y −186부터)는 비어 있고, 레인(화면 x 약 744~1176)과도 떨어져 있다.

## 3. 작업 범위 및 수정 대상 파일
| 파일 | 구분 | 역할 |
|---|---|---|
| `Assets/Scripts/Gameplay/ScoreComboState.cs` | 신규 | `OnJudged` 구독, 점수·콤보 갱신 및 Text 표시 |
| `Assets/Scenes/IngameScene.unity` | 수정 | `Canvas`, `ScoreText`, `ComboText`, `ScoreComboState` 추가 |
| `Assets/Scripts/Gameplay/ScoreComboState.cs` | 수정 (2026-11-15, 롱노트 틱) | `GameplayManager.OnTick` 구독, `HandleTick` 추가 |
| `Assets/Scripts/Gameplay/ScoreComboState.cs` | 수정 (2026-11-15, 결과 화면) | 최대 콤보 `MaxCombo` 추가 |

| `Assets/Scripts/Gameplay/PlayResult.cs` | 수정 (2026-11-30, 실시간 정확도) | 정확도 공식을 정적 메서드 `CalcAccuracy`로 꺼내고 `Accuracy`가 이를 호출 (값·동작 동일) |
| `Assets/Scripts/Gameplay/ScoreComboState.cs` | 수정 (2026-11-30, 실시간 정확도) | 판정별 개수 집계, `Rate` 속성, `rateText` 표시 |
| `Assets/Scenes/IngameScene.unity` | 수정 (2026-11-30, 실시간 정확도) | 레인 가운데 `RatePanel/RateText` 추가, `ScoreComboState.rateText` 연결 |

- 실시간 정확도 확장에서 수정하지 않음: `GameplayManager`, `ResultTransition`, `ResultScreen`, `IngameHud`, 점수·콤보·판정·랭크 계산, 다른 씬, 에셋(새 폰트·이미지 없음).
- 기존 스크립트는 수정하지 않는다. (롱노트 틱 이벤트 `OnTick`은 `long_note_plan.md` 작업에서 `GameplayManager`에 추가됨)
- 제외 범위: 최대 콤보, 결과 화면 전달, 판정 텍스트·연출, 패키지 및 프로젝트 설정 변경.

## 4. 상세 구현 방법 및 필요한 코드 스니펫
- `ScoreComboState`(MonoBehaviour)는 `GameplayManager`, `scoreText`, `comboText`를 인스펙터로 참조한다.
- `OnEnable`에서 `OnJudged`·`OnTick` 구독, `OnDisable`에서 해제한다.
- `Start`에서 점수·콤보를 0으로 초기화하고 표시를 갱신한다.
- 판정 수신 시 점수 가산, 콤보 증가 또는 초기화 후 표시를 갱신한다. 콤보가 0이면 `comboText`를 숨긴다.

```csharp
// 판정 등급별 점수
private static int GetPoints(Judgement judgement)
{
    switch (judgement)
    {
        case Judgement.Perfect: return 1000;
        case Judgement.Great: return 700;
        case Judgement.Good: return 300;
        default: return 0;
    }
}

private void HandleJudged(Judgement judgement, int lane)
{
    Score += GetPoints(judgement);
    Combo = judgement == Judgement.Miss ? 0 : Combo + 1;
    RefreshTexts();
}

// 롱노트 틱: 시작 판정 등급 점수의 30%, 콤보 +1 (OnJudged와 분리된 OnTick으로 수신)
private void HandleTick(Judgement headJudgement, int lane)
{
    Score += GetPoints(headJudgement) * 30 / 100;
    Combo++;
    RefreshTexts();
}
```

### 4.1 실시간 정확도(RATE) (2026-11-30 확장, 미구현)
#### 공식 재사용 (`PlayResult`)
```csharp
// 정확도(%): 판정 가중 평균 (Perfect 100 / Great 70 / Good 30 / Miss 0, 틱 제외). 판정이 없으면 0.
// 결과 화면(Accuracy)과 인게임 RATE(ScoreComboState)가 같은 공식을 쓰도록 한 곳에 둔다.
public static float CalcAccuracy(int perfect, int great, int good, int miss)
{
    int total = perfect + great + good + miss;
    return total == 0 ? 0f : (perfect * 100f + great * 70f + good * 30f) / total;
}

public float Accuracy => CalcAccuracy(Perfect, Great, Good, Miss); // 기존과 같은 식·같은 값
```
- 기존 식을 그대로 옮기므로 결과 화면 정확도·랭크·기록 값은 바뀌지 않는다(회귀 테스트로 확인).

#### 집계·표시 (`ScoreComboState`)
```csharp
[SerializeField] private Text rateText; // 실시간 정확도 값 ("100.00%", 라벨 RATE는 씬 고정)
private readonly int[] judgedCounts = new int[4]; // Judgement 순서 (Perfect, Great, Good, Miss). 틱은 세지 않음

// 지금까지 판정된 노트의 정확도(%). 판정이 없으면 100 (시작 시 100.00% 표시)
public float Rate
{
    get
    {
        int total = judgedCounts[0] + judgedCounts[1] + judgedCounts[2] + judgedCounts[3];
        return total == 0 ? 100f : PlayResult.CalcAccuracy(judgedCounts[0], judgedCounts[1], judgedCounts[2], judgedCounts[3]);
    }
}

// HandleJudged()에 추가: judgedCounts[(int)judgement]++;   (HandleTick에는 추가하지 않음)
// ResetState()에 추가:   System.Array.Clear(judgedCounts, 0, judgedCounts.Length);
// RefreshTexts()에 추가: if (rateText != null) rateText.text = Rate.ToString("F2", CultureInfo.InvariantCulture) + "%";
```
- 동시 판정: 판정마다 개수가 1씩 오르고 같은 프레임 안에서 순서대로 다시 계산된다 → 화면에는 그 프레임의 마지막 값.
- 곡 종료 시: `ResultTransition`과 같은 `OnJudged`를 세므로 개수가 같다. RATE는 F2, 결과 화면은 F1 → 예: 54.375 → RATE `54.38%` / 결과 `54.4%` (반올림 차이만).
- `ScoreComboState`에 둔 이유: 이미 `OnJudged`를 받아 점수·콤보 Text를 갱신하는 곳이라 구독·초기화·표시 흐름을 그대로 쓸 수 있다. `ResultTransition`의 개수 집계는 바꾸지 않는다(결과 저장 흐름 영향 없음).

#### UI 배치 (2026-11-30 확정 → 같은 날 사용자 요청으로 변경)
- 처음 확정안: ScorePanel 바로 아래 오른쪽 위에 `R A T E` 라벨 + 값(Kanit 40, 흰색). 구현 후 사용자 확인 결과 "보기 불편한 위치" → 아래처럼 변경.
- 변경 1 (사용자 요청, DJMAX처럼 레인 가운데에 작게): 콤보와 판정 이미지 사이로 이동, 라벨 16·값 24로 축소.
- 변경 2 (사용자 요청): `RATE` 라벨 제거(숫자만), 흰색이 너무 눈에 띄어 흐린 색으로.

| 오브젝트 | 위치 (anchor 화면 가운데) | 크기 | 폰트 / 색 |
|---|---|---|---|
| RatePanel (신규, 빈 RectTransform) | (0, −58) — 콤보 이펙트 아래 끝(약 y −27)과 판정 이미지 위 끝(약 y −88) 사이 | 220×30 | 그리기 순서: ComboBurst 뒤, ComboText·JudgementImage 앞 |
| └ RateText | 가운데 (0, 0) | 180×30 | Kanit 24, 가운데 정렬, 넘침 허용, `100.00%`, 흐린 회청색 #A8B3D9 알파 0.6 |

- 배경 패널 이미지는 넣지 않는다(새 스프라이트 없음).
- 레인 가운데이므로 작은 글자 + 흐린 색·반투명으로 내려오는 노트를 가리지 않게 한다.

#### 예상 문제 및 해결
| 문제 | 해결 |
|---|---|
| 공식을 옮기다 결과 화면 값이 달라짐 | 같은 식 그대로 이동, AUTO 1·2·3 결과 정확도·랭크 기준값 비교 |
| 곡 종료 시 RATE와 결과 화면 불일치 | 같은 `OnJudged` 집계. 마지막 RATE 값과 결과 화면 값을 같은 플레이에서 비교 |
| 틱이 섞임 | `HandleTick`에는 집계를 넣지 않음. 롱노트 곡에서 틱 전후 RATE가 변하지 않는지 확인 |
| Kanit 줄 높이로 글자가 잘림 | 넘침 허용 + 스크린샷 |

## 5. 구현 순서 및 진행 상태
- [x] 미확정 사항 확정 및 계획 승인
- [x] `ScoreComboState.cs` 작성 → 컴파일 확인 (에러 0건)
- [x] 씬에 Canvas·Text·`ScoreComboState` 구성 (`Canvas` 1920x1080 기준 ScaleWithScreenSize, `ScoreText` 오른쪽 위 64pt, `ComboText` 중앙 위쪽 80pt, 씬 저장)
- [x] Play 모드 검증 (점수·콤보 로직) — 실제 키 입력 판정은 사용자 확인 필요
- [x] 롱노트 틱 점수 추가 (2026-11-15, `long_note_plan.md` 요청에 따름)
- [x] 최대 콤보 `MaxCombo` 추가 (2026-11-15, `result_screen_plan.md`): AUTO 3단계 61, 1단계 2, 2단계 22 확인

- 완료: 계획, 구현, 로직 검증
- 진행 중: 없음
- 남은 작업: 없음

### 실시간 정확도(RATE) 확장 (2026-11-30) — 별도 체크리스트
- [x] 계획 확정 (2026-11-30 사용자 승인, 추천안)
- [x] 1단계: `PlayResult.CalcAccuracy` 분리 → 컴파일 확인 (에러 0건)
- [x] 2단계: `ScoreComboState` 집계·`Rate`·`rateText` → 컴파일 확인 (에러 0건)
- [x] 3단계: `IngameScene`에 `RatePanel` 추가·연결 → 사용자 요청으로 위치·크기·색 2차례 변경 (4.1)
- [x] 4단계: 6절 RATE 테스트 (RT-01~14) — kick 회귀는 사용자가 중단
- [x] 5단계: 7절에 결과 기록, 스크린샷 정리
- 완료: 계획, 구현, Claude 검증 / 진행 중: 없음 / 남은 작업: 사용자 확인 (7절)

## 6. 테스트 및 검증 방법
| 테스트 항목 | 기대 결과 | 상태 |
|---|---|---|
| 연속 성공 판정 | 점수 누적 및 콤보 증가 | 통과 (이벤트 주입) |
| 콤보 중단 판정 | 콤보 초기화 | 통과 (실제 Miss) |
| 동일 노트 중복 처리 | 점수 중복 증가 없음 | 통과 (AUTO 3단계 점수 35800 = 계산값, 중복 가산 없음) |
| 새 곡 시작 | 점수와 콤보 초기화 | 통과 (Play 시작 시 0) |
| 롱노트 틱 | 시작 등급 점수의 30% 가산, 콤보 +1 | 통과 (틱 간격 0.15초 기준 Great 틱 9회 → +1890, 콤보 +9. `long_note_plan.md` 7장) |

- [x] Unity 컴파일 오류 확인
- [x] 실제 플레이에서 기능 검증 (키 입력: 사용자 확인, 자동: AUTO TEST 1~3단계 요약 로그 점수 일치)
- [x] 관련 기존 기능 회귀 테스트 (노트 낙하·Miss 정상)

### 실시간 정확도(RATE) 테스트 (2026-11-30 확장)
C = Claude가 Play 모드에서 직접 확인, U = 사용자 확인. "판정 기록"은 Play 중 `OnJudged`·`OnTick`에 기록용 구독을 `ScoreComboState` 뒤에 붙여, 이벤트마다 (등급, 그때의 RATE 글자)를 모아 직접 계산한 값과 비교하는 방식.

| # | 항목 | 조건 / 방법 | 기대 결과 | 담당 | 결과 |
|---|---|---|---|---|---|
| RT-01 | 시작 값 | 곡 시작 직후 | `100.00%` | C | 통과 (시작 직후 `100.00%`) |
| RT-02 | 일반 노트 | AUTO 2 판정 기록 | 판정마다 RATE = 누적 개수로 계산한 값(F2) | C | 통과 (Test Song 1·2 AUTO 2: 판정마다 계산값과 일치, 불일치 0) |
| RT-03 | 전부 Perfect | AUTO 3 | 끝까지 `100.00%` | C | 통과 (Test Song 1·2 AUTO 3: 끝까지 `100.00%`) |
| RT-04 | Great·Good 포함 | AUTO 2 | 예: P1 G1 → `85.00%`, P1 G1 Good1 → `66.67%` 같은 계산값과 일치 | C | 통과 (Great·Good 섞인 AUTO 2 판정 전부 계산값과 일치) |
| RT-05 | Miss | AUTO 1 (Miss 다수) | Miss마다 내려감, 계산값과 일치 | C | 통과 (Test Song 1 AUTO 1: Miss 20회 반영, 최종 `20.00%`) |
| RT-06 | 롱노트 시작·끝 | 롱노트 곡 AUTO 2 | 시작·끝 각각 1회씩 반영 | C | 통과 (롱노트 곡 Test Song 1: 판정 25회(롱노트 시작·끝 포함) 모두 반영) |
| RT-07 | 롱노트 틱 | 같은 실행에서 `OnTick` 전후 RATE 비교 | 틱으로는 변하지 않음 | C | 통과 (틱 20~36회, 틱으로 RATE가 바뀐 경우 0) |
| RT-08 | 동시 판정 | 같은 프레임 여러 판정(동시 노트) 기록 | 판정마다 순서대로 반영, 프레임 끝 값 = 마지막 계산값 | C | 통과 (같은 프레임 다중 판정 1~6회 발생, 프레임 끝 값 불일치 0) |
| RT-09 | 일시정지 | RATE가 100이 아닐 때 일시정지 → 여러 프레임 | 값 그대로 | C | 통과 (65.00%에서 일시정지 → 15프레임 동안 65.00%) |
| RT-10 | 재시작 | 일시정지 메뉴 RESTART / 결과 화면 RETRY | `100.00%`로 초기화 | C | 통과 (RETRY 후·RESTART 후 모두 `100.00%`) |
| RT-11 | 결과 화면 일치 | AUTO 1·2·3 각각 곡 끝의 RATE와 결과 화면 ACCURACY 비교 | 같은 값 (F2 ↔ F1 반올림 차이만) | C | 통과 (46.80%↔46.8%, 20.00%↔20.0%, 100.00%↔100.0%, 66.25%↔66.3%, 52.00%↔52.0%) |
| RT-12 | AUTO TEST | AUTO 1·2·3 | 모두 정상 표시·갱신 | C | 통과 (AUTO 1·2·3 모두 정상 표시·갱신) |
| RT-13 | 회귀 | AUTO 3 기준값 (Test Song 1 35,800/61, Test Song 2 9,800/14, kick 121,600/186), 결과 화면 정확도·랭크(예: AUTO 1 Test Song 1 20.0% D), 기록 저장 | 기존과 같음 | C | 통과 — Test Song 1 35,800/61·AUTO 1 20.0% D, Test Song 2 9,800/14, 기록 값 변화 없음 / kick: 사용자 중단(76판정까지 정상)으로 미완료 |
| RT-14 | 화면 | 1920×1080 스크린샷: ScorePanel 아래 RATE, 겹침·잘림 / 실제 키 입력 플레이 | 겹침 없음, 가독성 | C (스크린샷) / U (실제 플레이·느낌) | C 통과 (변경 후 스크린샷: 콤보와 GREAT 이미지 사이에 흐린 `70.00%`, 겹침 없음) / U 미검증 |

## 7. 검증 결과 및 미해결 사항
- 검증 결과 (2026-11-15):
  - 컴파일 에러 0건.
  - Unity 창 포커스가 없어 Play 모드를 일시정지 후 `EditorApplication.Step()`으로 프레임을 넘기며 확인.
  - 시작 직후: score 0, combo 0, `ComboText` 숨김.
  - `OnJudged`에 Perfect, Perfect, Great, Good을 직접 호출(구독자 1개 확인): score 3000, combo 4, `ScoreText` "3000", `ComboText` "4 COMBO" 표시.
  - 이후 2.0초 노트 실제 Miss: score 3000 유지, combo 0, `ComboText` 숨김.
  - 콘솔 경고 1건("PlayerLoop internal function has been called recursively"): 검증용으로 `EditorApplication.Step()`을 외부에서 반복 호출해 생긴 것으로 판단. 게임 코드와 무관(추정).
- 미해결: 없음 (사용자 직접 플레이로 확인, 2026-11-15)
- 실시간 정확도(RATE) 확장 검증 결과 (2026-11-30, Claude가 Play 모드에서 직접 실행):
  - 컴파일 에러 0건, Play 모드 에러·경고 0건, `ScoreComboState` 참조 누락 0개.
  - 검증 방식: `OnJudged`·`OnTick`에 기록용 구독을 `ScoreComboState` 뒤에 붙여 이벤트마다 RATE 글자를 모으고, 누적 판정 개수로 직접 계산한 값과 비교. 매 프레임 끝 RATE가 그 프레임까지의 마지막 판정 값과 같은지도 비교.
  - 6절 RT-01~13 C 항목 통과 (표 참고). 계산 불일치 0, 프레임 불일치 0, 틱으로 값이 바뀐 경우 0.
  - 사용자 요청으로 표시 위치·모양을 2차례 변경(4.1). 변경 후 Test Song 1 AUTO 2로 다시 확인: 계산·프레임 불일치 0, 곡 종료 RATE 52.00% ↔ 결과 52.0%, AUTO 3 35,800/61·100.00%.
  - kick Easy AUTO 3 회귀는 실행 중 사용자가 Play를 멈춰 결과 화면까지 가지 못함(그때까지 76판정 모두 Perfect, RATE 계속 100.00%, 계산 불일치 0). 사용자 요청(희망·kick 테스트 줄이기)에 따라 다시 돌리지 않음.
  - 기록 값 변화 없음. 테스트 스크린샷 삭제.
  - 사용자 확인 필요: 실제 키보드 플레이에서 RATE 갱신·가독성, 위치·색(흐린 회청색) 느낌
- 변경 이력: 초안 작성 → 2026-11-15 미확정 사항 확정 및 상세 설계 반영 → 구현 및 로직 검증 → 롱노트 틱 점수 추가 → 2026-11-15 씬 이름 변경(SampleScene → IngameScene), 에디터 Play 시작 씬을 SongSelectScene으로 고정 → 2026-11-30 실시간 정확도(RATE) 확장 계획 추가 → 2026-11-30 구현·검증, 사용자 요청으로 RATE 위치(레인 가운데)·라벨 제거·색 변경
