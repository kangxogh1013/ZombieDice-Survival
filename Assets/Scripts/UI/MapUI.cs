using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieDice
{
    /// <summary>
    /// [M] 탐험형 지도. 도로와 도로 이름은 처음부터 보이고,
    /// 건물은 회색 "?" 블록으로 있다가 플레이어가 근처를 지나가면 이름과 색이 공개된다 (MapRevealer).
    /// 라디오/무전기/연구소 단서로 공개된 마커(MapMarker)도 표시.
    /// 카메라 없이 UI Image 로 그리므로 가볍다.
    /// </summary>
    public class MapUI : MonoBehaviour
    {
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameObject panel;
        [Tooltip("지도 종이 영역 (중앙 피벗)")]
        [SerializeField] private RectTransform mapArea;
        [Tooltip("비활성 상태의 라벨 템플릿 (mapArea 자식)")]
        [SerializeField] private TMP_Text labelTemplate;

        [Header("월드 범위")]
        [SerializeField] private Vector2 worldCenter = Vector2.zero;
        [SerializeField, Min(10f)] private float worldSize = 240f;

        [Header("색")]
        [SerializeField] private Color roadColor = new Color(0.85f, 0.85f, 0.8f);
        [SerializeField] private Color roadLabelColor = new Color(0.25f, 0.25f, 0.3f);
        [SerializeField] private Color unknownBuildingColor = new Color(0.55f, 0.55f, 0.55f, 0.8f);
        [SerializeField] private Color playerColor = new Color(0.1f, 0.5f, 1f);

        private class BuildingView
        {
            public MapBuilding building;
            public Image rect;
            public TMP_Text label;
            public bool shownRevealed;
        }

        private readonly List<BuildingView> buildings = new List<BuildingView>();
        private readonly List<TMP_Text> markerPool = new List<TMP_Text>();
        private PlayerInputHandler input;
        private TMP_Text playerLabel;
        private bool built;
        private bool open;
        private float nextRefresh;

        private void Awake()
        {
            input = player.Input;
            if (panel != null) panel.SetActive(false);
            if (labelTemplate != null) labelTemplate.gameObject.SetActive(false);
        }

        private void OnEnable() => input.MapToggled += Toggle;
        private void OnDisable() => input.MapToggled -= Toggle;

        private void Toggle()
        {
            if (Time.timeScale <= 0f && !open) return;

            open = !open;
            panel.SetActive(open);
            if (open)
            {
                player.PushUIBlock();
                if (!built) BuildStatic();
                RefreshBuildings();
            }
            else player.PopUIBlock();
        }

        private void LateUpdate()
        {
            if (!open) return;

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.5f;
                RefreshBuildings();
            }
            RefreshMarkers();
        }

        private float Scale => mapArea.rect.width / worldSize;

        private Vector2 WorldToMap(Vector3 p)
        {
            return new Vector2((p.x - worldCenter.x) * Scale, (p.z - worldCenter.y) * Scale);
        }

        // 도로와 건물 블록은 한 번만 생성
        private void BuildStatic()
        {
            built = true;

            foreach (var road in MapRoad.All)
            {
                float yaw = road.transform.eulerAngles.y;
                var img = CreateRect("Road", roadColor);
                img.rectTransform.anchoredPosition = WorldToMap(road.transform.position);
                img.rectTransform.sizeDelta = new Vector2(road.Width * Scale, road.Length * Scale);
                img.rectTransform.localEulerAngles = new Vector3(0f, 0f, -yaw);

                // 도로 이름은 도로 방향을 따라 표시
                var label = CreateLabel(road.RoadName, roadLabelColor, 20f);
                label.rectTransform.anchoredPosition = WorldToMap(road.transform.position);
                label.rectTransform.localEulerAngles = new Vector3(0f, 0f, 90f - yaw);
            }

            foreach (var b in MapBuilding.All)
            {
                var view = new BuildingView { building = b };
                view.rect = CreateRect("Building", unknownBuildingColor);
                view.rect.rectTransform.anchoredPosition = WorldToMap(b.transform.position);
                view.rect.rectTransform.sizeDelta = b.Size * Scale;
                view.label = CreateLabel("?", Color.white, 18f);
                view.label.rectTransform.anchoredPosition = WorldToMap(b.transform.position);
                buildings.Add(view);
            }

            playerLabel = CreateLabel("+ 나", playerColor, 22f);
        }

        private void RefreshBuildings()
        {
            foreach (var v in buildings)
            {
                bool revealed = v.building != null && v.building.Revealed;
                if (revealed == v.shownRevealed) continue;
                v.shownRevealed = revealed;
                v.rect.color = revealed ? v.building.RevealedColor : unknownBuildingColor;
                v.label.text = revealed ? v.building.DisplayName : "?";
                v.label.color = revealed ? Color.black : Color.white;
            }
        }

        private void RefreshMarkers()
        {
            int used = 0;
            var all = MapMarker.All;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                if (!m.Visible) continue;
                var label = GetMarkerLabel(used++);
                label.rectTransform.anchoredPosition = WorldToMap(m.transform.position) + new Vector2(0f, 18f);
                if (label.text != m.MapText) label.text = m.MapText;
                label.color = m.Color;
                label.gameObject.SetActive(true);
            }
            for (int i = used; i < markerPool.Count; i++) markerPool[i].gameObject.SetActive(false);

            if (playerLabel != null)
            {
                playerLabel.rectTransform.anchoredPosition = WorldToMap(player.transform.position);
                playerLabel.transform.SetAsLastSibling(); // 항상 맨 위에
            }
        }

        private TMP_Text GetMarkerLabel(int index)
        {
            while (markerPool.Count <= index) markerPool.Add(CreateLabel("", Color.white, 22f));
            return markerPool[index];
        }

        private Image CreateRect(string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(mapArea, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return img;
        }

        private TMP_Text CreateLabel(string text, Color color, float size)
        {
            var label = Instantiate(labelTemplate, mapArea);
            label.gameObject.SetActive(true);
            label.text = text;
            label.color = color;
            label.fontSize = size;
            return label;
        }
    }
}
