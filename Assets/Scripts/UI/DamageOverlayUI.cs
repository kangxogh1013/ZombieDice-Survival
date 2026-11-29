using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 피격 시 화면 가장자리 붉은 피 번짐, 체력이 낮으면 맥박처럼 깜빡임, 감염 시 초록빛,
    /// 사망 / 감염 엔딩 시 화면이 어두워지는 연출.
    /// </summary>
    public class DamageOverlayUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private Image damage;
        [SerializeField] private Image infection;
        [SerializeField] private Image fade;
        [SerializeField] private TMP_Text deathText;
        [SerializeField, Range(0f, 1f)] private float lowHealthAlpha = 0.45f;

        private float flash;
        private float fadeAlpha;
        private bool ended;

        private void Awake()
        {
            SetAlpha(damage, 0f);
            SetAlpha(infection, 0f);
            SetAlpha(fade, 0f);
            if (deathText != null) deathText.alpha = 0f;
        }

        private void OnEnable()
        {
            Fx.PlayerHurt += HandleHurt;
            GameEvents.GameEnded += HandleEnded;
        }

        private void OnDisable()
        {
            Fx.PlayerHurt -= HandleHurt;
            GameEvents.GameEnded -= HandleEnded;
        }

        private void HandleHurt(float severity) => flash = Mathf.Max(flash, Mathf.Lerp(0.45f, 1f, severity));

        private void HandleEnded(GameResult r)
        {
            ended = true;
            if (deathText != null)
            {
                deathText.text = r.reason == GameEndReason.Escaped ? "탈출" : r.reason == GameEndReason.Infected ? "감염" : "사망";
                deathText.color = r.reason == GameEndReason.Escaped ? new Color(0.6f, 1f, 0.6f) : new Color(0.8f, 0.1f, 0.1f);
            }
        }

        private void Update()
        {
            if (player == null) return;
            float dt = Time.unscaledDeltaTime;
            var s = player.Stats;

            flash = Mathf.MoveTowards(flash, 0f, dt * 1.2f);
            float hp = s.Health / s.MaxHealth;
            float low = hp < 0.35f ? lowHealthAlpha * (0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 5f)) * (1f - hp / 0.35f) : 0f;
            SetAlpha(damage, Mathf.Max(flash, low));

            float inf = s.IsInfected ? 0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 1.5f) : 0f;
            SetAlpha(infection, inf);

            // 끝나면 화면이 어두워지고 글자가 떠오름 (결과창이 그 위에 뜬다)
            if (ended || s.IsDead)
            {
                fadeAlpha = Mathf.MoveTowards(fadeAlpha, 0.85f, dt * 0.6f);
                if (deathText != null) deathText.alpha = Mathf.Clamp01(fadeAlpha * 1.5f) * (1f - Mathf.Clamp01((fadeAlpha - 0.6f) * 4f));
            }
            SetAlpha(fade, fadeAlpha);
        }

        private static void SetAlpha(Image img, float a)
        {
            if (img == null) return;
            var c = img.color;
            if (Mathf.Approximately(c.a, a)) return;
            c.a = a;
            img.color = c;
        }
    }
}
