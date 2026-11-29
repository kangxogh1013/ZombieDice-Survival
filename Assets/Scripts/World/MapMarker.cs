using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 지도[M]에 표시될 위치. 백신 재료 위치처럼 처음엔 숨겼다가 공개할 수 있다.
    /// </summary>
    public class MapMarker : MonoBehaviour, ISaveable
    {
        // 활성화된 마커 목록 (지도 UI 가 읽음)
        public static readonly List<MapMarker> All = new List<MapMarker>();

        [SerializeField] private string label = "장소";
        [SerializeField] private Color color = Color.white;
        [SerializeField] private bool visibleOnStart = true;

        private string mapText;

        public string Label => label;
        public string MapText => mapText ??= $"[{label}]"; // 지도 표시용 문자열 캐싱
        public Color Color => color;
        public bool Visible { get; private set; }

        private void Awake() => Visible = visibleOnStart;
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void SetVisible(bool value) => Visible = value;

        private void OnDrawGizmos()
        {
            Gizmos.color = color;
            Gizmos.DrawWireCube(transform.position + Vector3.up * 4f, Vector3.one * 1.5f);
        }

        #region 저장

        [System.Serializable]
        private class State { public bool value; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { value = Visible });

        public void RestoreState(string json)
        {
            Visible = JsonUtility.FromJson<State>(json).value;
        }

        #endregion
    }
}
