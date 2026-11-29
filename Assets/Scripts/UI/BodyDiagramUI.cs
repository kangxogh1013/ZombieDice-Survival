using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 신체 부위 도식. 부위마다 색으로 상태 표시:
    /// 정상 초록 -> 피해 누적 노랑 -> 부상 빨강 / 절단 회색 / 물림 초록빛 깜빡임 + 표시
    /// </summary>
    public class BodyDiagramUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [Tooltip("BodyPart 순서: 머리, 몸통, 왼팔, 오른팔, 왼다리, 오른다리")]
        [SerializeField] private Image[] parts = new Image[6];
        [SerializeField] private Image[] biteMarks = new Image[6];

        [SerializeField] private Color healthy = new Color(0.35f, 0.8f, 0.4f, 0.85f);
        [SerializeField] private Color damaged = new Color(0.95f, 0.8f, 0.25f, 0.9f);
        [SerializeField] private Color injured = new Color(0.95f, 0.2f, 0.15f, 0.95f);
        [SerializeField] private Color amputated = new Color(0.2f, 0.2f, 0.2f, 0.35f);
        [SerializeField] private Color infected = new Color(0.55f, 1f, 0.2f, 1f);

        private void Update()
        {
            if (player == null) return;
            var s = player.Stats;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);

            for (int i = 0; i < parts.Length && i < s.PartCount; i++)
            {
                var st = s.GetPart((BodyPart)i);
                var img = parts[i];
                if (img == null) continue;

                Color c;
                if (st.amputated) c = amputated;
                else if (st.injured) c = injured;
                else c = Color.Lerp(healthy, damaged, Mathf.Clamp01(st.damage / Mathf.Max(1f, st.injuryThreshold)));
                if (st.bitten && !st.amputated) c = Color.Lerp(c, infected, pulse * 0.7f);
                img.color = c;

                if (i < biteMarks.Length && biteMarks[i] != null)
                {
                    bool show = st.bitten && !st.amputated;
                    if (biteMarks[i].enabled != show) biteMarks[i].enabled = show;
                }
            }
        }
    }
}
