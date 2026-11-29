using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieDice.EditorTools
{
    /// <summary>
    /// Tools > ZombieDice > Setup Window
    /// 버튼 한 번으로 데이터(SO) / 프리팹 / 머티리얼 / 그레이박스 테스트 씬 / UI / NavMesh 를 생성한다.
    /// 이 파일: 창, 데이터, 프리팹, 에셋 헬퍼 / ZombieDiceSceneBuilder.cs: 씬 배치와 UI
    /// </summary>
    public partial class ZombieDiceSetupWindow : EditorWindow
    {
        private const string Root = "Assets/ZombieDice";
        private const string DataDir = Root + "/Data";
        private const string PrefabDir = Root + "/Prefabs";
        private const string MatDir = Root + "/Materials";
        private const string SceneDir = Root + "/Scenes";
        private const string ScenePath = SceneDir + "/ZombieDice_Test.unity";
        private const string NavMeshPath = SceneDir + "/ZombieDice_Test_NavMesh.asset";

        [SerializeField] private TMP_FontAsset koreanFont;

        [MenuItem("Tools/ZombieDice/Setup Window")]
        private static void Open() => GetWindow<ZombieDiceSetupWindow>("ZombieDice Setup");

        private void OnGUI()
        {
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "준비\n" +
                "1. Package Manager: Input System, AI Navigation 설치\n" +
                "2. Window > TextMeshPro > Import TMP Essential Resources\n" +
                "3. 한글 TTF(예: NotoSansKR)로 TMP Font Asset 생성 (Atlas Population Mode: Dynamic)\n" +
                "4. 아래에 폰트 지정 후 테스트 씬 생성\n" +
                "아트(텍스처, 아이콘, 사운드)는 Assets/ZombieDice/Art 폴더를 자동으로 연결한다.\n" +
                "에셋 스토어 모델은 EnemyData.modelPrefab / WeaponData.viewModelPrefab / AudioLibrary 에 넣으면 교체된다.", MessageType.Info);

            koreanFont = (TMP_FontAsset)EditorGUILayout.ObjectField("한글 TMP 폰트", koreanFont, typeof(TMP_FontAsset), false);
            EditorGUILayout.Space();

            if (GUILayout.Button("1. 데이터 / 프리팹만 생성 (갱신)", GUILayout.Height(30)))
            {
                BuildData();
                AssetDatabase.SaveAssets();
                Debug.Log("[ZombieDice] 데이터 생성 완료: " + DataDir);
            }

            if (GUILayout.Button("아트 임포트 설정만 다시 적용 (텍스처/아이콘/사운드)", GUILayout.Height(24)))
            {
                ConfigureArtImports();
                BuildAudioLibrary();
                AssetDatabase.SaveAssets();
            }

            if (GUILayout.Button("2. 테스트 씬 생성 (데이터 포함)", GUILayout.Height(40)))
            {
                if (koreanFont == null &&
                    !EditorUtility.DisplayDialog("폰트 없음", "한글 TMP 폰트가 지정되지 않았습니다. 한글이 네모로 보입니다. 계속할까요?", "계속", "취소"))
                    return;
                // 씬 교체를 OnGUI 도중에 하면 "EndLayoutGroup" 에러가 나므로 다음 에디터 프레임에 실행
                EditorApplication.delayCall += BuildScene;
                GUIUtility.ExitGUI();
            }
        }

        #region 데이터 묶음

        private class DB
        {
            // 식량 / 치료 / 도구
            public ItemData ramen, rice, tuna, spam;
            public ItemData bandage, painkiller, firstAid, firstAidKit, vaccine;
            public ItemData lighter, flashlight;
            // 제작 재료
            public ItemData towel, tape, cloth;
            // 방어구 / 가방
            public ItemData towelArmor, policeVest, riotShield, backpack;
            // 탄약 (실제 탄종)
            public ItemData ammo38, ammo12g, ammo762x39, ammo762x25;
            // 퀘스트
            public ItemData notebook, reagentA, reagentB, reagentC, decoyA, decoyB, armoryKey;
            // 무기
            public WeaponData knife, hammer, quietHammer, hangerRod, crowbar, sledge, baton, machete;
            public WeaponData m60, m10, rem870, ak47, ppsh41;
            public WeaponData grenade, molotov, bottle, can;
            // 레시피 / 루트 / 적
            public CraftRecipe rTowelArmor, rMolotov, rQuietHammer, rFirstAidKit;
            public LootTable lootHome, lootMart, lootHospital, lootHumanDrop, lootStreet;
            public EnemyData zBasic, zFast, zBig, zArmed, zJumper, zPolice, hGuardMelee, hGuardGunner, hRaider, hOwner;
            // 프리팹
            public ItemPickup pickupPrefab;
            public GameObject grenadePrefab, molotovPrefab, bottlePrefab, canPrefab;
            public EnemyController enemyPrefab;
            // 머티리얼
            public Material ground, road, floor, wall, door, doorLocked, steelDoor, prop, tv, shelter, lab, trader, enemy, sign, corpse, gear;
            // 텍스처 머티리얼 (v3)
            public Material brick, concrete, plaster, woodFloor, tile, roofMat, sidewalk, metalMat, windowMat, fabric, bark, foliage, crate;
            public Material skin, clothMat, denim, shoe, gunMetal, gunWood, glass, red;
            public Material lampOn, lampRed, lampBlue, screen, tire, carRed, carBlue, carWhite, carBlack, carPolice;
            public Material fxAdditive, fxAlpha, bloodDecal;
            public AudioLibrary audioLibrary;
            public GameDatabase gameDatabase;
        }

        #endregion

        #region 데이터 생성

        private DB BuildData()
        {
            EnsureFolder(Root);
            foreach (var d in new[] { DataDir, DataDir + "/Items", DataDir + "/Weapons", DataDir + "/Enemies", DataDir + "/Loot", DataDir + "/Recipes", PrefabDir, MatDir, SceneDir })
                EnsureFolder(d);

            ConfigureArtImports();
            EnsureFolder(Root + "/Art");

            var db = new DB
            {
                ground = TexMat("M_Ground", "T_Ground", Color.white, 0.05f),
                road = TexMat("M_Road", "T_Road", Color.white, 0.2f),
                floor = TexMat("M_Floor", "T_Concrete", new Color(0.85f, 0.83f, 0.8f), 0.2f),
                wall = TexMat("M_Wall", "T_Plaster", Color.white, 0.05f),
                door = TexMat("M_Door", "T_DoorWood", Color.white, 0.25f),
                doorLocked = TexMat("M_DoorLocked", "T_DoorWood", new Color(0.85f, 0.6f, 0.55f), 0.25f),
                steelDoor = TexMat("M_SteelDoor", "T_Metal", new Color(0.8f, 0.85f, 0.9f), 0.45f, 0.6f),
                prop = TexMat("M_Prop", "T_GunWood", new Color(0.75f, 0.7f, 0.65f), 0.2f),
                tv = TexMat("M_TV", "T_GunMetal", new Color(0.25f, 0.25f, 0.28f), 0.6f),
                shelter = TexMat("M_Shelter", "T_Metal", new Color(0.55f, 0.85f, 0.55f), 0.4f, 0.4f),
                lab = TexMat("M_Lab", "T_Tile", Color.white, 0.6f),
                trader = TexMat("M_Trader", "T_Cloth", new Color(0.35f, 0.4f, 0.7f)),
                enemy = Mat("M_Enemy", new Color(0.5f, 0.55f, 0.45f)),
                sign = Mat("M_Sign", new Color(0.08f, 0.35f, 0.2f)),
                corpse = TexMat("M_Corpse", "T_Cloth", new Color(0.45f, 0.2f, 0.18f)),
                gear = TexMat("M_Gear", "T_Cloth", new Color(0.18f, 0.2f, 0.3f), 0.3f),

                brick = TexMat("M_Brick", "T_Brick", Color.white, 0.05f),
                concrete = TexMat("M_Concrete", "T_Concrete", Color.white, 0.1f),
                plaster = TexMat("M_Plaster", "T_Plaster", Color.white, 0.05f),
                woodFloor = TexMat("M_WoodFloor", "T_WoodFloor", Color.white, 0.35f),
                tile = TexMat("M_Tile", "T_Tile", Color.white, 0.55f),
                roofMat = TexMat("M_Roof", "T_Roof", Color.white, 0.05f),
                sidewalk = TexMat("M_Sidewalk", "T_Sidewalk", Color.white, 0.1f),
                metalMat = TexMat("M_Metal", "T_Metal", Color.white, 0.5f, 0.7f),
                windowMat = TransparentMat("M_Window", "T_Window", new Color(1f, 1f, 1f, 0.85f)),
                fabric = TexMat("M_Fabric", "T_Fabric", Color.white, 0.05f),
                bark = TexMat("M_Bark", "T_GunWood", new Color(0.45f, 0.35f, 0.28f), 0.05f),
                foliage = TexMat("M_Foliage", "T_Ground", new Color(0.35f, 0.5f, 0.3f), 0.05f),
                crate = TexMat("M_Crate", "T_WoodFloor", new Color(0.9f, 0.8f, 0.65f), 0.2f),
                skin = TexMat("M_Skin", "T_Skin", Color.white, 0.25f),
                clothMat = TexMat("M_Cloth", "T_Cloth", Color.white, 0.05f),
                denim = TexMat("M_Denim", "T_Denim", Color.white, 0.05f),
                shoe = Mat("M_Shoe", new Color(0.12f, 0.1f, 0.09f)),
                gunMetal = TexMat("M_GunMetal", "T_GunMetal", Color.white, 0.55f, 0.8f),
                gunWood = TexMat("M_GunWood", "T_GunWood", Color.white, 0.35f),
                glass = TransparentMat("M_Glass", "T_Window", new Color(0.6f, 0.8f, 0.7f, 0.55f)),
                red = TexMat("M_RedPaint", "T_Metal", new Color(0.8f, 0.15f, 0.12f), 0.45f, 0.4f),
                lampOn = EmissiveMat("M_LampOn", new Color(1f, 0.9f, 0.7f), new Color(2.5f, 2.1f, 1.4f)),
                lampRed = EmissiveMat("M_LampRed", new Color(1f, 0.2f, 0.2f), new Color(3f, 0.3f, 0.3f)),
                lampBlue = EmissiveMat("M_LampBlue", new Color(0.2f, 0.4f, 1f), new Color(0.3f, 0.6f, 3f)),
                screen = EmissiveMat("M_Screen", new Color(0.3f, 0.4f, 0.5f), new Color(0.5f, 0.7f, 0.9f)),
                tire = Mat("M_Tire", new Color(0.06f, 0.06f, 0.06f)),
                carRed = TexMat("M_CarRed", "T_Metal", new Color(0.6f, 0.1f, 0.08f), 0.7f, 0.5f),
                carBlue = TexMat("M_CarBlue", "T_Metal", new Color(0.15f, 0.25f, 0.5f), 0.7f, 0.5f),
                carWhite = TexMat("M_CarWhite", "T_Metal", new Color(0.85f, 0.85f, 0.85f), 0.7f, 0.5f),
                carBlack = TexMat("M_CarBlack", "T_Metal", new Color(0.12f, 0.12f, 0.13f), 0.7f, 0.5f),
                carPolice = TexMat("M_CarPolice", "T_Metal", new Color(0.12f, 0.15f, 0.3f), 0.7f, 0.5f),
                fxAdditive = ParticleMat("M_FX_Additive", "P_Soft", true),
                fxAlpha = ParticleMat("M_FX_Alpha", "P_Smoke", false),
                bloodDecal = TransparentMat("M_BloodDecal", "D_Blood", Color.white)
            };
            db.floor.mainTextureScale = Vector2.one;

            // 프리팹 먼저 (투척 무기 데이터가 프리팹을 참조)
            db.pickupPrefab = BuildPickupPrefabV3(db);
            db.grenadePrefab = BuildProjectilePrefab("Grenade", PrimitiveType.Sphere, Vector3.one * 0.15f, new Color(0.25f, 0.35f, 0.2f), ProjectileEffect.Explode, false, 60f);
            db.molotovPrefab = BuildProjectilePrefab("Molotov", PrimitiveType.Capsule, new Vector3(0.1f, 0.15f, 0.1f), new Color(0.9f, 0.5f, 0.1f), ProjectileEffect.Fire, true, 12f);
            db.bottlePrefab = BuildProjectilePrefab("Bottle", PrimitiveType.Capsule, new Vector3(0.08f, 0.12f, 0.08f), new Color(0.3f, 0.6f, 0.35f), ProjectileEffect.Noise, true, 18f, SoundId.GlassBreak);
            db.canPrefab = BuildProjectilePrefab("Can", PrimitiveType.Cylinder, new Vector3(0.08f, 0.06f, 0.08f), new Color(0.7f, 0.7f, 0.75f), ProjectileEffect.Noise, true, 15f, SoundId.CanClatter);

            BuildItems(db);
            BuildWeapons(db);
            BuildRecipes(db);
            BuildLootTables(db);
            BuildEnemies(db);

            db.enemyPrefab = BuildHumanoidEnemyPrefab(db, db.pickupPrefab);
            db.audioLibrary = BuildAudioLibrary();
            db.gameDatabase = BuildGameDatabase();
            AssetDatabase.SaveAssets();
            return db;
        }

        private void BuildItems(DB db)
        {
            Color foodC = new Color(1f, 0.75f, 0.3f);
            Color medC = Color.white;
            Color toolC = new Color(0.9f, 0.9f, 0.3f);
            Color craftC = new Color(0.85f, 0.8f, 0.7f);
            Color ammoC = new Color(0.8f, 0.65f, 0.2f);
            Color questC = new Color(0.3f, 1f, 0.9f);

            // 식량 (총포상 화폐 겸용)
            db.ramen = Item("Food_Ramen", "라면", ItemCategory.Food, 0.15f, 0.5f, foodC, 2, "비상 식량. 배고픔 회복", ("hungerRestore", 25f), ("staminaRestore", 10f));
            db.rice = Item("Food_Rice", "햇반", ItemCategory.Food, 0.25f, 0.5f, foodC, 2, "비상 식량", ("hungerRestore", 30f), ("staminaRestore", 5f));
            db.tuna = Item("Food_Tuna", "참치캔", ItemCategory.Food, 0.2f, 0.4f, foodC, 2, "비상 식량", ("hungerRestore", 25f), ("staminaRestore", 10f));
            db.spam = Item("Food_Spam", "스팸", ItemCategory.Food, 0.35f, 0.5f, foodC, 3, "비상 식량. 든든하다", ("hungerRestore", 35f), ("staminaRestore", 10f));

            // 치료
            db.bandage = Item("Med_Bandage", "붕대", ItemCategory.Medical, 0.05f, 0.2f, medC, 2, "부상 부위 하나를 치료한다", ("medicalType", MedicalType.Bandage), ("healAmount", 10f));
            db.painkiller = Item("Med_Painkiller", "진통제", ItemCategory.Medical, 0.05f, 0.1f, medC, 2, "체력 회복 + 근육통 해소", ("medicalType", MedicalType.Medicine), ("healAmount", 25f));
            db.firstAid = Item("Med_FirstAid", "구급상자", ItemCategory.Medical, 1f, 1.5f, new Color(1f, 0.3f, 0.3f), 5, "체력 대량 회복 + 근육통 해소", ("medicalType", MedicalType.Medicine), ("healAmount", 60f));
            db.firstAidKit = Item("Med_FirstAidKit", "응급처치 키트", ItemCategory.Medical, 0.2f, 0.4f, new Color(1f, 0.6f, 0.6f), 5, "모든 부상 치료 (제작품)", ("medicalType", MedicalType.FirstAidKit), ("healAmount", 30f));
            db.vaccine = Item("Med_Vaccine", "백신", ItemCategory.Medical, 0.2f, 0.3f, new Color(0.2f, 1f, 0.6f), 0, "감염 완치. 대피소에 가져가면 최고 등급", ("medicalType", MedicalType.Vaccine), ("healAmount", 0f));

            // 도구
            db.lighter = Item("Tool_Lighter", "라이터", ItemCategory.Tool, 0.05f, 0.1f, toolC, 1, "화염병 제작 도구", ("toolType", ToolType.Lighter));
            db.flashlight = Item("Tool_Flashlight", "손전등", ItemCategory.Tool, 0.3f, 0.5f, toolC, 2, "[F] 로 켜고 끈다. 밤엔 좀비 눈에 띈다", ("toolType", ToolType.Flashlight));

            // 제작 재료
            db.towel = Item("Craft_Towel", "수건", ItemCategory.Crafting, 0.2f, 0.5f, craftC, 1, "방어구, 조용한 망치 재료");
            db.tape = Item("Craft_Tape", "테이프", ItemCategory.Crafting, 0.1f, 0.2f, craftC, 1, "수건을 옷 위에 감을 수 있다");
            db.cloth = Item("Craft_Cloth", "천 조각", ItemCategory.Crafting, 0.05f, 0.2f, craftC, 1, "화염병 심지");

            // 방어구 / 가방
            db.towelArmor = Item("Armor_Towel", "수건 방어구", ItemCategory.Armor, 0.8f, 1.5f, new Color(0.9f, 0.9f, 1f), 3, "옷 위에 수건을 테이프로 감았다. 물림을 막아준다",
                ("armorSlot", ArmorSlot.Body), ("damageReduction", 0.1f), ("biteProtection", 0.5f));
            db.policeVest = Item("Armor_PoliceVest", "경찰 보호구", ItemCategory.Armor, 3.5f, 3f, new Color(0.15f, 0.15f, 0.3f), 8, "경찰용 방검/방탄 조끼",
                ("armorSlot", ArmorSlot.Body), ("damageReduction", 0.35f), ("biteProtection", 0.6f));
            db.riotShield = Item("Armor_RiotShield", "진압 방패", ItemCategory.Armor, 4f, 4f, new Color(0.6f, 0.7f, 0.8f), 6, "경찰 진압용 방패",
                ("armorSlot", ArmorSlot.Shield), ("damageReduction", 0.2f), ("biteProtection", 0.3f));
            db.backpack = Item("Bag_Backpack", "백팩", ItemCategory.Bag, 0.8f, 2f, new Color(0.2f, 0.45f, 0.3f), 3, "용량 +24", ("bagCapacity", 24f));

            // 탄약 (1발 단위, 실제 탄종)
            db.ammo38 = Item("Ammo_38Special", ".38 스페셜탄", ItemCategory.Ammo, 0.01f, 0.02f, ammoC, 0, "S&W M60 / M10 리볼버용", ("ammoType", AmmoType.Special38));
            db.ammo12g = Item("Ammo_12Gauge", "12게이지 산탄", ItemCategory.Ammo, 0.04f, 0.05f, ammoC, 0, "레밍턴 870용", ("ammoType", AmmoType.Gauge12));
            db.ammo762x39 = Item("Ammo_762x39", "7.62x39mm 소총탄", ItemCategory.Ammo, 0.016f, 0.025f, ammoC, 0, "AK-47용", ("ammoType", AmmoType.Rifle762x39));
            db.ammo762x25 = Item("Ammo_762x25", "7.62x25mm 토카레프탄", ItemCategory.Ammo, 0.011f, 0.02f, ammoC, 0, "PPSh-41(따발총)용", ("ammoType", AmmoType.Tokarev762x25));

            // 퀘스트
            db.notebook = Item("Quest_Notebook", "연구 수첩", ItemCategory.Quest, 0.2f, 0.3f, questC, 0, "백신 재료: 항바이러스 시약, 감염자 혈액 샘플, 배양 촉매");
            db.reagentA = Item("Quest_ReagentA", "항바이러스 시약", ItemCategory.Quest, 0.3f, 0.5f, questC, 2, "백신 재료");
            db.reagentB = Item("Quest_ReagentB", "감염자 혈액 샘플", ItemCategory.Quest, 0.3f, 0.5f, questC, 2, "백신 재료");
            db.reagentC = Item("Quest_ReagentC", "배양 촉매", ItemCategory.Quest, 0.3f, 0.5f, questC, 2, "백신 재료");
            db.decoyA = Item("Misc_DecoyA", "정체불명 약품", ItemCategory.Misc, 0.6f, 1f, new Color(0.6f, 0.4f, 0.8f), 0, "라벨이 지워진 약품. 쓸모를 모르겠다");
            db.decoyB = Item("Misc_DecoyB", "실험용 시약병", ItemCategory.Misc, 0.6f, 1f, new Color(0.6f, 0.4f, 0.8f), 0, "무슨 시약인지 알 수 없다");
            db.armoryKey = Item("Quest_ArmoryKey", "무기고 열쇠", ItemCategory.Quest, 0.05f, 0.1f, new Color(1f, 0.85f, 0.2f), 0, "경찰서 무기고 철문 열쇠");
        }

        private void BuildWeapons(DB db)
        {
            Color meleeC = new Color(0.75f, 0.75f, 0.8f);
            Color gunC = new Color(0.15f, 0.15f, 0.15f);

            // 근접 (파일, 이름, 종류, 피해, 거리, 쿨다운, 소음, 스태미나, 무게, 부피, 색, 가치, 설명)
            db.knife = Weapon("Melee_Knife", "식칼", WeaponType.Melee, 25f, 1.7f, 0.45f, 2f, 4f, 0.3f, 0.5f, meleeC, 2, "찌르기. 날붙이 (물린 부위 절단 가능)",
                ("attackStyle", AttackStyle.Stab), ("isSharp", true));
            db.hammer = Weapon("Melee_Hammer", "망치", WeaponType.Melee, 35f, 1.6f, 0.7f, 4f, 7f, 0.8f, 1f, meleeC, 2, "내려치기. 문고리 3번에 부숨",
                ("attackStyle", AttackStyle.Overhead), ("doorBreakPower", 1));
            db.quietHammer = Weapon("Melee_QuietHammer", "조용한 망치", WeaponType.Melee, 33f, 1.6f, 0.7f, 1f, 7f, 0.9f, 1f, new Color(0.9f, 0.9f, 1f), 3, "수건을 감아 소리가 줄었다 (문 소음 판정 +1)",
                ("attackStyle", AttackStyle.Overhead), ("doorBreakPower", 1), ("doorNoiseBonus", 1));
            db.hangerRod = Weapon("Melee_HangerRod", "옷걸이 봉", WeaponType.Melee, 18f, 2.4f, 0.55f, 3f, 5f, 0.6f, 1.5f, meleeC, 1, "찌르기. 길어서 거리를 두고 공격",
                ("attackStyle", AttackStyle.Stab));
            db.crowbar = Weapon("Melee_Crowbar", "빠루", WeaponType.Melee, 40f, 1.8f, 0.8f, 5f, 9f, 2f, 1.5f, meleeC, 4, "문고리 2번, 철문을 비틀어 열 수 있는 유일한 도구",
                ("attackStyle", AttackStyle.Swing), ("doorBreakPower", 2), ("canPry", true));
            db.sledge = Weapon("Melee_Sledgehammer", "해머", WeaponType.Melee, 60f, 1.9f, 1.3f, 8f, 16f, 5f, 3f, meleeC, 4, "내려치기. 문고리를 한 번에 부숨 (철문은 불가)",
                ("attackStyle", AttackStyle.Overhead), ("doorBreakPower", 3));
            db.baton = Weapon("Melee_Baton", "삼단봉", WeaponType.Melee, 30f, 1.7f, 0.5f, 3f, 5f, 0.6f, 0.6f, meleeC, 3, "휘두르기. 경찰 장비",
                ("attackStyle", AttackStyle.Swing));
            db.machete = Weapon("Melee_Machete", "마체테", WeaponType.Melee, 45f, 1.9f, 0.65f, 3f, 8f, 1f, 1.2f, meleeC, 4, "휘두르기. 날붙이",
                ("attackStyle", AttackStyle.Swing), ("isSharp", true));

            // 총기 (실제 총과 기본 장탄수)
            db.m60 = Weapon("Gun_SW_M60", "S&W M60", WeaponType.Gun, 40f, 50f, 0.3f, 45f, 0f, 0.7f, 1f, gunC, 10, ".38 구경 리볼버. 실린더 5발, 한 발씩 장전",
                ("usesAmmo", AmmoType.Special38), ("magazineSize", 5), ("reloadStyle", ReloadStyle.SingleRound), ("reloadTime", 0.5f), ("spreadAngle", 1.8f), ("recoilKick", 3.5f));
            db.m10 = Weapon("Gun_SW_M10", "S&W M10", WeaponType.Gun, 40f, 55f, 0.3f, 45f, 0f, 1f, 1.2f, gunC, 10, ".38 구경 리볼버. 실린더 6발, 한 발씩 장전",
                ("usesAmmo", AmmoType.Special38), ("magazineSize", 6), ("reloadStyle", ReloadStyle.SingleRound), ("reloadTime", 0.5f), ("spreadAngle", 1.5f), ("recoilKick", 3f));
            db.rem870 = Weapon("Gun_Remington870", "레밍턴 870", WeaponType.Gun, 14f, 25f, 0.9f, 55f, 0f, 3.6f, 3.5f, gunC, 12, "펌프 샷건. 튜브 4발 + 약실 1발, 한 발씩 장전",
                ("usesAmmo", AmmoType.Gauge12), ("magazineSize", 5), ("reloadStyle", ReloadStyle.SingleRound), ("reloadTime", 0.6f), ("spreadAngle", 6f), ("pelletCount", 8), ("recoilKick", 6f));
            db.ak47 = Weapon("Gun_AK47", "AK-47", WeaponType.Gun, 42f, 80f, 0.1f, 60f, 0f, 3.9f, 4f, gunC, 15, "자동 소총. 탄창 30발. 연사하면 근육통 주의",
                ("usesAmmo", AmmoType.Rifle762x39), ("magazineSize", 30), ("reloadStyle", ReloadStyle.Magazine), ("reloadTime", 2.4f), ("spreadAngle", 2.5f), ("isAutomatic", true), ("recoilKick", 1.6f));
            db.ppsh41 = Weapon("Gun_PPSh41", "PPSh-41 (따발총)", WeaponType.Gun, 22f, 45f, 0.07f, 50f, 0f, 5.4f, 4f, gunC, 15, "기관단총. 드럼 탄창 71발",
                ("usesAmmo", AmmoType.Tokarev762x25), ("magazineSize", 71), ("reloadStyle", ReloadStyle.Magazine), ("reloadTime", 3f), ("spreadAngle", 3.5f), ("isAutomatic", true), ("recoilKick", 1f));

            // 투척
            db.grenade = Weapon("Throw_Grenade", "수류탄", WeaponType.Throwable, 0f, 1f, 1f, 0f, 2f, 0.4f, 0.5f, new Color(0.25f, 0.35f, 0.2f), 4, "2.5초 뒤 폭발. 좀비도 죽는다. 소음 매우 큼",
                ("projectilePrefab", db.grenadePrefab), ("throwForce", 14f));
            db.molotov = Weapon("Throw_Molotov", "화염병", WeaponType.Throwable, 0f, 1f, 1f, 0f, 2f, 0.5f, 0.6f, new Color(0.9f, 0.5f, 0.1f), 3, "깨지면 6초간 불길. 불은 좀비도 태운다",
                ("projectilePrefab", db.molotovPrefab), ("throwForce", 13f), ("model", WeaponModel.Molotov));
            db.bottle = Weapon("Throw_Bottle", "빈 병", WeaponType.Throwable, 0f, 1f, 0.8f, 0f, 1f, 0.3f, 0.5f, new Color(0.3f, 0.6f, 0.35f), 0, "던지면 깨지는 소리로 좀비를 유인. 화염병 재료",
                ("projectilePrefab", db.bottlePrefab), ("throwForce", 15f), ("model", WeaponModel.Bottle));
            db.can = Weapon("Throw_Can", "빈 캔", WeaponType.Throwable, 0f, 1f, 0.8f, 0f, 1f, 0.05f, 0.3f, new Color(0.7f, 0.7f, 0.75f), 0, "던져서 좀비를 유인",
                ("projectilePrefab", db.canPrefab), ("throwForce", 15f), ("model", WeaponModel.Can));
        }

        private void BuildRecipes(DB db)
        {
            db.rTowelArmor = Recipe("Recipe_TowelArmor", "수건 방어구", db.towelArmor, new[] { (db.towel, 1), (db.tape, 1) });
            db.rMolotov = Recipe("Recipe_Molotov", "화염병", db.molotov, new[] { (db.bottle as ItemData, 1), (db.cloth, 1) }, db.lighter);
            db.rQuietHammer = Recipe("Recipe_QuietHammer", "조용한 망치", db.quietHammer, new[] { (db.hammer as ItemData, 1), (db.towel, 1) });
            db.rFirstAidKit = Recipe("Recipe_FirstAidKit", "응급처치 키트", db.firstAidKit, new[] { (db.bandage, 1), (db.painkiller, 1) });
        }

        private void BuildLootTables(DB db)
        {
            db.lootHome = Loot("Loot_Home",
                (db.ramen, 1, 2, 0.6f), (db.tuna, 1, 1, 0.4f), (db.rice, 1, 1, 0.4f), (db.bandage, 1, 2, 0.4f),
                (db.painkiller, 1, 1, 0.3f), (db.towel, 1, 1, 0.3f), (db.tape, 1, 1, 0.25f), (db.cloth, 1, 2, 0.3f),
                (db.bottle, 1, 1, 0.3f), (db.flashlight, 1, 1, 0.1f), (db.hammer, 1, 1, 0.08f));
            db.lootMart = Loot("Loot_Mart",
                (db.ramen, 1, 3, 0.9f), (db.rice, 1, 3, 0.8f), (db.tuna, 1, 2, 0.7f), (db.spam, 1, 2, 0.6f),
                (db.lighter, 1, 1, 0.3f), (db.tape, 1, 1, 0.3f), (db.bottle, 1, 2, 0.4f));
            db.lootHospital = Loot("Loot_Hospital",
                (db.bandage, 1, 3, 0.9f), (db.painkiller, 1, 2, 0.7f), (db.firstAid, 1, 1, 0.4f), (db.cloth, 1, 2, 0.4f));
            db.lootHumanDrop = Loot("Loot_HumanDrop",
                (db.ramen, 1, 1, 0.5f), (db.spam, 1, 1, 0.3f), (db.ammo38, 4, 8, 0.35f), (db.bandage, 1, 1, 0.3f));
            db.lootStreet = Loot("Loot_Street",
                (db.can, 1, 2, 0.5f), (db.bottle, 1, 1, 0.4f), (db.ramen, 1, 1, 0.3f), (db.bandage, 1, 1, 0.2f), (db.cloth, 1, 1, 0.2f));
        }

        private void BuildEnemies(DB db)
        {
            // 좀비: 머리만 피해, 다리 = 넘어짐 (파일, 이름, 종류, 행동, 색, 크기, 체력, 걷기, 추적, 피해, 사거리, 쿨다운, 물림, 등장 단계, 가중치, 경험치)
            db.zBasic = Enemy("Zombie_Basic", "기본 좀비", EnemyKind.Zombie, EnemyBehavior.MeleeChaser, new Color(0.45f, 0.55f, 0.4f), 1f,
                40f, 1.2f, 2.8f, 10f, 1.6f, 1.6f, 0.25f, 0, 10f, 10);
            db.zFast = Enemy("Zombie_Fast", "빠른 좀비", EnemyKind.Zombie, EnemyBehavior.MeleeChaser, new Color(0.75f, 0.7f, 0.3f), 0.9f,
                30f, 1.8f, 4.8f, 8f, 1.5f, 1.1f, 0.3f, 1, 5f, 15, ("attackWindup", 0.3f), ("sightRange", 18f));
            db.zBig = Enemy("Zombie_Big", "덩치 좀비", EnemyKind.Zombie, EnemyBehavior.MeleeChaser, new Color(0.3f, 0.35f, 0.3f), 1.5f,
                120f, 0.9f, 2.2f, 25f, 2.1f, 2.2f, 0.2f, 2, 3f, 40, ("attackWindup", 0.7f), ("triggersFearOnSight", true), ("knockdownDuration", 1.5f));
            db.zArmed = Enemy("Zombie_Armed", "무기 든 좀비", EnemyKind.Zombie, EnemyBehavior.MeleeChaser, new Color(0.55f, 0.35f, 0.3f), 1.05f,
                60f, 1.2f, 3f, 20f, 2.2f, 1.5f, 0.1f, 2, 3f, 25);
            db.zJumper = Enemy("Zombie_Jumper", "점프 좀비", EnemyKind.Zombie, EnemyBehavior.Leaper, new Color(0.4f, 0.3f, 0.55f), 0.95f,
                40f, 1.4f, 3.4f, 14f, 1.6f, 1.4f, 0.35f, 3, 3f, 25, ("leapMinDistance", 4f), ("leapMaxDistance", 10f), ("leapCooldown", 5f), ("leapHeight", 3f));
            // 경찰 좀비: 헬멧(머리 1회 방어) + 방탄복(몸통 경직 없음). 다리로 넘어뜨리기는 가능
            db.zPolice = Enemy("Zombie_Police", "경찰 좀비", EnemyKind.Zombie, EnemyBehavior.MeleeChaser, new Color(0.25f, 0.3f, 0.45f), 1.05f,
                60f, 1.2f, 3f, 15f, 1.7f, 1.4f, 0.2f, 99, 0f, 50, ("helmetHits", 1), ("armoredBody", true));

            // 사람: 어느 부위든 피해 (머리 x2), 물지 않음, 넘어지지 않음, 좀비와 싸움
            var human = new (string, object)[] { ("headshotOnly", false), ("headDamageMultiplier", 2f), ("canBeKnockedDown", false), ("fightsZombies", true), ("hearingMultiplier", 0.8f) };
            db.hGuardMelee = Enemy("Human_GuardMelee", "편의점 생존자", EnemyKind.Human, EnemyBehavior.MeleeChaser, new Color(0.3f, 0.45f, 0.7f), 1f,
                90f, 1.5f, 3.8f, 15f, 1.8f, 1.2f, 0f, 99, 0f, 30, Concat(human, ("sightRange", 18f), ("startsHostile", false), ("dropTable", db.lootHumanDrop)));
            db.hGuardGunner = Enemy("Human_GuardGunner", "총든 생존자", EnemyKind.Human, EnemyBehavior.Shooter, new Color(0.25f, 0.3f, 0.6f), 1f,
                100f, 1.5f, 3.5f, 12f, 2f, 1f, 0f, 99, 0f, 30, Concat(human, ("sightRange", 25f), ("startsHostile", false), ("shootRange", 25f),
                ("shootAccuracy", 0.6f), ("preferredDistance", 10f), ("shotNoiseRadius", 45f), ("dropTable", db.lootHumanDrop)));
            db.hRaider = Enemy("Human_Raider", "약탈자", EnemyKind.Human, EnemyBehavior.Shooter, new Color(0.6f, 0.2f, 0.2f), 1f,
                100f, 1.5f, 3.5f, 12f, 2f, 1.1f, 0f, 99, 0f, 30, Concat(human, ("sightRange", 25f), ("startsHostile", true), ("shootRange", 25f),
                ("shootAccuracy", 0.55f), ("preferredDistance", 10f), ("shotNoiseRadius", 45f), ("dropTable", db.lootHumanDrop)));
            db.hOwner = Enemy("Human_Owner", "집주인", EnemyKind.Human, EnemyBehavior.MeleeChaser, new Color(0.6f, 0.5f, 0.4f), 1f,
                80f, 1.3f, 3.6f, 14f, 1.8f, 1.3f, 0f, 99, 0f, 30, Concat(human, ("startsHostile", false), ("dropTable", db.lootHome)));

            // 외형 (절차적 모델): 피부, 상의, 하의, 체격, 구부정함, 소품
            Color zSkin = new Color(0.62f, 0.7f, 0.58f), hSkin = new Color(0.93f, 0.78f, 0.65f);
            Look(db.zBasic, zSkin, new Color(0.55f, 0.55f, 0.6f), new Color(0.3f, 0.33f, 0.45f));
            Look(db.zFast, new Color(0.7f, 0.68f, 0.55f), new Color(0.75f, 0.3f, 0.25f), new Color(0.2f, 0.2f, 0.22f), 0.85f, 0.3f);
            Look(db.zBig, new Color(0.5f, 0.58f, 0.5f), new Color(0.85f, 0.85f, 0.8f), new Color(0.35f, 0.3f, 0.25f), 1.4f, 0.7f);
            Look(db.zArmed, zSkin, new Color(0.45f, 0.4f, 0.3f), new Color(0.25f, 0.25f, 0.25f), 1.05f, 0.5f, HeldProp.Pipe);
            Look(db.zJumper, new Color(0.58f, 0.55f, 0.65f), new Color(0.3f, 0.3f, 0.35f), new Color(0.2f, 0.2f, 0.25f), 0.85f, 0.9f);
            Look(db.zPolice, zSkin, new Color(0.18f, 0.22f, 0.38f), new Color(0.12f, 0.14f, 0.22f), 1.05f, 0.45f);
            Look(db.hGuardMelee, hSkin, new Color(0.3f, 0.45f, 0.7f), new Color(0.25f, 0.25f, 0.3f), 1f, 0f, HeldProp.Bat);
            Look(db.hGuardGunner, hSkin, new Color(0.25f, 0.32f, 0.25f), new Color(0.3f, 0.3f, 0.25f), 1f, 0f, HeldProp.Pistol);
            Look(db.hRaider, new Color(0.85f, 0.7f, 0.58f), new Color(0.15f, 0.15f, 0.15f), new Color(0.35f, 0.3f, 0.25f), 1.05f, 0f, HeldProp.Rifle);
            Look(db.hOwner, hSkin, new Color(0.7f, 0.6f, 0.45f), new Color(0.3f, 0.3f, 0.35f), 1.1f, 0.1f, HeldProp.Knife);
        }

        private static void Look(EnemyData e, Color skin, Color shirt, Color pants, float girth = 1f, float hunch = 0.5f, HeldProp prop = HeldProp.None)
        {
            Edit(e, so =>
            {
                Set(so, "skinColor", skin);
                Set(so, "shirtColor", shirt);
                Set(so, "pantsColor", pants);
                Set(so, "girth", girth);
                Set(so, "hunch", hunch);
                Set(so, "heldProp", prop);
            });
        }

        private static (string, object)[] Concat((string, object)[] a, params (string, object)[] b)
        {
            var list = new List<(string, object)>(a);
            list.AddRange(b);
            return list.ToArray();
        }

        #endregion

        #region 프리팹

        private ItemPickup BuildPickupPrefab()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Pickup";
            go.transform.localScale = Vector3.one * 0.3f;
            var pickup = go.AddComponent<ItemPickup>();
            Edit(pickup, so => Set(so, "visual", go.GetComponent<Renderer>()));

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/Pickup.prefab");
            DestroyImmediate(go);
            return prefab.GetComponent<ItemPickup>();
        }

        private GameObject BuildProjectilePrefab(string name, PrimitiveType shape, Vector3 scale, Color color, ProjectileEffect effect, bool impact, float noise,
            SoundId impactSound = SoundId.GlassBreak)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = name;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mat($"M_{name}", color);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var proj = go.AddComponent<ThrownExplosive>();
            Edit(proj, so =>
            {
                Set(so, "effect", effect);
                Set(so, "detonateOnImpact", impact);
                Set(so, "noiseRadius", noise);
                Set(so, "impactSound", impactSound);
            });

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
            DestroyImmediate(go);
            return prefab;
        }

        private EnemyController BuildEnemyPrefab(ItemPickup pickupPrefab, Material mat, Material gearMat)
        {
            var root = new GameObject("Enemy");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.angularSpeed = 540f;
            agent.acceleration = 14f;
            agent.enabled = false; // 위치 확정 후 EnemyController.Initialize 에서 켠다

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            // 몸통은 허리 위만 (다리 판정과 겹치지 않도록)
            var body = Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 1.12f, 0f), new Vector3(0.7f, 0.4f, 0.7f), mat);
            AddHitbox(body, HitZone.Body);

            var head = Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.72f, 0f), Vector3.one * 0.42f, mat);
            head.GetComponent<SphereCollider>().radius = 0.6f; // 헤드샷 판정 약간 넉넉하게
            AddHitbox(head, HitZone.Head);

            var armL = Prim(PrimitiveType.Cube, "ArmL", visual, new Vector3(-0.42f, 1.25f, 0.3f), new Vector3(0.14f, 0.14f, 0.65f), mat);
            AddHitbox(armL, HitZone.Arm);
            var armR = Prim(PrimitiveType.Cube, "ArmR", visual, new Vector3(0.42f, 1.25f, 0.3f), new Vector3(0.14f, 0.14f, 0.65f), mat);
            AddHitbox(armR, HitZone.Arm);

            // 다리: 맞으면 넘어진다
            var legL = Prim(PrimitiveType.Cube, "LegL", visual, new Vector3(-0.17f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.24f), mat);
            AddHitbox(legL, HitZone.Leg);
            var legR = Prim(PrimitiveType.Cube, "LegR", visual, new Vector3(0.17f, 0.4f, 0f), new Vector3(0.24f, 0.8f, 0.24f), mat);
            AddHitbox(legR, HitZone.Leg);

            // 경찰 장비 (콜라이더 없음, 데이터에 따라 켜짐)
            var helmet = Prim(PrimitiveType.Cube, "Helmet", head.transform, new Vector3(0f, 0.35f, 0f), new Vector3(1.15f, 0.55f, 1.15f), gearMat);
            DestroyImmediate(helmet.GetComponent<Collider>());
            helmet.SetActive(false);
            var vest = Prim(PrimitiveType.Cube, "Vest", body.transform, Vector3.zero, new Vector3(1.08f, 1.6f, 1.08f), gearMat);
            DestroyImmediate(vest.GetComponent<Collider>());
            vest.SetActive(false);

            var eye = new GameObject("Eye").transform;
            eye.SetParent(visual, false);
            eye.localPosition = new Vector3(0f, 1.72f, 0.05f);

            var ec = root.AddComponent<EnemyController>();
            var renderers = new[]
            {
                body.GetComponent<Renderer>(), head.GetComponent<Renderer>(), armL.GetComponent<Renderer>(),
                armR.GetComponent<Renderer>(), legL.GetComponent<Renderer>(), legR.GetComponent<Renderer>()
            };
            Edit(ec, so =>
            {
                Set(so, "eye", eye);
                Set(so, "visualRoot", visual);
                Set(so, "pickupPrefab", pickupPrefab);
                Set(so, "helmetVisual", helmet);
                Set(so, "vestVisual", vest);
                SetList(so, "bodyRenderers", renderers.Length, (el, i) => SetProp(el, renderers[i], "bodyRenderers"));
            });

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Enemy.prefab");
            DestroyImmediate(root);
            return prefab.GetComponent<EnemyController>();
        }

        private static void AddHitbox(GameObject go, HitZone zone)
        {
            var hb = go.AddComponent<Hitbox>();
            Edit(hb, so => Set(so, "zone", zone));
        }

        #endregion

        #region 에셋 헬퍼

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material Mat(string file, Color color)
        {
            string path = $"{MatDir}/{file}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(DefaultShader());
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color; // URP Lit(_BaseColor) / Standard(_Color) 모두 MainColor 로 매핑
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Shader cachedShader;

        // 현재 렌더 파이프라인의 기본 셰이더 (임시 큐브의 기본 머티리얼에서 가져옴)
        private static Shader DefaultShader()
        {
            if (cachedShader != null) return cachedShader;
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mat = temp.GetComponent<Renderer>().sharedMaterial;
            cachedShader = mat != null ? mat.shader : null;
            DestroyImmediate(temp);
            if (cachedShader == null) cachedShader = Shader.Find("Universal Render Pipeline/Lit");
            if (cachedShader == null) cachedShader = Shader.Find("Standard");
            return cachedShader;
        }

        private ItemData Item(string file, string displayName, ItemCategory cat, float weight, float volume, Color color, int score, string desc,
            params (string key, object value)[] extra)
        {
            var item = LoadOrCreate<ItemData>($"{DataDir}/Items/{file}.asset");
            Edit(item, so =>
            {
                Set(so, "displayName", displayName);
                Set(so, "description", desc);
                Set(so, "category", cat);
                Set(so, "weight", weight);
                Set(so, "volume", volume);
                Set(so, "worldColor", color);
                Set(so, "scoreValue", score);
                Set(so, "icon", IconFor(file));
                foreach (var (key, value) in extra) Set(so, key, value);
            });
            return item;
        }

        private WeaponData Weapon(string file, string displayName, WeaponType type, float damage, float range, float cooldown, float noise, float stamina,
            float weight, float volume, Color color, int score, string desc, params (string key, object value)[] extra)
        {
            var w = LoadOrCreate<WeaponData>($"{DataDir}/Weapons/{file}.asset");
            Edit(w, so =>
            {
                Set(so, "displayName", displayName);
                Set(so, "description", desc);
                Set(so, "category", ItemCategory.Weapon);
                Set(so, "weight", weight);
                Set(so, "volume", volume);
                Set(so, "worldColor", color);
                Set(so, "scoreValue", score);
                Set(so, "icon", IconFor(file));
                Set(so, "weaponType", type);
                Set(so, "damage", damage);
                Set(so, "range", range);
                Set(so, "cooldown", cooldown);
                Set(so, "noiseRadius", noise);
                Set(so, "staminaCost", stamina);
                foreach (var (key, value) in extra) Set(so, key, value);
            });
            return w;
        }

        private CraftRecipe Recipe(string file, string displayName, ItemData output, (ItemData item, int count)[] inputs, params ItemData[] tools)
        {
            var r = LoadOrCreate<CraftRecipe>($"{DataDir}/Recipes/{file}.asset");
            Edit(r, so =>
            {
                Set(so, "displayName", displayName);
                Set(so, "output", output);
                Set(so, "outputCount", 1);
                SetList(so, "inputs", inputs.Length, (el, i) =>
                {
                    Rel(el, "item", inputs[i].item);
                    Rel(el, "count", inputs[i].count);
                });
                SetList(so, "tools", tools.Length, (el, i) => SetProp(el, tools[i], "tools"));
            });
            return r;
        }

        private EnemyData Enemy(string file, string displayName, EnemyKind kind, EnemyBehavior behavior, Color color, float scale,
            float hp, float walk, float chase, float damage, float attackRange, float attackCooldown, float bite, int minThreat, float spawnWeight, int xp,
            params (string key, object value)[] extra)
        {
            var e = LoadOrCreate<EnemyData>($"{DataDir}/Enemies/{file}.asset");
            Edit(e, so =>
            {
                Set(so, "displayName", displayName);
                Set(so, "kind", kind);
                Set(so, "behavior", behavior);
                Set(so, "color", color);
                Set(so, "bodyScale", scale);
                Set(so, "maxHealth", hp);
                Set(so, "headshotOnly", kind == EnemyKind.Zombie);
                Set(so, "walkSpeed", walk);
                Set(so, "chaseSpeed", chase);
                Set(so, "attackDamage", damage);
                Set(so, "attackRange", attackRange);
                Set(so, "attackCooldown", attackCooldown);
                Set(so, "biteChance", bite);
                Set(so, "minThreatLevel", minThreat);
                Set(so, "spawnWeight", spawnWeight);
                Set(so, "xpReward", xp);
                foreach (var (key, value) in extra) Set(so, key, value);
            });
            return e;
        }

        private LootTable Loot(string file, params (ItemData item, int min, int max, float chance)[] entries)
        {
            var table = LoadOrCreate<LootTable>($"{DataDir}/Loot/{file}.asset");
            Edit(table, so => SetList(so, "entries", entries.Length, (el, i) =>
            {
                Rel(el, "item", entries[i].item);
                Rel(el, "minCount", entries[i].min);
                Rel(el, "maxCount", entries[i].max);
                Rel(el, "chance", entries[i].chance);
            }));
            return table;
        }

        // SerializedObject 로 private [SerializeField] 값을 설정
        private static void Edit(UnityEngine.Object target, Action<SerializedObject> apply)
        {
            var so = new SerializedObject(target);
            apply(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        private static void Set(SerializedObject so, string name, object value)
        {
            var p = so.FindProperty(name);
            if (p == null)
            {
                Debug.LogError($"[ZombieDice] 프로퍼티 없음: {so.targetObject.GetType().Name}.{name}");
                return;
            }
            SetProp(p, value, name);
        }

        private static void Rel(SerializedProperty element, string name, object value)
        {
            var p = element.FindPropertyRelative(name);
            if (p == null)
            {
                Debug.LogError($"[ZombieDice] 하위 프로퍼티 없음: {element.propertyPath}.{name}");
                return;
            }
            SetProp(p, value, name);
        }

        private static void SetList(SerializedObject so, string name, int count, Action<SerializedProperty, int> fill)
        {
            var p = so.FindProperty(name);
            if (p == null || !p.isArray)
            {
                Debug.LogError($"[ZombieDice] 리스트 프로퍼티 없음: {so.targetObject.GetType().Name}.{name}");
                return;
            }
            p.arraySize = count;
            for (int i = 0; i < count; i++) fill(p.GetArrayElementAtIndex(i), i);
        }

        private static void SetIntArray(SerializedProperty p, int[] values)
        {
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).intValue = values[i];
        }

        private static void SetProp(SerializedProperty p, object value, string debugName)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Float: p.floatValue = Convert.ToSingle(value); break;
                case SerializedPropertyType.Integer: p.intValue = Convert.ToInt32(value); break;
                case SerializedPropertyType.Boolean: p.boolValue = (bool)value; break;
                case SerializedPropertyType.String: p.stringValue = (string)value; break;
                case SerializedPropertyType.Enum: p.intValue = Convert.ToInt32(value); break;
                case SerializedPropertyType.Color: p.colorValue = (Color)value; break;
                case SerializedPropertyType.Vector2: p.vector2Value = (Vector2)value; break;
                case SerializedPropertyType.Vector3: p.vector3Value = (Vector3)value; break;
                case SerializedPropertyType.ObjectReference: p.objectReferenceValue = value as UnityEngine.Object; break;
                default:
                    Debug.LogError($"[ZombieDice] 지원하지 않는 타입: {debugName} ({p.propertyType})");
                    break;
            }
        }

        #endregion
    }
}
