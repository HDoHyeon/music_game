using UnityEngine;
using UnityEngine.UI;

// HP 게이지: 판정 결과로 HP를 회복·감소시키고 레인 왼쪽 세로 게이지에 표시한다. HP가 0이 되는 순간 1번 OnFailed를 알린다.
// - 판정(OnJudged)만 사용한다. 롱노트는 시작·끝이 각각 판정이고, 틱(OnTick)으로는 HP가 바뀌지 않는다.
// - 일시정지 중에는 판정이 없어 HP가 그대로이고, 재시작·다른 곡은 씬을 다시 불러와 100부터 시작한다.
// - 점수·콤보·정확도 계산과는 독립적이다 (ScoreComboState와 같은 "계산 + 표시" 방식).
public class HpGauge : MonoBehaviour
{
    public const float MaxHp = 100f;

    [SerializeField] private GameplayManager gameplay;
    [SerializeField] private Image fill;        // Image Type Filled, Vertical, 아래에서 위로
    [SerializeField] private Text percentText;  // "100%"

    [Header("판정별 HP 변화 (%)")]
    [SerializeField] private float perfectGain = 1f;
    [SerializeField] private float greatGain = 0.5f;
    [SerializeField] private float goodGain = 0f;
    [SerializeField] private float missLoss = 6f;

    [Header("표시")]
    [SerializeField] private float dangerThreshold = 30f;                       // 이 값 이하면 위험 상태
    [SerializeField] private Color normalColor = new Color(0.2f, 0.9f, 0.9f);   // #33E6E6
    [SerializeField] private Color dangerColor = new Color(1f, 0.3f, 0.42f);    // #FF4D6A
    [SerializeField] private float smoothTime = 0.05f;                          // 게이지가 목표값으로 따라가는 속도 (약 0.15초에 거의 도달)

    private float displayedHp = MaxHp; // 화면에 보이는 값 (부드럽게 따라감)

    public float Hp { get; private set; } = MaxHp;
    public bool IsFailed { get; private set; }
    public bool IsDanger => Hp <= dangerThreshold;

    // HP가 0이 된 순간 1번 호출된다 (ResultTransition이 실패 처리)
    public event System.Action OnFailed;

    private void OnEnable()
    {
        if (gameplay != null) gameplay.OnJudged += HandleJudged;
    }

    private void OnDisable()
    {
        if (gameplay != null) gameplay.OnJudged -= HandleJudged;
    }

    private void Start()
    {
        Hp = MaxHp;
        displayedHp = MaxHp;
        IsFailed = false;
        Refresh(true);
    }

    // 판정 1회마다 HP를 바꾸고 0~100으로 자른다. 0이 되면 실패를 1번 알린다.
    private void HandleJudged(Judgement judgement, int lane)
    {
        if (IsFailed) return; // 실패 후에는 변화 없음 (판정 자체도 GameplayManager.StopPlay로 멈춤)
        Hp = Mathf.Clamp(Hp + Delta(judgement), 0f, MaxHp);
        if (Hp <= 0f)
        {
            IsFailed = true;
            OnFailed?.Invoke();
        }
        Refresh(false);
    }

    private float Delta(Judgement judgement)
    {
        switch (judgement)
        {
            case Judgement.Perfect: return perfectGain;
            case Judgement.Great: return greatGain;
            case Judgement.Good: return goodGain;
            default: return -missLoss;
        }
    }

    // 게이지 채움은 목표값을 부드럽게 따라간다 (표시만, HP 값은 즉시 바뀜)
    private void LateUpdate()
    {
        if (Mathf.Approximately(displayedHp, Hp)) return;
        displayedHp = Mathf.Lerp(displayedHp, Hp, 1f - Mathf.Exp(-Time.unscaledDeltaTime / smoothTime));
        if (Mathf.Abs(displayedHp - Hp) < 0.05f) displayedHp = Hp;
        Refresh(false);
    }

    // 퍼센트 글자는 실제 HP(0보다 크면 최소 1%), 색은 위험 상태에 따라 바꾼다.
    private void Refresh(bool snap)
    {
        if (snap) displayedHp = Hp;
        Color color = IsDanger ? dangerColor : normalColor;
        if (fill != null)
        {
            fill.fillAmount = displayedHp / MaxHp;
            fill.color = color;
        }
        if (percentText != null)
        {
            percentText.text = Mathf.CeilToInt(Hp) + "%";
            Color c = color;
            c.a = percentText.color.a;
            percentText.color = c;
        }
    }
}
