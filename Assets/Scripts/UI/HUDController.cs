using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 상시 HUD. 수치는 refreshInterval 마다 갱신하고 TMP SetText(StringBuilder) 로 GC 를 줄인다.
    /// 게임 텍스트에는 특수문자/이모지 대신 단순 기호만 사용.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameSession session;

        [Header("텍스트")]
        [SerializeField] private TMP_Text statsText;      // 좌하단: 체력/스태미나/무게
        [SerializeField] private TMP_Text statusText;     // 좌상단: 상태이상/부상
        [SerializeField] private TMP_Text timeText;       // 상단 중앙: 시간/위협 단계
        [SerializeField] private TMP_Text objectiveText;  // 좌상단 위
        [SerializeField] private TMP_Text weaponText;     // 우하단: 무기/탄약
        [SerializeField] private TMP_Text promptText;     // 중앙 아래: 상호작용 안내
        [SerializeField] private TMP_Text messageText;    // 우상단: 메시지 로그
        [SerializeField] private TMP_Text subtitleText;   // 하단 중앙: 자막

        [Header("표시 방식")]
        [Tooltip("HUDBars 를 쓰면 끈다 (체력/스태미나/배고픔/경험치 글자 생략)")]
        [SerializeField] private bool showBarsAsText = true;

        [Header("시야 연출")]
        [SerializeField] private Image vignette;
        [SerializeField, Range(0f, 1f)] private float fearVignetteAlpha = 0.75f;
        [SerializeField, Range(0f, 1f)] private float lowHealthVignetteAlpha = 0.45f;

        [Header("갱신")]
        [SerializeField, Range(0.05f, 1f)] private float refreshInterval = 0.2f;
        [SerializeField, Range(1, 10)] private int maxMessages = 6;
        [SerializeField, Min(1f)] private float messageLifetime = 6f;

        private struct MessageEntry
        {
            public string text;
            public float expireTime;
        }

        private readonly List<MessageEntry> messages = new List<MessageEntry>();
        private readonly StringBuilder sb = new StringBuilder(256);
        private float nextRefresh;
        private bool messagesDirty;

        private void Awake()
        {
            if (vignette != null && vignette.sprite == null) vignette.sprite = CreateVignetteSprite(256);
        }

        private void OnEnable()
        {
            GameEvents.MessagePosted += HandleMessage;
            GameEvents.InteractPromptChanged += HandlePrompt;
            GameEvents.SubtitleChanged += HandleSubtitle;
            GameEvents.ObjectiveChanged += HandleObjective;
        }

        private void OnDisable()
        {
            GameEvents.MessagePosted -= HandleMessage;
            GameEvents.InteractPromptChanged -= HandlePrompt;
            GameEvents.SubtitleChanged -= HandleSubtitle;
            GameEvents.ObjectiveChanged -= HandleObjective;
        }

        private void Start()
        {
            HandlePrompt(null);
            HandleSubtitle(null);
        }

        private void Update()
        {
            UpdateVignette();

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + refreshInterval;

            if (player != null)
            {
                RefreshStats();
                RefreshStatus();
                RefreshWeapon();
            }
            RefreshTime();
            ExpireMessages();
        }

        #region 갱신

        private void RefreshStats()
        {
            if (statsText == null) return;
            var s = player.Stats;
            var inv = player.Inventory;

            sb.Clear();
            if (showBarsAsText)
            {
                sb.Append("체력 ").Append(Mathf.CeilToInt(s.Health)).Append(" / ").Append(Mathf.CeilToInt(s.MaxHealth)).Append('\n');
                sb.Append("스태미나 ").Append(Mathf.FloorToInt(s.Stamina)).Append('\n');
                sb.Append("배고픔 ").Append(Mathf.FloorToInt(s.Hunger)).Append('\n');
            }
            sb.Append("무게 ").Append(inv.CurrentWeight.ToString("0.0")).Append(" / ").Append(inv.MaxWeight.ToString("0")).Append(" kg");
            if (inv.IsOverloaded) sb.Append("  <color=#FF9A3C>(과적: 느려짐)</color>");
            sb.Append('\n');
            sb.Append("가방 ").Append(inv.CurrentVolume.ToString("0.#")).Append(" / ").Append(inv.Capacity.ToString("0")).Append('\n');

            // 레벨 / 스탯
            var pr = player.Progression;
            if (showBarsAsText)
            {
                sb.Append("Lv.").Append(pr.Level).Append("  경험치 ").Append(pr.Xp).Append(" / ").Append(pr.XpToNext);
                if (pr.UnspentPoints > 0) sb.Append("  <color=#FFD966>포인트 ").Append(pr.UnspentPoints).Append(" [P]</color>");
                sb.Append('\n');
            }
            sb.Append("<size=80%>힘 ").Append(pr.Get(StatType.Strength))
              .Append("  지구 ").Append(pr.Get(StatType.Endurance))
              .Append("  민첩 ").Append(pr.Get(StatType.Agility))
              .Append("  정신 ").Append(pr.Get(StatType.Willpower))
              .Append("  손재주 ").Append(pr.Get(StatType.Dexterity)).Append("</size>");
            statsText.SetText(sb);
        }

        private void RefreshStatus()
        {
            if (statusText == null) return;
            var s = player.Stats;
            var c = player.Conditions;

            sb.Clear();
            if (player.Motor.IsCrouching) sb.Append("- 웅크림 (발소리 없음, 눈에 덜 띔)\n");
            if (c.IsFeared) sb.Append("<color=#FF5050>- 공포 (시야 좁아짐, 반응 느림)</color>\n");
            if (c.HasMuscleAche) sb.Append("<color=#FFB050>- 근육통 (조준 흔들림)</color>\n");
            if (c.NeedsRest) sb.Append("<color=#FFB050>- 휴식 필요: 멈춰서 쉬기 ").Append(Mathf.FloorToInt(c.RestProgress * 100f)).Append("%</color>\n");
            else if (c.FatigueLevel > 0) sb.Append("- 보행 피로 ").Append(c.FatigueLevel).Append('\n');
            if (s.IsInfected) sb.Append("<color=#7CFF5A>- 감염 진행 ").Append(Mathf.CeilToInt(s.InfectionRemaining)).Append("초</color>\n");

            AppendParts("부상", false);
            AppendParts("절단", true);

            statusText.SetText(sb);
        }

        // 부상 또는 절단된 부위 나열
        private void AppendParts(string label, bool amputated)
        {
            var s = player.Stats;
            bool any = false;
            for (int i = 0; i < s.PartCount; i++)
            {
                var p = s.GetPart((BodyPart)i);
                bool match = amputated ? p.amputated : (p.injured && !p.amputated);
                if (!match) continue;
                sb.Append(any ? ", " : $"- {label}: ");
                sb.Append(BodyPartUtil.Korean(p.part));
                any = true;
            }
            if (any) sb.Append('\n');
        }

        private void RefreshWeapon()
        {
            if (weaponText == null) return;
            var inv = player.Inventory;
            var w = inv.EquippedWeapon;

            sb.Clear();
            if (w == null) sb.Append("맨손");
            else
            {
                sb.Append(w.DisplayName);
                if (w.IsGun)
                {
                    sb.Append("\n탄약 ").Append(inv.GetLoadedAmmo(w)).Append(" / ").Append(inv.GetReserveAmmo(w.UsesAmmo));
                    if (player.Combat.IsReloading) sb.Append("  재장전 중");
                }
                else if (w.WeaponType == WeaponType.Throwable)
                    sb.Append(" x").Append(inv.Count(w));
            }
            sb.Append("\n<size=70%>[1-4] 무기  [R] 재장전  [C] 웅크리기  [F] 손전등\n[M] 지도  [J] 수첩  [B] 제작  [P] 스탯  [Esc] 메뉴</size>");
            weaponText.SetText(sb);
        }

        private void RefreshTime()
        {
            if (timeText == null || session == null) return;
            sb.Clear();
            var clock = session.Clock;
            if (clock != null) sb.Append(clock.TimeText).Append(clock.IsNight ? " (밤)" : " (낮)").Append("   ");
            int total = Mathf.FloorToInt(session.ElapsedTime);
            sb.Append("생존 ").Append((total / 60).ToString("00")).Append(':').Append((total % 60).ToString("00"));
            sb.Append("   위협 ").Append(session.ThreatLevel);
            timeText.SetText(sb);
        }

        private void UpdateVignette()
        {
            if (vignette == null || player == null) return;

            float target = 0f;
            if (player.Conditions.IsFeared) target = fearVignetteAlpha;
            float hpRatio = player.Stats.Health / player.Stats.MaxHealth;
            if (hpRatio < 0.3f) target = Mathf.Max(target, lowHealthVignetteAlpha);
            if (player.Stats.IsHeadInjured) target = Mathf.Max(target, 0.35f);

            var col = vignette.color;
            col.a = Mathf.MoveTowards(col.a, target, Time.unscaledDeltaTime);
            vignette.color = col;
        }

        #endregion

        #region 이벤트

        private void HandleMessage(string text)
        {
            messages.Add(new MessageEntry { text = text, expireTime = Time.unscaledTime + messageLifetime });
            while (messages.Count > maxMessages) messages.RemoveAt(0);
            messagesDirty = true;
            RedrawMessages();
        }

        private void ExpireMessages()
        {
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime >= messages[i].expireTime)
                {
                    messages.RemoveAt(i);
                    messagesDirty = true;
                }
            }
            if (messagesDirty) RedrawMessages();
        }

        private void RedrawMessages()
        {
            messagesDirty = false;
            if (messageText == null) return;
            sb.Clear();
            for (int i = 0; i < messages.Count; i++) sb.Append(messages[i].text).Append('\n');
            messageText.SetText(sb);
        }

        private void HandlePrompt(string prompt)
        {
            if (promptText == null) return;
            promptText.text = prompt ?? string.Empty;
        }

        private void HandleSubtitle(string text)
        {
            if (subtitleText == null) return;
            subtitleText.text = text ?? string.Empty;
        }

        private void HandleObjective(string text)
        {
            if (objectiveText == null) return;
            objectiveText.text = text ?? string.Empty;
        }

        #endregion

        // 가장자리가 어두운 원형 그라데이션 텍스처 (공포 시 시야 좁아짐 연출)
        private static Sprite CreateVignetteSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.1f, d));
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
