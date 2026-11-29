using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    // 저장 파일 구조 (JsonUtility). 에셋은 이름(ItemData.name)으로만 기록한다.

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string savedAt;
        public int difficulty;
        public string sceneName;

        public PlayerSave player = new PlayerSave();
        public SessionSave session = new SessionSave();
        public float clockHours;
        public List<string> journal = new List<string>();
        public List<SaveEntry> objects = new List<SaveEntry>();
        public List<PickupSave> droppedPickups = new List<PickupSave>();
    }

    [Serializable]
    public class SaveEntry
    {
        public string key;
        public string json;
    }

    [Serializable]
    public class PlayerSave
    {
        public Vector3 position;
        public float yaw;
        public float pitch;
        public StatsSave stats = new StatsSave();
        public InventorySave inventory = new InventorySave();
        public ProgressionSave progression = new ProgressionSave();
    }

    [Serializable]
    public class StatsSave
    {
        public float health, stamina, hunger, infectionTimer = -1f;
        public bool criticalFearArmed = true;
        public List<BodyPartState> parts = new List<BodyPartState>();
    }

    [Serializable]
    public class StackSave
    {
        public string item;
        public int count;
    }

    [Serializable]
    public class InventorySave
    {
        public List<StackSave> stacks = new List<StackSave>();
        public List<StackSave> loadedAmmo = new List<StackSave>(); // (무기 이름, 장전 수)
        public string weapon, bag, bodyArmor, shield;
    }

    [Serializable]
    public class ProgressionSave
    {
        public int level = 1, xp, points;
        public int[] stats = { 5, 5, 5, 5, 5 };
    }

    [Serializable]
    public class SessionSave
    {
        public float elapsed;
        public int zombieKills, humanKills, itemsLooted, killPoints;
    }

    [Serializable]
    public class PickupSave
    {
        public string item;
        public int count;
        public Vector3 position;
    }
}
