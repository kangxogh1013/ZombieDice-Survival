using System;
using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ZombieDice.EditorTools
{
    /// <summary>
    /// 그레이박스 테스트 씬 배치 + UI 생성.
    /// 지도 구조: 중앙대로(가로), 연구단지로(가로, 북), 남부로(가로, 남, 동쪽 끝에 대피소), 호수로(세로, 동), 병원로(세로, 서)
    /// </summary>
    public partial class ZombieDiceSetupWindow
    {
        private DB db;
        private GameSession session;
        private GameClock clock;
        private Transform levelRoot, propsRoot, enemiesRoot, markersRoot, roadsRoot;

        private enum Side { North, South, East, West }

        private struct Room
        {
            public Transform root;
            public Vector3 center;
            public Vector3 doorPos;
            public Vector3 outward;   // 문 바깥 방향
            public Side side;
            public float doorWidth;
            public Vector3 Outside(float d) => doorPos + outward * d;
            public Vector3 Inside(float d) => doorPos - outward * d;
        }

        private void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            db = BuildData();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 조명 (GameClock 이 시간에 따라 회전/밝기 조절)
            var sunGO = new GameObject("Sun");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            BuildSky();

            levelRoot = new GameObject("Level (NavMesh)").transform;
            propsRoot = new GameObject("Props").transform;
            roadsRoot = new GameObject("Roads").transform;
            enemiesRoot = new GameObject("Enemies").transform;
            markersRoot = new GameObject("MapMarkers").transform;

            var systems = new GameObject("GameSystems");
            session = systems.AddComponent<GameSession>();
            clock = systems.AddComponent<GameClock>();
            Edit(clock, so => Set(so, "sun", sun));

            Box("Ground", levelRoot, new Vector3(0f, -0.05f, 0f), new Vector3(240f, 0.1f, 240f), db.ground);

            var player = BuildPlayer(new Vector3(-10f, 0.05f, -1f), 0f);
            var ctx = player.GetComponent<PlayerContext>();
            Edit(session, so =>
            {
                Set(so, "player", ctx);
                Set(so, "clock", clock);
                Set(so, "vaccineItem", db.vaccine);
            });

            BuildRoads();
            var quest = systems.AddComponent<VaccineQuest>();
            var shelterMarker = Marker("대피소 (구 체육관)", new Vector3(92f, 0f, -60f), new Color(0.2f, 0.8f, 0.3f), false);

            BuildApartment(quest, shelterMarker);
            BuildStore(quest);
            BuildPoliceStation(quest, shelterMarker);
            BuildGunShop();
            BuildShootingRange();
            BuildHospital();
            BuildLab(quest, ctx);
            BuildShelter();
            BuildExtraHouses();
            BuildSigns();
            BuildStreets();
            FurnishAll();
            PlaceStreetZombies();

            BakeNavMesh();
            BuildDirector(systems, player.transform);
            var creation = BuildCharacterCreation(systems, ctx);
            BuildIntro(systems, ctx, creation);
            var save = BuildSystemsV3(systems, ctx);
            var canvas = BuildUI(ctx);
            BuildMenusAndHud(canvas, ctx, creation, save);
            AssignSaveIds();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ZombieDice] 테스트 씬 생성 완료: {ScenePath}");
        }

        #region 도로 / 표지판

        private void BuildRoads()
        {
            Road("중앙대로", new Vector3(0f, 0f, -10f), 90f, 220f);
            Road("연구단지로", new Vector3(0f, 0f, 55f), 90f, 220f);
            Road("남부로", new Vector3(-13f, 0f, -60f), 90f, 194f);   // 동쪽 끝 = 구 체육관
            Road("호수로", new Vector3(25f, 0f, 0f), 0f, 220f);
            Road("병원로", new Vector3(-30f, 0f, 0f), 0f, 220f);
        }

        private void Road(string roadName, Vector3 center, float yaw, float length)
        {
            const float width = 8f;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"Road_{roadName}";
            DestroyImmediate(go.GetComponent<Collider>()); // 바닥은 Ground 가 담당
            go.transform.SetParent(roadsRoot);
            go.transform.SetPositionAndRotation(center + Vector3.up * 0.01f, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = new Vector3(width, 0.02f, length);
            go.GetComponent<Renderer>().sharedMaterial = db.road;
            FitUV(go, 8f); // 가로 8m = 텍스처 1장 (차선이 도로 폭에 맞음)

            var road = go.AddComponent<MapRoad>();
            Edit(road, so =>
            {
                Set(so, "roadName", roadName);
                Set(so, "length", length);
                Set(so, "width", width);
            });
        }

        private void BuildSigns()
        {
            Sign(new Vector3(20f, 0f, -15f), 0f, "호수로  |  중앙대로\n남쪽 > 남부로");
            Sign(new Vector3(-35f, 0f, -15f), 0f, "병원로  |  중앙대로");
            Sign(new Vector3(20f, 0f, 50f), 0f, "호수로  |  연구단지로");
            Sign(new Vector3(-35f, 0f, 50f), 0f, "병원로  |  연구단지로");
            Sign(new Vector3(20f, 0f, -55f), 0f, "남부로  |  호수로\n동쪽 끝 > 구 체육관");
            Sign(new Vector3(-6f, 0f, -5f), 0f, "중앙대로\n성안 아파트");
            Sign(new Vector3(80f, 0f, -55f), 90f, "구 체육관 - 임시 대피소\n개방 06:00 / 18:00");
        }

        private void Sign(Vector3 pos, float yaw, string text)
        {
            var root = new GameObject("Sign").transform;
            root.SetParent(propsRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            post.name = "Post";
            post.transform.SetParent(root, false);
            post.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            post.transform.localScale = new Vector3(0.12f, 2.4f, 0.12f);
            post.GetComponent<Renderer>().sharedMaterial = db.prop;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Board";
            board.transform.SetParent(root, false);
            board.transform.localPosition = new Vector3(0f, 2.4f, 0f);
            board.transform.localScale = new Vector3(3f, 1f, 0.08f);
            board.GetComponent<Renderer>().sharedMaterial = db.sign;

            // 앞뒤 양면 글자
            for (int i = 0; i < 2; i++)
            {
                var textGO = new GameObject(i == 0 ? "TextFront" : "TextBack");
                textGO.transform.SetParent(root, false);
                textGO.transform.localPosition = new Vector3(0f, 2.4f, i == 0 ? -0.06f : 0.06f);
                textGO.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 0f : 180f, 0f);
                var tmp = textGO.AddComponent<TextMeshPro>();
                if (koreanFont != null) tmp.font = koreanFont;
                tmp.text = text;
                tmp.fontSize = 2.6f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.rectTransform.sizeDelta = new Vector2(2.9f, 0.95f);
            }
        }

        #endregion

        #region 건물

        private void BuildApartment(VaccineQuest quest, MapMarker shelterMarker)
        {
            // 플레이어 집
            var home = BuildRoom("Apt_Home", "성안 아파트 (우리 집)", new Color(0.6f, 0.8f, 1f), new Vector3(-10f, 0f, 0f), 8f, 8f, Side.South, revealed: true, style: RoomStyle.Home, roof: false);
            CreateDoor(home, DoorLock.None, "Home", "현관문");

            Box("Counter", home.root, new Vector3(-12.6f, 0.4f, 1.5f), new Vector3(1.4f, 0.8f, 3f), db.prop);

            // 기획: 식칼, 망치, 옷걸이 봉, 수건+테이프(방어구 제작), 식량, 라이터, 손전등, 가방
            PlacePickup(db.knife, 1, new Vector3(-12.6f, 0.8f, 0.4f));
            PlacePickup(db.hammer, 1, new Vector3(-12.6f, 0.8f, 1.5f));
            PlacePickup(db.ramen, 2, new Vector3(-12.6f, 0.8f, 2.6f));
            PlacePickup(db.hangerRod, 1, new Vector3(-6.8f, 0f, 3f));
            PlacePickup(db.towel, 2, new Vector3(-6.8f, 0f, 1.8f));
            PlacePickup(db.backpack, 1, new Vector3(-7.5f, 0f, -2.8f));
            PlacePickup(db.bottle, 2, new Vector3(-12.8f, 0f, -0.8f));

            Container("냉장고", new Vector3(-13.3f, 1f, -2.6f), new Vector3(0.9f, 2f, 0.9f), db.prop, null, 0f,
                (db.rice, 1), (db.tuna, 1), (db.spam, 1));
            Container("서랍장", new Vector3(-6.7f, 0.5f, -0.4f), new Vector3(0.6f, 1f, 1.6f), db.prop, null, 0f,
                (db.lighter, 1), (db.flashlight, 1), (db.bandage, 2), (db.tape, 1), (db.cloth, 1));

            // 이웃집 A: 문고리 잠김 + 집주인 (조우: 싸움 / 회피)
            var aptA = BuildRoom("Apt_NeighborA", "옆집", new Color(0.75f, 0.7f, 0.6f), new Vector3(0f, 0f, 0f), 8f, 8f, Side.South, style: RoomStyle.Home, roof: false);
            CreateDoor(aptA, DoorLock.Handle, "NeighborA", "옆집 문");
            var owner = PlaceEnemy(db.hOwner, new Vector3(0f, 0f, 1.8f), 180f, false, 2f);
            Container("수납장", new Vector3(2.9f, 0.5f, 2.9f), new Vector3(1.2f, 1f, 0.8f), db.prop, db.lootHome, 0f);
            PlacePickup(db.crowbar, 1, new Vector3(-2.8f, 0f, 2.6f));

            var enc = Zone<HumanEncounter>("Encounter_NeighborA", aptA.center + new Vector3(0f, 1f, 0.6f), new Vector3(7.2f, 2f, 6.2f));
            Edit(enc, so =>
            {
                SetList(so, "members", 1, (el, i) => SetProp(el, owner, "members"));
                Set(so, "trigger", EncounterTrigger.EnterZone);
                Set(so, "groupName", "옆집 주인");
                Set(so, "description", "옆집 주인이 망치를 들고 노려본다. \"나가!\"");
                Set(so, "allowNegotiation", false);
                Set(so, "retreatPoint", RetreatPoint(aptA.Outside(2f), aptA.outward));
            });

            // 이웃집 B: 문고리 잠김, 해머, 라디오 (대피소 위치 + 연구소 단서), 시체
            var aptB = BuildRoom("Apt_NeighborB", "옆옆집", new Color(0.75f, 0.7f, 0.6f), new Vector3(10f, 0f, 0f), 8f, 8f, Side.South, style: RoomStyle.Home, roof: false);
            CreateDoor(aptB, DoorLock.Handle, "NeighborB", "옆옆집 문");
            Container("옷장", new Vector3(12.9f, 0.9f, 2.6f), new Vector3(0.8f, 1.8f, 1.6f), db.prop, db.lootHome, 0f);
            Container("주방 찬장", new Vector3(7.1f, 0.5f, 2.9f), new Vector3(1.4f, 1f, 0.8f), db.prop, db.lootHome, 0f);
            PlacePickup(db.sledge, 1, new Vector3(10f, 0f, 2.8f));
            Corpse(new Vector3(8f, 0f, -1.5f), "이웃의 시체 발견");

            Box("RadioTable", aptB.root, new Vector3(12.8f, 0.4f, -1f), new Vector3(0.8f, 0.8f, 1.2f), db.prop);
            Hint("라디오", "듣기", new Vector3(12.8f, 0.95f, -1f), new Vector3(0.4f, 0.25f, 0.2f),
                "...임시 대피소는 남부로 동쪽 끝 구 체육관입니다... 국립 바이러스 연구소 연구원 일부가 연구단지로 쪽에 남아 백신을... (잡음)",
                "대피소: 남부로 동쪽 끝 구 체육관. 연구원들이 연구단지로 쪽 연구소에 남아 있다",
                quest, "lab_road", shelterMarker, "지도[M]에 대피소 위치가 표시되었다");

            BuildApartmentUpper(quest);
        }

        private void BuildStore(VaccineQuest quest)
        {
            var store = BuildRoom("ConvenienceStore", "편의점", new Color(1f, 0.75f, 0.3f), new Vector3(0f, 0f, -24f), 16f, 10f, Side.North, style: RoomStyle.Store);
            CreateDoor(store, DoorLock.None, "Store", "편의점 문");

            Container("식품 진열대 A", new Vector3(-5f, 0.6f, -25f), new Vector3(1f, 1.2f, 5f), db.prop, db.lootMart, 0f);
            Container("식품 진열대 B", new Vector3(0f, 0.6f, -26f), new Vector3(1f, 1.2f, 4f), db.prop, db.lootMart, 0f);
            Container("식품 진열대 C", new Vector3(5f, 0.6f, -25f), new Vector3(1f, 1.2f, 5f), db.prop, db.lootMart, 0f);

            // 신문 (연구소 단서)
            Box("StoreCounter", store.root, new Vector3(6.5f, 0.5f, -21f), new Vector3(2f, 1f, 0.8f), db.prop);
            Hint("신문", "읽기", new Vector3(6.5f, 1.05f, -21f), new Vector3(0.5f, 0.05f, 0.35f),
                "<호외> 국립 바이러스 연구소, 하얀 외벽의 큰 건물... 연구단지로 북쪽 연구 단지 한가운데...",
                "연구소는 하얀 외벽의 큰 건물. 연구단지로 북쪽 연구 단지 한가운데",
                quest, "lab_white", null, null);

            // 늘 사람이 있다. 발견되면 조우 (싸움 / 협상 / 회피). 웅크려서 몰래 훔칠 수도 있다
            var m1 = PlaceEnemy(db.hGuardMelee, new Vector3(-3f, 0f, -27.5f), 0f, true, 3f);
            var m2 = PlaceEnemy(db.hGuardMelee, new Vector3(3f, 0f, -22.5f), 90f, true, 3f);
            var g1 = PlaceEnemy(db.hGuardGunner, new Vector3(6.5f, 0f, -27.5f), 0f, true, 2f);

            var groupGO = new GameObject("Encounter_Store");
            groupGO.transform.SetParent(propsRoot);
            groupGO.transform.position = store.center;
            var group = groupGO.AddComponent<HumanEncounter>();
            var members = new[] { m1, m2, g1 };
            Edit(group, so =>
            {
                SetList(so, "members", members.Length, (el, i) => SetProp(el, members[i], "members"));
                Set(so, "trigger", EncounterTrigger.Spotted);
                Set(so, "groupName", "편의점 생존자들");
                Set(so, "description", "생존자들이 식량 진열대를 지키고 있다. \"여긴 우리 구역이야.\"");
                Set(so, "allowNegotiation", true);
                Set(so, "negotiationFoodCost", 1);
                Set(so, "retreatPoint", RetreatPoint(store.Outside(4f), store.outward));
            });
        }

        private void BuildPoliceStation(VaccineQuest quest, MapMarker shelterMarker)
        {
            var ps = BuildRoom("PoliceStation", "경찰서", new Color(0.4f, 0.55f, 1f), new Vector3(45f, 0f, 25f), 16f, 12f, Side.West, style: RoomStyle.Police);
            CreateDoor(ps, DoorLock.None, "Police", "경찰서 정문");

            // 무기고: 안쪽 방, 철문 (빠루 또는 열쇠)
            var armory = BuildRoom("Armory", null, Color.clear, new Vector3(49.5f, 0f, 27.5f), 5f, 5f, Side.West, style: RoomStyle.Armory, roof: false);
            var steel = CreateDoor(armory, DoorLock.Steel, "Armory", "무기고 철문");
            Edit(steel, so => Set(so, "keyItem", db.armoryKey));

            // 기획: 권총 3 (S&W M60), 6탄창분(5발 x 6 = 30발), 삼단봉, 방패, 보호구. 15분 지나면 없음
            Container("무기고 선반", new Vector3(51f, 1f, 28.5f), new Vector3(1.2f, 2f, 2f), db.prop, null, 15f,
                (db.m60, 3), (db.ammo38, 30), (db.baton, 1), (db.riotShield, 1), (db.policeVest, 1));
            Container("사물함", new Vector3(51.5f, 1f, 21f), new Vector3(1.5f, 2f, 2.5f), db.prop, db.lootHome, 0f);

            // 무전기 (대피소 위치 + 연구소 단서)
            Box("Desk", ps.root, new Vector3(42f, 0.4f, 21f), new Vector3(2f, 0.8f, 1f), db.prop);
            Hint("무전기", "듣기", new Vector3(42f, 0.95f, 21f), new Vector3(0.15f, 0.3f, 0.1f),
                "...전 대원 남부로 동쪽 끝 구 체육관으로 집결... 연구소 경비 철수, 연구소 정문은 남쪽, 호수로와 병원로 사이...",
                "경찰 무전: 대피소는 남부로 동쪽 끝 구 체육관. 연구소 정문은 남쪽, 호수로와 병원로 사이",
                quest, "lab_between", shelterMarker, "지도[M]에 대피소 위치가 표시되었다");

            // 좀비가 된 경찰 3명 (헬멧 + 방탄복). 1명이 무기고 열쇠를 가지고 있다
            var keyHolder = PlaceEnemy(db.zPolice, new Vector3(42f, 0f, 28f), 270f, true, 4f);
            Edit(keyHolder, so => SetList(so, "extraDrops", 1, (el, i) =>
            {
                Rel(el, "item", db.armoryKey);
                Rel(el, "count", 1);
            }));
            keyHolder.name = "Zombie_Police (열쇠)";
            PlaceEnemy(db.zPolice, new Vector3(46f, 0f, 21f), 0f, true, 4f);
            PlaceEnemy(db.zPolice, new Vector3(34f, 0f, 22f), 90f, true, 6f);

            var zone = Zone<TriggerZone>("Zone_Police", ps.Inside(1.5f) + Vector3.up, new Vector3(2f, 2f, 4f));
            Edit(zone, so => Set(so, "enterMessage", "경찰서 - 무기고는 철문으로 잠겨 있다. 빠루나 열쇠가 필요하다 (15분 지나면 누군가 털어간다)"));
        }

        private void BuildGunShop()
        {
            var shop = BuildRoom("GunShop", "총포상", new Color(1f, 0.5f, 0.3f), new Vector3(45f, 0f, -30f), 10f, 8f, Side.West, style: RoomStyle.GunShop);
            CreateDoor(shop, DoorLock.None, "GunShop", "총포상 문");

            Box("ShopCounter", shop.root, new Vector3(46f, 0.5f, -30f), new Vector3(0.8f, 1f, 5f), db.prop);

            var trader = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            trader.name = "GunShopTrader";
            trader.transform.SetParent(propsRoot);
            trader.transform.position = new Vector3(47.2f, 1f, -30f);
            trader.GetComponent<Renderer>().sharedMaterial = db.trader;
            var gst = trader.AddComponent<GunShopTrader>();

            // 기본 가격: 총 2~5 (고급 총은 재고 1), 탄약 16발 = 식량 1. 위협 단계마다 +1 (최대 2배)
            var offers = new (ItemData item, int count, int cost, int stock)[]
            {
                (db.m10, 1, 2, -1), (db.rem870, 1, 3, -1), (db.ak47, 1, 5, 1), (db.ppsh41, 1, 5, 1),
                (db.machete, 1, 2, -1), (db.grenade, 1, 2, 2),
                (db.ammo38, 16, 1, -1), (db.ammo12g, 16, 1, -1), (db.ammo762x39, 16, 1, -1), (db.ammo762x25, 16, 1, -1)
            };
            Edit(gst, so =>
            {
                Set(so, "session", session);
                SetList(so, "offers", offers.Length, (el, i) =>
                {
                    Rel(el, "item", offers[i].item);
                    Rel(el, "count", offers[i].count);
                    Rel(el, "foodCost", offers[i].cost);
                    Rel(el, "stock", offers[i].stock);
                });
            });

            // 총포상 근처 약탈자 (적대)
            PlaceEnemy(db.hRaider, new Vector3(33f, 0f, -38f), 0f, true, 5f);
        }

        private void BuildShootingRange()
        {
            var range = BuildRoom("ShootingRange", "사격장", new Color(1f, 0.85f, 0.4f), new Vector3(-45f, 0f, -30f), 18f, 10f, Side.East, style: RoomStyle.Range);
            CreateDoor(range, DoorLock.None, "Range", "사격장 문");

            // 기획: 권총(M10), 샷건(870), AK-47 / 권총 3번 장전분(18), 샷건 32발, AK 6탄창(180). 20분 지나면 없음
            Container("사격장 보관함", new Vector3(-38f, 0.6f, -33.5f), new Vector3(2f, 1.2f, 1f), db.prop, null, 20f,
                (db.m10, 1), (db.rem870, 1), (db.ak47, 1), (db.ammo38, 18), (db.ammo12g, 32), (db.ammo762x39, 180));

            for (int i = 0; i < 4; i++)
                Box($"Target_{i}", range.root, new Vector3(-52.5f, 1f, -33f + i * 2f), new Vector3(0.2f, 2f, 1f), db.prop);

            var zone = Zone<TriggerZone>("Zone_Range", range.Inside(1.5f) + Vector3.up, new Vector3(2f, 2f, 4f));
            Edit(zone, so => Set(so, "enterMessage", "사격장 - 보관함에 총기가 남아 있을지도 (20분)"));

            PlaceEnemy(db.zBasic, new Vector3(-48f, 0f, -27f), 0f, true, 4f);
        }

        private void BuildHospital()
        {
            var hos = BuildRoom("Hospital", "병원", new Color(1f, 0.45f, 0.45f), new Vector3(-45f, 0f, 30f), 18f, 14f, Side.East, style: RoomStyle.Hospital);
            CreateDoor(hos, DoorLock.None, "Hospital", "병원 문");

            Container("약품 선반 A", new Vector3(-52.5f, 0.8f, 35.5f), new Vector3(2f, 1.6f, 1f), db.prop, db.lootHospital, 0f);
            Container("약품 선반 B", new Vector3(-52.5f, 0.8f, 24.5f), new Vector3(2f, 1.6f, 1f), db.prop, db.lootHospital, 0f);
            Container("응급 카트", new Vector3(-45f, 0.5f, 35.5f), new Vector3(1.2f, 1f, 0.8f), db.prop, db.lootHospital, 0f);
            Container("진료실 서랍", new Vector3(-45f, 0.5f, 24.5f), new Vector3(1.2f, 1f, 0.8f), db.prop, db.lootHospital, 0f);

            PlaceEnemy(db.zBasic, new Vector3(-48f, 0f, 30f), 0f, true, 5f);
            PlaceEnemy(db.zBasic, new Vector3(-42f, 0f, 33f), 90f, true, 5f);
            PlaceEnemy(db.zBasic, new Vector3(-50f, 0f, 26f), 180f, true, 5f);
            PlaceEnemy(db.zFast, new Vector3(-44f, 0f, 27f), 270f, true, 5f);
            PlaceEnemy(db.zBig, new Vector3(-50f, 0f, 34f), 90f, true, 3f);
            PlaceEnemy(db.zArmed, new Vector3(-40f, 0f, 30f), 90f, true, 4f);
            Corpse(hos.Inside(3f), "병원 입구의 시체 더미");

            var zone = Zone<TriggerZone>("Zone_Hospital", hos.Inside(1.5f) + Vector3.up, new Vector3(2f, 2f, 4f));
            Edit(zone, so => Set(so, "enterMessage", "병원 - 치료 물자가 많지만 좀비도 많다"));
        }

        private void BuildLab(VaccineQuest quest, PlayerContext player)
        {
            var lab = BuildRoom("ResearchLab", "국립 바이러스 연구소", new Color(0.3f, 1f, 0.9f), new Vector3(0f, 0f, 75f), 20f, 14f, Side.South, 2f, matOverride: db.lab, style: RoomStyle.Lab);
            CreateDoor(lab, DoorLock.None, "Lab", "연구소 정문");

            // 2개 이상 단서를 모으면 표시되는 추정 구역 (실제 위치에서 조금 어긋나게)
            var candidate = Marker("연구소 추정 구역", new Vector3(-6f, 0f, 70f), new Color(0.3f, 1f, 0.9f), false);

            var spotA = Container("시료 보관함 A", new Vector3(-8f, 0.6f, 80.5f), new Vector3(1.5f, 1.2f, 1f), db.lab, null, 0f, (db.reagentA, 1), (db.decoyA, 1));
            var spotB = Container("시료 보관함 B", new Vector3(8f, 0.6f, 80.5f), new Vector3(1.5f, 1.2f, 1f), db.lab, null, 0f, (db.reagentB, 1), (db.decoyB, 1));
            var spotC = Container("냉동 보관고 C", new Vector3(8.5f, 1f, 71f), new Vector3(1f, 2f, 1.5f), db.lab, null, 0f, (db.reagentC, 1), (db.decoyA, 1));

            var mA = Marker("수색 A", spotA.transform.position, new Color(0.3f, 1f, 0.9f), false);
            var mB = Marker("수색 B", spotB.transform.position, new Color(0.3f, 1f, 0.9f), false);
            var mC = Marker("수색 C", spotC.transform.position, new Color(0.3f, 1f, 0.9f), false);

            Box("Desk", lab.root, new Vector3(-7.5f, 0.4f, 71f), new Vector3(2f, 0.8f, 1f), db.lab);
            PlacePickup(db.notebook, 1, new Vector3(-7.5f, 0.8f, 71f));

            var required = new ItemData[] { db.reagentA, db.reagentB, db.reagentC };
            var markers = new MapMarker[] { mA, mB, mC };
            Edit(quest, so =>
            {
                Set(so, "player", player);
                Set(so, "notebook", db.notebook);
                Set(so, "vaccineItem", db.vaccine);
                Set(so, "candidateAreaMarker", candidate);
                SetList(so, "requiredItems", required.Length, (el, i) => SetProp(el, required[i], "requiredItems"));
                SetList(so, "searchSpotMarkers", markers.Length, (el, i) => SetProp(el, markers[i], "searchSpotMarkers"));
            });

            var bench = Box("VaccineWorkbench", lab.root, new Vector3(0f, 0.5f, 80.5f), new Vector3(3f, 1f, 1.2f), db.lab);
            var wb = bench.AddComponent<VaccineWorkbench>();
            Edit(wb, so => Set(so, "quest", quest));

            var zone = Zone<TriggerZone>("Zone_Lab", lab.Inside(1.5f) + Vector3.up, new Vector3(4f, 2f, 2f));
            Edit(zone, so =>
            {
                Set(so, "enterMessage", "국립 바이러스 연구소 - 백신을 만들 수 있는 곳");
                Set(so, "objective", "목표: 연구 수첩과 재료 3종을 찾아 작업대에서 백신 제조");
            });
            UnityEventTools.AddPersistentListener(zone.OnPlayerEnter, new UnityAction(quest.RevealSearchSpots));
            EditorUtility.SetDirty(zone);

            PlaceEnemy(db.zBasic, new Vector3(-4f, 0f, 77f), 180f, true, 5f);
            PlaceEnemy(db.zBasic, new Vector3(5f, 0f, 74f), 90f, true, 5f);
            PlaceEnemy(db.zArmed, new Vector3(0f, 0f, 72f), 180f, true, 4f);
            PlaceEnemy(db.zFast, new Vector3(-12f, 0f, 63f), 0f, true, 6f);
        }

        private void BuildShelter()
        {
            // 구 체육관: 서쪽 정문은 닫혀 있고, 정문 앞 구역에서 개방 시간에 탈출
            var gym = BuildRoom("Shelter_OldGym", "구 체육관 (대피소)", new Color(0.3f, 0.9f, 0.4f), new Vector3(92f, 0f, -60f), 14f, 14f, Side.West, 4f, height: 5f, style: RoomStyle.Gym);
            Box("ShelterGate", gym.root, gym.doorPos + Vector3.up * 1.15f, new Vector3(0.3f, 2.3f, 4f), db.shelter);

            var zone = Zone<ShelterZone>("ShelterZone (정문 앞)", gym.Outside(2f) + Vector3.up, new Vector3(4f, 2f, 6f));
            Edit(zone, so => Set(so, "clock", clock));
        }

        private void BuildExtraHouses()
        {
            // 반복 플레이용 랜덤 아이템 집
            var hA = BuildRoom("House_A", "주택", new Color(0.8f, 0.75f, 0.65f), new Vector3(-60f, 0f, -48f), 8f, 8f, Side.South, style: RoomStyle.House);
            CreateDoor(hA, DoorLock.Handle, "HouseA", "주택 문");
            RandomSpot(new Vector3(-62f, 0f, -46f), db.lootHome, 0.8f, 2);
            RandomSpot(new Vector3(-58f, 0f, -50f), db.lootHome, 0.6f, 1);

            var hB = BuildRoom("House_B", "주택", new Color(0.8f, 0.75f, 0.65f), new Vector3(40f, 0f, 63f), 8f, 8f, Side.South, style: RoomStyle.House);
            CreateDoor(hB, DoorLock.None, "HouseB", "주택 문");
            RandomSpot(new Vector3(38f, 0f, 65f), db.lootHome, 0.8f, 2);
            Corpse(new Vector3(42f, 0f, 61f), "주택 안의 시체");

            var shop = BuildRoom("Shop_C", "상가", new Color(0.85f, 0.8f, 0.6f), new Vector3(60f, 0f, -2f), 10f, 8f, Side.South, style: RoomStyle.Shop);
            CreateDoor(shop, DoorLock.Handle, "ShopC", "상가 문");
            RandomSpot(new Vector3(58f, 0f, 0f), db.lootMart, 0.8f, 2);
            RandomSpot(new Vector3(62f, 0f, 0f), db.lootStreet, 0.7f, 2);

            // 거리
            RandomSpot(new Vector3(10f, 0f, -12f), db.lootStreet, 0.6f, 1);
            RandomSpot(new Vector3(26f, 0f, 30f), db.lootStreet, 0.6f, 1);
            RandomSpot(new Vector3(-29f, 0f, -45f), db.lootStreet, 0.6f, 1);
            RandomSpot(new Vector3(50f, 0f, -58f), db.lootStreet, 0.6f, 1);
            Corpse(new Vector3(5f, 0f, -15f), "길가의 시체");
        }

        private void PlaceStreetZombies()
        {
            var points = new[]
            {
                new Vector3(0f, 0f, -12f), new Vector3(-16f, 0f, -10f), new Vector3(14f, 0f, -11f),
                new Vector3(25f, 0f, 8f), new Vector3(-30f, 0f, 12f), new Vector3(25f, 0f, -45f),
                new Vector3(20f, 0f, 55f), new Vector3(-20f, 0f, 55f), new Vector3(60f, 0f, -60f), new Vector3(75f, 0f, -62f)
            };
            for (int i = 0; i < points.Length; i++) PlaceEnemy(db.zBasic, points[i], i * 40f, true, 8f);
        }

        #endregion

        #region 시스템 / 플레이어

        private GameObject BuildPlayer(Vector3 pos, float yaw)
        {
            var go = new GameObject("Player") { tag = "Player" };
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.4f;

            var ctx = go.AddComponent<PlayerContext>();
            go.AddComponent<PlayerInputHandler>();
            var motor = go.AddComponent<PlayerMotor>();
            var stats = go.AddComponent<PlayerStats>();
            go.AddComponent<PlayerConditions>();
            go.AddComponent<PlayerProgression>();
            go.AddComponent<Journal>();
            var inv = go.AddComponent<Inventory>();
            go.AddComponent<PlayerInteractor>();
            var combat = go.AddComponent<PlayerCombat>();
            var view = go.AddComponent<PlayerViewEffects>();
            var crafting = go.AddComponent<PlayerCrafting>();
            go.AddComponent<MapRevealer>();
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;

            var pivot = new GameObject("CameraPivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1.6f, 0f);

            var camGO = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGO.transform.SetParent(pivot, false);
            var cam = camGO.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = 75f;
            camGO.AddComponent<AudioListener>();

            var flashGO = new GameObject("Flashlight");
            flashGO.transform.SetParent(camGO.transform, false);
            flashGO.transform.localPosition = new Vector3(0.2f, -0.2f, 0.2f);
            var flash = flashGO.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.range = 25f;
            flash.spotAngle = 55f;
            flash.intensity = 3f;
            flash.enabled = false;

            // 카메라 연출 (흔들림, 반동, 머리 흔들림)
            var camFx = camGO.AddComponent<CameraFx>();
            Edit(camFx, so => Set(so, "ctx", ctx));

            // 1인칭 손 + 무기 (절차적 모델 / 교체 슬롯)
            var vmGO = new GameObject("ViewModel");
            vmGO.transform.SetParent(camGO.transform, false);
            var muzzleLightGO = new GameObject("MuzzleLight");
            muzzleLightGO.transform.SetParent(vmGO.transform, false);
            var muzzleLight = muzzleLightGO.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.range = 8f;
            muzzleLight.intensity = 3f;
            muzzleLight.color = new Color(1f, 0.75f, 0.4f);
            muzzleLight.enabled = false;
            var vmc = vmGO.AddComponent<ViewModelController>();
            Edit(vmc, so =>
            {
                Set(so, "ctx", ctx);
                Set(so, "muzzleLight", muzzleLight);
                var m = so.FindProperty("materials");
                Rel(m, "metal", db.metalMat);
                Rel(m, "darkMetal", db.gunMetal);
                Rel(m, "wood", db.gunWood);
                Rel(m, "skin", db.skin);
                Rel(m, "sleeve", db.gear);
                Rel(m, "grip", db.tire);
                Rel(m, "red", db.red);
                Rel(m, "glass", db.glass);
                Rel(m, "cloth", db.clothMat);
            });

            Edit(ctx, so =>
            {
                Set(so, "playerCamera", cam);
                Set(so, "session", session);
            });
            Edit(motor, so => Set(so, "cameraPivot", pivot));
            Edit(stats, so => Set(so, "vaccineItem", db.vaccine));
            Edit(inv, so => Set(so, "pickupPrefab", db.pickupPrefab));
            Edit(combat, so => Set(so, "audioSource", audio));
            Edit(view, so => Set(so, "flashlight", flash));

            var recipes = new[] { db.rTowelArmor, db.rMolotov, db.rQuietHammer, db.rFirstAidKit };
            Edit(crafting, so => SetList(so, "recipes", recipes.Length, (el, i) => SetProp(el, recipes[i], "recipes")));
            return go;
        }

        private void BuildDirector(GameObject systems, Transform player)
        {
            var dir = systems.AddComponent<WaveDirector>();
            var entries = new[] { db.zBasic, db.zFast, db.zBig, db.zArmed, db.zJumper };
            Edit(dir, so =>
            {
                Set(so, "session", session);
                Set(so, "player", player);
                Set(so, "enemyPrefab", db.enemyPrefab);
                SetList(so, "entries", entries.Length, (el, i) =>
                {
                    Rel(el, "data", entries[i]);
                    Rel(el, "weightOverride", 0f);
                });
            });
        }

        private CharacterCreation BuildCharacterCreation(GameObject systems, PlayerContext player)
        {
            var cc = systems.AddComponent<CharacterCreation>();
            // 힘, 지구력, 민첩, 정신력, 손재주 (합계 25)
            var jobs = new (string name, int[] stats, (ItemData item, int count)[] items)[]
            {
                ("회사원", new[] { 5, 5, 5, 5, 5 }, new (ItemData, int)[0]),
                ("경찰", new[] { 6, 5, 5, 6, 3 }, new (ItemData, int)[] { (db.baton, 1) }),
                ("간호사", new[] { 3, 4, 5, 6, 7 }, new (ItemData, int)[] { (db.bandage, 2), (db.painkiller, 1) }),
                ("택배기사", new[] { 7, 7, 4, 4, 3 }, new (ItemData, int)[] { (db.backpack, 1) }),
                ("대학생", new[] { 4, 4, 7, 4, 6 }, new (ItemData, int)[] { (db.lighter, 1), (db.flashlight, 1) })
            };
            Edit(cc, so =>
            {
                Set(so, "player", player);
                SetList(so, "jobs", jobs.Length, (el, i) =>
                {
                    Rel(el, "jobName", jobs[i].name);
                    SetIntArray(el.FindPropertyRelative("stats"), jobs[i].stats);
                    var items = el.FindPropertyRelative("startItems");
                    items.arraySize = jobs[i].items.Length;
                    for (int k = 0; k < jobs[i].items.Length; k++)
                    {
                        var it = items.GetArrayElementAtIndex(k);
                        Rel(it, "item", jobs[i].items[k].item);
                        Rel(it, "count", jobs[i].items[k].count);
                    }
                });
            });
            return cc;
        }

        private void BuildIntro(GameObject systems, PlayerContext player, CharacterCreation creation)
        {
            var intro = systems.AddComponent<NewsIntro>();
            var lines = new (string text, float dur, string note)[]
            {
                ("[TV 뉴스] 긴급 속보입니다. 원인 불명의 바이러스가 도심 전역으로 급속히 퍼지고 있습니다.", 4f, ""),
                ("[TV 뉴스] 감염자에게 물리면 감염됩니다. 머리를 공격하지 않으면 쓰러지지 않는다는 제보가 있습니다.", 4.5f,
                    "감염자는 머리를 공격해야 쓰러진다. 물리면 감염"),
                ("[TV 뉴스] 정부는 임시 대피소를 마련했습니다. 호수로를 따라 남쪽으로 내려가 남부로를 만나면, 남부로를 따라 동쪽 끝까지 가십시오. 구 체육관입니다.", 6f,
                    "대피소: 호수로를 따라 남쪽 > 남부로를 따라 동쪽 끝 > 구 체육관"),
                ("[TV 뉴스] 대피소는 매일 오전 6시와 오후 6시에만 문을 엽니다. 시간을 꼭 지켜 주십시오.", 4.5f,
                    "대피소는 06시, 18시에만 문을 연다 (약 3시간)"),
                ("[TV 뉴스] 국립 바이러스 연구소에서는 백신 개발이 막바지에... (지지직)", 4f,
                    "국립 바이러스 연구소에서 백신을 개발 중이었다. 위치는 모름"),
                ("(방송이 끊겼다)", 2f, ""),
                ("[밖에서 비명소리, 유리 깨지는 소리, 짐승 같은 울음소리가 들려온다]", 3.5f, "")
            };
            Edit(intro, so =>
            {
                Set(so, "player", player);
                Set(so, "characterCreation", creation);
                SetList(so, "lines", lines.Length, (el, i) =>
                {
                    Rel(el, "text", lines[i].text);
                    Rel(el, "duration", lines[i].dur);
                    Rel(el, "journalNote", lines[i].note);
                });
            });
        }

        private void BakeNavMesh()
        {
            var surface = levelRoot.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            // 코드로 구운 NavMeshData 는 에셋으로 저장해야 씬에 유지된다
            if (AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath) != null) AssetDatabase.DeleteAsset(NavMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
            EditorUtility.SetDirty(surface);
        }

        #endregion

        #region UI

        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private GameObject BuildUI(PlayerContext player)
        {
            var canvasGO = new GameObject("UI", typeof(RectTransform));
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var t = canvasGO.transform;

            // HUD
            var vignette = Panel(t, "Vignette", Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0f));

            var objective = MakeText(t, "Objective", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -25f), new Vector2(1000f, 60f), 26f, TextAlignmentOptions.TopLeft);
            var time = MakeText(t, "Time", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(800f, 40f), 26f, TextAlignmentOptions.Top);
            Panel(t, "StatusBG", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -80f), new Vector2(580f, 250f), new Color(0f, 0f, 0f, 0.25f));
            var status = MakeText(t, "Status", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -90f), new Vector2(560f, 240f), 23f, TextAlignmentOptions.TopLeft);
            var message = MakeText(t, "Messages", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -80f), new Vector2(800f, 340f), 22f, TextAlignmentOptions.TopRight);
            // 체력 막대(HUDBars)와 신체 도식은 BuildMenusAndHud 에서 아래쪽에 만든다
            Panel(t, "StatsBG", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(150f, 190f), new Vector2(520f, 120f), new Color(0f, 0f, 0f, 0.35f));
            var stats = MakeText(t, "Stats", Vector2.zero, Vector2.zero, new Vector2(160f, 198f), new Vector2(500f, 105f), 22f, TextAlignmentOptions.BottomLeft);
            var weapon = MakeText(t, "Weapon", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(800f, 200f), 28f, TextAlignmentOptions.BottomRight);
            var prompt = MakeText(t, "Prompt", Center, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1100f, 50f), 28f, TextAlignmentOptions.Top);
            var subtitle = MakeText(t, "Subtitle", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 220f), new Vector2(1500f, 220f), 32f, TextAlignmentOptions.Bottom);

            var hud = canvasGO.AddComponent<HUDController>();
            Edit(hud, so =>
            {
                Set(so, "player", player);
                Set(so, "session", session);
                Set(so, "statsText", stats);
                Set(so, "statusText", status);
                Set(so, "timeText", time);
                Set(so, "objectiveText", objective);
                Set(so, "weaponText", weapon);
                Set(so, "promptText", prompt);
                Set(so, "messageText", message);
                Set(so, "subtitleText", subtitle);
                Set(so, "vignette", vignette);
                Set(so, "showBarsAsText", false);
            });

            // 주사위 팝업
            var diceBG = Panel(t, "DicePopup", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(820f, 210f), new Color(0f, 0f, 0f, 0.8f));
            var diceGroup = diceBG.gameObject.AddComponent<CanvasGroup>();
            var face = MakeText(diceBG.transform, "Face", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(150f, 150f), 96f, TextAlignmentOptions.Center, "6");
            var result = MakeText(diceBG.transform, "Result", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(620f, 190f), 25f, TextAlignmentOptions.Left);
            var dice = canvasGO.AddComponent<DicePopupUI>();
            Edit(dice, so =>
            {
                Set(so, "panel", diceGroup);
                Set(so, "faceText", face);
                Set(so, "resultText", result);
            });

            // 선택지 패널
            var choiceBG = Panel(t, "ChoicePanel", Center, Center, Center, Vector2.zero, new Vector2(1100f, 860f), new Color(0.05f, 0.05f, 0.07f, 0.94f));
            var cTitle = MakeText(choiceBG.transform, "Title", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -25f), new Vector2(1040f, 60f), 38f, TextAlignmentOptions.Top);
            var cBody = MakeText(choiceBG.transform, "Body", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -95f), new Vector2(1040f, 230f), 24f, TextAlignmentOptions.TopLeft);
            var cOpts = MakeText(choiceBG.transform, "Options", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -340f), new Vector2(1040f, 490f), 26f, TextAlignmentOptions.TopLeft);
            var choice = canvasGO.AddComponent<ChoicePromptUI>();
            Edit(choice, so =>
            {
                Set(so, "player", player);
                Set(so, "session", session);
                Set(so, "panel", choiceBG.gameObject);
                Set(so, "titleText", cTitle);
                Set(so, "bodyText", cBody);
                Set(so, "optionsText", cOpts);
            });

            // 인벤토리
            var invBG = Panel(t, "InventoryPanel", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(1140f, 780f), new Color(0.04f, 0.05f, 0.06f, 0.9f));
            var invList = MakeText(invBG.transform, "List", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -25f), new Vector2(620f, 90f), 24f, TextAlignmentOptions.TopLeft);
            var invDetail = MakeText(invBG.transform, "Detail", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(680f, -190f), new Vector2(430f, 470f), 23f, TextAlignmentOptions.TopLeft);
            var invUI = canvasGO.AddComponent<InventoryUI>();
            Edit(invUI, so =>
            {
                Set(so, "player", player);
                Set(so, "panel", invBG.gameObject);
                Set(so, "listText", invList);
                Set(so, "detailText", invDetail);
            });

            // 수첩
            var jBG = Panel(t, "JournalPanel", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-40f, 0f), new Vector2(900f, 820f), new Color(0.12f, 0.1f, 0.07f, 0.95f));
            var jBody = MakeText(jBG.transform, "Body", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(840f, 760f), 25f, TextAlignmentOptions.TopLeft);
            jBody.color = new Color(0.95f, 0.9f, 0.8f);
            var journalUI = canvasGO.AddComponent<JournalUI>();
            Edit(journalUI, so =>
            {
                Set(so, "player", player);
                Set(so, "panel", jBG.gameObject);
                Set(so, "bodyText", jBody);
            });

            // 지도 (도로만 보이는 종이 지도)
            var mapBG = Panel(t, "MapPanel", Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.85f));
            var paper = Panel(mapBG.transform, "Paper", Center, Center, Center, Vector2.zero, new Vector2(980f, 980f), new Color(0.93f, 0.91f, 0.85f, 1f));
            var labelTemplate = MakeText(paper.transform, "LabelTemplate", Center, Center, Vector2.zero, new Vector2(320f, 40f), 20f, TextAlignmentOptions.Center, "");
            MakeText(mapBG.transform, "Legend", Vector2.zero, Vector2.zero, new Vector2(30f, 30f), new Vector2(700f, 90f), 22f, TextAlignmentOptions.BottomLeft,
                "[M] 지도 닫기\n회색 ? = 아직 모르는 건물. 근처를 지나가면 공개된다");
            var mapUI = canvasGO.AddComponent<MapUI>();
            Edit(mapUI, so =>
            {
                Set(so, "player", player);
                Set(so, "panel", mapBG.gameObject);
                Set(so, "mapArea", paper.rectTransform);
                Set(so, "labelTemplate", labelTemplate);
                Set(so, "worldCenter", Vector2.zero);
                Set(so, "worldSize", 240f);
            });

            // 결과창
            var resBG = Panel(t, "ResultsPanel", Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.88f));
            var resTitle = MakeText(resBG.transform, "Title", Center, Center, new Vector2(0f, 260f), new Vector2(1600f, 100f), 56f, TextAlignmentOptions.Center);
            var resBody = MakeText(resBG.transform, "Body", Center, Center, new Vector2(0f, -20f), new Vector2(1100f, 520f), 30f, TextAlignmentOptions.Center);
            var res = canvasGO.AddComponent<ResultsUI>();
            Edit(res, so =>
            {
                Set(so, "panel", resBG.gameObject);
                Set(so, "titleText", resTitle);
                Set(so, "bodyText", resBody);
            });
            return canvasGO;
        }

        private TMP_Text MakeText(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align, string initial = "")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var text = go.AddComponent<TextMeshProUGUI>();
            if (koreanFont != null) text.font = koreanFont;
            text.fontSize = fontSize;
            text.alignment = align;
            text.text = initial;
            text.raycastTarget = false;
            text.richText = true;
            return text;
        }

        private static Image Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        #endregion

        #region 레벨 빌더 헬퍼

        /// <summary>벽/바닥 방 생성. mapName 이 있으면 지도 건물(MapBuilding)로 등록</summary>
        private Room BuildRoom(string name, string mapName, Color mapColor, Vector3 center, float width, float depth, Side doorSide,
            float doorWidth = 1.6f, float height = 3f, bool revealed = false, Material matOverride = null,
            RoomStyle style = RoomStyle.House, bool roof = true)
        {
            const float t = 0.2f;   // 벽 두께
            const float doorH = 2.3f;
            var wallMat = matOverride != null ? matOverride : WallFor(db, style);

            var root = new GameObject(name).transform;
            root.SetParent(levelRoot);
            root.position = center;

            Box("Floor", root, center + Vector3.up * 0.02f, new Vector3(width, 0.04f, depth), FloorFor(db, style));

            foreach (Side s in Enum.GetValues(typeof(Side)))
            {
                bool alongX = s == Side.North || s == Side.South;
                float length = (alongX ? width : depth) + t;
                Vector3 wallCenter = center + Normal(s) * ((alongX ? depth : width) * 0.5f) + Vector3.up * (height * 0.5f);
                Vector3 axis = alongX ? Vector3.right : Vector3.forward;

                if (s != doorSide)
                {
                    Box($"Wall_{s}", root, wallCenter, alongX ? new Vector3(length, height, t) : new Vector3(t, height, length), wallMat);
                    continue;
                }

                // 문 쪽 벽: 좌/우 두 조각 + 문 위 상인방
                float seg = (length - doorWidth) * 0.5f;
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 c = wallCenter + axis * (k * (doorWidth * 0.5f + seg * 0.5f));
                    Box($"Wall_{s}_{(k < 0 ? "L" : "R")}", root, c, alongX ? new Vector3(seg, height, t) : new Vector3(t, height, seg), wallMat);
                }
                Vector3 lintel = wallCenter + Vector3.up * (doorH * 0.5f);
                Box($"Wall_{s}_Lintel", root, lintel, alongX ? new Vector3(doorWidth, height - doorH, t) : new Vector3(t, height - doorH, doorWidth), wallMat);
            }

            if (!string.IsNullOrEmpty(mapName))
            {
                var mb = root.gameObject.AddComponent<MapBuilding>();
                Edit(mb, so =>
                {
                    Set(so, "displayName", mapName);
                    Set(so, "revealedColor", mapColor);
                    Set(so, "size", new Vector2(width, depth));
                    Set(so, "revealedOnStart", revealed);
                });
            }

            Vector3 doorPos = center + Normal(doorSide) * ((doorSide == Side.North || doorSide == Side.South ? depth : width) * 0.5f);
            var room = new Room { root = root, center = center, doorPos = doorPos, outward = Normal(doorSide), side = doorSide, doorWidth = doorWidth };
            // 지붕, 창문, 천장 조명 (일부는 고장나서 깜빡임)
            DressRoom(room, width, depth, height, roof, !string.IsNullOrEmpty(mapName) || style == RoomStyle.Home, true, UnityEngine.Random.value < 0.25f);
            return room;
        }

        private static Vector3 Normal(Side s)
        {
            switch (s)
            {
                case Side.North: return Vector3.forward;
                case Side.South: return Vector3.back;
                case Side.East: return Vector3.right;
                default: return Vector3.left;
            }
        }

        private LockableDoor CreateDoor(Room room, DoorLock lockType, string id, string doorName)
        {
            var root = new GameObject($"Door_{id}{(lockType != DoorLock.None ? $" ({lockType})" : "")}").transform;
            root.SetParent(propsRoot);
            root.position = room.doorPos;
            // 로컬 X 축이 벽을 따라가도록 회전
            float yaw = room.side == Side.North || room.side == Side.South ? 0f : 90f;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);

            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(-room.doorWidth * 0.5f, 0f, 0f);

            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Panel";
            panel.transform.SetParent(hinge, false);
            panel.transform.localPosition = new Vector3(room.doorWidth * 0.5f, 1.12f, 0f);
            panel.transform.localScale = new Vector3(room.doorWidth - 0.05f, 2.24f, lockType == DoorLock.Steel ? 0.12f : 0.08f);
            panel.GetComponent<Renderer>().sharedMaterial =
                lockType == DoorLock.Steel ? db.steelDoor : lockType == DoorLock.Handle ? db.doorLocked : db.door;

            var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            knob.name = "Knob";
            DestroyImmediate(knob.GetComponent<Collider>());
            knob.transform.SetParent(panel.transform, false);
            knob.transform.localPosition = new Vector3(0.4f, -0.02f, 0f);
            knob.transform.localScale = new Vector3(0.05f, 0.04f, 1.6f);
            knob.GetComponent<Renderer>().sharedMaterial = db.metalMat;

            // 닫힌 문은 좀비 길찾기를 막는다
            var obstacle = panel.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.carving = true;

            var door = root.gameObject.AddComponent<LockableDoor>();
            Edit(door, so =>
            {
                Set(so, "hinge", hinge);
                Set(so, "lockType", lockType);
                Set(so, "doorName", doorName);
            });
            return door;
        }

        private Transform RetreatPoint(Vector3 pos, Vector3 facing)
        {
            var t = new GameObject("RetreatPoint").transform;
            t.SetParent(propsRoot);
            t.position = pos + Vector3.up * 0.05f;
            t.rotation = Quaternion.LookRotation(facing);
            return t;
        }

        private ItemPickup PlacePickup(ItemData item, int count, Vector3 pos)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(db.pickupPrefab.gameObject);
            go.transform.SetParent(propsRoot);
            go.transform.position = pos + Vector3.up * 0.15f;
            go.name = $"Pickup_{item.name}";
            var p = go.GetComponent<ItemPickup>();
            Edit(p, so =>
            {
                Set(so, "item", item);
                Set(so, "count", count);
            });
            return p;
        }

        private LootContainer Container(string label, Vector3 pos, Vector3 size, Material mat, LootTable table, float expireMinutes, params (ItemData item, int count)[] fixedItems)
        {
            var go = Box($"Container_{label}", levelRoot, pos, size, mat);
            var lc = go.AddComponent<LootContainer>();
            Edit(lc, so =>
            {
                Set(so, "containerName", label);
                Set(so, "lootTable", table);
                Set(so, "session", session);
                Set(so, "lootedByOthersAfterMinutes", expireMinutes);
                Set(so, "visual", go.GetComponent<Renderer>());
                SetList(so, "fixedItems", fixedItems.Length, (el, i) =>
                {
                    Rel(el, "item", fixedItems[i].item);
                    Rel(el, "count", fixedItems[i].count);
                });
            });
            return lc;
        }

        private void Hint(string sourceName, string verb, Vector3 pos, Vector3 size, string content, string note,
            VaccineQuest quest, string hintId, MapMarker reveal, string revealMessage)
        {
            var go = Box($"Hint_{sourceName}", propsRoot, pos, size, db.tv);
            var hs = go.AddComponent<HintSource>();
            Edit(hs, so =>
            {
                Set(so, "sourceName", sourceName);
                Set(so, "actionVerb", verb);
                Set(so, "content", content);
                Set(so, "journalNote", note);
                Set(so, "quest", quest);
                Set(so, "vaccineHintId", hintId);
                SetList(so, "revealMarkers", reveal != null ? 1 : 0, (el, i) => SetProp(el, reveal, "revealMarkers"));
                Set(so, "revealMessage", revealMessage ?? "");
            });
        }

        private void Corpse(Vector3 pos, string reason)
        {
            CorpseModel(pos);

            var fear = Zone<FearTrigger>("FearTrigger_Corpse", pos + Vector3.up, new Vector3(6f, 2f, 6f));
            Edit(fear, so => Set(so, "reason", reason));
        }

        private void RandomSpot(Vector3 pos, LootTable table, float chance, int maxItems)
        {
            var go = new GameObject("RandomPickupSpot");
            go.transform.SetParent(propsRoot);
            go.transform.position = pos;
            var spot = go.AddComponent<RandomPickupSpot>();
            Edit(spot, so =>
            {
                Set(so, "table", table);
                Set(so, "pickupPrefab", db.pickupPrefab);
                Set(so, "spawnChance", chance);
                Set(so, "maxItems", maxItems);
            });
        }

        private EnemyController PlaceEnemy(EnemyData data, Vector3 pos, float yaw, bool wander, float wanderRadius)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(db.enemyPrefab.gameObject);
            go.transform.SetParent(enemiesRoot);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.name = data.name;
            var ec = go.GetComponent<EnemyController>();
            Edit(ec, so =>
            {
                Set(so, "data", data);
                Set(so, "wanderEnabled", wander);
                Set(so, "wanderRadius", wanderRadius);
            });
            return ec;
        }

        private MapMarker Marker(string label, Vector3 pos, Color color, bool visible)
        {
            var go = new GameObject($"Marker_{label}");
            go.transform.SetParent(markersRoot);
            go.transform.position = pos;
            var m = go.AddComponent<MapMarker>();
            Edit(m, so =>
            {
                Set(so, "label", label);
                Set(so, "color", color);
                Set(so, "visibleOnStart", visible);
            });
            return m;
        }

        private T Zone<T>(string name, Vector3 center, Vector3 size) where T : Component
        {
            var go = new GameObject(name);
            go.transform.SetParent(propsRoot);
            go.transform.position = center;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            var rb = go.AddComponent<Rigidbody>(); // 트리거 이벤트 안정성 확보
            rb.isKinematic = true;
            rb.useGravity = false;
            return go.AddComponent<T>();
        }

        private static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            FitUV(go, 2f); // 텍스처가 크기에 맞춰 반복 (2m = 1장)
            return go;
        }

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        #endregion
    }
}
