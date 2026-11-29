using System;
using UnityEngine;

namespace ZombieDice
{
    /// <summary>
    /// 설정값 (PlayerPrefs 저장). 설정 화면에서 바꾸면 Changed 이벤트로 각 시스템이 반영한다.
    /// </summary>
    public static class GameSettings
    {
        private const string KeySens = "zd_sens";
        private const string KeyMaster = "zd_vol_master";
        private const string KeyMusic = "zd_vol_music";
        private const string KeySfx = "zd_vol_sfx";
        private const string KeyFov = "zd_fov";
        private const string KeyBob = "zd_headbob";
        private const string KeyShake = "zd_shake";

        private static bool loaded;
        private static float sensitivity = 1f, master = 0.8f, music = 0.6f, sfx = 0.9f, fov = 75f;
        private static bool headBob = true, shake = true;

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
            loaded = false;
        }

        private static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            sensitivity = PlayerPrefs.GetFloat(KeySens, 1f);
            master = PlayerPrefs.GetFloat(KeyMaster, 0.8f);
            music = PlayerPrefs.GetFloat(KeyMusic, 0.6f);
            sfx = PlayerPrefs.GetFloat(KeySfx, 0.9f);
            fov = PlayerPrefs.GetFloat(KeyFov, 75f);
            headBob = PlayerPrefs.GetInt(KeyBob, 1) == 1;
            shake = PlayerPrefs.GetInt(KeyShake, 1) == 1;
        }

        // 마우스 감도 배율 (0.2 ~ 3)
        public static float Sensitivity { get { EnsureLoaded(); return sensitivity; } set { EnsureLoaded(); sensitivity = Mathf.Clamp(value, 0.2f, 3f); Save(); } }
        public static float MasterVolume { get { EnsureLoaded(); return master; } set { EnsureLoaded(); master = Mathf.Clamp01(value); Save(); } }
        public static float MusicVolume { get { EnsureLoaded(); return music; } set { EnsureLoaded(); music = Mathf.Clamp01(value); Save(); } }
        public static float SfxVolume { get { EnsureLoaded(); return sfx; } set { EnsureLoaded(); sfx = Mathf.Clamp01(value); Save(); } }
        public static float Fov { get { EnsureLoaded(); return fov; } set { EnsureLoaded(); fov = Mathf.Clamp(value, 60f, 95f); Save(); } }
        public static bool HeadBob { get { EnsureLoaded(); return headBob; } set { EnsureLoaded(); headBob = value; Save(); } }
        public static bool ScreenShake { get { EnsureLoaded(); return shake; } set { EnsureLoaded(); shake = value; Save(); } }

        private static void Save()
        {
            PlayerPrefs.SetFloat(KeySens, sensitivity);
            PlayerPrefs.SetFloat(KeyMaster, master);
            PlayerPrefs.SetFloat(KeyMusic, music);
            PlayerPrefs.SetFloat(KeySfx, sfx);
            PlayerPrefs.SetFloat(KeyFov, fov);
            PlayerPrefs.SetInt(KeyBob, headBob ? 1 : 0);
            PlayerPrefs.SetInt(KeyShake, shake ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
