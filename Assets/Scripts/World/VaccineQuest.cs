using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 백신 루트.
    /// 1) 라디오/무전기/신문 힌트 수집 -> 2개 이상이면 지도에 "연구소 추정 구역" 표시. 연구소는 직접 찾아야 함
    /// 2) 연구소 진입 -> 지도에 수색 위치 3곳 표시
    /// 3) 연구 수첩 획득 -> 필요한 재료 3종 확인
    /// 4) 작업대에서 제조 -> 백신 아이템 획득. 물렸을 때 쓰거나, 대피소에 가져가면 최고 등급
    /// </summary>
    public class VaccineQuest : MonoBehaviour, ISaveable
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private ItemData notebook;
        [SerializeField] private List<ItemData> requiredItems = new List<ItemData>();
        [SerializeField] private ItemData vaccineItem;

        [Header("지도")]
        [SerializeField] private List<MapMarker> searchSpotMarkers = new List<MapMarker>();
        [SerializeField] private MapMarker candidateAreaMarker;
        [SerializeField, Range(1, 5)] private int hintsForCandidateArea = 2;

        private readonly HashSet<string> hints = new HashSet<string>();
        private bool spotsRevealed;

        public bool NotebookFound { get; private set; }
        public bool VaccineCrafted { get; private set; }
        public int HintCount => hints.Count;
        public ItemData VaccineItem => vaccineItem;
        public IReadOnlyList<ItemData> RequiredItems => requiredItems;

        private void OnEnable() => GameEvents.ItemLooted += HandleItemLooted;
        private void OnDisable() => GameEvents.ItemLooted -= HandleItemLooted;

        private void Start()
        {
            foreach (var m in searchSpotMarkers) if (m != null) m.SetVisible(false);
            if (candidateAreaMarker != null) candidateAreaMarker.SetVisible(false);
        }

        /// <summary>HintSource 에서 호출. 같은 힌트는 한 번만 센다</summary>
        public void AddHint(string hintId)
        {
            if (string.IsNullOrEmpty(hintId) || !hints.Add(hintId)) return;

            if (hints.Count >= hintsForCandidateArea && candidateAreaMarker != null && !candidateAreaMarker.Visible)
            {
                candidateAreaMarker.SetVisible(true);
                GameEvents.Message("단서들이 이어진다. 지도[M]에 연구소 추정 구역이 표시되었다");
            }
        }

        private void HandleItemLooted(ItemData item, int count)
        {
            if (NotebookFound || item != notebook) return;
            NotebookFound = true;
            RevealSearchSpots();

            string names = RequiredItemNames();
            GameEvents.Message($"연구 수첩: 백신 재료 - {names}");
            if (player != null && player.Journal != null) player.Journal.AddNote($"[연구 수첩] 백신 재료: {names}. 연구소 작업대에서 제조");
            GameEvents.RaiseObjective($"목표: 백신 재료 수집 ({names}) 후 연구소 작업대에서 제조");
        }

        /// <summary>연구소 입구 TriggerZone 에서 호출</summary>
        public void RevealSearchSpots()
        {
            if (spotsRevealed) return;
            spotsRevealed = true;
            foreach (var m in searchSpotMarkers) if (m != null) m.SetVisible(true);
            GameEvents.Message("지도[M]에 수색 위치 3곳이 표시되었다. 연구 수첩도 찾아야 한다");
        }

        public int CountOwned(Inventory inv)
        {
            int n = 0;
            foreach (var item in requiredItems) if (item != null && inv.Count(item) > 0) n++;
            return n;
        }

        public bool HasAll(Inventory inv) => CountOwned(inv) >= requiredItems.Count;

        public string MissingItemNames(Inventory inv) => JoinNames(inv, true);
        public string RequiredItemNames() => JoinNames(null, false);

        private string JoinNames(Inventory inv, bool onlyMissing)
        {
            var sb = new StringBuilder();
            foreach (var item in requiredItems)
            {
                if (item == null || (onlyMissing && inv.Count(item) > 0)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(item.DisplayName);
            }
            return sb.ToString();
        }

        /// <summary>작업대 제조 완료</summary>
        public void CompleteVaccine(PlayerContext ctx)
        {
            foreach (var item in requiredItems) if (item != null) ctx.Inventory.Remove(item, 1);
            VaccineCrafted = true;

            if (vaccineItem != null && ctx.Inventory.TryAdd(vaccineItem, 1) <= 0)
                ctx.Inventory.SpawnPickup(vaccineItem, 1, ctx.transform.position + ctx.transform.forward);

            GameEvents.Message("백신 완성! 물렸을 때 쓰거나, 대피소에 가져가면 최고 등급");
            GameEvents.RaiseObjective("목표: 백신을 지키며 대피소 개방 시간에 맞춰 탈출");
        }

        #region 저장 (지도 마커 공개 여부는 MapMarker 가 각자 저장)

        [System.Serializable]
        private class State
        {
            public List<string> hints = new List<string>();
            public bool spotsRevealed, notebook, crafted;
        }

        public string SaveKey => SaveId.KeyFor(this);

        public string CaptureState()
        {
            var s = new State { spotsRevealed = spotsRevealed, notebook = NotebookFound, crafted = VaccineCrafted };
            s.hints.AddRange(hints);
            return JsonUtility.ToJson(s);
        }

        public void RestoreState(string json)
        {
            var s = JsonUtility.FromJson<State>(json);
            hints.Clear();
            foreach (var h in s.hints) hints.Add(h);
            spotsRevealed = s.spotsRevealed;
            NotebookFound = s.notebook;
            VaccineCrafted = s.crafted;
        }

        #endregion
    }
}
