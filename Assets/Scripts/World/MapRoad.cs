using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 지도에 처음부터 보이는 도로와 도로 이름. 로컬 Z 축 방향이 도로 길이 방향.
    /// 대피소 추리(뉴스의 "OO로를 따라...")의 기준이 된다.
    /// </summary>
    public class MapRoad : MonoBehaviour
    {
        public static readonly List<MapRoad> All = new List<MapRoad>();

        [SerializeField] private string roadName = "도로";
        [SerializeField, Min(1f)] private float length = 100f;
        [SerializeField, Min(1f)] private float width = 8f;

        public string RoadName => roadName;
        public float Length => length;
        public float Width => width;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.3f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(width, 0.1f, length));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
