using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ZombieDice
{
    /// <summary>
    /// 저장 / 불러오기 (JSON, 슬롯 1개).
    /// - 저장: 플레이어 상태 + 시간/통계 + 씬 오브젝트(ISaveable, SaveId 필요) + 바닥에 버린 아이템
    /// - 불러오기: 저장 데이터를 static 으로 보관하고 씬을 다시 로드 -> 모든 Start 가 끝난 뒤 적용
    ///   (타이틀, 캐릭터 생성, 뉴스 연출, 랜덤 아이템 생성은 HasPendingLoad 를 보고 건너뛴다)
    /// 단축키: F5 빠른 저장, F9 빠른 불러오기
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class SaveSystem : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] private GameDatabase database;
        [SerializeField] private PlayerContext player;
        [SerializeField] private GameSession session;
        [SerializeField] private ItemPickup pickupPrefab;

        [Header("옵션")]
        [SerializeField] private bool quickKeys = true;

        private const string FileName = "zombiedice_save.json";
        private static SaveData pending;

        public static string SavePath => Path.Combine(Application.persistentDataPath, FileName);
        public static bool HasSave => File.Exists(SavePath);
        public static bool HasPendingLoad => pending != null;

        // 저장 완료 / 불러오기 완료 알림 (UI 용)
        public static event Action<string> StatusChanged;

        private static readonly List<MonoBehaviour> Buffer = new List<MonoBehaviour>(256);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            pending = null;
            StatusChanged = null;
        }

        private IEnumerator Start()
        {
            if (pending == null) yield break;
            // 모든 오브젝트의 Start (시작 아이템 지급, 스폰 등)가 끝난 뒤 덮어쓴다
            yield return null;
            yield return null;
            var data = pending;
            pending = null;
            Apply(data);
        }

        private void Update()
        {
            if (!quickKeys) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f5Key.wasPressedThisFrame) Save();
            else if (kb.f9Key.wasPressedThisFrame) LoadAndReload();
        }

        #region 저장

        public bool CanSave => player != null && !player.Stats.IsDead && (session == null || !session.IsOver);

        public bool Save()
        {
            if (!CanSave)
            {
                GameEvents.Message("지금은 저장할 수 없다");
                return false;
            }

            try
            {
                var data = Capture();
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, false));
                GameEvents.Message("저장했다 (F9 불러오기)");
                StatusChanged?.Invoke("저장 완료");
                Debug.Log("[ZombieDice] 저장: " + SavePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[ZombieDice] 저장 실패: " + e);
                GameEvents.Message("저장 실패");
                return false;
            }
        }

        private SaveData Capture()
        {
            var data = new SaveData
            {
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                difficulty = (int)Difficulty.Current,
                sceneName = SceneManager.GetActiveScene().name
            };

            // 플레이어
            var t = player.transform;
            data.player.position = t.position;
            data.player.yaw = t.eulerAngles.y;
            data.player.pitch = player.Motor.Pitch;
            player.Progression.Capture(data.player.progression);
            player.Stats.Capture(data.player.stats);
            player.Inventory.Capture(data.player.inventory);
            if (player.Journal != null) data.journal.AddRange(player.Journal.Notes);

            // 시간 / 통계
            if (session != null)
            {
                session.Capture(data.session);
                if (session.Clock != null) data.clockHours = session.Clock.ElapsedHours;
            }

            // 씬 오브젝트
            CollectSaveables();
            foreach (var mb in Buffer)
            {
                var s = (ISaveable)mb;
                string key = s.SaveKey;
                if (string.IsNullOrEmpty(key)) continue;
                data.objects.Add(new SaveEntry { key = key, json = s.CaptureState() });
            }

            // 런타임에 생긴 바닥 아이템 (버린 것, 적 드랍, 랜덤 생성)
            foreach (var p in FindObjectsByType<ItemPickup>(FindObjectsSortMode.None))
            {
                if (p.SaveKey != null || p.Item == null || p.Count <= 0) continue;
                data.droppedPickups.Add(new PickupSave { item = p.Item.name, count = p.Count, position = p.transform.position });
            }
            return data;
        }

        private static void CollectSaveables()
        {
            Buffer.Clear();
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mb is ISaveable) Buffer.Add(mb);
        }

        #endregion

        #region 불러오기

        public static SaveData ReadFile()
        {
            if (!HasSave) return null;
            try
            {
                return JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            }
            catch (Exception e)
            {
                Debug.LogError("[ZombieDice] 저장 파일 읽기 실패: " + e);
                return null;
            }
        }

        /// <summary>저장 파일을 읽고 씬을 다시 불러온다 (타이틀 이어하기, F9, 일시정지 메뉴)</summary>
        public static bool LoadAndReload()
        {
            var data = ReadFile();
            if (data == null)
            {
                GameEvents.Message("저장 파일이 없다");
                return false;
            }

            pending = data;
            Difficulty.Current = (DifficultyLevel)data.difficulty;
            Time.timeScale = 1f;
            string scene = string.IsNullOrEmpty(data.sceneName) ? SceneManager.GetActiveScene().name : data.sceneName;
            SceneManager.LoadScene(scene);
            return true;
        }

        public static void DeleteSave()
        {
            if (HasSave) File.Delete(SavePath);
        }

        private void Apply(SaveData data)
        {
            Difficulty.Current = (DifficultyLevel)data.difficulty;

            // 씬 오브젝트: 저장 당시 없던 것(주운 아이템, 사라진 적)은 제거
            var map = new Dictionary<string, string>();
            foreach (var e in data.objects) if (e != null && !string.IsNullOrEmpty(e.key)) map[e.key] = e.json;

            CollectSaveables();
            foreach (var mb in Buffer)
            {
                if (mb == null) continue;
                var s = (ISaveable)mb;
                string key = s.SaveKey;
                if (string.IsNullOrEmpty(key)) continue;

                if (map.TryGetValue(key, out var json))
                {
                    try { s.RestoreState(json); }
                    catch (Exception ex) { Debug.LogWarning($"[ZombieDice] 복원 실패 {key}: {ex.Message}"); }
                }
                else if (mb is ItemPickup || mb is EnemyController)
                {
                    Destroy(mb.gameObject);
                }
            }

            // 바닥 아이템 다시 생성
            if (pickupPrefab != null && database != null)
            {
                foreach (var p in data.droppedPickups)
                {
                    var item = database.FindItem(p.item);
                    if (item == null) continue;
                    var go = Instantiate(pickupPrefab, p.position, Quaternion.identity);
                    go.Setup(item, p.count);
                }
            }

            // 플레이어 (스탯 -> 체력 순서: 최대 스태미나가 지구력에 의존)
            player.Progression.Restore(data.player.progression);
            player.Inventory.Restore(data.player.inventory, database);
            player.Stats.Restore(data.player.stats);
            if (player.Journal != null) player.Journal.Restore(data.journal);
            player.Motor.Teleport(data.player.position, Quaternion.Euler(0f, data.player.yaw, 0f));
            player.Motor.SetPitch(data.player.pitch);
            player.Motor.InputLocked = false;

            if (session != null)
            {
                session.Restore(data.session);
                if (session.Clock != null) session.Clock.ElapsedHours = data.clockHours;
            }

            Time.timeScale = 1f;
            GameEvents.Message($"불러오기 완료 ({data.savedAt}, 난이도 {Difficulty.Korean(Difficulty.Current)})");
            StatusChanged?.Invoke("불러오기 완료");
        }

        #endregion
    }
}
