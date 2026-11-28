using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 총포상 주인. 식량으로 무기/탄약 교환.
    /// 종말 물가: 위협 단계마다 가격 +1 (기본 가격의 최대 2배). 고급 총은 재고 제한.
    /// </summary>
    public class GunShopTrader : MonoBehaviour, IInteractable
    {
        [Serializable]
        public class Offer
        {
            public ItemData item;
            [Min(1)] public int count = 1;
            [Tooltip("기본 가격 (식량 개수)")]
            [Min(0)] public int foodCost = 1;
            [Tooltip("-1 = 무제한")]
            public int stock = -1;
        }

        [SerializeField] private string traderName = "총포상 주인";
        [SerializeField] private GameSession session;
        [SerializeField] private List<Offer> offers = new List<Offer>();

        [Header("종말 물가")]
        [SerializeField] private bool inflation = true;
        [SerializeField, Range(0, 5)] private int extraCostPerThreat = 1;
        [SerializeField, Range(1f, 5f)] private float maxPriceMultiplier = 2f;

        public string GetPrompt(PlayerContext ctx) => $"[E] {traderName}와 거래 (식량으로 교환)";

        public void Interact(PlayerContext ctx) => OpenMenu(ctx);

        private int Price(Offer o)
        {
            if (!inflation || session == null) return o.foodCost;
            int raised = o.foodCost + session.ThreatLevel * extraCostPerThreat;
            int cap = Mathf.CeilToInt(o.foodCost * maxPriceMultiplier);
            return Mathf.Min(raised, Mathf.Max(cap, o.foodCost));
        }

        private void OpenMenu(PlayerContext ctx)
        {
            int food = ctx.Inventory.CountCategory(ItemCategory.Food);
            int threat = session != null ? session.ThreatLevel : 0;
            var req = new ChoiceRequest
            {
                title = traderName,
                body = $"\"식량 있으면 거래하지. 요즘 물가가 하루가 다르게 올라.\"\n" +
                       $"보유 식량: {food}개   가방 {ctx.Inventory.CurrentVolume:0.#}/{ctx.Inventory.Capacity:0}" +
                       (threat > 0 ? $"   (종말 물가 +{threat * extraCostPerThreat})" : ""),
                allowCancel = true
            };

            foreach (var offer in offers)
            {
                if (offer.item == null) continue;
                var o = offer; // 클로저 캡처용
                string stockText = o.stock < 0 ? "" : o.stock == 0 ? " (품절)" : $" (재고 {o.stock})";
                req.options.Add(new ChoiceOption(
                    $"{o.item.DisplayName} x{o.count} - 식량 {Price(o)}개{stockText}",
                    () => { Buy(ctx, o); OpenMenu(ctx); })); // 구매 후 메뉴 다시 열기
            }

            GameEvents.RequestChoice(req);
        }

        private void Buy(PlayerContext ctx, Offer offer)
        {
            var inv = ctx.Inventory;
            int price = Price(offer);

            if (offer.stock == 0) { GameEvents.Message("품절이다"); return; }
            if (inv.CountCategory(ItemCategory.Food) < price) { GameEvents.Message("식량이 부족하다"); return; }
            if (!inv.CanFit(offer.item, offer.count)) { GameEvents.Message("가방 공간이 부족하다"); return; }

            inv.RemoveCategory(ItemCategory.Food, price);
            inv.TryAdd(offer.item, offer.count);
            if (offer.stock > 0) offer.stock--;
            GameEvents.Message($"{offer.item.DisplayName} x{offer.count} 구매 (식량 {price}개)");
        }
    }
}
