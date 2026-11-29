using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZombieDice
{
    // 1인칭 모델에 쓰는 머티리얼 묶음 (Setup Window 가 텍스처 머티리얼을 넣어 준다)
    [Serializable]
    public class ViewModelMaterials
    {
        public Material metal;
        public Material darkMetal;
        public Material wood;
        public Material skin;
        public Material sleeve;
        public Material grip;
        public Material red;
        public Material glass;
        public Material cloth;
    }

    /// <summary>
    /// 무기 / 손 절차적 모델 생성기 (기본 도형 메시 조합, 콜라이더 없음).
    /// 원점 = 오른손 위치. 근접무기는 손잡이가 +Y, 총은 총열이 +Z 방향.
    /// 총은 "Muzzle" 자식을 만든다 (총구 화염 위치).
    /// </summary>
    public static class WeaponModelFactory
    {
        private static readonly Dictionary<PrimitiveType, Mesh> Meshes = new Dictionary<PrimitiveType, Mesh>();

        // 콜라이더 없는 기본 도형 메시 (한 번만 만들어 캐싱)
        public static Mesh PrimitiveMesh(PrimitiveType type)
        {
            if (Meshes.TryGetValue(type, out var m) && m != null) return m;
            var temp = GameObject.CreatePrimitive(type);
            m = temp.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.DestroyImmediate(temp);
            Meshes[type] = m;
            return m;
        }

        public static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = PrimitiveMesh(type);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private static Transform Empty(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        public static WeaponModel Resolve(WeaponData w)
        {
            if (w == null) return WeaponModel.Auto;
            if (w.Model != WeaponModel.Auto) return w.Model;
            switch (w.WeaponType)
            {
                case WeaponType.Gun:
                    if (w.PelletCount > 1) return WeaponModel.Shotgun;
                    if (w.ReloadStyle == ReloadStyle.SingleRound) return WeaponModel.Revolver;
                    return w.MagazineSize > 40 ? WeaponModel.Smg : WeaponModel.Rifle;
                case WeaponType.Throwable:
                    return WeaponModel.Grenade;
                default:
                    if (w.IsSharp) return w.AttackStyle == AttackStyle.Stab ? WeaponModel.Knife : WeaponModel.Machete;
                    if (w.CanPry) return WeaponModel.Crowbar;
                    if (w.DoorBreakPower >= 3) return WeaponModel.Sledgehammer;
                    if (w.DoorBreakPower > 0) return WeaponModel.Hammer;
                    return w.AttackStyle == AttackStyle.Stab ? WeaponModel.Rod : WeaponModel.Baton;
            }
        }

        public static bool IsTwoHanded(WeaponModel m) =>
            m == WeaponModel.Shotgun || m == WeaponModel.Rifle || m == WeaponModel.Smg || m == WeaponModel.Sledgehammer;

        public static bool IsGunModel(WeaponModel m) =>
            m == WeaponModel.Revolver || m == WeaponModel.Shotgun || m == WeaponModel.Rifle || m == WeaponModel.Smg;

        /// <summary>무기 모델 + 손/팔 생성</summary>
        public static GameObject Build(WeaponModel kind, Transform parent, ViewModelMaterials m, Color tint)
        {
            var root = new GameObject("VM_" + kind);
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            var t = root.transform;
            var C = PrimitiveType.Cube;
            var Y = PrimitiveType.Cylinder;
            var S = PrimitiveType.Sphere;

            switch (kind)
            {
                case WeaponModel.Knife:
                    Part(t, "Handle", C, new Vector3(0f, 0.01f, 0f), new Vector3(0.026f, 0.11f, 0.032f), m.wood);
                    Part(t, "Bolster", C, new Vector3(0f, 0.07f, 0f), new Vector3(0.03f, 0.012f, 0.036f), m.metal);
                    Part(t, "Blade", C, new Vector3(0f, 0.16f, 0.004f), new Vector3(0.006f, 0.17f, 0.034f), m.metal);
                    Part(t, "Tip", C, new Vector3(0f, 0.25f, -0.006f), new Vector3(0.0055f, 0.03f, 0.022f), m.metal, new Vector3(-30f, 0f, 0f));
                    break;

                case WeaponModel.Hammer:
                    Part(t, "Handle", Y, new Vector3(0f, 0.11f, 0f), new Vector3(0.028f, 0.16f, 0.028f), m.wood);
                    Part(t, "Head", C, new Vector3(0f, 0.28f, 0.015f), new Vector3(0.036f, 0.04f, 0.12f), m.darkMetal);
                    Part(t, "Claw", C, new Vector3(0f, 0.29f, -0.065f), new Vector3(0.03f, 0.02f, 0.05f), m.darkMetal, new Vector3(25f, 0f, 0f));
                    break;

                case WeaponModel.Rod:
                    Part(t, "Rod", Y, new Vector3(0f, 0.3f, 0f), new Vector3(0.016f, 0.45f, 0.016f), m.metal);
                    Part(t, "Hook", Y, new Vector3(0f, 0.75f, 0.02f), new Vector3(0.012f, 0.04f, 0.012f), m.metal, new Vector3(60f, 0f, 0f));
                    break;

                case WeaponModel.Crowbar:
                    Part(t, "Bar", Y, new Vector3(0f, 0.2f, 0f), new Vector3(0.024f, 0.3f, 0.024f), m.red);
                    Part(t, "Bend", Y, new Vector3(0f, 0.52f, 0.035f), new Vector3(0.022f, 0.05f, 0.022f), m.red, new Vector3(45f, 0f, 0f));
                    Part(t, "Claw", C, new Vector3(0f, 0.55f, 0.08f), new Vector3(0.02f, 0.012f, 0.05f), m.red, new Vector3(80f, 0f, 0f));
                    break;

                case WeaponModel.Sledgehammer:
                    Part(t, "Handle", Y, new Vector3(0f, 0.25f, 0f), new Vector3(0.034f, 0.38f, 0.034f), m.wood);
                    Part(t, "Head", C, new Vector3(0f, 0.62f, 0f), new Vector3(0.085f, 0.085f, 0.2f), m.darkMetal);
                    break;

                case WeaponModel.Baton:
                    Part(t, "Grip", Y, new Vector3(0f, 0.02f, 0f), new Vector3(0.032f, 0.08f, 0.032f), m.grip);
                    Part(t, "Shaft", Y, new Vector3(0f, 0.2f, 0f), new Vector3(0.024f, 0.12f, 0.024f), m.darkMetal);
                    Part(t, "Shaft2", Y, new Vector3(0f, 0.38f, 0f), new Vector3(0.018f, 0.08f, 0.018f), m.metal);
                    Part(t, "Tip", S, new Vector3(0f, 0.46f, 0f), Vector3.one * 0.025f, m.metal);
                    break;

                case WeaponModel.Machete:
                    Part(t, "Handle", C, new Vector3(0f, 0.01f, 0f), new Vector3(0.028f, 0.12f, 0.034f), m.grip);
                    Part(t, "Blade", C, new Vector3(0f, 0.27f, 0.008f), new Vector3(0.005f, 0.4f, 0.05f), m.metal);
                    Part(t, "Tip", C, new Vector3(0f, 0.47f, 0.018f), new Vector3(0.0045f, 0.05f, 0.04f), m.metal, new Vector3(-25f, 0f, 0f));
                    break;

                case WeaponModel.Revolver:
                    Part(t, "Grip", C, new Vector3(0f, -0.02f, -0.02f), new Vector3(0.026f, 0.08f, 0.035f), m.wood, new Vector3(-15f, 0f, 0f));
                    Part(t, "Frame", C, new Vector3(0f, 0.035f, 0.025f), new Vector3(0.026f, 0.05f, 0.08f), m.darkMetal);
                    Part(t, "Cylinder", Y, new Vector3(0f, 0.035f, 0.035f), new Vector3(0.045f, 0.022f, 0.045f), m.metal, new Vector3(90f, 0f, 0f));
                    Part(t, "Barrel", Y, new Vector3(0f, 0.045f, 0.12f), new Vector3(0.016f, 0.06f, 0.016f), m.darkMetal, new Vector3(90f, 0f, 0f));
                    Part(t, "Trigger", C, new Vector3(0f, 0.0f, 0.03f), new Vector3(0.006f, 0.025f, 0.006f), m.darkMetal);
                    Empty(t, "Muzzle", new Vector3(0f, 0.045f, 0.185f));
                    break;

                case WeaponModel.Shotgun:
                    Part(t, "Grip", C, new Vector3(0f, -0.02f, -0.03f), new Vector3(0.03f, 0.07f, 0.04f), m.wood, new Vector3(-20f, 0f, 0f));
                    Part(t, "Receiver", C, new Vector3(0f, 0.035f, 0.06f), new Vector3(0.04f, 0.055f, 0.18f), m.darkMetal);
                    Part(t, "Barrel", Y, new Vector3(0f, 0.05f, 0.38f), new Vector3(0.022f, 0.24f, 0.022f), m.darkMetal, new Vector3(90f, 0f, 0f));
                    Part(t, "Tube", Y, new Vector3(0f, 0.022f, 0.34f), new Vector3(0.02f, 0.2f, 0.02f), m.darkMetal, new Vector3(90f, 0f, 0f));
                    Part(t, "Pump", C, new Vector3(0f, 0.02f, 0.3f), new Vector3(0.042f, 0.04f, 0.13f), m.wood);
                    Part(t, "Stock", C, new Vector3(0f, 0.0f, -0.17f), new Vector3(0.036f, 0.07f, 0.22f), m.wood, new Vector3(8f, 0f, 0f));
                    Empty(t, "Muzzle", new Vector3(0f, 0.05f, 0.62f));
                    Empty(t, "LeftHand", new Vector3(0f, 0.0f, 0.3f));
                    break;

                case WeaponModel.Rifle:
                    Part(t, "Grip", C, new Vector3(0f, -0.025f, -0.01f), new Vector3(0.026f, 0.075f, 0.035f), m.wood, new Vector3(-20f, 0f, 0f));
                    Part(t, "Receiver", C, new Vector3(0f, 0.035f, 0.06f), new Vector3(0.042f, 0.06f, 0.24f), m.darkMetal);
                    Part(t, "Handguard", C, new Vector3(0f, 0.035f, 0.26f), new Vector3(0.045f, 0.05f, 0.16f), m.wood);
                    Part(t, "Barrel", Y, new Vector3(0f, 0.05f, 0.42f), new Vector3(0.014f, 0.1f, 0.014f), m.darkMetal, new Vector3(90f, 0f, 0f));
                    Part(t, "FrontSight", C, new Vector3(0f, 0.075f, 0.48f), new Vector3(0.008f, 0.03f, 0.01f), m.darkMetal);
                    Part(t, "Mag", C, new Vector3(0f, -0.04f, 0.12f), new Vector3(0.026f, 0.12f, 0.045f), m.darkMetal, new Vector3(-20f, 0f, 0f));
                    Part(t, "Stock", C, new Vector3(0f, 0.01f, -0.17f), new Vector3(0.034f, 0.06f, 0.22f), m.wood, new Vector3(8f, 0f, 0f));
                    Empty(t, "Muzzle", new Vector3(0f, 0.05f, 0.53f));
                    Empty(t, "LeftHand", new Vector3(0f, 0.01f, 0.26f));
                    break;

                case WeaponModel.Smg:
                    Part(t, "Grip", C, new Vector3(0f, -0.02f, -0.02f), new Vector3(0.026f, 0.07f, 0.035f), m.wood, new Vector3(-20f, 0f, 0f));
                    Part(t, "Shroud", Y, new Vector3(0f, 0.045f, 0.2f), new Vector3(0.04f, 0.16f, 0.04f), m.darkMetal, new Vector3(90f, 0f, 0f));
                    Part(t, "Receiver", C, new Vector3(0f, 0.04f, 0.02f), new Vector3(0.04f, 0.05f, 0.14f), m.darkMetal);
                    Part(t, "Drum", Y, new Vector3(0f, -0.04f, 0.1f), new Vector3(0.12f, 0.025f, 0.12f), m.darkMetal, new Vector3(0f, 0f, 90f));
                    Part(t, "Stock", C, new Vector3(0f, 0.0f, -0.17f), new Vector3(0.04f, 0.07f, 0.24f), m.wood, new Vector3(8f, 0f, 0f));
                    Empty(t, "Muzzle", new Vector3(0f, 0.045f, 0.37f));
                    Empty(t, "LeftHand", new Vector3(0f, -0.01f, 0.2f));
                    break;

                case WeaponModel.Grenade:
                    Part(t, "Body", S, new Vector3(0f, 0.05f, 0.02f), new Vector3(0.06f, 0.075f, 0.06f), m.cloth);
                    Part(t, "Fuse", C, new Vector3(0f, 0.1f, 0.02f), new Vector3(0.02f, 0.025f, 0.02f), m.metal);
                    Part(t, "Lever", C, new Vector3(0f, 0.08f, 0.045f), new Vector3(0.012f, 0.06f, 0.004f), m.metal, new Vector3(-10f, 0f, 0f));
                    break;

                case WeaponModel.Molotov:
                case WeaponModel.Bottle:
                    Part(t, "Bottle", Y, new Vector3(0f, 0.06f, 0.02f), new Vector3(0.06f, 0.07f, 0.06f), m.glass);
                    Part(t, "Neck", Y, new Vector3(0f, 0.15f, 0.02f), new Vector3(0.025f, 0.03f, 0.025f), m.glass);
                    if (kind == WeaponModel.Molotov)
                    {
                        Part(t, "Rag", C, new Vector3(0f, 0.2f, 0.02f), new Vector3(0.03f, 0.05f, 0.012f), m.cloth, new Vector3(0f, 0f, 15f));
                        Part(t, "Fuel", Y, new Vector3(0f, 0.04f, 0.02f), new Vector3(0.058f, 0.04f, 0.058f), m.red);
                    }
                    break;

                case WeaponModel.Can:
                    Part(t, "Can", Y, new Vector3(0f, 0.05f, 0.02f), new Vector3(0.06f, 0.055f, 0.06f), m.metal);
                    Part(t, "Label", Y, new Vector3(0f, 0.05f, 0.02f), new Vector3(0.062f, 0.025f, 0.062f), m.red);
                    break;
            }

            // 손 + 팔
            bool gun = IsGunModel(kind);
            AddHand(t, "HandR", Vector3.zero, m, gun);
            var left = t.Find("LeftHand");
            if (left != null) AddHand(t, "HandL", left.localPosition, m, true, true);
            else if (kind == WeaponModel.Sledgehammer) AddHand(t, "HandL", new Vector3(0f, 0.12f, 0f), m, false, true);

            // 색 보정 (데이터의 worldColor 와 섞지 않음. 필요 시 tint 사용)
            _ = tint;
            return root;
        }

        /// <summary>손(주먹) + 소매 팔뚝. gunGrip 이면 손이 총을 아래에서 잡는 자세</summary>
        public static Transform AddHand(Transform parent, string name, Vector3 pos, ViewModelMaterials m, bool gunGrip, bool left = false)
        {
            var hand = Empty(parent, name, pos);
            float side = left ? -1f : 1f;
            if (gunGrip)
            {
                Part(hand, "Palm", PrimitiveType.Cube, new Vector3(0f, -0.01f, 0f), new Vector3(0.05f, 0.045f, 0.08f), m.skin);
                Part(hand, "Thumb", PrimitiveType.Cube, new Vector3(-0.028f * side, 0.012f, 0.01f), new Vector3(0.016f, 0.016f, 0.05f), m.skin);
                Part(hand, "Forearm", PrimitiveType.Cylinder, new Vector3(0.03f * side, -0.11f, -0.17f), new Vector3(0.065f, 0.16f, 0.065f), m.sleeve, new Vector3(-62f, 0f, -12f * side));
            }
            else
            {
                Part(hand, "Fist", PrimitiveType.Cube, new Vector3(0f, 0f, 0f), new Vector3(0.055f, 0.07f, 0.08f), m.skin);
                Part(hand, "Thumb", PrimitiveType.Cube, new Vector3(-0.03f * side, 0.01f, 0.02f), new Vector3(0.016f, 0.03f, 0.03f), m.skin);
                Part(hand, "Forearm", PrimitiveType.Cylinder, new Vector3(0.02f * side, -0.12f, -0.12f), new Vector3(0.065f, 0.16f, 0.065f), m.sleeve, new Vector3(-45f, 0f, -10f * side));
            }
            return hand;
        }
    }
}
