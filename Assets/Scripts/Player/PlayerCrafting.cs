using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// [B] 제작 메뉴. 손재주 보정 주사위 판정.
    /// 실패해도 재료는 잃지 않지만 failCooldown 동안 다시 시도할 수 없다.
    /// </summary>
    public class PlayerCrafting : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private PlayerContext ctx;

        [Header("레시피")]
        [SerializeField] private List<CraftRecipe> recipes = new List<CraftRecipe>();

        [Header("판정")]
        [SerializeField, Min(0f)] private float failCooldown = 10f;

        private readonly StringBuilder sb = new StringBuilder(128);
        private PlayerInputHandler input;
        private float nextCraftTime;

        private void Awake()
        {
            if (ctx == null) ctx = GetComponent<PlayerContext>();
            input = ctx.Input;
        }

        private void OnEnable() => input.CraftPressed += OpenMenu;
        private void OnDisable() => input.CraftPressed -= OpenMenu;

        public void OpenMenu()
        {
            if (!ctx.CanAct) return;

            var inv = ctx.Inventory;
            var req = new ChoiceRequest
            {
                title = "제작",
                body = $"손재주 판정 4 이상 성공. 실패하면 재료는 그대로, {failCooldown:0}초 뒤 재시도",
                allowCancel = true
            };

            foreach (var recipe in recipes)
            {
                if (recipe == null) continue;
                var r = recipe; // 클로저 캡처용
                string state = r.CanCraft(inv) ? "" : "  (재료 부족)";
                req.options.Add(new ChoiceOption($"{r.DisplayName} = {Describe(r)}{state}", () => TryCraft(r)));
            }

            if (req.options.Count == 0) GameEvents.Message("아는 제작법이 없다");
            else GameEvents.RequestChoice(req);
        }

        private string Describe(CraftRecipe r)
        {
            sb.Clear();
            foreach (var s in r.Inputs)
            {
                if (s.item == null) continue;
                if (sb.Length > 0) sb.Append(" + ");
                sb.Append(s.item.DisplayName);
                if (s.count > 1) sb.Append(" x").Append(s.count);
            }
            foreach (var t in r.Tools)
                if (t != null) sb.Append(" (도구: ").Append(t.DisplayName).Append(')');
            return sb.ToString();
        }

        private void TryCraft(CraftRecipe r)
        {
            var inv = ctx.Inventory;

            if (Time.time < nextCraftTime)
            {
                GameEvents.Message($"손이 떨린다. {Mathf.CeilToInt(nextCraftTime - Time.time)}초 뒤 다시 시도");
                return;
            }
            if (!r.CanCraft(inv))
            {
                GameEvents.Message($"재료가 부족하다: {Describe(r)}");
                return;
            }

            var roll = DiceSystem.Roll($"제작 판정 - {r.DisplayName}", ctx.Progression.Mod(StatType.Dexterity));
            if (!roll.success)
            {
                nextCraftTime = Time.time + failCooldown;
                GameEvents.Message("제작 실패. 재료는 무사하다");
                return;
            }

            foreach (var s in r.Inputs)
                if (s.item != null) inv.Remove(s.item, s.count);

            int added = inv.TryAdd(r.Output, r.OutputCount);
            if (added < r.OutputCount)
            {
                inv.SpawnPickup(r.Output, r.OutputCount - added, transform.position + transform.forward);
                GameEvents.Message("가방이 가득 차서 발밑에 내려놓았다");
            }

            GameEvents.Message($"{r.Output.DisplayName} 제작 완료");
            ctx.Progression.AddXp(ctx.Progression.CraftXp, "제작");
        }
    }
}
