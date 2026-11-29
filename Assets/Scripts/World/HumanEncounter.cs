using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    public enum EncounterTrigger
    {
        EnterZone, // 집 안에 들어가면 (집주인) - 이 오브젝트에 트리거 콜라이더 필요
        Spotted    // 그룹 멤버가 플레이어를 발견하면 (편의점 사람들)
    }

    /// <summary>
    /// 사람 그룹 조우. 플레이어가 선택:
    /// - 싸운다: 그룹 전체 적대
    /// - 협상한다 (선택): 식량 지불 + 주사위(손재주, 총 소지 +1). 성공 = 영구 중립 / 실패 = 식량만 뺏기고 전투
    /// - 물러난다: 주사위(민첩, 총 소지 +1). 성공 = 아이템을 골라 두고 나감 (식량 1개 필수, 식량이 없으면 아무거나 2개)
    ///             실패 = 전투
    /// </summary>
    public class HumanEncounter : MonoBehaviour, ISaveable
    {
        [Header("그룹")]
        [SerializeField] private List<EnemyController> members = new List<EnemyController>();
        [SerializeField] private EncounterTrigger trigger = EncounterTrigger.EnterZone;
        [SerializeField] private string groupName = "집주인";
        [SerializeField, TextArea] private string description = "집주인이 무기를 들고 노려본다.";

        [Header("협상")]
        [SerializeField] private bool allowNegotiation;
        [SerializeField, Min(1)] private int negotiationFoodCost = 1;

        [Header("회피")]
        [Tooltip("회피 성공 시 이동할 위치")]
        [SerializeField] private Transform retreatPoint;
        [Tooltip("식량이 없을 때 두고 나와야 하는 아이템 수")]
        [SerializeField, Range(1, 5)] private int itemsToLeaveWithoutFood = 2;
        [Tooltip("플레이어가 이 거리 이상 멀어지면 조우가 다시 가능")]
        [SerializeField, Min(3f)] private float rearmDistance = 15f;

        private bool armed = true;
        private bool resolved;      // 싸움 또는 협상 성공으로 끝남
        private PlayerContext lastPlayer;

        public bool IsPacified { get; private set; }

        private void Start()
        {
            foreach (var m in members) if (m != null) m.SetEncounter(this);
        }

        private void Update()
        {
            // 물러난 뒤 충분히 멀어지면 다시 조우 가능
            if (armed || resolved || lastPlayer == null) return;
            if ((lastPlayer.transform.position - transform.position).sqrMagnitude > rearmDistance * rearmDistance) armed = true;
        }

        private bool AnyAlive()
        {
            foreach (var m in members) if (m != null && !m.IsDead) return true;
            return false;
        }

        private bool CanOpen => armed && !resolved && AnyAlive();

        private void OnTriggerEnter(Collider other)
        {
            if (trigger != EncounterTrigger.EnterZone || !CanOpen) return;
            var ctx = other.GetComponentInParent<PlayerContext>();
            if (ctx != null) Open(ctx);
        }

        /// <summary>멤버가 중립 상태에서 플레이어를 발견 (Spotted 모드)</summary>
        public void NotifySpotted(EnemyController member, PlayerContext ctx)
        {
            if (trigger != EncounterTrigger.Spotted || !CanOpen || ctx.Stats.IsDead) return;
            Open(ctx);
        }

        /// <summary>플레이어가 멤버를 공격하면 협상 여부와 관계없이 전투</summary>
        public void OnMemberAttacked()
        {
            if (resolved && !IsPacified) return;
            IsPacified = false;
            BecomeHostile();
        }

        private void Open(PlayerContext ctx)
        {
            armed = false;
            lastPlayer = ctx;
            int food = ctx.Inventory.CountCategory(ItemCategory.Food);

            var req = new ChoiceRequest
            {
                title = $"{groupName}와(과) 마주쳤다",
                body = $"{description}\n\n물러나기: 주사위 4 이상이면 회피 (식량 1개를 골라 두고 나감, 식량이 없으면 아이템 {itemsToLeaveWithoutFood}개)\n" +
                       (allowNegotiation ? $"협상: 식량 {negotiationFoodCost}개를 내밀고 주사위. 실패하면 식량만 뺏긴다\n" : "") +
                       $"보유 식량: {food}개"
            };
            req.options.Add(new ChoiceOption("싸운다", BecomeHostile));
            if (allowNegotiation)
                req.options.Add(new ChoiceOption($"협상한다 - 식량 {negotiationFoodCost}개 (손재주 판정)", () => Negotiate(ctx)));
            req.options.Add(new ChoiceOption("물러난다 (민첩 판정)", () => Retreat(ctx)));
            GameEvents.RequestChoice(req);
        }

        private static DiceModifier GunBonus(PlayerContext ctx)
        {
            var w = ctx.Inventory.EquippedWeapon;
            return new DiceModifier("총 소지", w != null && w.IsGun ? 1 : 0);
        }

        private void Negotiate(PlayerContext ctx)
        {
            var inv = ctx.Inventory;
            if (inv.CountCategory(ItemCategory.Food) < negotiationFoodCost)
            {
                GameEvents.Message("내밀 식량이 없다");
                Open(ctx); // 다른 선택지로 다시
                return;
            }

            inv.RemoveCategory(ItemCategory.Food, negotiationFoodCost);
            var r = DiceSystem.Roll($"{groupName} 협상 판정", ctx.Progression.Mod(StatType.Dexterity), GunBonus(ctx));
            if (r.success)
            {
                resolved = true;
                IsPacified = true;
                GameEvents.Message($"협상 성공. {groupName}은(는) 더 이상 당신을 건드리지 않는다");
                return;
            }

            GameEvents.Message("식량만 빼앗기고 협상이 결렬됐다!");
            BecomeHostile();
        }

        private void Retreat(PlayerContext ctx)
        {
            var r = DiceSystem.Roll($"{groupName} 회피 판정", ctx.Progression.Mod(StatType.Agility), GunBonus(ctx));
            if (!r.success)
            {
                GameEvents.Message("회피 실패! 덤벼든다");
                BecomeHostile();
                return;
            }

            var inv = ctx.Inventory;
            if (inv.Stacks.Count == 0)
            {
                GameEvents.Message("회피 성공. 가진 게 없어 그냥 나왔다");
                Escape(ctx);
                return;
            }

            if (inv.CountCategory(ItemCategory.Food) > 0) ChooseItem(ctx, true, 1);
            else ChooseItem(ctx, false, itemsToLeaveWithoutFood);
        }

        // 두고 나올 아이템을 플레이어가 고른다 (foodOnly 면 식량 중에서)
        private void ChooseItem(PlayerContext ctx, bool foodOnly, int remaining)
        {
            var inv = ctx.Inventory;
            if (remaining <= 0 || inv.Stacks.Count == 0)
            {
                Escape(ctx);
                return;
            }

            var req = new ChoiceRequest
            {
                title = foodOnly ? "두고 나올 식량 선택" : $"두고 나올 아이템 선택 (남은 {remaining}개)",
                body = foodOnly ? "식량 1개를 내려놓고 물러난다" : "식량이 없어 다른 물건을 내놓아야 한다"
            };

            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var stack = inv.Stacks[i];
                if (foodOnly && stack.item.Category != ItemCategory.Food) continue;
                var item = stack.item;
                req.options.Add(new ChoiceOption($"{item.DisplayName} (보유 {stack.count})", () =>
                {
                    inv.DropItemAt(item, 1, DropPosition());
                    GameEvents.Message($"{item.DisplayName}을(를) 두고 나왔다");
                    ChooseItem(ctx, false, foodOnly ? 0 : remaining - 1);
                }));
            }

            if (req.options.Count == 0) Escape(ctx);
            else GameEvents.RequestChoice(req);
        }

        private Vector3 DropPosition()
        {
            foreach (var m in members)
                if (m != null && !m.IsDead) return m.transform.position + m.transform.forward;
            return transform.position;
        }

        private void Escape(PlayerContext ctx)
        {
            GameEvents.Message("무사히 물러났다");
            if (retreatPoint != null) ctx.Motor.Teleport(retreatPoint.position, retreatPoint.rotation);
        }

        private void BecomeHostile()
        {
            resolved = true;
            foreach (var m in members)
                if (m != null && !m.IsDead) m.SetHostileToPlayer(true);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, rearmDistance);
            if (TryGetComponent<BoxCollider>(out var box))
            {
                Gizmos.color = new Color(1f, 0.6f, 0f, 0.2f);
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.matrix = Matrix4x4.identity;
            }
            if (retreatPoint != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(transform.position, retreatPoint.position);
            }
        }

        #region 저장

        [System.Serializable]
        private class State { public bool armed, resolved, pacified; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { armed = armed, resolved = resolved, pacified = IsPacified });

        public void RestoreState(string json)
        {
            var s = JsonUtility.FromJson<State>(json);
            armed = s.armed;
            resolved = s.resolved;
            IsPacified = s.pacified;
        }

        #endregion
    }
}
