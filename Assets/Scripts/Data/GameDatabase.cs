using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 저장/불러오기용 에셋 목록. 저장 파일에는 에셋 이름만 기록하고, 불러올 때 이 목록에서 찾는다.
    /// Setup Window 가 자동으로 채운다.
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Game Database", fileName = "GameDatabase")]
    public class GameDatabase : ScriptableObject
    {
        [SerializeField] private List<ItemData> items = new List<ItemData>();
        [SerializeField] private List<EnemyData> enemies = new List<EnemyData>();

        private Dictionary<string, ItemData> itemMap;
        private Dictionary<string, EnemyData> enemyMap;

        public IReadOnlyList<ItemData> Items => items;

        public ItemData FindItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (itemMap == null)
            {
                itemMap = new Dictionary<string, ItemData>();
                foreach (var i in items) if (i != null) itemMap[i.name] = i;
            }
            return itemMap.TryGetValue(id, out var item) ? item : null;
        }

        public EnemyData FindEnemy(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (enemyMap == null)
            {
                enemyMap = new Dictionary<string, EnemyData>();
                foreach (var e in enemies) if (e != null) enemyMap[e.name] = e;
            }
            return enemyMap.TryGetValue(id, out var data) ? data : null;
        }
    }
}
