using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace ZombieDice.EditorTools
{
    /// <summary>
    /// 맵 꾸미기: 창문, 지붕, 실내등, 가구, 아파트 2층 + 계단, 인도, 가로등, 버려진 차, 나무, 바리케이드, 쓰레기, 시체.
    /// 콜라이더가 있는 가구/차/나무는 Level 아래에 두어 NavMesh 장애물로 굽고, 장식(지붕, 창문, 조명)은 Props 아래에 둔다.
    /// </summary>
    public partial class ZombieDiceSetupWindow
    {
        private enum RoomStyle { Home, Store, Police, GunShop, Range, Hospital, Lab, Gym, House, Shop, Armory }

        private static Material FloorFor(DB d, RoomStyle s)
        {
            switch (s)
            {
                case RoomStyle.Home: case RoomStyle.House: return d.woodFloor;
                case RoomStyle.Store: case RoomStyle.Hospital: case RoomStyle.Lab: return d.tile;
                default: return d.concrete;
            }
        }

        private static Material WallFor(DB d, RoomStyle s)
        {
            switch (s)
            {
                case RoomStyle.Home: case RoomStyle.House: return d.brick;
                case RoomStyle.Lab: case RoomStyle.Hospital: return d.lab;
                case RoomStyle.Gym: return d.shelter;
                case RoomStyle.Armory: return d.metalMat;
                case RoomStyle.Police: case RoomStyle.Store: case RoomStyle.Shop: return d.concrete;
                default: return d.plaster;
            }
        }

        #region 방 장식 (창문, 지붕, 조명)

        private void DressRoom(Room r, float width, float depth, float height, bool roof, bool windows, bool lamp, bool brokenLamp)
        {
            if (roof)
            {
                var rf = Box("Roof", propsRoot, r.center + Vector3.up * (height + 0.1f), new Vector3(width + 0.6f, 0.2f, depth + 0.6f), db.roofMat);
                rf.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
                // 처마 띠
                Box("RoofTrim", propsRoot, r.center + Vector3.up * (height + 0.25f), new Vector3(width + 0.7f, 0.1f, depth + 0.7f), db.concrete);
            }

            if (windows)
            {
                foreach (Side s in System.Enum.GetValues(typeof(Side)))
                {
                    if (s == r.side) continue;
                    bool alongX = s == Side.North || s == Side.South;
                    float len = alongX ? width : depth;
                    int count = Mathf.FloorToInt(len / 4f);
                    Vector3 axis = alongX ? Vector3.right : Vector3.forward;
                    Vector3 wallCenter = r.center + Normal(s) * ((alongX ? depth : width) * 0.5f);
                    for (int i = 0; i < count; i++)
                    {
                        float off = (i - (count - 1) * 0.5f) * 4f;
                        Vector3 p = wallCenter + axis * off + Vector3.up * 1.6f;
                        WindowQuad(p + Normal(s) * 0.11f, Normal(s));
                        WindowQuad(p - Normal(s) * 0.11f, -Normal(s));
                    }
                }
            }

            if (lamp) CeilingLamp(r.center + Vector3.up * (height - 0.05f), Mathf.Max(width, depth) * 0.85f, brokenLamp);
        }

        private void WindowQuad(Vector3 pos, Vector3 facing)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "Window";
            DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(propsRoot, true);
            q.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-facing));
            q.transform.localScale = new Vector3(1.4f, 1.1f, 1f);
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = db.windowMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void CeilingLamp(Vector3 pos, float range, bool broken)
        {
            var root = new GameObject("CeilingLamp").transform;
            root.SetParent(propsRoot);
            root.position = pos;
            var bulb = Prim(PrimitiveType.Cube, "Fixture", root, new Vector3(0f, -0.05f, 0f), new Vector3(0.6f, 0.06f, 0.25f), db.lampOn);
            DestroyImmediate(bulb.GetComponent<Collider>());
            var lightGO = new GameObject("Light");
            lightGO.transform.SetParent(root, false);
            lightGO.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            var l = lightGO.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = 1.3f;
            l.color = new Color(1f, 0.88f, 0.7f);
            l.shadows = LightShadows.None;
            if (broken) lightGO.AddComponent<LightFlicker>().Configure(0.2f, 6f, 0f, true);
            var sl = root.gameObject.AddComponent<StreetLight>();
            Edit(sl, so =>
            {
                Set(so, "lamp", l);
                Set(so, "bulb", bulb.GetComponent<Renderer>());
                Set(so, "alwaysOn", true);
            });
        }

        #endregion

        #region 가구

        private GameObject Furn(string name, Vector3 pos, Vector3 size, Material mat, float yaw = 0f, bool solid = true)
        {
            var go = Box(name, solid ? levelRoot : propsRoot, pos + Vector3.up * (size.y * 0.5f), size, mat);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (!solid) DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private void Sofa(Vector3 pos, float yaw)
        {
            var root = new GameObject("Sofa").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Seat", root, new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.5f, 0.9f), db.fabric);
            Prim(PrimitiveType.Cube, "Back", root, new Vector3(0f, 0.65f, -0.35f), new Vector3(2.2f, 0.6f, 0.2f), db.fabric);
            Prim(PrimitiveType.Cube, "ArmL", root, new Vector3(-1.05f, 0.45f, 0f), new Vector3(0.2f, 0.5f, 0.9f), db.fabric);
            Prim(PrimitiveType.Cube, "ArmR", root, new Vector3(1.05f, 0.45f, 0f), new Vector3(0.2f, 0.5f, 0.9f), db.fabric);
        }

        private void Bed(Vector3 pos, float yaw, Material sheet)
        {
            var root = new GameObject("Bed").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Frame", root, new Vector3(0f, 0.2f, 0f), new Vector3(1.5f, 0.4f, 2.1f), db.prop);
            var m = Prim(PrimitiveType.Cube, "Mattress", root, new Vector3(0f, 0.48f, 0f), new Vector3(1.4f, 0.16f, 2f), sheet);
            DestroyImmediate(m.GetComponent<Collider>());
            var p = Prim(PrimitiveType.Cube, "Pillow", root, new Vector3(0f, 0.62f, 0.8f), new Vector3(0.9f, 0.12f, 0.35f), db.plaster);
            DestroyImmediate(p.GetComponent<Collider>());
            Prim(PrimitiveType.Cube, "Head", root, new Vector3(0f, 0.6f, 1.02f), new Vector3(1.5f, 1.2f, 0.08f), db.prop);
        }

        private void Table(Vector3 pos, float yaw, int chairs)
        {
            var root = new GameObject("Table").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var top = Prim(PrimitiveType.Cube, "Top", root, new Vector3(0f, 0.74f, 0f), new Vector3(1.3f, 0.06f, 0.8f), db.prop);
            DestroyImmediate(top.GetComponent<Collider>());
            foreach (var x in new[] { -0.58f, 0.58f })
                foreach (var z in new[] { -0.34f, 0.34f })
                    Prim(PrimitiveType.Cube, "Leg", root, new Vector3(x, 0.36f, z), new Vector3(0.06f, 0.72f, 0.06f), db.prop);
            for (int i = 0; i < chairs; i++)
            {
                float z = i % 2 == 0 ? -0.75f : 0.75f;
                var c = new GameObject("Chair").transform;
                c.SetParent(root, false);
                c.localPosition = new Vector3((i / 2) * 0.6f - 0.3f, 0f, z);
                c.localRotation = Quaternion.Euler(0f, z > 0 ? 180f : 0f, Random.Range(-8f, 8f));
                Prim(PrimitiveType.Cube, "Seat", c, new Vector3(0f, 0.45f, 0f), new Vector3(0.45f, 0.06f, 0.45f), db.prop);
                Prim(PrimitiveType.Cube, "Back", c, new Vector3(0f, 0.75f, -0.2f), new Vector3(0.45f, 0.55f, 0.05f), db.prop);
            }
        }

        private void Rug(Vector3 pos, Vector2 size, Material mat)
        {
            var r = Furn("Rug", pos + Vector3.up * 0.03f, new Vector3(size.x, 0.01f, size.y), mat, 0f, false);
            r.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private void TvSet(Vector3 pos, float yaw)
        {
            var root = new GameObject("TvSet").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Stand", root, new Vector3(0f, 0.25f, 0f), new Vector3(2.2f, 0.5f, 0.45f), db.prop);
            var screen = Prim(PrimitiveType.Cube, "Screen", root, new Vector3(0f, 1.05f, 0.05f), new Vector3(1.9f, 1.05f, 0.04f), db.screen);
            DestroyImmediate(screen.GetComponent<Collider>());
            // TV 화면 빛 (뉴스 연출)
            var lightGO = new GameObject("TvLight");
            lightGO.transform.SetParent(root, false);
            lightGO.transform.localPosition = new Vector3(0f, 1f, 0.6f);
            var l = lightGO.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 0.7f, 1f);
            l.range = 5f;
            l.intensity = 1.2f;
            lightGO.AddComponent<LightFlicker>().Configure(0.35f, 4f, 0f);
        }

        private void Shelf(Vector3 pos, float yaw, float length)
        {
            var root = new GameObject("Shelf").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Back", root, new Vector3(0f, 0.9f, 0f), new Vector3(length, 1.8f, 0.1f), db.metalMat);
            for (int i = 0; i < 4; i++)
            {
                var b = Prim(PrimitiveType.Cube, "Board", root, new Vector3(0f, 0.2f + i * 0.5f, 0.2f), new Vector3(length, 0.04f, 0.4f), db.metalMat);
                DestroyImmediate(b.GetComponent<Collider>());
                // 물건 몇 개
                for (int k = 0; k < 3; k++)
                {
                    if (Random.value < 0.4f) continue;
                    var item = Prim(PrimitiveType.Cube, "Goods", root, new Vector3(Random.Range(-length * 0.4f, length * 0.4f), 0.32f + i * 0.5f, 0.2f),
                        new Vector3(0.25f, 0.22f, 0.2f), Random.value < 0.5f ? db.crate : db.red);
                    DestroyImmediate(item.GetComponent<Collider>());
                }
            }
        }

        private void FridgeCase(Vector3 pos, float yaw)
        {
            var root = new GameObject("FridgeCase").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Body", root, new Vector3(0f, 1f, 0f), new Vector3(2.5f, 2f, 0.7f), db.metalMat);
            var g = Prim(PrimitiveType.Cube, "Glass", root, new Vector3(0f, 1f, 0.36f), new Vector3(2.3f, 1.8f, 0.02f), db.glass);
            DestroyImmediate(g.GetComponent<Collider>());
            var l = Prim(PrimitiveType.Cube, "Light", root, new Vector3(0f, 1.9f, 0.3f), new Vector3(2.2f, 0.04f, 0.05f), db.lampOn);
            DestroyImmediate(l.GetComponent<Collider>());
        }

        private void HospitalBed(Vector3 pos, float yaw)
        {
            Bed(pos, yaw, db.plaster);
            var stand = Furn("IVStand", pos + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.9f, 0f, 0.7f), new Vector3(0.05f, 1.8f, 0.05f), db.metalMat, 0f, false);
            stand.name = "IVStand";
        }

        private void LabBench(Vector3 pos, float yaw)
        {
            var root = new GameObject("LabBench").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Body", root, new Vector3(0f, 0.45f, 0f), new Vector3(3f, 0.9f, 1f), db.lab);
            for (int i = 0; i < 4; i++)
            {
                var f = Prim(PrimitiveType.Cylinder, "Flask", root, new Vector3(-1.1f + i * 0.7f, 1f, Random.Range(-0.25f, 0.25f)), new Vector3(0.12f, 0.1f, 0.12f), db.glass);
                DestroyImmediate(f.GetComponent<Collider>());
            }
            var mon = Prim(PrimitiveType.Cube, "Monitor", root, new Vector3(0.9f, 1.15f, -0.3f), new Vector3(0.6f, 0.4f, 0.05f), db.screen);
            DestroyImmediate(mon.GetComponent<Collider>());
        }

        private void Locker(Vector3 pos, float yaw)
        {
            var root = new GameObject("Locker").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Body", root, new Vector3(0f, 0.95f, 0f), new Vector3(1.8f, 1.9f, 0.5f), db.metalMat);
        }

        private void GunRack(Vector3 pos, float yaw)
        {
            var root = new GameObject("GunRack").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cube, "Board", root, new Vector3(0f, 1.3f, 0f), new Vector3(3.5f, 1.6f, 0.08f), db.prop);
            for (int i = 0; i < 5; i++)
            {
                var g = Prim(PrimitiveType.Cube, "Gun", root, new Vector3(-1.4f + i * 0.7f, 1.3f, 0.08f), new Vector3(0.08f, 1.1f, 0.06f), db.gunMetal);
                DestroyImmediate(g.GetComponent<Collider>());
                var s = Prim(PrimitiveType.Cube, "Stock", root, new Vector3(-1.4f + i * 0.7f, 0.75f, 0.08f), new Vector3(0.1f, 0.3f, 0.07f), db.gunWood);
                DestroyImmediate(s.GetComponent<Collider>());
            }
        }

        #endregion

        #region 건물별 가구 배치 (기존 상자/아이템 위치와 겹치지 않게)

        private void FurnishAll()
        {
            // 우리 집 (-10, 0)
            TvSet(new Vector3(-10f, 0f, 3.5f), 180f);
            Sofa(new Vector3(-10f, 0f, 0.6f), 0f);
            Rug(new Vector3(-10f, 0f, 2f), new Vector2(3f, 2f), db.fabric);
            Table(new Vector3(-10.8f, 0f, -2.3f), 0f, 2);

            // 옆집 (0, 0)
            Bed(new Vector3(-2.6f, 0f, -1.4f), 90f, db.fabric);
            Table(new Vector3(2.4f, 0f, -2.2f), 90f, 2);

            // 옆옆집 (10, 0)
            Table(new Vector3(10.6f, 0f, -2.6f), 0f, 2);
            Rug(new Vector3(10f, 0f, 0.8f), new Vector2(2.5f, 1.8f), db.fabric);

            // 편의점 (0, -24)
            FridgeCase(new Vector3(-3f, 0f, -28.5f), 0f);
            FridgeCase(new Vector3(3f, 0f, -28.5f), 0f);

            // 경찰서 (45, 25)
            Furn("Desk", new Vector3(40.5f, 0f, 29.2f), new Vector3(1.6f, 0.75f, 0.8f), db.prop);
            Furn("Desk", new Vector3(44.5f, 0f, 29.2f), new Vector3(1.6f, 0.75f, 0.8f), db.prop);
            Locker(new Vector3(39f, 0f, 30.6f), 180f);

            // 총포상 (45, -30)
            GunRack(new Vector3(49.85f, 0f, -30f), 270f);

            // 사격장 (-45, -30): 사대 칸막이
            for (int i = 0; i < 4; i++) Furn("Booth", new Vector3(-46.5f, 0f, -34f + i * 2f), new Vector3(1.2f, 1.3f, 0.08f), db.prop);

            // 병원 (-45, 30)
            HospitalBed(new Vector3(-40.5f, 0f, 35.6f), 90f);
            HospitalBed(new Vector3(-40.5f, 0f, 24.4f), 90f);

            // 연구소 (0, 75)
            LabBench(new Vector3(-5f, 0f, 78f), 0f);
            LabBench(new Vector3(5f, 0f, 78f), 0f);

            // 주택 / 상가
            Table(new Vector3(-57.5f, 0f, -45.5f), 0f, 2);
            Bed(new Vector3(42.6f, 0f, 65f), 0f, db.fabric);
            Shelf(new Vector3(60f, 0f, 1.6f), 180f, 3f);
        }

        #endregion

        #region 아파트 2층 + 계단

        /// <summary>1층 세 집 위에 2층 세 집 + 동쪽 외부 계단 + 남쪽 복도</summary>
        private void BuildApartmentUpper(VaccineQuest quest)
        {
            const float floorY = 3f;
            // 남쪽 복도 (1층 문 위 차양 겸용)
            Box("Walkway", levelRoot, new Vector3(1.5f, floorY - 0.1f, -5.2f), new Vector3(32f, 0.2f, 2.4f), db.concrete);
            // 난간은 계단 입구(동쪽 끝) 전까지만
            Box("Railing", levelRoot, new Vector3(0.5f, floorY + 0.5f, -6.35f), new Vector3(30f, 1f, 0.08f), db.metalMat);
            Box("Railing_W", levelRoot, new Vector3(-14.45f, floorY + 0.5f, -5.2f), new Vector3(0.08f, 1f, 2.4f), db.metalMat);

            // 동쪽 외부 계단 (0.2m x 15칸, 복도 동쪽 끝에서 남쪽으로 내려감)
            for (int i = 0; i < 15; i++)
            {
                float y = floorY - 0.2f * (i + 1);
                float z = -6.6f - 0.3f * i;
                Box($"Stair_{i}", levelRoot, new Vector3(16.4f, y * 0.5f, z), new Vector3(1.6f, y, 0.3f), db.concrete);
            }
            Box("StairLanding", levelRoot, new Vector3(16.4f, floorY - 0.1f, -5.2f), new Vector3(1.6f, 0.2f, 2.4f), db.concrete);
            Box("StairRail", levelRoot, new Vector3(17.25f, floorY * 0.5f + 0.4f, -8.9f), new Vector3(0.06f, 1f, 4.6f), db.metalMat);

            // 2층 세 집
            var u201 = BuildRoom("Apt_201", null, Color.clear, new Vector3(-10f, floorY, 0f), 8f, 8f, Side.South, style: RoomStyle.Home);
            CreateDoor(u201, DoorLock.None, "201", "201호 문");
            Container("201호 옷장", new Vector3(-13.3f, floorY + 0.9f, 2.8f), new Vector3(0.8f, 1.8f, 1.6f), db.prop, db.lootHome, 0f);
            Bed(new Vector3(-7.6f, floorY, 2.2f), 0f, db.fabric);
            RandomSpot(new Vector3(-9f, floorY, -1f), db.lootHome, 0.7f, 2);
            PlaceEnemy(db.zBasic, new Vector3(-11f, floorY, 0.5f), 90f, true, 2f);

            var u202 = BuildRoom("Apt_202", null, Color.clear, new Vector3(0f, floorY, 0f), 8f, 8f, Side.South, style: RoomStyle.Home);
            CreateDoor(u202, DoorLock.Handle, "202", "202호 문");
            Container("202호 서랍", new Vector3(2.9f, floorY + 0.5f, 2.9f), new Vector3(1.2f, 1f, 0.8f), db.prop, null, 0f,
                (db.ammo38, 12), (db.painkiller, 1), (db.cloth, 1));
            Table(new Vector3(-1.5f, floorY, 1.5f), 0f, 2);
            Corpse(new Vector3(1.2f, floorY, -1.2f), "202호의 시체 - 문을 잠그고 버티다 죽었다");

            var u203 = BuildRoom("Apt_203", null, Color.clear, new Vector3(10f, floorY, 0f), 8f, 8f, Side.South, style: RoomStyle.Home);
            CreateDoor(u203, DoorLock.None, "203", "203호 문");
            Container("203호 냉장고", new Vector3(13.3f, floorY + 1f, 2.6f), new Vector3(0.9f, 2f, 0.9f), db.prop, db.lootMart, 0f);
            Sofa(new Vector3(9f, floorY, 1.2f), 0f);
            PlaceEnemy(db.zFast, new Vector3(11f, floorY, -1f), 270f, true, 2f);
            PlaceEnemy(db.zBasic, new Vector3(8f, floorY, 2.5f), 180f, true, 2f);

            var zone = Zone<TriggerZone>("Zone_AptStairs", new Vector3(16.4f, 1f, -9f), new Vector3(2f, 2f, 3f));
            Edit(zone, so => Set(so, "enterMessage", "계단 위 2층 복도 - 201, 202, 203호. 위층에서 무언가 움직인다"));
        }

        #endregion

        #region 거리 (인도, 가로등, 차, 나무, 쓰레기, 바리케이드)

        private void BuildStreets()
        {
            // 인도: 도로 양옆 (콜라이더 없음, 바닥 위 장식)
            var roads = new (Vector3 c, float yaw, float len)[]
            {
                (new Vector3(0f, 0f, -10f), 90f, 220f), (new Vector3(0f, 0f, 55f), 90f, 220f), (new Vector3(-13f, 0f, -60f), 90f, 194f),
                (new Vector3(25f, 0f, 0f), 0f, 220f), (new Vector3(-30f, 0f, 0f), 0f, 220f)
            };
            foreach (var r in roads)
            {
                var rot = Quaternion.Euler(0f, r.yaw, 0f);
                for (int k = -1; k <= 1; k += 2)
                {
                    var side = Box("Sidewalk", roadsRoot, r.c + rot * new Vector3(5f * k, 0.012f, 0f), Vector3.one, db.sidewalk);
                    side.transform.rotation = rot;
                    side.transform.localScale = new Vector3(2f, 0.02f, r.len);
                    DestroyImmediate(side.GetComponent<Collider>());
                    FitUV(side, 2f);
                }

                // 가로등: 40m 간격, 좌우 번갈아
                int n = Mathf.FloorToInt(r.len / 40f);
                for (int i = 0; i <= n; i++)
                {
                    float along = -r.len * 0.5f + 10f + i * 40f;
                    int k = i % 2 == 0 ? 1 : -1;
                    Vector3 p = r.c + rot * new Vector3(5.6f * k, 0f, along);
                    StreetLamp(p, r.yaw + (k > 0 ? 270f : 90f), i % 5 == 3);
                }
            }

            // 버려진 차 (도로 가장자리, 일부는 비스듬히)
            var cars = new (Vector3 p, float yaw, Material m)[]
            {
                (new Vector3(-20f, 0f, -12.5f), 92f, db.carRed), (new Vector3(12f, 0f, -7.6f), 265f, db.carWhite),
                (new Vector3(23f, 0f, 20f), 5f, db.carBlue), (new Vector3(27.5f, 0f, -30f), 175f, db.carBlack),
                (new Vector3(-28f, 0f, 40f), 10f, db.carWhite), (new Vector3(-32f, 0f, -25f), 190f, db.carRed),
                (new Vector3(10f, 0f, 57.5f), 80f, db.carBlack), (new Vector3(-40f, 0f, 52.5f), 100f, db.carBlue),
                (new Vector3(40f, 0f, -62.5f), 88f, db.carWhite), (new Vector3(65f, 0f, -57.6f), 275f, db.carRed),
                (new Vector3(-60f, 0f, -12f), 95f, db.carBlue), (new Vector3(60f, 0f, -7.5f), 85f, db.carBlack)
            };
            foreach (var c in cars) Car(c.p, c.yaw, c.m, false);
            Car(new Vector3(33f, 0f, 31f), 0f, db.carPolice, true);
            Car(new Vector3(33f, 0f, 18f), 170f, db.carPolice, true);

            // 나무 (도로, 건물과 겹치지 않는 빈 땅)
            var trees = new[]
            {
                new Vector3(-20f, 0f, 15f), new Vector3(-16f, 0f, 22f), new Vector3(10f, 0f, 20f), new Vector3(15f, 0f, 35f),
                new Vector3(-18f, 0f, 38f), new Vector3(35f, 0f, 45f), new Vector3(55f, 0f, 40f), new Vector3(70f, 0f, 20f),
                new Vector3(75f, 0f, -30f), new Vector3(-65f, 0f, 10f), new Vector3(-70f, 0f, 45f), new Vector3(-20f, 0f, -40f),
                new Vector3(5f, 0f, -45f), new Vector3(-62f, 0f, -70f), new Vector3(30f, 0f, 80f), new Vector3(-35f, 0f, 75f),
                new Vector3(85f, 0f, 10f), new Vector3(100f, 0f, -35f)
            };
            foreach (var t in trees) PlantTree(t);

            // 쓰레기, 상자 (장식)
            var trash = new[]
            {
                new Vector3(-4f, 0f, -5.5f), new Vector3(6f, 0f, -5.8f), new Vector3(-8f, 0f, -19f), new Vector3(9f, 0f, -18.5f),
                new Vector3(36f, 0f, 20f), new Vector3(37f, 0f, -26f), new Vector3(-36f, 0f, 28f), new Vector3(-36f, 0f, -34f),
                new Vector3(-3f, 0f, 66f), new Vector3(78f, 0f, -52f), new Vector3(55f, 0f, -6f), new Vector3(-55f, 0f, -44f)
            };
            foreach (var t in trash) TrashPile(t);

            // 대피소 앞 바리케이드 + 경찰서 앞 바리케이드
            for (int i = 0; i < 4; i++)
            {
                Furn("Barrier", new Vector3(80f, 0f, -66f + i * 4f), new Vector3(0.5f, 0.85f, 2f), db.concrete, i * 8f);
                Furn("Sandbag", new Vector3(83.5f, 0f, -68f + i * 5f), new Vector3(1.6f, 0.6f, 0.8f), db.fabric, 90f + i * 10f);
            }
            Furn("Barrier", new Vector3(34f, 0f, 21f), new Vector3(0.5f, 0.85f, 2f), db.concrete, 10f);
            Furn("Barrier", new Vector3(34f, 0f, 29.5f), new Vector3(0.5f, 0.85f, 2f), db.concrete, -15f);

            // 대피소 투광등
            for (int i = 0; i < 2; i++) StreetLamp(new Vector3(82f, 0f, -70f + i * 20f), 90f, false, 1.6f);
        }

        private void StreetLamp(Vector3 pos, float yaw, bool broken, float intensityScale = 1f)
        {
            var root = new GameObject("StreetLamp").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Prim(PrimitiveType.Cylinder, "Pole", root, new Vector3(0f, 2.5f, 0f), new Vector3(0.14f, 2.5f, 0.14f), db.metalMat);
            var arm = Prim(PrimitiveType.Cube, "Arm", root, new Vector3(0f, 4.9f, 0.7f), new Vector3(0.1f, 0.1f, 1.5f), db.metalMat);
            DestroyImmediate(arm.GetComponent<Collider>());
            var head = Prim(PrimitiveType.Cube, "Head", root, new Vector3(0f, 4.82f, 1.35f), new Vector3(0.35f, 0.12f, 0.6f), db.lampOn);
            DestroyImmediate(head.GetComponent<Collider>());

            var lightGO = new GameObject("Light");
            lightGO.transform.SetParent(root, false);
            lightGO.transform.localPosition = new Vector3(0f, 4.7f, 1.35f);
            lightGO.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = lightGO.AddComponent<Light>();
            l.type = LightType.Spot;
            l.range = 14f;
            l.spotAngle = 110f;
            l.intensity = 4f * intensityScale;
            l.color = new Color(1f, 0.8f, 0.5f);
            l.shadows = LightShadows.None;
            l.enabled = false;
            if (broken) lightGO.AddComponent<LightFlicker>().Configure(0.3f, 5f, 0f, true);

            var sl = root.gameObject.AddComponent<StreetLight>();
            Edit(sl, so =>
            {
                Set(so, "lamp", l);
                Set(so, "bulb", head.GetComponent<Renderer>());
                Set(so, "alwaysOn", false);
            });
        }

        private void Car(Vector3 pos, float yaw, Material paint, bool police)
        {
            var root = new GameObject(police ? "PoliceCar" : "Car").transform;
            root.SetParent(levelRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, Random.Range(-1.5f, 1.5f)));
            Prim(PrimitiveType.Cube, "Body", root, new Vector3(0f, 0.6f, 0f), new Vector3(1.85f, 0.7f, 4.3f), paint);
            Prim(PrimitiveType.Cube, "Cabin", root, new Vector3(0f, 1.2f, -0.25f), new Vector3(1.65f, 0.55f, 2.2f), paint);
            var glassF = Prim(PrimitiveType.Cube, "Windshield", root, new Vector3(0f, 1.2f, 0.87f), new Vector3(1.55f, 0.48f, 0.04f), db.windowMat);
            glassF.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            DestroyImmediate(glassF.GetComponent<Collider>());
            var glassS = Prim(PrimitiveType.Cube, "SideGlass", root, new Vector3(0f, 1.22f, -0.25f), new Vector3(1.67f, 0.4f, 1.9f), db.windowMat);
            DestroyImmediate(glassS.GetComponent<Collider>());
            foreach (var x in new[] { -0.85f, 0.85f })
            {
                foreach (var z in new[] { -1.35f, 1.35f })
                {
                    var w = Prim(PrimitiveType.Cylinder, "Wheel", root, new Vector3(x, 0.35f, z), new Vector3(0.65f, 0.12f, 0.65f), db.tire);
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    DestroyImmediate(w.GetComponent<Collider>());
                }
            }
            var hl = Prim(PrimitiveType.Cube, "Headlights", root, new Vector3(0f, 0.65f, 2.16f), new Vector3(1.5f, 0.12f, 0.02f), db.plaster);
            DestroyImmediate(hl.GetComponent<Collider>());

            if (!police) return;
            var stripe = Prim(PrimitiveType.Cube, "Stripe", root, new Vector3(0f, 0.65f, 0f), new Vector3(1.87f, 0.15f, 3.6f), db.plaster);
            DestroyImmediate(stripe.GetComponent<Collider>());
            var red = Prim(PrimitiveType.Cube, "LightRed", root, new Vector3(-0.3f, 1.55f, -0.25f), new Vector3(0.5f, 0.12f, 0.25f), db.lampRed);
            DestroyImmediate(red.GetComponent<Collider>());
            var blue = Prim(PrimitiveType.Cube, "LightBlue", root, new Vector3(0.3f, 1.55f, -0.25f), new Vector3(0.5f, 0.12f, 0.25f), db.lampBlue);
            DestroyImmediate(blue.GetComponent<Collider>());
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject(i == 0 ? "RedLight" : "BlueLight");
                lg.transform.SetParent(root, false);
                lg.transform.localPosition = new Vector3(i == 0 ? -0.3f : 0.3f, 1.8f, -0.25f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = i == 0 ? new Color(1f, 0.1f, 0.1f) : new Color(0.15f, 0.3f, 1f);
                l.range = 9f;
                l.intensity = 2.5f;
                lg.AddComponent<LightFlicker>().Configure(1f, i == 0 ? 7f : 9f, 0f);
            }
        }

        private void PlantTree(Vector3 pos)
        {
            var root = new GameObject("Tree").transform;
            root.SetParent(levelRoot);
            root.position = pos;
            float h = Random.Range(3f, 4.5f);
            Prim(PrimitiveType.Cylinder, "Trunk", root, new Vector3(0f, h * 0.5f, 0f), new Vector3(0.35f, h * 0.5f, 0.35f), db.bark);
            for (int i = 0; i < 3; i++)
            {
                var leaf = Prim(PrimitiveType.Sphere, "Leaves", root,
                    new Vector3(Random.Range(-0.6f, 0.6f), h + Random.Range(-0.2f, 0.8f), Random.Range(-0.6f, 0.6f)),
                    Vector3.one * Random.Range(1.8f, 2.8f), db.foliage);
                DestroyImmediate(leaf.GetComponent<Collider>());
            }
        }

        private void TrashPile(Vector3 pos)
        {
            var root = new GameObject("Trash").transform;
            root.SetParent(propsRoot);
            root.position = pos;
            for (int i = 0; i < 4; i++)
            {
                bool bag = Random.value < 0.6f;
                var go = Prim(bag ? PrimitiveType.Sphere : PrimitiveType.Cube, bag ? "Bag" : "Box", root,
                    new Vector3(Random.Range(-0.7f, 0.7f), 0.25f, Random.Range(-0.7f, 0.7f)),
                    bag ? new Vector3(0.6f, 0.5f, 0.55f) : new Vector3(0.5f, 0.4f, 0.4f), bag ? db.shoe : db.crate);
                go.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                DestroyImmediate(go.GetComponent<Collider>());
            }
        }

        #endregion

        #region 시체 모델 / 핏자국

        private void CorpseModel(Vector3 pos)
        {
            var root = new GameObject("CorpseModel").transform;
            root.SetParent(propsRoot);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            var shirt = Random.value < 0.5f ? db.clothMat : db.corpse;
            P(root, "Torso", PrimitiveType.Cube, new Vector3(0f, 0.13f, 0f), new Vector3(0.45f, 0.24f, 0.62f), shirt, Vector3.zero);
            P(root, "Head", PrimitiveType.Sphere, new Vector3(0.05f, 0.13f, 0.48f), new Vector3(0.26f, 0.24f, 0.28f), db.skin, Vector3.zero);
            P(root, "ArmL", PrimitiveType.Cube, new Vector3(-0.42f, 0.07f, 0.25f), new Vector3(0.11f, 0.11f, 0.6f), shirt, new Vector3(0f, -35f, 0f));
            P(root, "ArmR", PrimitiveType.Cube, new Vector3(0.38f, 0.07f, -0.05f), new Vector3(0.11f, 0.11f, 0.6f), db.skin, new Vector3(0f, 20f, 0f));
            P(root, "LegL", PrimitiveType.Cube, new Vector3(-0.13f, 0.09f, -0.75f), new Vector3(0.16f, 0.16f, 0.85f), db.denim, new Vector3(0f, 8f, 0f));
            P(root, "LegR", PrimitiveType.Cube, new Vector3(0.17f, 0.09f, -0.72f), new Vector3(0.16f, 0.16f, 0.85f), db.denim, new Vector3(0f, -14f, 0f));
            BloodPool(pos, Random.Range(1.6f, 2.4f));
        }

        private static void P(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler)
        {
            var go = Prim(type, name, parent, pos, scale, mat);
            go.transform.localRotation = Quaternion.Euler(euler);
            DestroyImmediate(go.GetComponent<Collider>());
        }

        private void BloodPool(Vector3 pos, float size)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "BloodPool";
            DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(propsRoot, true);
            q.transform.SetPositionAndRotation(pos + Vector3.up * 0.035f, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            q.transform.localScale = Vector3.one * size;
            var r = q.GetComponent<Renderer>();
            r.sharedMaterial = db.bloodDecal;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        #endregion
    }
}
