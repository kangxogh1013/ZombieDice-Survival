using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 바닥에 놓인 아이템. [E] 로 줍는다. 가방 공간이 모자라면 들어가는 만큼만 줍는다.
    /// </summary>
    public class ItemPickup : MonoBehaviour, IInteractable, ISaveable
    {
        [SerializeField] private ItemData item;
        [SerializeField, Min(1)] private int count = 1;
        [Tooltip("아이템 색을 입힐 렌더러 (그레이박스용)")]
        [SerializeField] private Renderer visual;
        [Tooltip("아이템 아이콘을 띄우는 스프라이트 (카메라를 바라보며 위아래로 떠다님)")]
        [SerializeField] private SpriteRenderer iconRenderer;

        private static Camera cachedCamera;
        private GameObject modelInstance;
        private float bobSeed;
        private Vector3 iconBase;

        public ItemData Item => item;
        public int Count => count;

        private void Start()
        {
            bobSeed = Random.value * 10f;
            if (iconRenderer != null) iconBase = iconRenderer.transform.localPosition;
            ApplyVisual();
        }

        private void LateUpdate()
        {
            if (iconRenderer == null || !iconRenderer.enabled) return;
            if (cachedCamera == null) cachedCamera = Camera.main;
            var t = iconRenderer.transform;
            t.localPosition = iconBase + Vector3.up * (Mathf.Sin(Time.time * 2f + bobSeed) * 0.05f);
            if (cachedCamera != null) t.rotation = Quaternion.LookRotation(t.position - cachedCamera.transform.position);
        }

        public void Setup(ItemData newItem, int newCount)
        {
            item = newItem;
            count = Mathf.Max(1, newCount);
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            if (visual == null) visual = GetComponentInChildren<MeshRenderer>();
            if (item == null) return;
            if (visual != null) ColorUtil.SetColor(visual, item.WorldColor);
            if (iconRenderer != null)
            {
                iconRenderer.sprite = item.Icon;
                iconRenderer.enabled = item.Icon != null;
            }

            // 교체 모델 슬롯: 아이템 데이터에 월드 모델이 있으면 상자 대신 표시
            if (item.WorldModel != null && modelInstance == null)
            {
                modelInstance = Instantiate(item.WorldModel, transform);
                foreach (var c in modelInstance.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                if (visual != null) visual.enabled = false;
            }
        }

        public string GetPrompt(PlayerContext ctx)
        {
            if (item == null) return null;
            return count > 1 ? $"[E] {item.DisplayName} x{count} 줍기" : $"[E] {item.DisplayName} 줍기";
        }

        public void Interact(PlayerContext ctx)
        {
            if (item == null) return;

            int added = ctx.Inventory.TryAdd(item, count);
            if (added <= 0)
            {
                GameEvents.Message("가방이 가득 찼다");
                return;
            }

            GameEvents.RaiseItemLooted(item, added);
            GameEvents.Message($"{item.DisplayName} x{added} 획득");
            Fx.Play(SoundId.Pickup, transform.position, 0.8f);
            count -= added;
            if (count <= 0) Destroy(gameObject);
        }

        #region 저장 (씬에 배치된 아이템만. 런타임 생성분은 SaveSystem 이 따로 저장)

        [System.Serializable]
        private class State { public int count; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { count = count });
        public void RestoreState(string json) => count = Mathf.Max(1, JsonUtility.FromJson<State>(json).count);

        #endregion
    }
}
