using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ZombieDice.EditorTools
{
    /// <summary>
    /// 아트 리소스 연결: 임포트 설정, 텍스처 머티리얼, 아이콘, 사운드 라이브러리, 절차적 캐릭터 프리팹,
    /// 후처리(Volume), 하늘, 저장용 DB.
    /// Art 폴더: Assets/ZombieDice/Art/{Textures, Icons, UI, Audio/SFX, Audio/Music}
    /// </summary>
    public partial class ZombieDiceSetupWindow
    {
        private const string ArtDir = Root + "/Art";
        private const string TexDir = ArtDir + "/Textures";
        private const string IconDir = ArtDir + "/Icons";
        private const string UIDir = ArtDir + "/UI";
        private const string SfxDir = ArtDir + "/Audio/SFX";
        private const string MusicDir = ArtDir + "/Audio/Music";

        #region 임포트 설정

        /// <summary>텍스처 = 반복 + 밉맵, 아이콘/UI = 스프라이트, 효과음 = 메모리, 음악 = 스트리밍</summary>
        private static void ConfigureArtImports()
        {
            AssetDatabase.Refresh();
            int changed = 0;

            foreach (var path in FilesIn(TexDir, "*.png"))
            {
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                string file = Path.GetFileName(path);
                bool clamp = file.StartsWith("P_") || file.StartsWith("D_");
                bool dirty = ti.textureType != TextureImporterType.Default || ti.mipmapEnabled != true
                             || ti.wrapMode != (clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat) || ti.alphaIsTransparency != clamp;
                if (!dirty) continue;
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = true;
                ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.alphaIsTransparency = clamp;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
                changed++;
            }

            foreach (var dir in new[] { IconDir, UIDir })
            {
                foreach (var path in FilesIn(dir, "*.png"))
                {
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (ti == null) continue;
                    string file = Path.GetFileNameWithoutExtension(path);
                    // 9 슬라이스 패널
                    Vector4 border = file.StartsWith("UI_") ? new Vector4(16, 16, 16, 16) : Vector4.zero;
                    bool dirty = ti.textureType != TextureImporterType.Sprite || ti.spriteBorder != border || ti.mipmapEnabled;
                    if (!dirty) continue;
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.mipmapEnabled = false;
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.spriteBorder = border;
                    ti.maxTextureSize = file.StartsWith("Title") ? 2048 : 512;
                    ti.SaveAndReimport();
                    changed++;
                }
            }

            foreach (var (dir, streaming) in new[] { (SfxDir, false), (MusicDir, true) })
            {
                foreach (var path in FilesIn(dir, "*.wav"))
                {
                    var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (ai == null) continue;
                    var s = ai.defaultSampleSettings;
                    var want = streaming ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    if (s.loadType == want && ai.forceToMono == !streaming) continue;
                    s.loadType = want;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = streaming ? 0.6f : 0.75f;
                    ai.defaultSampleSettings = s;
                    ai.forceToMono = !streaming;
                    ai.SaveAndReimport();
                    changed++;
                }
            }

            if (changed > 0) Debug.Log($"[ZombieDice] 아트 임포트 설정 {changed}개 적용");
        }

        private static IEnumerable<string> FilesIn(string assetDir, string pattern)
        {
            string full = Path.Combine(Directory.GetCurrentDirectory(), assetDir);
            if (!Directory.Exists(full)) yield break;
            foreach (var f in Directory.GetFiles(full, pattern, SearchOption.TopDirectoryOnly))
                yield return assetDir + "/" + Path.GetFileName(f);
        }

        private static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");
        private static Sprite UISprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UIDir}/{name}.png");
        private static Sprite IconFor(string itemFile) => AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/Icon_{itemFile}.png");

        #endregion

        #region 머티리얼

        /// <summary>텍스처 머티리얼 (URP Lit). 텍스처가 없으면 단색</summary>
        private static Material TexMat(string file, string tex, Color color, float smoothness = 0.15f, float metallic = 0f)
        {
            var mat = Mat(file, color);
            var t = Tex(tex);
            if (t != null) mat.mainTexture = t;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>스스로 빛나는 머티리얼 (가로등 전구, TV 화면, 경광등)</summary>
        private static Material EmissiveMat(string file, Color color, Color emission)
        {
            var mat = Mat(file, color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>반투명 (유리창, 핏자국 데칼)</summary>
        private static Material TransparentMat(string file, string tex, Color color)
        {
            var mat = TexMat(file, tex, color, 0.6f);
            SetTransparent(mat, false);
            return mat;
        }

        private static void SetTransparent(Material mat, bool additive)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", additive ? 2f : 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", 1f);
            mat.SetFloat("_DstBlendAlpha", additive ? 1f : (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>파티클 머티리얼 (URP Particles/Unlit)</summary>
        private static Material ParticleMat(string file, string tex, bool additive)
        {
            string path = $"{MatDir}/{file}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = DefaultShader();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            var t = Tex(tex);
            if (t != null) mat.mainTexture = t;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            SetTransparent(mat, additive);
            return mat;
        }

        #endregion

        #region 박스 UV (텍스처가 늘어나지 않도록 크기에 맞춰 반복)

        private static readonly Dictionary<string, Mesh> UvMeshes = new Dictionary<string, Mesh>();

        /// <summary>단위 큐브 메시를 복제하고 UV 를 실제 크기(m) / tile 로 다시 계산한다</summary>
        private static void FitUV(GameObject go, float tile)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) return;
            Vector3 s = go.transform.lossyScale;
            string key = $"{s.x:0.00}_{s.y:0.00}_{s.z:0.00}_{tile:0.0}";
            if (!UvMeshes.TryGetValue(key, out var mesh) || mesh == null)
            {
                mesh = UnityEngine.Object.Instantiate(WeaponModelFactory.PrimitiveMesh(PrimitiveType.Cube));
                mesh.name = "BoxUV_" + key;
                var v = mesh.vertices;
                var n = mesh.normals;
                var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = Vector3.Scale(v[i], s) / tile;
                    Vector3 a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
                    if (a.x > 0.5f) uv[i] = new Vector2(p.z, p.y);
                    else if (a.y > 0.5f) uv[i] = new Vector2(p.x, p.z);
                    else uv[i] = new Vector2(p.x, p.y);
                }
                mesh.uv = uv;
                UvMeshes[key] = mesh;
            }
            mf.sharedMesh = mesh;
        }

        #endregion

        #region 절차적 캐릭터 (적 프리팹)

        private static Transform JointT(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        // 메시 파트 (hitZone 이 있으면 콜라이더 + Hitbox, 없으면 콜라이더 제거)
        private static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, HitZone? zone = null, Vector3 euler = default)
        {
            var go = Prim(type, name, parent, pos, scale, mat);
            go.transform.localRotation = Quaternion.Euler(euler);
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.On;
            if (zone.HasValue) AddHitbox(go, zone.Value);
            else DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private EnemyController BuildHumanoidEnemyPrefab(DB d, ItemPickup pickupPrefab)
        {
            var root = new GameObject("Enemy");
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.35f;
            agent.height = 1.8f;
            agent.angularSpeed = 540f;
            agent.acceleration = 14f;
            agent.enabled = false;
            // 움직이는 부위 콜라이더가 많으므로 키네마틱 리지드바디로 묶어 물리 갱신 비용을 줄인다
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var visual = JointT(root.transform, "Visual", Vector3.zero);
            var hips = JointT(visual, "Hips", new Vector3(0f, 0.92f, 0f));
            Part(hips, "Pants_Pelvis", PrimitiveType.Cube, Vector3.zero, new Vector3(0.36f, 0.2f, 0.22f), d.denim, HitZone.Body);

            var spine = JointT(hips, "Spine", new Vector3(0f, 0.08f, 0f));
            Part(spine, "Shirt_Torso", PrimitiveType.Cube, new Vector3(0f, 0.27f, 0f), new Vector3(0.42f, 0.52f, 0.24f), d.clothMat, HitZone.Body);
            Part(spine, "Shirt_Chest", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0.02f), new Vector3(0.46f, 0.18f, 0.25f), d.clothMat);
            var vest = Part(spine, "Gear_Vest", PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(0.47f, 0.46f, 0.29f), d.gear);
            vest.SetActive(false);

            var neck = JointT(spine, "Neck", new Vector3(0f, 0.55f, 0f));
            Part(neck, "Skin_Neck", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.11f, 0.05f, 0.11f), d.skin);
            var head = Part(neck, "Skin_Head", PrimitiveType.Sphere, new Vector3(0f, 0.17f, 0.01f), new Vector3(0.25f, 0.28f, 0.26f), d.skin, HitZone.Head);
            head.GetComponent<SphereCollider>().radius = 0.6f; // 헤드샷 판정 약간 넉넉하게
            Part(neck, "Skin_Jaw", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.06f), new Vector3(0.15f, 0.06f, 0.12f), d.skin);
            Part(neck, "Shirt_Hair", PrimitiveType.Sphere, new Vector3(0f, 0.24f, -0.02f), new Vector3(0.26f, 0.16f, 0.25f), d.shoe);
            Part(neck, "Eye_L", PrimitiveType.Sphere, new Vector3(-0.055f, 0.19f, 0.12f), Vector3.one * 0.04f, d.lampOn);
            Part(neck, "Eye_R", PrimitiveType.Sphere, new Vector3(0.055f, 0.19f, 0.12f), Vector3.one * 0.04f, d.lampOn);
            var helmet = Part(neck, "Gear_Helmet", PrimitiveType.Sphere, new Vector3(0f, 0.24f, 0f), new Vector3(0.31f, 0.22f, 0.32f), d.gear);
            Part(helmet.transform, "Gear_Visor", PrimitiveType.Cube, new Vector3(0f, -0.25f, 0.42f), new Vector3(0.9f, 0.35f, 0.08f), d.windowMat);
            helmet.SetActive(false);
            var eye = JointT(neck, "Eye", new Vector3(0f, 0.18f, 0.08f));

            foreach (var side in new[] { "L", "R" })
            {
                float x = side == "L" ? -1f : 1f;
                var shoulder = JointT(spine, "Shoulder" + side, new Vector3(0.27f * x, 0.47f, 0f));
                Part(shoulder, "Shirt_UpperArm" + side, PrimitiveType.Cube, new Vector3(0f, -0.14f, 0f), new Vector3(0.12f, 0.3f, 0.12f), d.clothMat, HitZone.Arm);
                var elbow = JointT(shoulder, "Elbow" + side, new Vector3(0f, -0.29f, 0f));
                Part(elbow, "Skin_Forearm" + side, PrimitiveType.Cube, new Vector3(0f, -0.13f, 0f), new Vector3(0.1f, 0.27f, 0.1f), d.skin, HitZone.Arm);
                Part(elbow, "Skin_Hand" + side, PrimitiveType.Cube, new Vector3(0f, -0.3f, 0.01f), new Vector3(0.08f, 0.1f, 0.05f), d.skin);
                var anchor = JointT(elbow, "HandAnchor" + side, new Vector3(0f, -0.3f, 0.02f));

                var hip = JointT(hips, "Hip" + side, new Vector3(0.1f * x, -0.04f, 0f));
                Part(hip, "Pants_Thigh" + side, PrimitiveType.Cube, new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.44f, 0.17f), d.denim, HitZone.Leg);
                var knee = JointT(hip, "Knee" + side, new Vector3(0f, -0.44f, 0f));
                Part(knee, "Pants_Shin" + side, PrimitiveType.Cube, new Vector3(0f, -0.2f, 0f), new Vector3(0.14f, 0.4f, 0.14f), d.denim, HitZone.Leg);
                Part(knee, "Shoes_Foot" + side, PrimitiveType.Cube, new Vector3(0f, -0.43f, 0.05f), new Vector3(0.13f, 0.07f, 0.26f), d.shoe);

                if (side != "R") continue;
                // 오른손 소품 (팔 방향 = -Y 로 뻗음)
                var pipe = JointT(anchor, "Prop_Pipe", Vector3.zero);
                Part(pipe, "PipeMesh", PrimitiveType.Cylinder, new Vector3(0f, -0.3f, 0f), new Vector3(0.045f, 0.36f, 0.045f), d.metalMat);
                pipe.gameObject.SetActive(false);
                var knife = JointT(anchor, "Prop_Knife", Vector3.zero);
                Part(knife, "KnifeMesh", PrimitiveType.Cube, new Vector3(0f, -0.14f, 0f), new Vector3(0.01f, 0.22f, 0.04f), d.metalMat);
                knife.gameObject.SetActive(false);
                var bat = JointT(anchor, "Prop_Bat", Vector3.zero);
                Part(bat, "BatMesh", PrimitiveType.Cylinder, new Vector3(0f, -0.35f, 0f), new Vector3(0.06f, 0.36f, 0.06f), d.gunWood);
                bat.gameObject.SetActive(false);
                var pistol = JointT(anchor, "Prop_Pistol", Vector3.zero);
                Part(pistol, "PistolSlide", PrimitiveType.Cube, new Vector3(0f, -0.1f, 0.03f), new Vector3(0.035f, 0.18f, 0.05f), d.gunMetal);
                Part(pistol, "PistolGrip", PrimitiveType.Cube, new Vector3(0f, -0.01f, -0.01f), new Vector3(0.03f, 0.05f, 0.09f), d.gunWood);
                JointT(pistol, "Muzzle", new Vector3(0f, -0.2f, 0.03f));
                pistol.gameObject.SetActive(false);
                var rifle = JointT(anchor, "Prop_Rifle", Vector3.zero);
                Part(rifle, "RifleBody", PrimitiveType.Cube, new Vector3(0f, -0.22f, 0.03f), new Vector3(0.05f, 0.5f, 0.07f), d.gunMetal);
                Part(rifle, "RifleStock", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.045f, 0.25f, 0.08f), d.gunWood);
                Part(rifle, "RifleMag", PrimitiveType.Cube, new Vector3(0f, -0.12f, -0.06f), new Vector3(0.03f, 0.06f, 0.1f), d.gunMetal);
                JointT(rifle, "MuzzleRifle", new Vector3(0f, -0.5f, 0.03f));
                rifle.gameObject.SetActive(false);
            }

            var ec = root.AddComponent<EnemyController>();
            var ev = root.AddComponent<EnemyVisual>();
            var renderers = visual.GetComponentsInChildren<Renderer>(true);
            Edit(ev, so => Set(so, "visualRoot", visual));
            Edit(ec, so =>
            {
                Set(so, "eye", eye);
                Set(so, "visualRoot", visual);
                Set(so, "visual", ev);
                Set(so, "pickupPrefab", pickupPrefab);
                Set(so, "helmetVisual", helmet);
                Set(so, "vestVisual", vest);
                SetList(so, "bodyRenderers", renderers.Length, (el, i) => SetProp(el, renderers[i], "bodyRenderers"));
            });

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Enemy.prefab");
            DestroyImmediate(root);
            return prefab.GetComponent<EnemyController>();
        }

        /// <summary>바닥 아이템: 나무 상자 + 떠다니는 아이콘</summary>
        private ItemPickup BuildPickupPrefabV3(DB d)
        {
            var root = new GameObject("Pickup");
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.4f, 0.35f, 0.4f);
            col.center = new Vector3(0f, 0.05f, 0f);
            var box = Prim(PrimitiveType.Cube, "Box", root.transform, new Vector3(0f, -0.02f, 0f), new Vector3(0.3f, 0.2f, 0.24f), d.crate);
            DestroyImmediate(box.GetComponent<Collider>());
            var iconGO = new GameObject("Icon");
            iconGO.transform.SetParent(root.transform, false);
            iconGO.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            iconGO.transform.localScale = Vector3.one * 0.35f;
            var sr = iconGO.AddComponent<SpriteRenderer>();
            sr.shadowCastingMode = ShadowCastingMode.Off;

            var pickup = root.AddComponent<ItemPickup>();
            Edit(pickup, so =>
            {
                Set(so, "visual", box.GetComponent<Renderer>());
                Set(so, "iconRenderer", sr);
            });
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Pickup.prefab");
            DestroyImmediate(root);
            return prefab.GetComponent<ItemPickup>();
        }

        #endregion

        #region 사운드 / DB / 후처리 / 하늘

        private static readonly Dictionary<SoundId, (float vol, float dist)> SoundDefaults = new Dictionary<SoundId, (float, float)>
        {
            { SoundId.Footstep, (0.45f, 15f) }, { SoundId.Land, (0.6f, 15f) }, { SoundId.Swing, (0.6f, 10f) }, { SoundId.Push, (0.7f, 10f) },
            { SoundId.HitFlesh, (0.8f, 25f) }, { SoundId.HitHead, (0.9f, 25f) }, { SoundId.HitWall, (0.6f, 20f) }, { SoundId.HitMetal, (0.7f, 25f) },
            { SoundId.ShotRevolver, (1f, 120f) }, { SoundId.ShotShotgun, (1f, 130f) }, { SoundId.ShotRifle, (1f, 140f) }, { SoundId.ShotSmg, (0.9f, 120f) },
            { SoundId.DryFire, (0.6f, 8f) }, { SoundId.ReloadShell, (0.7f, 10f) }, { SoundId.ReloadMag, (0.7f, 10f) }, { SoundId.ShotgunPump, (0.7f, 12f) },
            { SoundId.DoorHit, (0.9f, 40f) }, { SoundId.DoorBreak, (1f, 50f) }, { SoundId.DoorOpen, (0.5f, 15f) }, { SoundId.DoorLocked, (0.6f, 10f) },
            { SoundId.MetalDoorPry, (0.9f, 50f) }, { SoundId.ZombieGroan, (0.7f, 25f) }, { SoundId.ZombieAttack, (0.9f, 25f) }, { SoundId.ZombieDeath, (0.8f, 25f) },
            { SoundId.ZombieScream, (1f, 60f) }, { SoundId.HumanShout, (0.9f, 35f) }, { SoundId.HumanDeath, (0.8f, 30f) }, { SoundId.PlayerHurt, (0.8f, 10f) },
            { SoundId.PlayerBite, (1f, 10f) }, { SoundId.Heartbeat, (0.8f, 5f) }, { SoundId.Explosion, (1f, 150f) }, { SoundId.FireLoop, (0.7f, 25f) },
            { SoundId.GlassBreak, (0.8f, 40f) }, { SoundId.CanClatter, (0.7f, 40f) }, { SoundId.Pickup, (0.5f, 8f) }, { SoundId.Eat, (0.6f, 8f) },
            { SoundId.Bandage, (0.6f, 8f) }, { SoundId.Craft, (0.6f, 8f) }, { SoundId.UIClick, (0.5f, 5f) }, { SoundId.UIOpen, (0.5f, 5f) },
            { SoundId.DiceRoll, (0.6f, 5f) }, { SoundId.DiceSuccess, (0.6f, 5f) }, { SoundId.DiceFail, (0.6f, 5f) }, { SoundId.LevelUp, (0.6f, 5f) },
            { SoundId.Siren, (0.6f, 200f) }, { SoundId.TvStatic, (0.4f, 10f) }, { SoundId.RadioStatic, (0.6f, 12f) }, { SoundId.NewsJingle, (0.6f, 10f) },
            { SoundId.DistantScream, (0.6f, 200f) }
        };

        private static AudioLibrary BuildAudioLibrary()
        {
            var lib = LoadOrCreate<AudioLibrary>($"{DataDir}/AudioLibrary.asset");
            var ids = new List<SoundId>();
            foreach (SoundId id in Enum.GetValues(typeof(SoundId))) if (id != SoundId.None) ids.Add(id);

            var sfxFiles = new List<string>(FilesIn(SfxDir, "*.wav"));
            Edit(lib, so =>
            {
                SetList(so, "sounds", ids.Count, (el, i) =>
                {
                    var id = ids[i];
                    var clips = new List<AudioClip>();
                    foreach (var f in sfxFiles)
                        if (Path.GetFileNameWithoutExtension(f).StartsWith(id + "_")) clips.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(f));
                    var d = SoundDefaults.TryGetValue(id, out var v) ? v : (0.7f, 30f);
                    bool voice = id.ToString().StartsWith("Zombie") || id.ToString().StartsWith("Human") || id == SoundId.PlayerHurt;
                    bool ui = id.ToString().StartsWith("UI") || id.ToString().StartsWith("Dice") || id == SoundId.LevelUp || id == SoundId.NewsJingle;

                    Rel(el, "id", id);
                    Rel(el, "volume", d.Item1);
                    Rel(el, "maxDistance", d.Item2);
                    Rel(el, "pitch", ui ? new Vector2(1f, 1f) : voice ? new Vector2(0.85f, 1.1f) : new Vector2(0.92f, 1.08f));
                    var arr = el.FindPropertyRelative("clips");
                    arr.arraySize = clips.Count;
                    for (int k = 0; k < clips.Count; k++) arr.GetArrayElementAtIndex(k).objectReferenceValue = clips[k];
                });

                var moods = new[] { MusicMood.Title, MusicMood.Explore, MusicMood.Night, MusicMood.Combat, MusicMood.Ending };
                SetList(so, "music", moods.Length, (el, i) =>
                {
                    Rel(el, "mood", moods[i]);
                    Rel(el, "clip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicDir}/Music_{moods[i]}.wav"));
                    Rel(el, "volume", moods[i] == MusicMood.Combat ? 0.6f : 0.5f);
                });
                Set(so, "ambience", AssetDatabase.LoadAssetAtPath<AudioClip>($"{MusicDir}/Ambience_City.wav"));
            });
            return lib;
        }

        private static GameDatabase BuildGameDatabase()
        {
            var gdb = LoadOrCreate<GameDatabase>($"{DataDir}/GameDatabase.asset");
            var items = new List<ItemData>();
            foreach (var guid in AssetDatabase.FindAssets("t:ItemData", new[] { DataDir }))
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guid));
                if (item != null && !items.Contains(item)) items.Add(item);
            }
            var enemies = new List<EnemyData>();
            foreach (var guid in AssetDatabase.FindAssets("t:EnemyData", new[] { DataDir }))
            {
                var e = AssetDatabase.LoadAssetAtPath<EnemyData>(AssetDatabase.GUIDToAssetPath(guid));
                if (e != null) enemies.Add(e);
            }
            Edit(gdb, so =>
            {
                SetList(so, "items", items.Count, (el, i) => SetProp(el, items[i], "items"));
                SetList(so, "enemies", enemies.Count, (el, i) => SetProp(el, enemies[i], "enemies"));
            });
            return gdb;
        }

        /// <summary>URP 후처리: 톤매핑, 블룸, 비네트, 색 보정(채도 낮춤), 필름 그레인</summary>
        private static void BuildPostProcessing(Camera cam)
        {
            string path = $"{Root}/Settings_PostFX.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            EnsureFolder(Root);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.7f);
            bloom.threshold.Override(1f);
            bloom.scatter.Override(0.65f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.32f);
            vig.smoothness.Override(0.45f);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(-22f);
            color.contrast.Override(14f);
            color.colorFilter.Override(new Color(1f, 0.97f, 0.93f));
            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Medium1);
            grain.intensity.Override(0.25f);
            var ca = profile.Add<ChromaticAberration>(true);
            ca.intensity.Override(0.08f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var volGO = new GameObject("PostProcess (Global Volume)");
            var vol = volGO.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
        }

        private static void BuildSky()
        {
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return;
            string path = $"{MatDir}/M_Skybox.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 1.3f);
            sky.SetColor("_SkyTint", new Color(0.55f, 0.48f, 0.45f));
            sky.SetColor("_GroundColor", new Color(0.18f, 0.17f, 0.16f));
            sky.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }

        #endregion

        #region 저장 ID

        /// <summary>저장 대상 컴포넌트가 붙은 씬 오브젝트에 고유 ID 부여</summary>
        private static void AssignSaveIds()
        {
            int n = 0;
            foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(mb is ISaveable)) continue;
                var sid = mb.GetComponent<SaveId>();
                if (sid == null) sid = mb.gameObject.AddComponent<SaveId>();
                if (!string.IsNullOrEmpty(sid.Id)) continue;
                var so = new SerializedObject(sid);
                so.FindProperty("id").stringValue = Guid.NewGuid().ToString("N");
                so.ApplyModifiedPropertiesWithoutUndo();
                n++;
            }
            Debug.Log($"[ZombieDice] 저장 ID {n}개 부여");
        }

        #endregion
    }
}
