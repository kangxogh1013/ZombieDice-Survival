using System.Collections;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 연구소 작업대. 수첩 + 재료 3종이 있으면 [E] 로 제조 시작 (한 번만).
    /// 제조 중엔 기계 소음이 나고 근처(maxDistance)에 있어야 진행된다. 완료 시 백신 아이템 지급.
    /// </summary>
    public class VaccineWorkbench : MonoBehaviour, IInteractable
    {
        [SerializeField] private VaccineQuest quest;
        [SerializeField, Min(1f)] private float craftDuration = 8f;
        [Tooltip("이 거리를 벗어나면 제조 진행이 멈춘다")]
        [SerializeField, Min(1f)] private float maxDistance = 4f;
        [SerializeField, Min(0f)] private float machineNoiseRadius = 30f;

        private bool crafting;
        private float progress;

        public string GetPrompt(PlayerContext ctx)
        {
            if (quest == null) return null;
            if (quest.VaccineCrafted) return "연구 장비 (백신 제조 완료)";
            if (crafting) return $"백신 제조 중... {Mathf.FloorToInt(progress / craftDuration * 100f)}% (자리를 지켜라)";
            if (!quest.NotebookFound) return "[E] 연구 장비 (무엇을 만들어야 할지 모른다)";

            int have = quest.CountOwned(ctx.Inventory);
            int need = quest.RequiredItems.Count;
            return have >= need ? "[E] 백신 제조 시작" : $"[E] 백신 제조 (재료 {have}/{need})";
        }

        public void Interact(PlayerContext ctx)
        {
            if (crafting || quest == null || quest.VaccineCrafted) return;

            if (!quest.NotebookFound)
            {
                GameEvents.Message("연구 수첩이 있어야 무엇을 만들지 알 수 있다");
                return;
            }
            if (!quest.HasAll(ctx.Inventory))
            {
                GameEvents.Message($"부족한 재료: {quest.MissingItemNames(ctx.Inventory)}");
                return;
            }

            StartCoroutine(CraftRoutine(ctx));
        }

        private IEnumerator CraftRoutine(PlayerContext ctx)
        {
            crafting = true;
            progress = 0f;
            NoiseSystem.Emit(transform.position, machineNoiseRadius); // 기계 소리에 좀비가 몰려온다
            GameEvents.Message("백신 제조 시작. 기계 소리가 울린다");

            bool warned = false;
            while (progress < craftDuration)
            {
                if (ctx.Stats.IsDead) yield break;

                bool near = (ctx.transform.position - transform.position).sqrMagnitude <= maxDistance * maxDistance;
                if (near)
                {
                    progress += Time.deltaTime;
                    warned = false;
                }
                else if (!warned)
                {
                    warned = true;
                    GameEvents.Message("작업대에서 멀어져 제조가 멈췄다");
                }
                yield return null;
            }

            crafting = false;
            quest.CompleteVaccine(ctx);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, maxDistance);
        }
    }
}
