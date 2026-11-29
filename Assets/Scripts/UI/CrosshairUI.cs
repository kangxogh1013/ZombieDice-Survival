using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// 조준점. 총을 들면 탄 퍼짐에 맞춰 4개의 선이 벌어지고, 근접무기는 점만 표시.
    /// 적을 맞히면 히트마커 (머리 = 빨강). UI 가 열려 있으면 숨긴다.
    /// </summary>
    public class CrosshairUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private CanvasGroup group;
        [SerializeField] private RectTransform[] lines = new RectTransform[4]; // 위, 아래, 왼쪽, 오른쪽
        [SerializeField] private Image hitMarker;
        [SerializeField, Min(1f)] private float pixelsPerDegree = 9f;
        [SerializeField, Min(0f)] private float minGap = 6f;

        private float gap;
        private float hitTimer;

        private void OnEnable() => Fx.HitConfirmed += HandleHit;
        private void OnDisable() => Fx.HitConfirmed -= HandleHit;

        private void HandleHit(bool head)
        {
            hitTimer = 0.25f;
            if (hitMarker != null) hitMarker.color = head ? new Color(1f, 0.2f, 0.15f) : Color.white;
        }

        private void Update()
        {
            if (player == null) return;
            float dt = Time.unscaledDeltaTime;
            bool visible = player.CanAct;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, dt * 8f);

            var w = player.Inventory.EquippedWeapon;
            bool gun = w != null && w.IsGun;
            float target = minGap;
            if (gun)
            {
                float spread = w.SpreadAngle * player.Stats.AimSpreadMultiplier * player.Conditions.SpreadMultiplier;
                if (player.Motor.IsMoving) spread *= 1.5f;
                target += spread * pixelsPerDegree;
            }
            gap = Mathf.Lerp(gap, target, 1f - Mathf.Exp(-12f * dt));

            for (int i = 0; i < lines.Length; i++)
            {
                var l = lines[i];
                if (l == null) continue;
                if (l.gameObject.activeSelf != gun) l.gameObject.SetActive(gun);
                Vector2 dir = i == 0 ? Vector2.up : i == 1 ? Vector2.down : i == 2 ? Vector2.left : Vector2.right;
                l.anchoredPosition = dir * (gap + 8f);
            }

            if (hitMarker != null)
            {
                hitTimer = Mathf.Max(0f, hitTimer - dt);
                var c = hitMarker.color;
                c.a = hitTimer / 0.25f;
                hitMarker.color = c;
                hitMarker.rectTransform.localScale = Vector3.one * (1f + (0.25f - hitTimer) * 1.5f);
            }
        }
    }
}
