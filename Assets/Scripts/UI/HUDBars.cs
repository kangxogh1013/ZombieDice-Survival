using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 체력 / 스태미나 / 배고픔 / 경험치 막대. 줄어들 때 흰 잔상이 천천히 따라오고, 체력이 낮으면 깜빡인다.
    /// Image Type = Filled (Horizontal) 인 fill 이미지를 사용한다.
    /// </summary>
    public class HUDBars : MonoBehaviour
    {
        [System.Serializable]
        public class Bar
        {
            public Image fill;
            public Image trail;
            public TMP_Text label;
            [HideInInspector] public float shown = 1f;
            [HideInInspector] public float trailValue = 1f;
        }

        [SerializeField] private PlayerContext player;
        [SerializeField] private Bar health = new Bar();
        [SerializeField] private Bar stamina = new Bar();
        [SerializeField] private Bar hunger = new Bar();
        [SerializeField] private Bar xp = new Bar();

        [Header("색")]
        [SerializeField] private Color healthColor = new Color(0.85f, 0.18f, 0.15f);
        [SerializeField] private Color healthLowColor = new Color(1f, 0.05f, 0.05f);
        [SerializeField] private Color staminaColor = new Color(0.95f, 0.8f, 0.25f);
        [SerializeField] private Color hungerColor = new Color(0.9f, 0.55f, 0.2f);
        [SerializeField] private Color xpColor = new Color(0.45f, 0.75f, 1f);
        [SerializeField, Range(0.05f, 0.5f)] private float labelRefresh = 0.2f;

        private float nextLabel;

        private void Update()
        {
            if (player == null) return;
            var s = player.Stats;
            var pr = player.Progression;
            float dt = Time.unscaledDeltaTime;

            float hp = s.Health / s.MaxHealth;
            Drive(health, hp, dt);
            Drive(stamina, s.Stamina / Mathf.Max(1f, s.MaxStamina), dt);
            Drive(hunger, s.Hunger / 100f, dt);
            Drive(xp, (float)pr.Xp / Mathf.Max(1, pr.XpToNext), dt);

            if (health.fill != null)
            {
                bool low = hp < 0.3f;
                float pulse = low ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
                health.fill.color = Color.Lerp(healthColor, healthLowColor, pulse);
            }
            if (stamina.fill != null) stamina.fill.color = staminaColor;
            if (hunger.fill != null) hunger.fill.color = s.Hunger < 30f ? Color.Lerp(hungerColor, Color.red, 0.5f) : hungerColor;
            if (xp.fill != null) xp.fill.color = xpColor;

            if (Time.unscaledTime < nextLabel) return;
            nextLabel = Time.unscaledTime + labelRefresh;
            SetLabel(health, $"{Mathf.CeilToInt(s.Health)}");
            SetLabel(stamina, $"{Mathf.FloorToInt(s.Stamina)}");
            SetLabel(hunger, $"{Mathf.FloorToInt(s.Hunger)}");
            SetLabel(xp, pr.UnspentPoints > 0 ? $"Lv.{pr.Level}  +{pr.UnspentPoints} [P]" : $"Lv.{pr.Level}");
        }

        private static void Drive(Bar b, float value, float dt)
        {
            value = Mathf.Clamp01(value);
            b.shown = Mathf.MoveTowards(b.shown, value, dt * 2.5f);
            // 잔상: 줄어들 땐 늦게, 늘어날 땐 즉시
            b.trailValue = value > b.trailValue ? value : Mathf.MoveTowards(b.trailValue, value, dt * 0.6f);
            if (b.fill != null) b.fill.fillAmount = b.shown;
            if (b.trail != null) b.trail.fillAmount = b.trailValue;
        }

        private static void SetLabel(Bar b, string text)
        {
            if (b.label != null) b.label.text = text;
        }
    }
}
