using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 지도에 표시되는 건물. 처음엔 회색 블록 "?" 로, 플레이어가 근처를 지나가면 이름과 색이 공개된다.
    /// 건물 루트(벽들의 부모)에 붙인다.
    /// </summary>
    public class MapBuilding : MonoBehaviour, ISaveable
    {
        public static readonly List<MapBuilding> All = new List<MapBuilding>();

        [SerializeField] private string displayName = "건물";
        [SerializeField] private Color revealedColor = new Color(0.7f, 0.7f, 0.7f);
        [Tooltip("건물 크기 (X 폭, Z 깊이)")]
        [SerializeField] private Vector2 size = new Vector2(8f, 8f);
        [SerializeField] private bool revealedOnStart;

        public string DisplayName => displayName;
        public Color RevealedColor => revealedColor;
        public Vector2 Size => size;
        public bool Revealed { get; private set; }

        private void Awake() => Revealed = revealedOnStart;
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void Reveal() => Revealed = true;

        // 건물 외곽(사각형)까지의 수평 거리. 안에 있으면 0
        public float DistanceXZ(Vector3 p)
        {
            Vector3 c = transform.position;
            float dx = Mathf.Max(Mathf.Abs(p.x - c.x) - size.x * 0.5f, 0f);
            float dz = Mathf.Max(Mathf.Abs(p.z - c.z) - size.y * 0.5f, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(revealedColor.r, revealedColor.g, revealedColor.b, 0.5f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 3.2f, new Vector3(size.x, 0.1f, size.y));
        }

        #region 저장

        [System.Serializable]
        private class State { public bool value; }

        public string SaveKey => SaveId.KeyFor(this);
        public string CaptureState() => JsonUtility.ToJson(new State { value = Revealed });

        public void RestoreState(string json)
        {
            Revealed = JsonUtility.FromJson<State>(json).value;
        }

        #endregion
    }
}
